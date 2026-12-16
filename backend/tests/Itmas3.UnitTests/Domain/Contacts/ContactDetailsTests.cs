using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Domain.Contacts;

/// <summary>SPEC-0013 RN-1, RN-2 and RN-8: validated data of a contact.</summary>
public sealed class ContactDetailsTests
{
    private static readonly ContactDraft Minimal = new("Ana Ruiz", null, null, null, null, null, null, null);

    [Fact]
    public void CA07_only_the_name_is_required()
    {
        var details = ContactDetails.Create(Minimal);

        Assert.Equal("Ana Ruiz", details.Name);
        Assert.Equal("anaruiz", details.NameKey);
        Assert.Null(details.AreaKey);
        Assert.False(details.HasContactData);
    }

    [Fact]
    public void CA07_any_contact_medium_counts_as_contact_data()
    {
        Assert.True(ContactDetails.Create(Minimal with { Email = "ana@a.example" }).HasContactData);
        Assert.True(ContactDetails.Create(Minimal with { PrimaryPhone = "300 000 0001" }).HasContactData);
        Assert.True(ContactDetails.Create(Minimal with { SecondaryPhone = "300 000 0001" }).HasContactData);
        Assert.True(ContactDetails.Create(Minimal with { WhatsApp = "ana.ruiz" }).HasContactData);
        Assert.False(ContactDetails.Create(Minimal with { Position = "Jefe", Area = "TI", Notes = "Nota" }).HasContactData);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void CA07_a_contact_without_a_name_is_rejected(string? name) =>
        Assert.Equal("El nombre del contacto es obligatorio.", Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Name = name })).Message);

    [Fact]
    public void TryCreate_reports_every_error()
    {
        var created = ContactDetails.TryCreate(Minimal with { Name = " ", Email = "x", PrimaryPhone = "12" }, out var details, out var errors);

        Assert.False(created);
        Assert.Null(details);
        Assert.Collection(
            errors,
            e => Assert.Equal("El nombre del contacto es obligatorio.", e),
            e => Assert.Equal("El correo no es válido. Escribe una sola dirección, como nombre@dominio.com.", e),
            e => Assert.StartsWith("El teléfono principal no es válido.", e, StringComparison.Ordinal));
    }

    [Fact]
    public void TryCreate_returns_the_details_without_errors()
    {
        Assert.True(ContactDetails.TryCreate(Minimal, out var details, out var errors));
        Assert.Equal("Ana Ruiz", details!.Name);
        Assert.Empty(errors);
    }

    [Fact]
    public void An_email_is_lowercased() =>
        Assert.Equal("ana@a.example", ContactDetails.Create(Minimal with { Email = " ANA@A.Example " }).Email);

    [Theory]
    [InlineData("ana@a.example; luis@a.example")]
    [InlineData("Ana <ana@a.example>")]
    [InlineData("ana@localhost")]
    public void An_email_is_a_single_strict_address(string email) =>
        Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Email = email }));

    public static TheoryData<string, int> Lengths => new()
    {
        { nameof(ContactDraft.Name), 120 },
        { nameof(ContactDraft.Position), 120 },
        { nameof(ContactDraft.Area), 80 },
        { nameof(ContactDraft.WhatsApp), 60 },
        { nameof(ContactDraft.Notes), 1000 },
    };

    [Theory]
    [MemberData(nameof(Lengths))]
    public void Each_field_admits_its_maximum_length_and_not_one_more(string field, int maximum)
    {
        ContactDetails.Create(With(field, new string('a', maximum)));

        var error = Assert.Throws<DomainException>(() => ContactDetails.Create(With(field, new string('a', maximum + 1))));
        Assert.Contains($"supera la longitud máxima de {maximum} caracteres.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_email_admits_254_characters_and_not_255()
    {
        // 64 (local) + @ + 63 + . + 63 + . + 61 = 254
        var domain = $"{new string('b', 63)}.{new string('c', 63)}.{new string('d', 61)}";
        var longest = $"{new string('a', 64)}@{domain}";

        Assert.Equal(254, ContactDetails.Create(Minimal with { Email = longest }).Email!.Length);
        Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Email = longest + "d" }));
    }

    [Fact]
    public void A_line_rejects_a_line_break_and_the_notes_accept_it()
    {
        Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Position = "Jefe\nde TI" }));
        Assert.Equal("Una\r\n\tdos  tres", ContactDetails.Create(Minimal with { Notes = " Una\r\n\tdos  tres​ " }).Notes);
        Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Notes = "a\u0007b" }));
    }

    [Fact]
    public void A_lone_surrogate_cannot_be_stored_and_is_rejected()
    {
        Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Position = "a\ud800b" }));
        Assert.Throws<DomainException>(() => ContactDetails.Create(Minimal with { Notes = "a\udc00b" }));
        Assert.Equal("Turno 😀", ContactDetails.Create(Minimal with { Notes = "Turno 😀" }).Notes);
    }

    [Fact]
    public void Repeated_spaces_become_one_and_invisible_marks_disappear() =>
        Assert.Equal("Ana Ruiz", ContactDetails.Create(Minimal with { Name = "﻿ Ana    Ruiz‏" }).Name);

    [Fact]
    public void Empty_optionals_are_null()
    {
        var details = ContactDetails.Create(new ContactDraft("Ana Ruiz", " ", "", " ", "", " ", "", " \n "));

        Assert.Equal(ContactDetails.Create(Minimal), details);
    }

    [Fact]
    public void WithArea_changes_only_the_spelling_of_the_area()
    {
        var details = ContactDetails.Create(Minimal with { Area = "infraestructura", Notes = "Nota" }).WithArea("Infraestructura");

        Assert.Equal(ContactDetails.Create(Minimal with { Area = "Infraestructura", Notes = "Nota" }), details);
    }

    private static ContactDraft With(string field, string value) => field switch
    {
        nameof(ContactDraft.Name) => Minimal with { Name = value },
        nameof(ContactDraft.Position) => Minimal with { Position = value },
        nameof(ContactDraft.Area) => Minimal with { Area = value },
        nameof(ContactDraft.WhatsApp) => Minimal with { WhatsApp = value },
        _ => Minimal with { Notes = value },
    };
}
