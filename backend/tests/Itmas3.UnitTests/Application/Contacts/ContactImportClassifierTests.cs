using Itmas3.Application.Contacts.Import;
using Itmas3.Domain.Contacts;
using static Itmas3.UnitTests.Application.Contacts.ImportTestData;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>SPEC-0013 RN-10 to RN-14 and §8.2: what happens to each row of the file.</summary>
public sealed class ContactImportClassifierTests
{
    private readonly ContactsWorld _world = new();
    private readonly Customer _acme;

    public ContactImportClassifierTests()
    {
        _acme = _world.HasCustomer("Acme");
    }

    [Fact]
    public void CA15_each_row_is_classified_with_its_number_and_reason()
    {
        _world.HasContact(_acme, "Luis Mora", phone: "300 000 0002");

        var plan = Classify(
            Row(2, "Acme", "Ana Ruiz", phone: "300 000 0001"),
            Row(3, "ACME", "luis mora", phone: "300 000 0002"),
            Row(4, "Acme", "Ana  Ruíz", phone: "300 000 0001"),
            Row(5, "Acme", null, email: "x"));

        Assert.Equal(
            [(2, ImportRowStatus.New), (3, ImportRowStatus.Existing), (4, ImportRowStatus.Repeated), (5, ImportRowStatus.Invalid)],
            plan.Rows.Select(row => (row.Number, row.Status)));
        Assert.Equal(
            ["El nombre del contacto es obligatorio.", "El correo no es válido. Escribe una sola dirección, como nombre@dominio.com."], plan.Rows[3].Messages);
        Assert.Equal("x", plan.Rows[3].Values[ContactField.Email]);
        Assert.All(plan.Rows.Take(3), row => Assert.Empty(row.Messages));
        Assert.Equal("Ana Ruiz", Assert.Single(plan.NewContacts).Details.Name);
        Assert.Empty(plan.NewCustomers);
    }

    [Fact]
    public void CA15_a_row_with_errors_does_not_make_the_next_one_repeated()
    {
        var plan = Classify(Row(2, "Acme", "Ana Ruiz", email: "x"), Row(3, "Acme", "Ana Ruiz"));

        Assert.Equal([ImportRowStatus.Invalid, ImportRowStatus.New], plan.Rows.Select(row => row.Status));
    }

    [Fact]
    public void CA15_the_customer_is_validated_too()
    {
        var plan = Classify(Row(2, null, "Ana Ruiz"), Row(3, "...", "Ana Ruiz", email: "x"));

        Assert.Equal(["El nombre del cliente es obligatorio."], plan.Rows[0].Messages);
        Assert.Equal(2, plan.Rows[1].Messages.Count);
        Assert.Equal("El nombre del cliente debe tener al menos una letra o un número.", plan.Rows[1].Messages[0]);
    }

    [Fact]
    public void CA15_a_cell_with_an_excel_error_is_the_only_reason_for_its_field()
    {
        var plan = Classify(
            Row(2, "Acme", null, cellErrors: ContactField.Name),
            Row(3, null, "Ana Ruiz", cellErrors: [ContactField.Customer, ContactField.PrimaryPhone]));

        Assert.Equal(["La celda de Contacto tiene un error de Excel."], plan.Rows[0].Messages);
        Assert.Equal(["La celda de Cliente tiene un error de Excel.", "La celda de Número telefónico principal tiene un error de Excel."], plan.Rows[1].Messages);
        Assert.Empty(plan.NewContacts);
    }

    [Fact]
    public void CA14_an_existing_contact_reports_the_phone_that_differs()
    {
        _world.HasContact(_acme, "Ana Ruiz", "TI", "ana@a.example", "300 000 0009");

        var row = Assert.Single(Classify(Row(2, "Acme", "Ana Ruiz", "ti", "ANA@a.example", "300 000 0001")).Rows);

        Assert.Equal(ImportRowStatus.Existing, row.Status);
        Assert.Equal([ContactField.PrimaryPhone], row.DifferentFields);
    }

    [Fact]
    public void CA14_a_datum_that_the_contact_does_not_have_is_different()
    {
        _world.HasContact(_acme, "Ana Ruiz");

        Assert.Equal(
            [ContactField.Area, ContactField.Email, ContactField.PrimaryPhone, ContactField.Notes],
            Assert.Single(Classify(Row(2, "Acme", "Ana Ruiz", "TI", "ana@a.example", "300 000 0001", "Nota")).Rows).DifferentFields);
    }

    [Theory]
    [InlineData(ContactField.Position, "Jefa")]
    [InlineData(ContactField.Area, "Compras")]
    [InlineData(ContactField.Email, "otra@a.example")]
    [InlineData(ContactField.PrimaryPhone, "300 000 0007")]
    [InlineData(ContactField.SecondaryPhone, "300 000 0008")]
    [InlineData(ContactField.WhatsApp, "otra.ana")]
    [InlineData(ContactField.Notes, "Otra nota")]
    public void CA14_every_datum_is_compared(ContactField field, string value)
    {
        var first = new Dictionary<ContactField, string>
        {
            [ContactField.Customer] = "Acme", [ContactField.Name] = "Ana Ruiz", [ContactField.Position] = "Analista", [ContactField.Area] = "TI",
            [ContactField.Email] = "ana@a.example", [ContactField.PrimaryPhone] = "300 000 0001", [ContactField.SecondaryPhone] = "300 000 0002",
            [ContactField.WhatsApp] = "ana.ruiz", [ContactField.Notes] = "Nota",
        };
        var second = new Dictionary<ContactField, string>(first) { [field] = value };

        var rows = Classify(new WorkbookRow(2, first, []), new WorkbookRow(3, second, []), new WorkbookRow(4, first, [])).Rows;

        Assert.Equal([field], rows[1].DifferentFields);
        Assert.Empty(rows[2].DifferentFields);
    }

    [Fact]
    public void Other_separators_are_not_a_difference()
    {
        _world.HasContact(_acme, "Ana Ruiz", phone: "300-000-0001");

        Assert.Empty(Assert.Single(Classify(Row(2, "Acme", "Ana Ruiz", phone: "300 000 0001")).Rows).DifferentFields);
    }

    [Fact]
    public void An_empty_cell_is_not_a_difference()
    {
        _world.HasContact(_acme, "Ana Ruiz", "TI", "ana@a.example", "300 000 0001", "Nota");

        Assert.Empty(Assert.Single(Classify(Row(2, "Acme", "Ana Ruiz", area: "  ")).Rows).DifferentFields);
    }

    [Fact]
    public void CA14_a_repeated_row_is_compared_with_the_datum_that_stays()
    {
        _world.HasContact(_acme, "Luis Mora", phone: "300 000 0002");

        var rows = Classify(
            Row(2, "Acme", "Ana Ruiz", phone: "300 000 0001"),
            Row(3, "Acme", "Ana Ruiz", phone: "300 000 0007"),
            Row(4, "Acme", "Luis Mora", phone: "300 000 0008"),
            Row(5, "Acme", "Luis Mora", phone: "300 000 0002")).Rows;

        Assert.Equal((ImportRowStatus.Repeated, ContactField.PrimaryPhone), (rows[1].Status, Assert.Single(rows[1].DifferentFields)));
        Assert.Equal((ImportRowStatus.Existing, ContactField.PrimaryPhone), (rows[2].Status, Assert.Single(rows[2].DifferentFields)));
        Assert.Equal(ImportRowStatus.Repeated, rows[3].Status);
        Assert.Empty(rows[3].DifferentFields);
    }

    [Fact]
    public void CA16_two_new_contacts_with_the_same_email_are_both_imported_and_flagged()
    {
        var plan = Classify(
            Row(2, "Acme", "Ana Ruiz", email: "soporte@a.example"),
            Row(3, "Acme", "Eva Díaz", email: "Soporte@a.example"),
            Row(4, "Acme", "Luis Mora", email: "luis@a.example"));

        Assert.Equal([true, true, false], plan.Rows.Select(row => row.PossibleDuplicate));
        Assert.Equal(3, plan.NewContacts.Count);
    }

    [Fact]
    public void CA16_a_new_contact_with_the_email_of_one_of_ITMas_is_flagged()
    {
        _world.HasContact(_acme, "Soporte", email: "soporte@a.example");

        Assert.True(Assert.Single(Classify(Row(2, "Acme", "Ana Ruiz", email: "soporte@a.example")).Rows).PossibleDuplicate);
    }

    [Fact]
    public void CA16_the_same_email_in_another_customer_is_not_flagged()
    {
        _world.HasContact(_world.HasCustomer("Otra"), "Soporte", email: "soporte@a.example");

        Assert.False(Assert.Single(Classify(Row(2, "Acme", "Ana Ruiz", email: "soporte@a.example")).Rows).PossibleDuplicate);
    }

    [Fact]
    public void CA07_a_row_with_only_customer_and_name_is_new_and_flagged_without_contact_data()
    {
        _world.HasContact(_acme, "Luis Mora");

        var rows = Classify(Row(2, "Acme", "Ana Ruiz", area: "TI"), Row(3, "Acme", "Eva Díaz", phone: "300 000 0001"), Row(4, "Acme", "Luis Mora")).Rows;

        Assert.Equal(ImportRowStatus.New, rows[0].Status);
        Assert.Equal([true, false, false], rows.Select(row => row.WithoutContactData));
    }

    [Fact]
    public void New_customers_are_listed_once_with_the_first_spelling()
    {
        var plan = Classify(Row(2, "Cliente D", "Ana Ruiz"), Row(3, "CLIENTE D.", "Eva Díaz"), Row(4, "Cliente C", "Ana Ruiz"), Row(5, "acme", "Ana Ruiz"));

        Assert.Equal(["Cliente D", "Cliente C"], plan.NewCustomers.Values);
        Assert.Equal(["cliented", "cliented", "clientec", "acme"], plan.NewContacts.Select(contact => contact.CustomerKey));
    }

    [Fact]
    public void A_customer_with_only_invalid_rows_is_not_created() =>
        Assert.Empty(Classify(Row(2, "Cliente D", null)).NewCustomers);

    [Fact]
    public void CA10_an_imported_area_uses_the_existing_spelling()
    {
        _world.HasContact(_acme, "Luis Mora", area: "Operación");

        var plan = Classify(Row(2, "Acme", "Ana Ruiz", area: "OPERACION"), Row(3, "Acme", "Eva Díaz", area: "Compras"), Row(4, "Acme", "Leo Paz", area: "compras"));

        Assert.Equal(["Operación", "Compras", "Compras"], plan.NewContacts.Select(contact => contact.Details.Area));
    }

    private ContactImportPlan Classify(params WorkbookRow[] rows) => ContactImportClassifier.Classify(
        File(rows),
        new ImportSnapshot(
            _world.Customers.Items.ToDictionary(customer => customer.NameKey),
            _world.Contacts.Items,
            _world.Contacts.Items.Where(contact => contact.AreaKey is not null).DistinctBy(contact => contact.AreaKey).ToDictionary(contact => contact.AreaKey!, contact => contact.Area!)));
}
