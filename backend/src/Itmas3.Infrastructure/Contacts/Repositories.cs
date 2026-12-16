using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Domain.Contacts;
using Itmas3.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Itmas3.Infrastructure.Contacts;

internal sealed class CustomerRepository(AppDbContext db) : ICustomerRepository
{
    public Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Customers.SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<string, Customer>> FindByKeysAsync(IReadOnlyCollection<string> nameKeys, CancellationToken cancellationToken)
    {
        var wanted = nameKeys.ToArray();
        return await db.Customers.Where(customer => wanted.Contains(customer.NameKey))
            .ToDictionaryAsync(customer => customer.NameKey, StringComparer.Ordinal, cancellationToken);
    }

    public Task<int> CountContactsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Contacts.CountAsync(contact => contact.CustomerId == id, cancellationToken);

    public void Add(Customer customer) => db.Customers.Add(customer);

    public void Remove(Customer customer) => db.Customers.Remove(customer);
}

internal sealed class ContactRepository(AppDbContext db) : IContactRepository
{
    public Task<Contact?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Contacts.SingleOrDefaultAsync(contact => contact.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(Guid customerId, string nameKey, Guid? excludeId, CancellationToken cancellationToken) =>
        db.Contacts.AnyAsync(contact => contact.CustomerId == customerId && contact.NameKey == nameKey && contact.Id != excludeId, cancellationToken);

    public async Task<IReadOnlyList<Contact>> ListByCustomersAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken)
    {
        var wanted = customerIds.ToArray();
        return await db.Contacts.Where(contact => wanted.Contains(contact.CustomerId)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> FindAreaSpellingsAsync(IReadOnlyCollection<string> areaKeys, CancellationToken cancellationToken)
    {
        var wanted = areaKeys.ToArray();
        var spellings = await AreaSpelling.Of(db.Contacts.AsNoTracking().Where(contact => wanted.Contains(contact.AreaKey)), null).ToListAsync(cancellationToken);
        return spellings.GroupBy(spelling => spelling.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, AreaSpelling.Preferred, StringComparer.Ordinal);
    }

    public void Add(Contact contact) => db.Contacts.Add(contact);

    public void AddRange(IEnumerable<Contact> contacts) => db.Contacts.AddRange(contacts);

    public void Remove(Contact contact) => db.Contacts.Remove(contact);
}

/// <summary>One way of writing an area (SPEC-0013 RN-5) and how many contacts use it, in all and in the chosen customer.</summary>
internal sealed class AreaSpelling
{
    public required string Key { get; init; }

    public required string Name { get; init; }

    public int Count { get; init; }

    public int CustomerCount { get; init; }

    public DateTimeOffset Oldest { get; init; }

    public static IQueryable<AreaSpelling> Of(IQueryable<Contact> contacts, Guid? customerId) =>
        contacts.Where(contact => contact.AreaKey != null)
            .GroupBy(contact => new { contact.AreaKey, contact.Area })
            .Select(group => new AreaSpelling
            {
                Key = group.Key.AreaKey!,
                Name = group.Key.Area!,
                Count = group.Count(),
                CustomerCount = group.Count(contact => customerId == null || contact.CustomerId == customerId),
                Oldest = group.Min(contact => contact.CreatedAt),
            });

    /// <summary>The most used spelling and, on a tie, the one of the oldest contact.</summary>
    public static string Preferred(IEnumerable<AreaSpelling> spellings) =>
        spellings.OrderByDescending(spelling => spelling.Count)
            .ThenBy(spelling => spelling.Oldest)
            .ThenBy(spelling => spelling.Name, StringComparer.Ordinal)
            .First().Name;
}
