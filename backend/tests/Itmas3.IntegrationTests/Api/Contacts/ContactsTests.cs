using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itmas3.IntegrationTests.Infrastructure;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>SPEC-0013 RF-5 and RF-11 to RF-13: read, create, change and delete contacts through the API and PostgreSQL.</summary>
public sealed class ContactsTests(PostgreSqlFixture database) : ContactsTestBase(database)
{
    [Fact]
    public async Task CA05_the_response_has_the_number_and_the_dial()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");

        var created = await CreateContactAsync(admin, customer, "Ana Ruiz", primaryPhone: "+57 (300) 000-0001 ext. 12");

        var phone = created.GetProperty("primaryPhone");
        Assert.Equal(("+57 (300) 000-0001 ext. 12", "+573000000001"), (phone.GetProperty("number").GetString(), phone.GetProperty("dial").GetString()));
        Assert.Equal(JsonValueKind.Null, created.GetProperty("secondaryPhone").ValueKind);
    }

    [Fact]
    public async Task CA07_only_the_customer_and_the_name_are_required()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var customer = await CreateCustomerAsync(admin, $"Cliente {suffix}");

        var response = await admin.PostAsJsonAsync(Contacts, new { customerId = customer, name = "Ana Ruiz" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("\"1\"", response.Headers.ETag!.Tag);
        var json = await ReadJsonAsync(response);
        Assert.Equal($"/api/v1/contacts/{json.GetProperty("id").GetGuid()}", response.Headers.Location!.ToString());
        Assert.Equal(($"Cliente {suffix}", customer), (json.GetProperty("customerName").GetString(), json.GetProperty("customerId").GetGuid()));
    }

    [Fact]
    public async Task RF11_every_datum_is_saved_and_returned_in_its_place()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        var body = new Dictionary<string, object>(EveryDatum.ToDictionary(datum => datum.Key, datum => (object)datum.Value)) { ["customerId"] = customer };

        var response = await admin.PostAsJsonAsync(Contacts, body, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadJsonAsync(response);
        Assert.Equal(EveryDatum, DataOf(created)!);
        Assert.Equal(EveryDatum, DataOf(await ReadJsonAsync(await admin.GetAsync(ContactUrl(created.GetProperty("id").GetGuid()), Ct)))!);
        Assert.Equal(EveryDatum, DataOf(Assert.Single(await ListAsync(admin, customer)))!);
    }

    [Fact]
    public async Task CA07_an_incomplete_or_malformed_contact_is_rejected_and_not_saved()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");

        async Task<HttpStatusCode> PostAsync(object body) => (await admin.PostAsJsonAsync(Contacts, body, Ct)).StatusCode;

        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostAsync(new { customerId = customer }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostAsync(new { customerId = customer, name = "  " }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostAsync(new { name = "Ana Ruiz" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostAsync(new { customerId = Guid.NewGuid(), name = "Ana Ruiz" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostAsync(new { customerId = customer, name = "Ana Ruiz", email = "x" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await PostAsync(new { customerId = customer, name = "Ana Ruiz", primaryPhone = "12" }));
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(new { customerId = customer, name = new string('a', 121) }));
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(new { customerId = customer, name = "Ana Ruiz", cases = "x" }));
        Assert.Empty(await ListAsync(admin, customer));
    }

    [Fact]
    public async Task CA09_a_repeated_name_is_409_in_the_customer_and_valid_in_another()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        var other = await CreateCustomerAsync(admin, $"Otro {Suffix()}");
        await CreateContactAsync(admin, customer, "Ana Ruiz");

        var repeated = await admin.PostAsJsonAsync(Contacts, new { customerId = customer, name = "ana  ruíz" }, Ct);

        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal("Este cliente ya tiene un contacto con ese nombre.", await DetailAsync(repeated));
        var moved = await CreateContactAsync(admin, other, "ana ruíz");
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await PutAsync(admin, ContactUrl(moved.GetProperty("id").GetGuid()), new { customerId = customer, name = "ana ruíz" }, 1)).StatusCode);
    }

    [Fact]
    public async Task CA10_the_area_takes_the_existing_spelling_when_created_and_the_written_one_when_changed()
    {
        var admin = await AdminAsync();
        var area = $"Operacion {Suffix()}";
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        await CreateContactAsync(admin, customer, "Ana Ruiz", area);

        var second = await CreateContactAsync(admin, customer, "Luis Mora", area.ToUpperInvariant());
        Assert.Equal(area, second.GetProperty("area").GetString());

        var corrected = area.Replace("cion", "ción", StringComparison.Ordinal);
        var changed = await PutAsync(admin, ContactUrl(second.GetProperty("id").GetGuid()), new { customerId = customer, name = "Luis Mora", area = corrected }, 1);

        Assert.Equal(corrected, (await ReadJsonAsync(changed)).GetProperty("area").GetString());
        Assert.Equal(2, (await ListAsync(admin, customer, $"&area={Query(corrected)}")).Count);
    }

    [Fact]
    public async Task CA11_changing_a_contact_needs_its_current_version()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        var uri = ContactUrl((await CreateContactAsync(admin, customer, "Ana Ruiz")).GetProperty("id").GetGuid());
        var body = new { customerId = customer, name = "Ana Ruiz", position = "Jefe" };

        Assert.Equal((HttpStatusCode)428, (await PutAsync(admin, uri, body, null)).StatusCode);
        var changed = await PutAsync(admin, uri, body, 1);
        Assert.Equal((HttpStatusCode.OK, "\"2\""), (changed.StatusCode, changed.Headers.ETag!.Tag));
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await PutAsync(admin, uri, body, 1)).StatusCode);
        Assert.Equal("\"2\"", (await admin.GetAsync(uri, Ct)).Headers.ETag!.Tag);
    }

    [Fact]
    public async Task A_deleted_contact_is_gone()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        var uri = ContactUrl((await CreateContactAsync(admin, customer, "Ana Ruiz")).GetProperty("id").GetGuid());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(uri, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(uri, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(uri, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(admin, uri, new { customerId = customer, name = "Ana" }, 1)).StatusCode);
    }

    [Fact]
    public async Task CA19_events_have_the_person_and_the_values()
    {
        var user = await Factory.CreateUserAsync(false, "contacts.read", "contacts.manage");
        var client = Factory.CreateClientFor(user);
        var suffix = Suffix();
        var customer = await CreateCustomerAsync(client, $"Cliente {suffix}");
        var id = (await CreateContactAsync(client, customer, "Ana Ruiz", "TI", "ana@a.example", "300 000 0001")).GetProperty("id").GetGuid();
        await PutAsync(client, ContactUrl(id), new { customerId = customer, name = "Ana Ruiz", area = "TI", email = "ana@a.example", primaryPhone = "300 000 0009" }, 1);
        await client.DeleteAsync(ContactUrl(id), Ct);

        var events = await AuditAsync(id);

        Assert.Equal(["contacts.contact.created", "contacts.contact.updated", "contacts.contact.deleted"], events.Select(entry => entry.Action));
        Assert.All(events, entry => Assert.Equal(("contact", user.Id, user.DisplayName, "success"), (entry.ResourceType, entry.ActorUserId!.Value, entry.ActorDisplayName, entry.Result)));
        Assert.Equal("300 000 0001", Parse(events[1].Before).GetProperty("primaryPhone").GetString());
        Assert.Equal("300 000 0009", Parse(events[1].After).GetProperty("primaryPhone").GetString());
        Assert.Equal($"Cliente {suffix}", Parse(events[2].Before).GetProperty("customerName").GetString());
        Assert.Null(events[2].After);
        Assert.Equal($"Cliente {suffix}", Parse(Assert.Single(await AuditAsync(customer)).After).GetProperty("name").GetString());
    }
}
