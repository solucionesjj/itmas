using Itmas3.Application.Common;

namespace Itmas3.Application.Contacts.Queries;

public enum ContactSort
{
    Customer,
    Name,
    Area,
}

/// <summary>Filters of the contact list (SPEC-0013 RF-2 to RF-4). All of them must be met. <see cref="Area"/> and <see cref="WithoutArea"/> exclude each other.</summary>
public sealed record ContactFilter(
    string? Search,
    Guid? CustomerId,
    string? Area,
    bool WithoutArea,
    ContactSort Sort,
    bool Descending,
    PageRequest Page);

public sealed record ContactView(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string Name,
    string? Position,
    string? Area,
    string? Email,
    string? PrimaryPhone,
    string? SecondaryPhone,
    string? WhatsApp,
    string? Notes,
    int Revision);

public sealed record CustomerView(Guid Id, string Name, int ContactCount, int Revision);

public sealed record AreaCount(string Name, int Count);

/// <summary>The existing areas, each one with its most used spelling, and how many contacts have none.</summary>
public sealed record ContactAreasView(IReadOnlyList<AreaCount> Items, int WithoutArea);

/// <summary>Read side of the emergency contacts (SPEC-0013 §12.1): read-only projections with no domain rules.</summary>
public interface IContactQueries
{
    /// <summary>
    /// Contacts that meet the filter. Each word of the search must appear in some datum of the contact or in the name of its
    /// customer, ignoring case and accents; phones are also compared by their digits (RF-3, RN-7).
    /// </summary>
    Task<PagedResult<ContactView>> SearchContactsAsync(ContactFilter filter, CancellationToken cancellationToken);

    Task<ContactView?> GetContactAsync(Guid id, CancellationToken cancellationToken);

    Task<ContactAreasView> ListAreasAsync(Guid? customerId, CancellationToken cancellationToken);

    /// <summary>Customers by name. <paramref name="exactName"/> finds the one that is the same customer (RN-3).</summary>
    Task<PagedResult<CustomerView>> SearchCustomersAsync(string? search, string? exactName, PageRequest page, CancellationToken cancellationToken);

    Task<CustomerView?> GetCustomerAsync(Guid id, CancellationToken cancellationToken);
}
