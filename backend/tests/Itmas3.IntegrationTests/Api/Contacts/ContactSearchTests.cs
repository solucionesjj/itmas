using System.Net;
using System.Text.Json;
using Itmas3.IntegrationTests.Infrastructure;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>SPEC-0013 RF-1 to RF-4: list, search, filters and areas with PostgreSQL.</summary>
public sealed class ContactSearchTests(PostgreSqlFixture database) : ContactsTestBase(database)
{
    [Theory]
    [InlineData("ruiz operacion", true)] // CA-1
    [InlineData("RUÍZ Operación", true)]
    [InlineData("ruiz compras", false)]
    [InlineData("300-000-0001", true)] // CA-2
    [InlineData("3000000001", true)]
    [InlineData("300 000 0001", true)]
    [InlineData("(300) 000", true)]
    [InlineData("‪300-000-0001‬", true)]
    [InlineData("300-000-0002", false)]
    [InlineData("ana_r@a", true)] // wildcards are text
    [InlineData("anaxr@a", false)]
    [InlineData("%", false)]
    [InlineData("_", true)]
    [InlineData("\\", false)]
    [InlineData("Ruiz, Ana;", true)] // as a pasted list
    [InlineData("ruiz\0", true)]
    public async Task CA01_CA02_search_finds_the_contact(string search, bool found)
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        await CreateContactAsync(admin, customer, "Ana Ruiz", "Operación", "ana_r@a.example", "300 000 0001");
        await CreateContactAsync(admin, customer, "Luis Mora");

        var names = await NamesAsync(admin, customer, $"&search={Query(search)}");

        Assert.Equal(found, names.Contains("Ana Ruiz"));
        Assert.DoesNotContain("Luis Mora", names);
    }

    [Fact]
    public async Task CA01_search_by_the_customer_name_ignores_dots()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var customer = await CreateCustomerAsync(admin, $"Acme SAS {suffix}");
        await CreateContactAsync(admin, customer, "Ana Ruiz");
        var other = await CreateCustomerAsync(admin, $"Otra {suffix}");
        await CreateContactAsync(admin, other, "Ana Ruiz");

        var json = await ReadJsonAsync(await admin.GetAsync(Url($"/api/v1/contacts?search={Query($"s.a.s. {suffix} ruiz")}"), Ct));

        Assert.Equal(1, json.GetProperty("total").GetInt32());
        Assert.Equal(customer, json.GetProperty("items")[0].GetProperty("customerId").GetGuid());
    }

    [Fact]
    public async Task CA03_filters_combine_and_areas_are_the_ones_of_the_customer()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var (first, second) = (await CreateCustomerAsync(admin, $"Uno {suffix}"), await CreateCustomerAsync(admin, $"Dos {suffix}"));
        await CreateContactAsync(admin, first, "Ana Ruiz", $"TI {suffix}");
        await CreateContactAsync(admin, first, "Eva Díaz", $"Compras {suffix}");
        await CreateContactAsync(admin, second, "Luis Mora", $"TI {suffix}");

        Assert.Equal(["Ana Ruiz"], await NamesAsync(admin, first, $"&area={Query($"ti  {suffix}")}"));
        Assert.Empty(await NamesAsync(admin, first, $"&area={Query($"TI {suffix}")}&search=eva"));
        Assert.Equal([($"Compras {suffix}", 1), ($"TI {suffix}", 1)], (await AreasAsync(admin, first)).Items);
        Assert.Equal([($"TI {suffix}", 1)], (await AreasAsync(admin, second)).Items);
    }

    [Fact]
    public async Task CA24_contacts_without_area_are_listed_and_filtered()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        await CreateContactAsync(admin, customer, "Ana Ruiz", "TI");
        await CreateContactAsync(admin, customer, "Luis Mora");

        Assert.Equal(["Ana Ruiz", "Luis Mora"], await NamesAsync(admin, customer));
        Assert.Equal(["Luis Mora"], await NamesAsync(admin, customer, "&withoutArea=true"));
        Assert.Equal(["Ana Ruiz"], await NamesAsync(admin, customer, "&area=ti"));
        Assert.Equal(1, (await AreasAsync(admin, customer)).WithoutArea);
    }

    [Fact]
    public async Task Contacts_without_area_go_last_in_both_directions()
    {
        var admin = await AdminAsync();
        var customer = await CreateCustomerAsync(admin, $"Cliente {Suffix()}");
        await CreateContactAsync(admin, customer, "Ana Ruiz", "Compras");
        await CreateContactAsync(admin, customer, "Eva Díaz");
        await CreateContactAsync(admin, customer, "Luis Mora", "TI");

        Assert.Equal(["Ana Ruiz", "Luis Mora", "Eva Díaz"], await NamesAsync(admin, customer, "&sort=area"));
        Assert.Equal(["Luis Mora", "Ana Ruiz", "Eva Díaz"], await NamesAsync(admin, customer, "&sort=-area"));
        Assert.Equal(["Luis Mora", "Eva Díaz", "Ana Ruiz"], await NamesAsync(admin, customer, "&sort=-name"));
    }

    [Fact]
    public async Task RF1_the_list_is_ordered_by_customer_and_name_and_is_paged()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var (b, a) = (await CreateCustomerAsync(admin, $"B {suffix}"), await CreateCustomerAsync(admin, $"A {suffix}"));
        await CreateContactAsync(admin, b, "Ana");
        await CreateContactAsync(admin, a, "Zoe");
        await CreateContactAsync(admin, a, "Eva");

        async Task<(List<string> Names, int Total)> PageAsync(string query)
        {
            var json = await ReadJsonAsync(await admin.GetAsync(Url($"/api/v1/contacts?search={suffix}{query}"), Ct));
            return ([.. json.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)], json.GetProperty("total").GetInt32());
        }

        Assert.Equal(["Eva", "Zoe", "Ana"], (await PageAsync("")).Names);
        Assert.Equal(["Ana", "Zoe", "Eva"], (await PageAsync("&sort=-customer")).Names);
        Assert.Equal(["Ana", "Eva", "Zoe"], (await PageAsync("&sort=name")).Names);
        var second = await PageAsync("&page=2&pageSize=2");
        Assert.Equal((3, "Ana"), (second.Total, Assert.Single(second.Names)));
    }

    [Fact]
    public async Task CA10_between_two_spellings_as_used_the_one_of_the_oldest_contact_is_shown()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var customer = await CreateCustomerAsync(admin, $"Cliente {suffix}");
        await CreateContactAsync(admin, customer, "Ana Ruiz", $"Operacion {suffix}");
        var second = await CreateContactAsync(admin, customer, "Eva Díaz", $"Operacion {suffix}");
        await PutAsync(admin, ContactUrl(second.GetProperty("id").GetGuid()), new { customerId = customer, name = "Eva Díaz", area = $"Operación {suffix}" }, 1);

        Assert.Equal([($"Operacion {suffix}", 2)], (await AreasAsync(admin, customer)).Items);
    }

    [Fact]
    public async Task CA10_areas_that_only_differ_in_accents_are_one_with_the_most_used_spelling()
    {
        var admin = await AdminAsync();
        var suffix = Suffix();
        var customer = await CreateCustomerAsync(admin, $"Cliente {suffix}");
        var other = await CreateCustomerAsync(admin, $"Otro {suffix}");
        await CreateContactAsync(admin, customer, "Ana Ruiz", $"Operacion {suffix}");
        foreach (var name in new[] { "Eva Díaz", "Luis Mora" })
        {
            var contact = await CreateContactAsync(admin, other, name, $"Operacion {suffix}");
            await PutAsync(admin, ContactUrl(contact.GetProperty("id").GetGuid()), new { customerId = other, name, area = $"Operación {suffix}" }, 1);
        }

        // The spelling is the most used one of the whole directory, so it does not change when a customer is chosen.
        Assert.Equal([($"Operación {suffix}", 1)], (await AreasAsync(admin, customer)).Items);
        Assert.Contains(($"Operación {suffix}", 3), (await AreasAsync(admin, null)).Items);
        Assert.Equal(["Ana Ruiz"], await NamesAsync(admin, customer, $"&area={Query($"Operación {suffix}")}"));
    }

    [Theory]
    [InlineData("area=TI&withoutArea=true")]
    [InlineData("sort=phone")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    [InlineData("page=2147483647")]
    [InlineData("customerId=x")]
    public async Task An_invalid_query_is_400(string query)
    {
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(Url($"/api/v1/contacts?{query}"), Ct)).StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/contacts?search=%00")]
    [InlineData("/api/v1/contacts?area=%00")]
    [InlineData("/api/v1/customers?search=a%00")]
    [InlineData("/api/v1/customers?name=a%00")]
    public async Task A_character_that_the_database_rejects_does_not_break_a_search(string path)
    {
        var response = await (await AdminAsync()).GetAsync(Url(path), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_customer_is_found_by_its_whole_name_even_if_it_is_as_long_as_possible()
    {
        var admin = await AdminAsync();
        var name = $"{Suffix()} {new string('a', 150)}"[..150];
        var customer = await CreateCustomerAsync(admin, name);

        var json = await ReadJsonAsync(await admin.GetAsync(Url($"/api/v1/customers?search={Query(name)}"), Ct));

        Assert.Equal(customer, json.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_search_over_100_characters_is_400()
    {
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(Url($"/api/v1/contacts?search={new string('a', 101)}"), Ct)).StatusCode);
    }

    private static async Task<(List<(string Name, int Count)> Items, int WithoutArea)> AreasAsync(HttpClient client, Guid? customerId)
    {
        var response = await client.GetAsync(Url($"/api/v1/contact-areas{(customerId is null ? string.Empty : $"?customerId={customerId}")}"), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ReadJsonAsync(response);
        return (
            [.. json.GetProperty("items").EnumerateArray().Select((JsonElement item) => (item.GetProperty("name").GetString()!, item.GetProperty("count").GetInt32()))],
            json.GetProperty("withoutArea").GetInt32());
    }
}
