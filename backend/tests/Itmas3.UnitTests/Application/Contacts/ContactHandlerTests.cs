using Itmas3.Application.Common.Exceptions;
using Itmas3.Application.Contacts.People;
using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>SPEC-0013 RF-11 to RF-13, RN-4 and RN-5: create, change and delete contacts.</summary>
public sealed class ContactHandlerTests
{
    private readonly ContactsWorld _world = new();
    private readonly Customer _acme;
    private readonly Customer _other;

    public ContactHandlerTests()
    {
        _acme = _world.HasCustomer("Acme");
        _other = _world.HasCustomer("Otra");
    }

    [Fact]
    public async Task CA07_only_the_customer_and_the_name_are_needed()
    {
        var contact = await CreateAsync(_acme.Id, ContactsWorld.Draft("Ana Ruiz"));

        Assert.Equal((_acme.Id, "Ana Ruiz", 1), (contact.CustomerId, contact.Name, contact.Revision));
        Assert.Equal([contact], _world.Contacts.Items);
    }

    [Fact]
    public async Task CA07_a_missing_customer_or_name_saves_nothing()
    {
        var error = await Assert.ThrowsAsync<DomainException>(() => CreateAsync(Guid.Empty, ContactsWorld.Draft("Ana Ruiz")));
        await Assert.ThrowsAsync<DomainException>(() => CreateAsync(_acme.Id, ContactsWorld.Draft(null)));

        Assert.Equal("El cliente indicado no existe.", error.Message);
        Assert.Empty(_world.Contacts.Items);
        Assert.Empty(_world.UnitOfWork.Entries);
    }

    [Fact]
    public async Task CA09_a_repeated_name_in_the_customer_is_a_conflict_and_is_valid_in_another()
    {
        _world.HasContact(_acme, "Ana Ruiz");

        var error = await Assert.ThrowsAsync<ConflictException>(() => CreateAsync(_acme.Id, ContactsWorld.Draft("ana ruíz")));

        Assert.Equal("Este cliente ya tiene un contacto con ese nombre.", error.Message);
        Assert.Equal("ana ruíz", (await CreateAsync(_other.Id, ContactsWorld.Draft("ana ruíz"))).Name);
    }

    [Fact]
    public async Task CA09_moving_a_contact_to_a_customer_with_the_same_name_is_a_conflict()
    {
        var ana = _world.HasContact(_acme, "Ana Ruiz");
        _world.HasContact(_other, "Ana Ruiz");

        await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(ana.Id, 1, _other.Id, ContactsWorld.Draft("Ana Ruiz")));

        Assert.Equal(_acme.Id, ana.CustomerId);
    }

    [Fact]
    public async Task CA09_a_contact_can_keep_its_own_name_with_another_spelling()
    {
        var ana = _world.HasContact(_acme, "Ana Ruiz");

        Assert.Equal("Ana Ruíz", (await UpdateAsync(ana.Id, 1, _acme.Id, ContactsWorld.Draft("Ana Ruíz"))).Name);
    }

    [Fact]
    public async Task CA10_creating_uses_the_existing_spelling_of_the_area()
    {
        _world.HasContact(_other, "Luis Mora", area: "Infraestructura");

        Assert.Equal("Infraestructura", (await CreateAsync(_acme.Id, ContactsWorld.Draft("Ana Ruiz", area: "infraestructura"))).Area);
        Assert.Equal("Compras", (await CreateAsync(_acme.Id, ContactsWorld.Draft("Eva Díaz", area: "Compras"))).Area);
    }

    [Fact]
    public async Task CA10_updating_keeps_what_was_written()
    {
        var ana = _world.HasContact(_acme, "Ana Ruiz", area: "Operacion");
        _world.HasContact(_acme, "Luis Mora", area: "Operacion");

        Assert.Equal("Operación", (await UpdateAsync(ana.Id, 1, _acme.Id, ContactsWorld.Draft("Ana Ruiz", area: "Operación"))).Area);
    }

    [Fact]
    public async Task CA11_an_old_revision_is_rejected()
    {
        var ana = _world.HasContact(_acme, "Ana Ruiz");

        var error = await Assert.ThrowsAsync<PreconditionFailedException>(() => UpdateAsync(ana.Id, 2, _acme.Id, ContactsWorld.Draft(null)));

        Assert.Equal("Otra persona modificó este contacto. Recarga los datos e inténtalo de nuevo.", error.Message);
        Assert.Equal(1, ana.Revision);
    }

    [Fact]
    public async Task A_contact_that_does_not_exist_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => UpdateAsync(Guid.CreateVersion7(), 1, _acme.Id, ContactsWorld.Draft("Ana")));
        await Assert.ThrowsAsync<NotFoundException>(() => DeleteAsync(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task CA19_every_change_records_the_fields_before_and_after()
    {
        var ana = await CreateAsync(_acme.Id, new ContactDraft("Ana Ruiz", "Jefe", "TI", "ana@a.example", "300 000 0001", "300 000 0002", "ana.ruiz", "Nota"));
        await UpdateAsync(ana.Id, 1, _other.Id, ContactsWorld.Draft("Ana Ruiz", phone: "300 000 0009"));
        await DeleteAsync(ana.Id);

        Assert.Equal(["contacts.contact.created", "contacts.contact.updated", "contacts.contact.deleted"], _world.Actions);
        Assert.All(_world.UnitOfWork.Entries, entry => Assert.Equal(("contact", ana.Id.ToString()), (entry.ResourceType, entry.ResourceId)));
        Assert.Empty(_world.Contacts.Items);

        var created = ContactsWorld.Json(_world.UnitOfWork.Entries[0].After);
        Assert.Null(_world.UnitOfWork.Entries[0].Before);
        Assert.Equal(_acme.Id, created.GetProperty("customerId").GetGuid());
        string[] expected = ["Acme", "Ana Ruiz", "Jefe", "TI", "ana@a.example", "300 000 0001", "300 000 0002", "ana.ruiz", "Nota"];
        string[] fields = ["customerName", "name", "position", "area", "email", "primaryPhone", "secondaryPhone", "whatsApp", "notes"];
        Assert.Equal(expected, fields.Select(field => created.GetProperty(field).GetString()));

        var (before, after) = (ContactsWorld.Json(_world.UnitOfWork.Entries[1].Before), ContactsWorld.Json(_world.UnitOfWork.Entries[1].After));
        Assert.Equal(("Acme", "300 000 0001"), (before.GetProperty("customerName").GetString(), before.GetProperty("primaryPhone").GetString()));
        Assert.Equal(("Otra", "300 000 0009"), (after.GetProperty("customerName").GetString(), after.GetProperty("primaryPhone").GetString()));

        Assert.Equal("300 000 0009", ContactsWorld.Json(_world.UnitOfWork.Entries[2].Before).GetProperty("primaryPhone").GetString());
        Assert.Null(_world.UnitOfWork.Entries[2].After);
    }

    [Fact]
    public async Task CA19_saving_without_changes_records_nothing()
    {
        var ana = _world.HasContact(_acme, "Ana Ruiz", email: "ana@a.example");

        Assert.Equal(1, (await UpdateAsync(ana.Id, 1, _acme.Id, ContactsWorld.Draft("Ana Ruiz", email: "ANA@a.example"))).Revision);

        Assert.Empty(_world.UnitOfWork.Entries);
    }

    private Task<Contact> CreateAsync(Guid customerId, ContactDraft draft) =>
        new CreateContactHandler(_world.Customers, _world.Contacts, _world.UnitOfWork, _world.Clock)
            .HandleAsync(new ContactInput(customerId, draft), CancellationToken.None);

    private Task<Contact> UpdateAsync(Guid id, int revision, Guid customerId, ContactDraft draft) =>
        new UpdateContactHandler(_world.Customers, _world.Contacts, _world.UnitOfWork, _world.Clock)
            .HandleAsync(new UpdateContactCommand(id, revision, new ContactInput(customerId, draft)), CancellationToken.None);

    private Task DeleteAsync(Guid id) =>
        new DeleteContactHandler(_world.Customers, _world.Contacts, _world.UnitOfWork).HandleAsync(id, CancellationToken.None);
}
