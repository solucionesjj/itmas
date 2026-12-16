using Itmas3.Application.Common.Exceptions;
using Itmas3.Application.Contacts.Customers;
using Itmas3.Domain.Common;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>SPEC-0013 RF-14, RN-3 and RN-13: create, rename and delete customers.</summary>
public sealed class CustomerHandlerTests
{
    private readonly ContactsWorld _world = new();

    [Fact]
    public async Task CA08_a_repeated_customer_is_a_conflict()
    {
        _world.HasCustomer("ACME S.A.S.");

        var error = await Assert.ThrowsAsync<ConflictException>(() => CreateAsync("Acme SAS"));

        Assert.Equal("Ya existe el cliente «ACME S.A.S.».", error.Message);
        Assert.Single(_world.Customers.Items);
        Assert.Equal("Acme", (await CreateAsync("Acme")).Name);
    }

    [Fact]
    public async Task CA07_a_customer_without_a_name_is_rejected() =>
        await Assert.ThrowsAsync<DomainException>(() => CreateAsync(" "));

    [Fact]
    public async Task CA27_renaming_to_another_spelling_of_itself_is_allowed()
    {
        var acme = _world.HasCustomer("Acme");

        var renamed = await RenameAsync(acme.Id, 1, "ACME");

        Assert.Equal("ACME", renamed.Name);
        Assert.Equal(2, renamed.Revision);
    }

    [Fact]
    public async Task Renaming_to_another_customer_is_a_conflict_and_moves_nothing()
    {
        var acme = _world.HasCustomer("Acme");
        var target = _world.HasCustomer("ACME S.A.S.");
        var ana = _world.HasContact(acme, "Ana Ruiz");

        var error = await Assert.ThrowsAsync<ConflictException>(() => RenameAsync(acme.Id, 1, "ACME SAS"));

        Assert.Contains("«ACME S.A.S.»", error.Message, StringComparison.Ordinal);
        Assert.Equal("Acme", acme.Name);
        Assert.Equal(acme.Id, ana.CustomerId);
        Assert.Contains(target, _world.Customers.Items);
        Assert.Empty(_world.UnitOfWork.Entries);
    }

    [Fact]
    public async Task CA11_an_old_revision_is_rejected()
    {
        var acme = _world.HasCustomer("Acme");
        acme.Rename("ACME", ContactsWorld.Now);

        var error = await Assert.ThrowsAsync<PreconditionFailedException>(() => RenameAsync(acme.Id, 1, "Otra"));

        Assert.Equal("Otra persona modificó este cliente. Recarga los datos e inténtalo de nuevo.", error.Message);
        Assert.Equal("ACME", acme.Name);
    }

    [Fact]
    public async Task The_revision_is_checked_before_the_name()
    {
        var acme = _world.HasCustomer("Acme");

        await Assert.ThrowsAsync<PreconditionFailedException>(() => RenameAsync(acme.Id, 7, ""));
        await Assert.ThrowsAsync<NotFoundException>(() => RenameAsync(Guid.CreateVersion7(), 1, ""));
    }

    [Theory]
    [InlineData(5, "El cliente tiene 5 contactos. Elimínalos o pásalos a otro cliente antes.")]
    [InlineData(1, "El cliente tiene 1 contacto. Elimínalo o pásalo a otro cliente antes.")]
    public async Task CA12_a_customer_with_contacts_is_not_deleted(int contacts, string message)
    {
        var acme = _world.HasCustomer("Acme");
        for (var i = 1; i <= contacts; i++)
        {
            _world.HasContact(acme, $"Persona {i}");
        }

        var error = await Assert.ThrowsAsync<ConflictException>(() => DeleteAsync(acme.Id));

        Assert.Equal(message, error.Message);
        Assert.Contains(acme, _world.Customers.Items);
        Assert.Empty(_world.UnitOfWork.Entries);
    }

    [Fact]
    public async Task CA12_a_customer_without_contacts_is_deleted()
    {
        var acme = _world.HasCustomer("Acme");

        await DeleteAsync(acme.Id);

        Assert.Empty(_world.Customers.Items);
        await Assert.ThrowsAsync<NotFoundException>(() => DeleteAsync(acme.Id));
    }

    [Fact]
    public async Task CA19_every_change_records_the_name_before_and_after()
    {
        var acme = await CreateAsync("Acme");
        await RenameAsync(acme.Id, 1, "Otra");
        await DeleteAsync(acme.Id);

        Assert.Collection(
            _world.UnitOfWork.Entries,
            created =>
            {
                Assert.Equal(("contacts.customer.created", "customer", acme.Id.ToString()), (created.Action, created.ResourceType, created.ResourceId));
                Assert.Null(created.Before);
                Assert.Equal("Acme", ContactsWorld.Json(created.After).GetProperty("name").GetString());
                Assert.False(ContactsWorld.Json(created.After).TryGetProperty("importId", out _));
            },
            updated =>
            {
                Assert.Equal("contacts.customer.updated", updated.Action);
                Assert.Equal("Acme", ContactsWorld.Json(updated.Before).GetProperty("name").GetString());
                Assert.Equal("Otra", ContactsWorld.Json(updated.After).GetProperty("name").GetString());
            },
            deleted =>
            {
                Assert.Equal("contacts.customer.deleted", deleted.Action);
                Assert.Equal("Otra", ContactsWorld.Json(deleted.Before).GetProperty("name").GetString());
                Assert.Null(deleted.After);
            });
    }

    [Fact]
    public async Task CA19_saving_without_changes_records_nothing()
    {
        var acme = _world.HasCustomer("Acme");

        Assert.Equal(1, (await RenameAsync(acme.Id, 1, "Acme")).Revision);

        Assert.Empty(_world.UnitOfWork.Entries);
    }

    private Task<Itmas3.Domain.Contacts.Customer> CreateAsync(string? name) =>
        new CreateCustomerHandler(_world.Customers, _world.UnitOfWork, _world.Clock).HandleAsync(name, CancellationToken.None);

    private Task<Itmas3.Domain.Contacts.Customer> RenameAsync(Guid id, int revision, string? name) =>
        new RenameCustomerHandler(_world.Customers, _world.UnitOfWork, _world.Clock).HandleAsync(new RenameCustomerCommand(id, revision, name), CancellationToken.None);

    private Task DeleteAsync(Guid id) =>
        new DeleteCustomerHandler(_world.Customers, _world.UnitOfWork).HandleAsync(id, CancellationToken.None);
}
