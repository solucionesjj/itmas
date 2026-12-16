using Itmas3.Application.Contacts.Import;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>SPEC-0013 §8.2: the accepted headers of the Excel file.</summary>
public sealed class ContactColumnsTests
{
    [Theory]
    [InlineData("CLIENTE", ContactField.Customer)]
    [InlineData("Entidad", ContactField.Customer)]
    [InlineData("Contacto", ContactField.Name)]
    [InlineData("contacto (nombre)", ContactField.Name)]
    [InlineData("Nombre", ContactField.Name)]
    [InlineData("cargo", ContactField.Position)]
    [InlineData("Área", ContactField.Area)]
    [InlineData("Area a la que pertenece", ContactField.Area)]
    [InlineData("Correo electronico", ContactField.Email)]
    [InlineData("Correo", ContactField.Email)]
    [InlineData("Número telefónico principal", ContactField.PrimaryPhone)]
    [InlineData("Teléfono principal", ContactField.PrimaryPhone)]
    [InlineData("Teléfono", ContactField.PrimaryPhone)]
    [InlineData("Número  telefonico secundario", ContactField.SecondaryPhone)]
    [InlineData("Teléfono secundario", ContactField.SecondaryPhone)]
    [InlineData("Usuario WhatsApp", ContactField.WhatsApp)]
    [InlineData("whatsapp", ContactField.WhatsApp)]
    [InlineData(" Notas ", ContactField.Notes)]
    public void CA17_headers_ignore_case_accents_and_spaces(string header, ContactField field) =>
        Assert.Equal(field, ContactColumns.Match(header));

    [Theory]
    [InlineData("Ciudad")]
    [InlineData("")]
    [InlineData("Clientes")]
    public void An_unknown_header_is_not_matched(string header) => Assert.Null(ContactColumns.Match(header));

    [Fact]
    public void CA17_the_headers_of_the_template_are_recognized() =>
        Assert.All(Enum.GetValues<ContactField>(), field => Assert.Equal(field, ContactColumns.Match(ContactColumns.TemplateHeader(field))));
}
