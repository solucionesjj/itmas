using System.Linq.Expressions;
using Itmas3.Application.Common;
using Itmas3.Application.Contacts.Queries;
using Itmas3.Domain.Contacts;
using Itmas3.Infrastructure.Authorization;
using Itmas3.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Itmas3.Infrastructure.Contacts;

/// <summary>Read-only projections of the emergency contacts (no tracking, parameterised SQL only).</summary>
internal sealed class ContactQueries(AppDbContext db) : IContactQueries
{
    private static readonly Expression<Func<ContactRow, ContactView>> ToView = row => new ContactView(
        row.Contact.Id,
        row.Contact.CustomerId,
        row.Customer.Name,
        row.Contact.Name,
        row.Contact.Position,
        row.Contact.Area,
        row.Contact.Email,
        row.Contact.PrimaryPhone,
        row.Contact.SecondaryPhone,
        row.Contact.WhatsApp,
        row.Contact.Notes,
        row.Contact.Revision);

    public async Task<PagedResult<ContactView>> SearchContactsAsync(ContactFilter filter, CancellationToken cancellationToken)
    {
        var rows = Rows();
        if (filter.CustomerId is { } customerId)
        {
            rows = rows.Where(row => row.Contact.CustomerId == customerId);
        }

        if (filter.WithoutArea)
        {
            rows = rows.Where(row => row.Contact.AreaKey == null);
        }
        else if (!string.IsNullOrWhiteSpace(filter.Area))
        {
            var areaKey = TextKeys.Compact(filter.Area);
            rows = rows.Where(row => row.Contact.AreaKey == areaKey);
        }

        foreach (var word in Words(filter.Search))
        {
            // Each word must appear in some datum of the contact, in the name of its customer or, if it is a phone, in its digits.
            var text = LikePattern.Contains(word)!;
            var customer = LikePattern.Contains(TextKeys.Customer(word)) ?? text;
            var digits = IsPhone(word) ? LikePattern.Contains(TextKeys.Digits(word))! : text;
            rows = rows.Where(row => EF.Functions.Like(row.Contact.SearchText, text, LikePattern.Escape)
                || EF.Functions.Like(row.Customer.NameKey, customer, LikePattern.Escape)
                || EF.Functions.Like(row.Contact.SearchText, digits, LikePattern.Escape));
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await Ordered(rows, filter.Sort, filter.Descending)
            .ThenBy(row => row.Contact.Id)
            .Skip(filter.Page.Skip).Take(filter.Page.PageSize)
            .Select(ToView)
            .ToListAsync(cancellationToken);
        return new PagedResult<ContactView>(items, filter.Page.Page, filter.Page.PageSize, total);
    }

    public Task<ContactView?> GetContactAsync(Guid id, CancellationToken cancellationToken) =>
        Rows().Where(row => row.Contact.Id == id).Select(ToView).SingleOrDefaultAsync(cancellationToken);

    public async Task<ContactAreasView> ListAreasAsync(Guid? customerId, CancellationToken cancellationToken)
    {
        // The spelling is chosen among all the contacts, also when a customer is chosen: the same area is always written the same way.
        var spellings = await AreaSpelling.Of(db.Contacts.AsNoTracking(), customerId).ToListAsync(cancellationToken);
        var withoutArea = await db.Contacts.CountAsync(
            contact => contact.AreaKey == null && (customerId == null || contact.CustomerId == customerId), cancellationToken);

        return new ContactAreasView(
            [.. spellings.GroupBy(spelling => spelling.Key, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new AreaCount(AreaSpelling.Preferred(group), group.Sum(spelling => spelling.CustomerCount)))
                .Where(area => area.Count > 0)],
            withoutArea);
    }

    public async Task<PagedResult<CustomerView>> SearchCustomersAsync(string? search, string? exactName, PageRequest page, CancellationToken cancellationToken)
    {
        var customers = db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(exactName))
        {
            var nameKey = TextKeys.Customer(exactName);
            customers = customers.Where(customer => customer.NameKey == nameKey);
        }

        foreach (var word in Words(search))
        {
            if (LikePattern.Contains(TextKeys.Customer(word)) is { } pattern)
            {
                customers = customers.Where(customer => EF.Functions.Like(customer.NameKey, pattern, LikePattern.Escape));
            }
        }

        var total = await customers.CountAsync(cancellationToken);
        var items = await Views(customers.OrderBy(customer => customer.NameKey).ThenBy(customer => customer.Id).Skip(page.Skip).Take(page.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<CustomerView>(items, page.Page, page.PageSize, total);
    }

    public Task<CustomerView?> GetCustomerAsync(Guid id, CancellationToken cancellationToken) =>
        Views(db.Customers.AsNoTracking().Where(customer => customer.Id == id)).SingleOrDefaultAsync(cancellationToken);

    private IQueryable<ContactRow> Rows() =>
        db.Contacts.AsNoTracking().Join(
            db.Customers, contact => contact.CustomerId, customer => customer.Id, (contact, customer) => new ContactRow { Contact = contact, Customer = customer });

    private IQueryable<CustomerView> Views(IQueryable<Customer> customers) =>
        customers.Select(customer => new CustomerView(
            customer.Id, customer.Name, db.Contacts.Count(contact => contact.CustomerId == customer.Id), customer.Revision));

    private static IOrderedQueryable<ContactRow> Ordered(IQueryable<ContactRow> rows, ContactSort sort, bool descending) => (sort, descending) switch
    {
        (ContactSort.Name, false) => rows.OrderBy(row => row.Contact.NameKey).ThenBy(row => row.Customer.NameKey),
        (ContactSort.Name, true) => rows.OrderByDescending(row => row.Contact.NameKey).ThenByDescending(row => row.Customer.NameKey),
        // Contacts without an area go last in both directions (RF-4).
        (ContactSort.Area, false) => rows.OrderBy(row => row.Contact.AreaKey == null).ThenBy(row => row.Contact.AreaKey)
            .ThenBy(row => row.Customer.NameKey).ThenBy(row => row.Contact.NameKey),
        (ContactSort.Area, true) => rows.OrderBy(row => row.Contact.AreaKey == null).ThenByDescending(row => row.Contact.AreaKey)
            .ThenBy(row => row.Customer.NameKey).ThenBy(row => row.Contact.NameKey),
        (_, true) => rows.OrderByDescending(row => row.Customer.NameKey).ThenByDescending(row => row.Contact.NameKey),
        _ => rows.OrderBy(row => row.Customer.NameKey).ThenBy(row => row.Contact.NameKey),
    };

    /// <summary>
    /// The words to search, already without accents, capitals or invisible marks, nor the punctuation that separates them:
    /// «Ruiz, Ana» finds Ana Ruiz.
    /// </summary>
    private static IEnumerable<string> Words(string? search) =>
        TextKeys.Fold(search ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Trim(',', ';') is { Length: > 0 } clean ? clean : word);

    private static bool IsPhone(string word) =>
        word.Any(char.IsAsciiDigit) && word.All(c => char.IsAsciiDigit(c) || c is '+' or '-' or '(' or ')' or '.');

    private sealed class ContactRow
    {
        public required Contact Contact { get; init; }

        public required Customer Customer { get; init; }
    }
}
