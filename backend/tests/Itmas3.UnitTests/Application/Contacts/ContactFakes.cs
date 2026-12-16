using System.Text.Json;
using Itmas3.Application.Authorization.Abstractions;
using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Domain.Contacts;
using Itmas3.UnitTests.Application.Inventory;

namespace Itmas3.UnitTests.Application.Contacts;

internal sealed class InMemoryCustomers(InMemoryContacts contacts) : ICustomerRepository
{
    public List<Customer> Items { get; } = [];

    public Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(customer => customer.Id == id));

    public Task<IReadOnlyDictionary<string, Customer>> FindByKeysAsync(IReadOnlyCollection<string> nameKeys, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, Customer>>(Items.Where(customer => nameKeys.Contains(customer.NameKey)).ToDictionary(customer => customer.NameKey));

    public Task<int> CountContactsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(contacts.Items.Count(contact => contact.CustomerId == id));

    public void Add(Customer customer) => Items.Add(customer);

    public void Remove(Customer customer) => Items.Remove(customer);
}

internal sealed class InMemoryContacts : IContactRepository
{
    public List<Contact> Items { get; } = [];

    public Task<Contact?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(contact => contact.Id == id));

    public Task<bool> NameExistsAsync(Guid customerId, string nameKey, Guid? excludeId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Any(contact => contact.CustomerId == customerId && contact.NameKey == nameKey && contact.Id != excludeId));

    public Task<IReadOnlyList<Contact>> ListByCustomersAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Contact>>([.. Items.Where(contact => customerIds.Contains(contact.CustomerId))]);

    public Task<IReadOnlyDictionary<string, string>> FindAreaSpellingsAsync(IReadOnlyCollection<string> areaKeys, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(Items
            .Where(contact => contact.AreaKey is not null && areaKeys.Contains(contact.AreaKey))
            .GroupBy(contact => contact.AreaKey!)
            .ToDictionary(
                group => group.Key,
                group => group.GroupBy(contact => contact.Area!).OrderByDescending(spelling => spelling.Count()).ThenBy(spelling => spelling.Min(contact => contact.CreatedAt)).First().Key));

    public void Add(Contact contact) => Items.Add(contact);

    public void AddRange(IEnumerable<Contact> contacts) => Items.AddRange(contacts);

    public void Remove(Contact contact) => Items.Remove(contact);
}

/// <summary>Runs the work and keeps the audit entries it recorded, like the real unit of work does inside its transaction.</summary>
internal sealed class RecordingContactsUnitOfWork : IContactsUnitOfWork
{
    public List<AuditEntry> Entries { get; } = [];

    /// <summary>How many operations were started.</summary>
    public int Executions { get; private set; }

    public async Task<T> ExecuteAsync<T>(Func<AuditTrail, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        Executions++;
        var trail = new AuditTrail();
        var result = await work(trail, cancellationToken);
        Entries.AddRange(trail.Entries);
        return result;
    }
}

/// <summary>The repositories, the unit of work and the clock shared by the tests of the contacts use cases.</summary>
internal sealed class ContactsWorld
{
    public static readonly DateTimeOffset Created = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Now = new(2026, 12, 15, 15, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private int _minutes;

    public ContactsWorld()
    {
        Contacts = new InMemoryContacts();
        Customers = new InMemoryCustomers(Contacts);
    }

    public InMemoryContacts Contacts { get; }

    public InMemoryCustomers Customers { get; }

    public RecordingContactsUnitOfWork UnitOfWork { get; } = new();

    public TimeProvider Clock { get; } = new FixedTimeProvider(Now);

    public Customer HasCustomer(string name)
    {
        var customer = Customer.Create(name, Created);
        Customers.Items.Add(customer);
        return customer;
    }

    public Contact HasContact(Customer customer, string name, string? area = null, string? email = null, string? phone = null, string? notes = null)
    {
        var contact = Contact.Create(customer.Id, ContactDetails.Create(Draft(name, area, email, phone, notes)), Created.AddMinutes(_minutes++));
        Contacts.Items.Add(contact);
        return contact;
    }

    public static ContactDraft Draft(string? name, string? area = null, string? email = null, string? phone = null, string? notes = null) =>
        new(name, null, area, email, phone, null, null, notes);

    /// <summary>An audited view as the audit log stores it.</summary>
    public static JsonElement Json(object? view) => JsonSerializer.SerializeToElement(view, WebJson);

    public IEnumerable<string> Actions => UnitOfWork.Entries.Select(entry => entry.Action);
}
