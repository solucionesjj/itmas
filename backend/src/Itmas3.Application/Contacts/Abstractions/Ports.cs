using Itmas3.Application.Authorization.Abstractions;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.Abstractions;

public interface ICustomerRepository
{
    Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The customers whose <see cref="Customer.NameKey"/> is one of <paramref name="nameKeys"/>, by key.</summary>
    Task<IReadOnlyDictionary<string, Customer>> FindByKeysAsync(IReadOnlyCollection<string> nameKeys, CancellationToken cancellationToken);

    /// <summary>Contacts saved for the customer, without the changes pending in the current operation.</summary>
    Task<int> CountContactsAsync(Guid id, CancellationToken cancellationToken);

    void Add(Customer customer);

    void Remove(Customer customer);
}

public interface IContactRepository
{
    Task<Contact?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(Guid customerId, string nameKey, Guid? excludeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Contact>> ListByCustomersAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken);

    /// <summary>
    /// Area key → spelling to use (SPEC-0013 RN-5): the most used one and, on a tie, the one of the oldest contact. Keys
    /// without contacts are not in the result.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> FindAreaSpellingsAsync(IReadOnlyCollection<string> areaKeys, CancellationToken cancellationToken);

    void Add(Contact contact);

    void AddRange(IEnumerable<Contact> contacts);

    void Remove(Contact contact);
}

/// <summary>
/// Executes an operation of the contacts module atomically: persists the changes and the audit entries recorded in the trail
/// (shared audit log of SPEC-0001) in a single transaction. The work can run more than once if the connection fails.
/// Concurrent changes (<c>xmin</c>), unique-index races and a customer deleted meanwhile are reported as
/// <c>ConflictException</c> (409).
/// </summary>
public interface IContactsUnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<AuditTrail, CancellationToken, Task<T>> work, CancellationToken cancellationToken);
}
