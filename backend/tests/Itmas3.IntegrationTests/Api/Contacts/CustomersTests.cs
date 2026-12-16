using System.Net;
using System.Net.Http.Json;
using Itmas3.IntegrationTests.Infrastructure;
using Npgsql;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>SPEC-0013 RF-14, RF-14b, RN-3, RN-13 and RN-15 through the API and PostgreSQL.</summary>
public sealed class CustomersTests(PostgreSqlFixture database) : ContactsTestBase(database)
{
    [Fact]
    public async Task CA08_a_repeated_customer_is_409_and_another_name_is_valid()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S.");

        var repeated = await admin.PostAsJsonAsync(Customers, new { name = $"Acmé {suffix} SAS" }, Ct);

        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal($"Ya existe el cliente «ACME {suffix} S.A.S.».", await DetailAsync(repeated));
        await CreateCustomerAsync(admin, $"Acme {suffix}");
    }

    [Fact]
    public async Task CA07_the_name_of_a_customer_is_validated()
    {
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PostAsJsonAsync(Customers, new { }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PostAsJsonAsync(Customers, new { name = "..." }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Customers, new { name = new string('a', 151) }, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_customer_is_read_with_its_contact_count_and_its_version()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var id = await CreateCustomerAsync(admin, $"Cliente {suffix}");
        await CreateContactAsync(admin, id, "Ana Ruiz");

        var response = await admin.GetAsync(CustomerUrl(id), Ct);

        Assert.Equal("\"1\"", response.Headers.ETag!.Tag);
        var json = await ReadJsonAsync(response);
        Assert.Equal(($"Cliente {suffix}", 1, 1), (json.GetProperty("name").GetString(), json.GetProperty("contactCount").GetInt32(), json.GetProperty("revision").GetInt32()));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(CustomerUrl(Guid.NewGuid()), Ct)).StatusCode);
    }

    [Fact]
    public async Task Customers_are_searched_without_accents_or_dots()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        await CreateCustomerAsync(admin, $"Compañía {suffix} S.A.");
        await CreateCustomerAsync(admin, $"Otra {suffix}");

        var json = await ReadJsonAsync(await admin.GetAsync(Url($"/api/v1/customers?search={Query($"s.a. compania {suffix}")}"), Ct));

        Assert.Equal(1, json.GetProperty("total").GetInt32());
        Assert.Equal($"Compañía {suffix} S.A.", json.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Exact_name_finds_the_same_customer()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var id = await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S.");
        await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S. Norte");

        var json = await ReadJsonAsync(await admin.GetAsync(Url($"/api/v1/customers?name={Query($"acme {suffix} sas")}"), Ct));

        Assert.Equal([id], json.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task CA27_a_customer_is_renamed_to_another_spelling_of_itself()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var id = await CreateCustomerAsync(admin, $"Acme {suffix}");

        var response = await PutAsync(admin, CustomerUrl(id), new { name = $"ACME {suffix}" }, 1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("\"2\"", response.Headers.ETag!.Tag);
        Assert.Equal($"ACME {suffix}", (await ReadJsonAsync(response)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task CA11_changing_a_customer_needs_its_current_version()
    {
        var admin = await AdminAsync();
        var id = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        var target = await CreateCustomerAsync(admin, $"Destino {Suffix()}");

        Assert.Equal((HttpStatusCode)428, (await PutAsync(admin, CustomerUrl(id), new { name = "X" }, null)).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await MergeAsync(admin, id, target, revision: null)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await PutAsync(admin, CustomerUrl(id), new { name = "X" }, 9)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await MergeAsync(admin, id, target, revision: 9)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await MergeAsync(admin, id, target, revision: 9, dryRun: true)).StatusCode);
    }

    [Fact]
    public async Task CA12_a_customer_with_contacts_is_not_deleted_and_an_empty_one_is()
    {
        var admin = await AdminAsync();
        var id = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        var contact = (await CreateContactAsync(admin, id, "Ana Ruiz")).GetProperty("id").GetGuid();

        var refused = await admin.DeleteAsync(CustomerUrl(id), Ct);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("1 contacto.", await DetailAsync(refused), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(ContactUrl(contact), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(CustomerUrl(id), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(CustomerUrl(id), Ct)).StatusCode);
    }

    [Fact]
    public async Task CA25_merging_moves_every_contact_deletes_the_source_and_audits_it()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var source = await CreateCustomerAsync(admin, $"Acme {suffix}");
        var target = await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S.");
        var moved = new List<Guid>();
        for (var i = 1; i <= 5; i++)
        {
            moved.Add((await CreateContactAsync(admin, source, $"Persona {i}", "Soporte", $"p{i}@a.example", $"300 000 000{i}", notes: $"Nota {i}")).GetProperty("id").GetGuid());
        }

        for (var i = 1; i <= 3; i++)
        {
            await CreateContactAsync(admin, target, $"Otra {i}");
        }

        // Renaming never merges: it only says that the customer exists.
        Assert.Equal(HttpStatusCode.Conflict, (await PutAsync(admin, CustomerUrl(source), new { name = $"ACME {suffix} SAS" }, 1)).StatusCode);

        var preview = await ReadJsonAsync(await MergeAsync(admin, source, target, dryRun: true));
        Assert.True(preview.GetProperty("dryRun").GetBoolean());
        Assert.Equal((5, 3), (preview.GetProperty("movedContacts").GetInt32(), preview.GetProperty("target").GetProperty("contactCount").GetInt32()));
        Assert.Equal(0, preview.GetProperty("conflictingContacts").GetArrayLength());
        Assert.Equal(5, (await ListAsync(admin, source)).Count);
        Assert.Single(await AuditAsync(source));

        var response = await MergeAsync(admin, source, target);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await ReadJsonAsync(response);
        Assert.False(result.GetProperty("dryRun").GetBoolean());
        Assert.Equal(8, result.GetProperty("target").GetProperty("contactCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(CustomerUrl(source), Ct)).StatusCode);
        var contacts = await ListAsync(admin, target);
        Assert.Equal(8, contacts.Count);
        var first = contacts.Single(contact => contact.GetProperty("id").GetGuid() == moved[0]);
        Assert.Equal(
            ("Persona 1", "Soporte", "p1@a.example", "300 000 0001", "Nota 1", 2),
            (first.GetProperty("name").GetString(), first.GetProperty("area").GetString(), first.GetProperty("email").GetString(),
                first.GetProperty("primaryPhone").GetProperty("number").GetString(), first.GetProperty("notes").GetString(), first.GetProperty("revision").GetInt32()));

        var events = await AuditAsync(source);
        Assert.Equal(["contacts.customer.created", "contacts.customer.merged"], events.Select(entry => entry.Action));
        Assert.NotNull(events[1].ActorUserId);
        Assert.Equal(events[0].ActorUserId, events[1].ActorUserId);
        Assert.Equal(target, Parse(events[1].After).GetProperty("mergedIntoId").GetGuid());
        Assert.Equal(5, Parse(events[1].After).GetProperty("movedContacts").GetInt32());
        var contactEvents = await AuditAsync(moved[0]);
        Assert.Equal(["contacts.contact.created", "contacts.contact.updated"], contactEvents.Select(entry => entry.Action));
        Assert.Equal($"Acme {suffix}", Parse(contactEvents[1].Before).GetProperty("customerName").GetString());
        Assert.Equal($"ACME {suffix} S.A.S.", Parse(contactEvents[1].After).GetProperty("customerName").GetString());
    }

    [Fact]
    public async Task CA26_a_shared_contact_name_stops_the_merge_and_moves_nothing()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var source = await CreateCustomerAsync(admin, $"Acme {suffix}");
        var target = await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S.");
        await CreateContactAsync(admin, source, "Ana Ruiz");
        await CreateContactAsync(admin, source, "Eva Díaz");
        await CreateContactAsync(admin, target, "ana ruíz");

        var preview = await ReadJsonAsync(await MergeAsync(admin, source, target, dryRun: true));
        Assert.Equal(["Ana Ruiz"], preview.GetProperty("conflictingContacts").EnumerateArray().Select(name => name.GetString()));

        var refused = await MergeAsync(admin, source, target);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("Ana Ruiz", await DetailAsync(refused), StringComparison.Ordinal);
        Assert.Equal(2, (await ListAsync(admin, source)).Count);
        Assert.Single(await ListAsync(admin, target));
    }

    [Fact]
    public async Task An_unknown_target_or_the_same_customer_is_422()
    {
        var admin = await AdminAsync();
        var source = await CreateCustomerAsync(admin, $"Acme {Suffix()}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await MergeAsync(admin, source, source)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await MergeAsync(admin, source, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await MergeAsync(admin, Guid.NewGuid(), source)).StatusCode);
    }

    [Fact]
    public async Task CA25_a_contact_added_during_the_merge_is_not_lost()
    {
        var admin = await AdminAsync();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var suffix = Suffix();
            var source = await CreateCustomerAsync(admin, $"Acme {suffix}");
            var target = await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S.");
            await CreateContactAsync(admin, source, "Ana Ruiz");

            var merging = MergeAsync(admin, source, target);
            var adding = admin.PostAsJsonAsync(Contacts, new { customerId = source, name = "Eva Díaz" }, Ct);
            var (merge, add) = (await merging, await adding);

            if (merge.StatusCode == HttpStatusCode.Conflict)
            {
                // The merge lost: nothing moved and the new contact is where it was created.
                Assert.Equal(HttpStatusCode.Created, add.StatusCode);
                Assert.Equal(["Ana Ruiz", "Eva Díaz"], await NamesAsync(admin, source));
                continue;
            }

            Assert.Equal(HttpStatusCode.OK, merge.StatusCode);
            var names = await NamesAsync(admin, target);
            if (add.StatusCode == HttpStatusCode.Created)
            {
                Assert.Equal(["Ana Ruiz", "Eva Díaz"], names);
            }
            else
            {
                Assert.Contains(add.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity });
                Assert.Equal(["Ana Ruiz"], names);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CA25_merging_or_deleting_a_customer_that_is_getting_a_contact_is_409(bool merge)
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var source = await CreateCustomerAsync(admin, $"Acme {suffix}");
        var target = await CreateCustomerAsync(admin, $"ACME {suffix} S.A.S.");

        // Another transaction has added a contact but has not committed yet: the operation cannot see it and waits for it.
        await using var holder = new NpgsqlConnection(Database.AdminConnectionString);
        await holder.OpenAsync(Ct);
        await using var transaction = await holder.BeginTransactionAsync(Ct);
        await using (var insert = new NpgsqlCommand(
            "INSERT INTO app.contacts (id, customer_id, name, name_key, search_text, revision, created_at, updated_at) VALUES (@id, @customer, 'Eva', 'eva', 'eva', 1, now(), now())",
            holder,
            transaction))
        {
            insert.Parameters.AddWithValue("id", Guid.CreateVersion7());
            insert.Parameters.AddWithValue("customer", source);
            await insert.ExecuteNonQueryAsync(Ct);
        }

        var request = merge ? MergeAsync(admin, source, target) : admin.DeleteAsync(CustomerUrl(source), Ct);
        await WaitUntilBlockedByAsync(holder.ProcessID, request);
        await transaction.CommitAsync(Ct);

        var response = await request;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Los datos cambiaron mientras se guardaban. Inténtalo de nuevo.", await DetailAsync(response));
        Assert.Equal(["Eva"], await NamesAsync(admin, source));
    }

    /// <summary>Waits until a backend waits for a lock held by the backend <paramref name="holderPid"/>.</summary>
    private async Task WaitUntilBlockedByAsync(int holderPid, Task request)
    {
        await using var connection = new NpgsqlConnection(Database.AdminConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE @holder = ANY(pg_blocking_pids(pid))", connection);
        command.Parameters.AddWithValue("holder", holderPid);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while ((long)(await command.ExecuteScalarAsync(Ct))! == 0)
        {
            Assert.False(request.IsCompleted, "The request finished without waiting for the other transaction.");
            Assert.True(DateTime.UtcNow < deadline, "The request never waited for the other transaction.");
            await Task.Delay(25, Ct);
        }
    }

    [Fact]
    public async Task CA08_two_people_creating_the_same_customer_at_once_create_one()
    {
        var admin = await AdminAsync();
        var name = $"Cliente {Suffix()}";

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => admin.PostAsJsonAsync(Customers, new { name }, Ct)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
    }
}
