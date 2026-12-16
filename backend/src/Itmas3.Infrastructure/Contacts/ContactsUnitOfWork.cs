using System.Diagnostics;
using System.Text.Json;
using Itmas3.Application.Abstractions.Identity;
using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Application.Authorization.Abstractions;
using Itmas3.Application.Common.Exceptions;
using Itmas3.Infrastructure.Persistence;
using Itmas3.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Itmas3.Infrastructure.Contacts;

/// <summary>
/// Transactional boundary of the contacts operations (SPEC-0013 §12.3): the changes and their audit entries are committed together.
/// Concurrent changes (xmin), unique-index races (a repeated name) and a customer deleted or merged while a contact was added
/// to it (foreign key) are reported as conflicts (409): repeating the operation is enough.
/// </summary>
internal sealed class ContactsUnitOfWork(AppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider) : IContactsUnitOfWork
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<T> ExecuteAsync<T>(Func<AuditTrail, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        try
        {
            return await RunAsync(work, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw Changed(exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("Ya existe un registro con esos datos. Inténtalo de nuevo.", exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            // PostgreSQL 18 reports a delete refused by ON DELETE RESTRICT with its own code; an insert keeps the general one.
            SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation,
        })
        {
            throw Changed(exception);
        }
    }

    private static ConflictException Changed(Exception exception) =>
        new("Los datos cambiaron mientras se guardaban. Inténtalo de nuevo.", exception);

    private Task<T> RunAsync<T>(Func<AuditTrail, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            var trail = new AuditTrail();

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await work(trail, ct);

            var actor = trail.Actor ?? CurrentActor();
            var now = timeProvider.GetUtcNow();
            foreach (var entry in trail.Entries)
            {
                db.AuditEvents.Add(new AuditEventRecord
                {
                    Id = Guid.CreateVersion7(now),
                    OccurredAt = now,
                    ActorUserId = actor.UserId,
                    ActorDisplayName = actor.DisplayName,
                    Action = entry.Action,
                    ResourceType = entry.ResourceType,
                    ResourceId = entry.ResourceId,
                    Result = "success",
                    Before = entry.Before is null ? null : JsonSerializer.Serialize(entry.Before, JsonOptions),
                    After = entry.After is null ? null : JsonSerializer.Serialize(entry.After, JsonOptions),
                    TraceId = Activity.Current?.TraceId.ToString(),
                });
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }

    /// <summary>The signed-in user for operations made from the UI; the system otherwise.</summary>
    private AuditActor CurrentActor() =>
        currentUser.ApplicationUserId is { } userId
            ? new AuditActor(userId, currentUser.DisplayName ?? currentUser.Username ?? "Desconocido")
            : AuditActor.System;
}
