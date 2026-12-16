using Itmas3.Application.Contacts.Import;
using static Itmas3.UnitTests.Application.Contacts.ImportTestData;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>SPEC-0013 RF-16 to RF-19: preview and confirmation of an import.</summary>
public sealed class ImportContactsHandlerTests
{
    private readonly ContactsWorld _world = new();

    [Fact]
    public async Task CA13_a_dry_run_saves_and_records_nothing()
    {
        var result = await ImportAsync(dryRun: true, Row(2, "Cliente C", "Ana Ruiz", phone: "300 000 0001"), Row(3, "Cliente C", null));

        Assert.True(result.DryRun);
        Assert.Null(result.ImportId);
        Assert.Equal((1, 0, 0, 1), (result.New, result.Existing, result.Repeated, result.Invalid));
        Assert.Equal(["Cliente C"], result.NewCustomers);
        Assert.Equal(["Ciudad"], result.IgnoredColumns);
        Assert.Equal([2, 3], result.Rows.Select(row => row.Number));
        Assert.Empty(_world.Customers.Items);
        Assert.Empty(_world.Contacts.Items);
        Assert.Equal(0, _world.UnitOfWork.Executions);
    }

    [Fact]
    public async Task CA14_confirming_does_not_touch_existing_contacts()
    {
        var acme = _world.HasCustomer("Acme");
        var ana = _world.HasContact(acme, "Ana Ruiz", phone: "300 000 0009");

        var result = await ImportAsync(dryRun: false, Row(2, "ACME", "ana ruiz", phone: "300 000 0001"), Row(3, "ACME", "Eva Díaz"));

        Assert.Equal((1, 1), (result.New, result.Existing));
        Assert.Equal(("300 000 0009", 1), (ana.PrimaryPhone, ana.Revision));
        Assert.Equal("Acme", Assert.Single(_world.Customers.Items).Name);
        Assert.Equal(["Ana Ruiz", "Eva Díaz"], _world.Contacts.Items.Select(contact => contact.Name));
        Assert.All(_world.Contacts.Items, contact => Assert.Equal(acme.Id, contact.CustomerId));
    }

    [Fact]
    public async Task CA19_confirming_records_one_event_per_contact_and_customer_and_one_summary()
    {
        var result = await ImportAsync(
            dryRun: false,
            Row(2, "Cliente C", "Ana Ruiz", email: "ana@a.example"),
            Row(3, "Cliente C", "Eva Díaz"),
            Row(4, "Cliente C", "Eva Díaz"),
            Row(5, "Cliente C", null));

        Assert.NotNull(result.ImportId);
        var customer = Assert.Single(_world.Customers.Items);
        Assert.Equal(
            ["contacts.customer.created", "contacts.contact.created", "contacts.contact.created", "contacts.import.completed"], _world.Actions);

        var entries = _world.UnitOfWork.Entries;
        Assert.All(entries.Take(3), entry => Assert.Equal(result.ImportId, ContactsWorld.Json(entry.After).GetProperty("importId").GetGuid()));
        Assert.Equal(customer.Id.ToString(), entries[0].ResourceId);
        Assert.Equal("ana@a.example", ContactsWorld.Json(entries[1].After).GetProperty("email").GetString());
        Assert.Equal("Cliente C", ContactsWorld.Json(entries[1].After).GetProperty("customerName").GetString());

        Assert.Equal(("contact-import", result.ImportId.ToString()), (entries[3].ResourceType, entries[3].ResourceId));
        Assert.Equal("""{"new":2,"existing":0,"repeated":1,"invalid":1,"newCustomers":1}""", ContactsWorld.Json(entries[3].After).GetRawText());
        Assert.Null(entries[3].Before);
    }

    private Task<ContactImportResult> ImportAsync(bool dryRun, params WorkbookRow[] rows) =>
        new ImportContactsHandler(new StubWorkbook(new WorkbookContent(rows, ["Ciudad"])), _world.Customers, _world.Contacts, _world.UnitOfWork, _world.Clock)
            .HandleAsync(new ImportContactsCommand(Stream.Null, dryRun), CancellationToken.None);

    private sealed class StubWorkbook(WorkbookContent content) : IContactWorkbook
    {
        public WorkbookContent Read(Stream stream, CancellationToken cancellationToken) => content;

        public byte[] CreateTemplate() => [];
    }
}
