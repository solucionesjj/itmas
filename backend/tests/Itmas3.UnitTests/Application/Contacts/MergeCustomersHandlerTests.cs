using Itmas3.Application.Common.Exceptions;
using Itmas3.Application.Contacts.Customers;
using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>SPEC-0013 RF-14b and RN-15: merge two repeated customers.</summary>
public sealed class MergeCustomersHandlerTests
{
    private readonly ContactsWorld _world = new();
    private readonly Customer _source;
    private readonly Customer _target;

    public MergeCustomersHandlerTests()
    {
        _source = _world.HasCustomer("Acme");
        _target = _world.HasCustomer("ACME S.A.S.");
    }

    [Fact]
    public async Task CA25_merging_moves_every_contact_and_deletes_the_source()
    {
        HasFiveAndThree();

        var result = await MergeAsync(dryRun: false);

        Assert.Equal((5, 8), (result.MovedContacts, result.TargetContactCount));
        Assert.Empty(result.ConflictingContacts);
        Assert.Equal("ACME S.A.S.", result.Target.Name);
        Assert.Equal([_target], _world.Customers.Items);
        Assert.Equal(8, _world.Contacts.Items.Count(contact => contact.CustomerId == _target.Id));
        var moved = _world.Contacts.Items.Single(contact => contact.Name == "Persona 1");
        Assert.Equal(("p1@a.example", "300 000 0001", "Nota 1", 2), (moved.Email, moved.PrimaryPhone, moved.Notes, moved.Revision));
        Assert.Equal(1, _world.Contacts.Items.Single(contact => contact.Name == "Otra 1").Revision);
    }

    [Fact]
    public async Task CA25_the_merge_is_audited_with_the_previous_and_the_new_customer()
    {
        HasFiveAndThree();

        await MergeAsync(dryRun: false);

        Assert.Equal(5, _world.Actions.Count(action => action == "contacts.contact.updated"));
        Assert.Equal(6, _world.UnitOfWork.Entries.Count);
        var contact = _world.UnitOfWork.Entries.First(entry => entry.Action == "contacts.contact.updated");
        Assert.Equal("Acme", ContactsWorld.Json(contact.Before).GetProperty("customerName").GetString());
        Assert.Equal("ACME S.A.S.", ContactsWorld.Json(contact.After).GetProperty("customerName").GetString());

        var merged = Assert.Single(_world.UnitOfWork.Entries, entry => entry.Action == "contacts.customer.merged");
        Assert.Equal(("customer", _source.Id.ToString()), (merged.ResourceType, merged.ResourceId));
        Assert.Equal("Acme", ContactsWorld.Json(merged.Before).GetProperty("name").GetString());
        var after = ContactsWorld.Json(merged.After);
        Assert.Equal(_target.Id, after.GetProperty("mergedIntoId").GetGuid());
        Assert.Equal("ACME S.A.S.", after.GetProperty("mergedIntoName").GetString());
        Assert.Equal(5, after.GetProperty("movedContacts").GetInt32());
    }

    [Fact]
    public async Task CA25_a_dry_run_changes_nothing()
    {
        HasFiveAndThree();

        var result = await MergeAsync(dryRun: true);

        Assert.Equal((5, 3), (result.MovedContacts, result.TargetContactCount));
        Assert.Equal(5, _world.Contacts.Items.Count(contact => contact.CustomerId == _source.Id && contact.Revision == 1));
        Assert.Contains(_source, _world.Customers.Items);
        Assert.Equal(0, _world.UnitOfWork.Executions);
    }

    [Fact]
    public async Task CA26_a_shared_contact_name_stops_the_merge()
    {
        _world.HasContact(_source, "Ana Ruiz");
        _world.HasContact(_source, "Eva Díaz");
        _world.HasContact(_target, "ana ruíz");

        Assert.Equal(["Ana Ruiz"], (await MergeAsync(dryRun: true)).ConflictingContacts);
        var error = await Assert.ThrowsAsync<ConflictException>(() => MergeAsync(dryRun: false));

        Assert.Equal(
            "Los dos clientes tienen estos contactos: Ana Ruiz. Elimina o cambia el nombre de uno de cada pareja y vuelve a intentarlo.", error.Message);
        Assert.Equal(2, _world.Contacts.Items.Count(contact => contact.CustomerId == _source.Id));
        Assert.Contains(_source, _world.Customers.Items);
        Assert.Empty(_world.UnitOfWork.Entries);
    }

    [Fact]
    public async Task CA26_the_message_names_ten_contacts_and_counts_the_rest()
    {
        for (var i = 1; i <= 12; i++)
        {
            _world.HasContact(_source, $"Persona {i:00}");
            _world.HasContact(_target, $"Persona {i:00}");
        }

        Assert.Equal(12, (await MergeAsync(dryRun: true)).ConflictingContacts.Count);
        var error = await Assert.ThrowsAsync<ConflictException>(() => MergeAsync(dryRun: false));

        Assert.Contains("Persona 01, Persona 02", error.Message, StringComparison.Ordinal);
        Assert.Contains("Persona 10 y 2 más.", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Persona 11", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CA11_an_old_revision_is_rejected(bool dryRun) =>
        await Assert.ThrowsAsync<PreconditionFailedException>(() => MergeAsync(dryRun, revision: 3));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_target_must_exist_and_be_another_customer(bool dryRun)
    {
        var itself = await Assert.ThrowsAsync<DomainException>(() => MergeAsync(dryRun, target: _source.Id));
        var missing = await Assert.ThrowsAsync<DomainException>(() => MergeAsync(dryRun, target: Guid.CreateVersion7()));

        Assert.Equal("Elige otro cliente: no se puede unir un cliente consigo mismo.", itself.Message);
        Assert.Equal("El cliente indicado no existe.", missing.Message);
    }

    [Fact]
    public async Task The_source_must_exist() =>
        await Assert.ThrowsAsync<NotFoundException>(() => Handler.HandleAsync(new MergeCustomersCommand(Guid.CreateVersion7(), 1, _target.Id, true), CancellationToken.None));

    private MergeCustomersHandler Handler => new(_world.Customers, _world.Contacts, _world.UnitOfWork, _world.Clock);

    private Task<CustomerMergeResult> MergeAsync(bool dryRun, int revision = 1, Guid? target = null) =>
        Handler.HandleAsync(new MergeCustomersCommand(_source.Id, revision, target ?? _target.Id, dryRun), CancellationToken.None);

    private void HasFiveAndThree()
    {
        for (var i = 1; i <= 5; i++)
        {
            _world.HasContact(_source, $"Persona {i}", "Soporte", $"p{i}@a.example", $"300 000 000{i}", $"Nota {i}");
        }

        for (var i = 1; i <= 3; i++)
        {
            _world.HasContact(_target, $"Otra {i}");
        }
    }
}
