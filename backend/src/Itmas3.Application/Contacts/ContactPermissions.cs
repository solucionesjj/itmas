using Itmas3.Application.Authorization;

namespace Itmas3.Application.Contacts;

/// <summary>Permissions of the emergency contacts (SPEC-0013 §7). Every action of <see cref="Manage"/> also requires <see cref="Read"/>.</summary>
public static class ContactPermissions
{
    public const string Category = "Contactos";

    public const string Read = "contacts.read";
    public const string Manage = "contacts.manage";
}

internal sealed class ContactPermissionDefinitions : IPermissionDefinitionProvider
{
    public IEnumerable<PermissionDeclaration> GetPermissions() =>
    [
        new(ContactPermissions.Read, "Consultar los contactos de emergencia", "Buscar y ver los contactos de los clientes, copiar sus datos y llamarlos, y ver la lista de clientes y áreas para filtrar.", ContactPermissions.Category),
        new(ContactPermissions.Manage, "Gestionar los contactos de emergencia", "Crear, modificar, eliminar e importar contactos, y administrar y unir clientes. Exige también «Consultar los contactos de emergencia».", ContactPermissions.Category),
    ];
}
