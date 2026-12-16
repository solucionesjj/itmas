# Contactos de emergencia de los clientes — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Un módulo de ITMas donde el equipo encuentra, copia y llama a los contactos de cada cliente, los gestiona a mano o los importa desde Excel, con auditoría.

**Architecture:** Dos agregados en el dominio (`Customer`, `Contact`) con claves de comparación sin tildes guardadas en columnas. Casos de uso en Application con una unidad de trabajo que escribe la auditoría en la misma transacción. La clasificación del Excel vive en Application; el lector `.xlsx` es un adaptador de Infrastructure. En Angular, un *feature* nuevo `contacts/` con lista, clientes e importación.

**Tech Stack:** .NET 10, EF Core 10 + PostgreSQL 18, `DocumentFormat.OpenXml` 3.5.1 (nueva), xUnit v3 + Testcontainers, Angular 22 + Material, Vitest.

**Spec:** [`specs/features/SPEC-0013-customer-emergency-contacts.md`](../../../specs/features/SPEC-0013-customer-emergency-contacts.md) (Approved, 2026-12-15). Quien ejecute lee los dos documentos; `RN-`, `RF-` y `CA-` remiten a la spec.

## Global Constraints

- `constitution.md` y `AGENTS.md` prevalecen. Código, nombres y comentarios en inglés; textos de pantalla, mensajes de la API, manual y documentos en español.
- Permisos exactos: `contacts.read` y `contacts.manage`. Todo endpoint de escritura o importación lleva **los dos** `[RequirePermission]`. Sin roles.
- Obligatorios: solo cliente y nombre. Longitudes: cliente 150, nombre 120, cargo 120, área 80, correo 254, teléfono 40, WhatsApp 60, notas 1 000.
- Importación: `.xlsx`, máximo 1 048 576 bytes y 2 000 filas con datos. Solo agrega; nunca modifica ni elimina (RN-10).
- El límite de 1 MB de Kestrel y nginx no cambia. Sin variables de entorno nuevas. Sin ADR.
- Nada de EF Core fuera de Infrastructure, ni de Open XML fuera de `Infrastructure/Contacts`. Controllers sin lógica.
- Ningún dato de contacto en los logs. Los filtros no van en la dirección del navegador. Nunca `innerHTML`.
- Estilos: solo layout con `--mat-sys-*`/`--itmas-*`, sin clases internas de Material (`styles-guard.spec.ts`).
- Pruebas, plantilla y manual usan solo datos ficticios (dominios `.example`). Nunca leer ni modificar `.env`.
- Los nombres de las pruebas empiezan por su criterio: `CA09_…` en C#, `CA-9: …` en Vitest.
- `DocumentFormat.OpenXml` exactamente `3.5.1`, en `Directory.Packages.props`.

**Entorno:** Docker Desktop debe estar abierto para las pruebas de integración. Para `npm` y `ng`: `export PATH=~/.nvm/versions/node/v24.21.0/bin:$PATH`.

**Ramas y commits:** se trabaja en la rama `spec-0013-emergency-contacts`, con un commit `SPEC-0013: …` por tarea, que termina con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Al cerrar se juntan en uno solo sobre `main`, que es como se trabaja en este repositorio. Nada se publica (`push`) sin que la persona solicitante lo pida.

## Review Focus

1. **Datos pegados con caracteres invisibles** (espacio duro U+00A0, marcas de dirección U+202A/U+202C que añaden Windows y WhatsApp a los teléfonos): se limpian y el dato se acepta, en lugar de un "no es válido" inexplicable. → Tarea 1.
2. **Indicativo entre paréntesis, `(+57) 300 000 0001`**, muy habitual: se acepta y se marca `+573000000001`. Se interpreta que el `+` va "al inicio" cuando va antes del primer dígito (RN-6). → Tarea 1.
3. **Corregir el Excel y volver a elegir el mismo archivo, o modificarlo entre la vista previa y la confirmación:** se lee otra vez al elegirlo, y lo que se confirma son los mismos bytes que se previsualizaron. → Tarea 8.
4. **Buscar `%`, `_` o un correo con `_`:** se buscan como texto, no como comodines. → Tarea 3.
5. **Un Excel con cientos de filas vacías con formato, o una columna con datos y sin encabezado:** las vacías no cuentan para el límite y la columna se avisa como ignorada. → Tarea 5.

## Estructura de archivos

| Archivo | Responsabilidad |
|---|---|
| `backend/src/Itmas3.Domain/Common/EmailAddress.cs` | Regla estricta del correo, movida desde `AgendaEmail` |
| `backend/src/Itmas3.Domain/Contacts/TextKeys.cs`, `ContactText.cs`, `PhoneNumber.cs` | Plegado sin tildes y claves; limpieza y validación de textos; teléfonos |
| `backend/src/Itmas3.Domain/Contacts/Customer.cs`, `Contact.cs`, `ContactDetails.cs` | Entidades y sus datos validados |
| `backend/src/Itmas3.Application/Contacts/` | `ContactPermissions.cs`, `ContactAuditActions.cs`, `Abstractions/Ports.cs`, `Queries/IContactQueries.cs`, `Customers/CustomerHandlers.cs`, `Customers/MergeCustomersHandler.cs`, `People/ContactHandlers.cs` |
| `backend/src/Itmas3.Application/Contacts/Import/` | `ContactColumns.cs`, `IContactWorkbook.cs`, `ContactImportClassifier.cs`, `ImportContactsHandler.cs` |
| `backend/src/Itmas3.Infrastructure/Contacts/` | `Repositories.cs`, `ContactsUnitOfWork.cs`, `ContactQueries.cs`, `OpenXmlContactWorkbook.cs` |
| `backend/src/Itmas3.Infrastructure/Persistence/Configurations/ContactsConfiguration.cs` | Tablas `customers` y `contacts` |
| `backend/src/Itmas3.Api/Contracts/Contacts/`, `Controllers/Contacts/` | DTO y cuatro controllers: `ContactsController`, `ContactAreasController`, `CustomersController`, `ContactImportsController` |
| `frontend/src/app/features/contacts/` | `contacts.routes.ts`, `data/`, `components/`, `list/`, `customers/`, `import/` |

Patrones que se copian: `Agenda/Types/EventTypeHandlers.cs`, `AgendaUnitOfWork.cs` (sin el reintento de etiquetas), `AgendaCatalogControllers.cs`, `features/inventory/devices/devices-page.ts`, `features/agenda/types/type-dialog.ts`.

---

### Task 1: Dominio — textos, teléfonos, clientes y contactos

**Files:**
- Create: los archivos de `Domain/Common/EmailAddress.cs` y `Domain/Contacts/` de la tabla
- Modify: `backend/src/Itmas3.Domain/Agenda/AgendaEmail.cs` (delega en `EmailAddress`; su API pública y `AgendaEmailTests` no cambian)
- Modify: estado a `In Progress` en la spec, `specs/README.md` y `specs/features/README.md`; en RN-6, aclarar que el `+` va antes del primer dígito, también entre paréntesis (`(+57) 300…`)
- Test: `backend/tests/Itmas3.UnitTests/Domain/Contacts/{TextKeysTests,PhoneNumberTests,CustomerTests,ContactDetailsTests,ContactTests}.cs`

**Interfaces — Produces** (todo en `Itmas3.Domain.Contacts`, salvo `EmailAddress`):

```csharp
public static class EmailAddress { const int MaxLength = 254; static string? Normalize(string?); static bool IsValid(string?); static string DomainOf(string); }

public static class TextKeys {
    static string Fold(string value);          // lowercase, no accents; keeps spaces and punctuation
    static string Compact(string value);       // Fold without white space: contact names, areas, Excel headers
    static string Customer(string value);      // Compact without '.' and ','
    static string Digits(string value);        // only 0-9
}
public static class PhoneNumber {
    static string? Normalize(string? value, string field);   // DomainException when invalid; null when empty
    static string Dial(string number);                        // "+573000000001"
    static bool AreSame(string a, string b);                  // same Dial and same extension
}
public sealed class Customer : Entity<Guid> {
    const int MaxNameLength = 150; string Name; string NameKey; DateTimeOffset CreatedAt, UpdatedAt; int Revision;
    static Customer Create(string? name, DateTimeOffset now);
    bool Rename(string? name, DateTimeOffset now);            // false when the spelling does not change
}
public sealed record ContactDraft(string? Name, string? Position, string? Area, string? Email,
    string? PrimaryPhone, string? SecondaryPhone, string? WhatsApp, string? Notes);
public sealed record ContactDetails {                         // normalized; only built by these two
    string Name; string? Position, Area, Email, PrimaryPhone, SecondaryPhone, WhatsApp, Notes;
    string NameKey { get; } string? AreaKey { get; } bool HasContactData { get; }
    static ContactDetails Create(ContactDraft draft);         // throws with the first error
    static bool TryCreate(ContactDraft draft, out ContactDetails? details, out IReadOnlyList<string> errors); // every error
    ContactDetails WithArea(string area);
}
public sealed class Contact : Entity<Guid> {
    Guid CustomerId; /* the fields of ContactDetails */ string NameKey; string? AreaKey; string SearchText; DateTimeOffset CreatedAt, UpdatedAt; int Revision;
    static Contact Create(Guid customerId, ContactDetails details, DateTimeOffset now);
    bool Update(Guid customerId, ContactDetails details, DateTimeOffset now);   // false when nothing changes
    void MoveTo(Guid customerId, DateTimeOffset now);
}
```

Decisiones:
- `Fold` sustituye **cada carácter por uno solo** (`ß`→`s`, `æ`→`a`, `œ`→`o`, `þ`→`t`, `ĳ`→`i`), con una tabla fija de Latin-1 y Latin Extended-A, y elimina U+0300–U+036F. Así una clave nunca es más larga que su texto y cabe en su columna. No usa `string.Normalize`: la API corre con `InvariantGlobalization`.
- Limpieza de una línea, en este orden: quitar U+200B, U+200E, U+200F, U+202A–U+202E, U+2060, U+2066–U+2069 y U+FEFF; recortar; rechazar caracteres de control; reducir cada grupo de espacios (incluido U+00A0) a un espacio normal. Las notas solo quitan los invisibles, se recortan y admiten `\n`, `\r` y `\t`.
- Teléfono: dígitos `0-9`, espacio, `-`, `(`, `)`, `.`, y como mucho un `+`, antes del primer dígito; al final, opcional, `ext`, `ext.` o `x` (sin distinguir mayúsculas) y de 1 a 6 dígitos. De 3 a 15 dígitos sin la extensión y 40 caracteres en total.
- `SearchText` son líneas separadas por `\n`: `Fold` de nombre, cargo, área, correo, los dos teléfonos, WhatsApp y notas, más `TextKeys.Digits` de cada teléfono y del WhatsApp. `Contact` lo recalcula al crear y al modificar.
- Mensajes: `"El nombre del contacto es obligatorio."`, `"El nombre del cliente es obligatorio."`, `"El nombre del cliente debe tener al menos una letra o un número."`, `"{campo} supera la longitud máxima de {n} caracteres."`, `"{campo} contiene caracteres no permitidos."`, `"El correo no es válido. Escribe una sola dirección, como nombre@dominio.com."`, `"{El teléfono principal|El teléfono secundario} no es válido. Escribe un solo número, con espacios, guiones, paréntesis, + al inicio y, si la tiene, la extensión al final (ext. 12)."`.

- [ ] **Step 1: Crear la rama y pasar la spec a `In Progress`** en sus tres sitios.

```bash
git switch -c spec-0013-emergency-contacts
```

- [ ] **Step 2: Escribir las pruebas que fallan**

```csharp
// TextKeysTests
[Theory]
[InlineData("ACME S.A.S.", "Acme SAS")]
[InlineData("Compañía Ñandú, S.A.", "compania nandu SA")]
public void CA08_customers_that_only_differ_in_case_accents_spaces_dots_or_commas_share_the_key(string a, string b)
    => Assert.Equal(TextKeys.Customer(a), TextKeys.Customer(b));
[Fact] public void CA08_a_different_name_has_another_key() => Assert.NotEqual(TextKeys.Customer("Acme"), TextKeys.Customer("ACME S.A.S."));
[Fact] public void CA09_composed_and_decomposed_accents_are_the_same() => Assert.Equal(TextKeys.Compact("ana ruíz"), TextKeys.Compact("Ana  Ruíz"));
[Fact] public void Fold_never_lengthens_the_text() => Assert.All("ßæœþĳŉĿſŁđÿİ", c => Assert.Equal(1, TextKeys.Fold(c.ToString()).Length));

// PhoneNumberTests
[Theory]
[InlineData("300 000 0001", "3000000001")]
[InlineData("+57 (300) 000-0001 ext. 12", "+573000000001")]
[InlineData("(+57) 300 000 0001", "+573000000001")]      // Review Focus 2
[InlineData("601.000.0001 x12", "6010000001")]
[InlineData("123", "123")]
public void CA05_dial_keeps_the_plus_and_the_digits_without_the_extension(string number, string dial)
    => Assert.Equal(dial, PhoneNumber.Dial(PhoneNumber.Normalize(number, "El teléfono principal")!));
[Fact] public void Invisible_marks_and_hard_spaces_are_removed()                                        // Review Focus 1
    => Assert.Equal("+57 300 000 0001", PhoneNumber.Normalize("‪+57 300 000 0001‬", "El teléfono principal"));
[Theory]
[InlineData("12")] [InlineData("1234567890123456")] [InlineData("300+0000001")] [InlineData("++57300")]
[InlineData("300 000 0001 / 300 000 0002")] [InlineData("no tiene")] [InlineData("300 000 0001 ext. 1234567")] [InlineData("tel:300")]
public void An_invalid_phone_is_rejected(string value) => Assert.Throws<DomainException>(() => PhoneNumber.Normalize(value, "El teléfono principal"));
[Fact] public void Same_number_with_other_separators() => Assert.True(PhoneNumber.AreSame("300-000-0001", "300 000 0001"));
[Fact] public void Other_extension_is_not_the_same() => Assert.False(PhoneNumber.AreSame("300 000 0001 ext. 1", "300 000 0001 ext. 2"));
```

En `ContactDetailsTests`: `CA07_only_the_name_is_required` (solo `Name = "Ana Ruiz"`: se crea y `HasContactData` es `false`); `TryCreate_reports_every_error` (sin nombre, correo `"x"` y teléfono `"12"` → 3 errores); `An_email_is_lowercased` (`" ANA@A.Example "` → `ana@a.example`); una `[Theory]` con cada longitud máxima válida y con una más, rechazada; `A_line_rejects_a_line_break_and_the_notes_accept_it`; `Empty_optionals_are_null`.
En `CustomerTests`: `"..."` se rechaza; `CA27_rename_to_another_spelling_changes_the_name_and_the_revision`; `Rename_with_the_same_spelling_changes_nothing`.
En `ContactTests`: `CA01_search_text_has_no_accents`; `CA02_search_text_has_the_phone_digits` (contiene `\n3000000001`); `Update_without_changes_returns_false_and_keeps_the_revision`; `MoveTo_changes_only_the_customer_and_the_revision`.

- [ ] **Step 3: Comprobar que fallan**

Run: `cd backend && dotnet test --project tests/Itmas3.UnitTests --filter-namespace "*Domain.Contacts"`
Expected: error de compilación, porque los tipos no existen.

- [ ] **Step 4: Implementar los tipos** con las firmas y decisiones anteriores.
- [ ] **Step 5: Comprobar que pasan, también las de la agenda**

Run: `cd backend && dotnet test --project tests/Itmas3.UnitTests`
Expected: PASS, con `AgendaEmailTests` sin modificar.

- [ ] **Step 6: Commit** — `SPEC-0013: domain of customers and emergency contacts`

---

### Task 2: Casos de uso de clientes y contactos

**Files:**
- Create: los archivos de `Application/Contacts/` de la tabla (sin `Import/`)
- Modify: `backend/src/Itmas3.Application/DependencyInjection.cs`
- Test: `backend/tests/Itmas3.UnitTests/Application/Contacts/{ContactFakes,CustomerHandlerTests,MergeCustomersHandlerTests,ContactHandlerTests}.cs`

**Interfaces — Consumes:** Tarea 1; `AuditTrail`, `ConflictException`, `NotFoundException`, `PreconditionFailedException`, `PagedResult<T>`.
**Produces:**

```csharp
public static class ContactPermissions { const string Category = "Contactos", Read = "contacts.read", Manage = "contacts.manage"; }
public static class ContactAuditActions {
    const string ContactCreated = "contacts.contact.created", ContactUpdated = "contacts.contact.updated", ContactDeleted = "contacts.contact.deleted",
        CustomerCreated = "contacts.customer.created", CustomerUpdated = "contacts.customer.updated", CustomerDeleted = "contacts.customer.deleted",
        CustomerMerged = "contacts.customer.merged", ImportCompleted = "contacts.import.completed",
        ContactResourceType = "contact", CustomerResourceType = "customer", ImportResourceType = "contact-import";
}
internal static class ContactAuditViews { static object Of(Contact c, string customerName, Guid? importId = null); static object Of(Customer c, Guid? importId = null); }

public interface ICustomerRepository {
    Task<Customer?> GetAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyDictionary<string, Customer>> FindByKeysAsync(IReadOnlyCollection<string> nameKeys, CancellationToken ct);
    Task<int> CountContactsAsync(Guid id, CancellationToken ct);
    void Add(Customer customer); void Remove(Customer customer);
}
public interface IContactRepository {
    Task<Contact?> GetAsync(Guid id, CancellationToken ct);
    Task<bool> NameExistsAsync(Guid customerId, string nameKey, Guid? excludeId, CancellationToken ct);
    Task<IReadOnlyList<Contact>> ListByCustomersAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken ct);
    /// area key → spelling to use (RN-5: the most used; on a tie, the one of the oldest contact)
    Task<IReadOnlyDictionary<string, string>> FindAreaSpellingsAsync(IReadOnlyCollection<string> areaKeys, CancellationToken ct);
    void Add(Contact contact); void AddRange(IEnumerable<Contact> contacts); void Remove(Contact contact);
}
public interface IContactsUnitOfWork { Task<T> ExecuteAsync<T>(Func<AuditTrail, CancellationToken, Task<T>> work, CancellationToken ct); }

public sealed record ContactInput(Guid CustomerId, ContactDraft Draft);
public sealed record UpdateContactCommand(Guid ContactId, int ExpectedRevision, ContactInput Input);
public sealed record RenameCustomerCommand(Guid CustomerId, int ExpectedRevision, string? Name);
public sealed record MergeCustomersCommand(Guid SourceId, int ExpectedRevision, Guid TargetId, bool DryRun);
public sealed record CustomerMergeResult(Customer Target, int TargetContactCount, int MovedContacts, IReadOnlyList<string> ConflictingContacts);
// CreateCustomerHandler(string? name) → Customer · RenameCustomerHandler → Customer · DeleteCustomerHandler(Guid) · MergeCustomersHandler → CustomerMergeResult
// CreateContactHandler(ContactInput) → Contact · UpdateContactHandler → Contact · DeleteContactHandler(Guid). Each: HandleAsync(…, CancellationToken)

public sealed record ContactFilter(string? Search, Guid? CustomerId, string? Area, bool WithoutArea, ContactSort Sort, bool Descending, PageRequest Page);
public enum ContactSort { Customer, Name, Area }
public sealed record ContactView(Guid Id, Guid CustomerId, string CustomerName, string Name, string? Position, string? Area, string? Email,
    string? PrimaryPhone, string? SecondaryPhone, string? WhatsApp, string? Notes, int Revision);
public sealed record CustomerView(Guid Id, string Name, int ContactCount, int Revision);
public sealed record AreaCount(string Name, int Count);
public sealed record ContactAreasView(IReadOnlyList<AreaCount> Items, int WithoutArea);
public interface IContactQueries {
    Task<PagedResult<ContactView>> SearchContactsAsync(ContactFilter filter, CancellationToken ct);
    Task<ContactView?> GetContactAsync(Guid id, CancellationToken ct);
    Task<ContactAreasView> ListAreasAsync(Guid? customerId, CancellationToken ct);
    Task<PagedResult<CustomerView>> SearchCustomersAsync(string? search, string? exactName, PageRequest page, CancellationToken ct);
    Task<CustomerView?> GetCustomerAsync(Guid id, CancellationToken ct);
}
```

Decisiones:
- Orden de comprobaciones: existe (`404`), versión (`412`), reglas (`422`), nombre repetido (`409`). Un `CustomerId` o un `TargetId` inexistente es `DomainException("El cliente indicado no existe.")`; unir un cliente consigo mismo, `DomainException("Elige otro cliente: no se puede unir un cliente consigo mismo.")`.
- Crear usa la escritura existente del área; modificar usa la escrita (RN-5). Un cambio sin diferencias no audita ni cambia la versión.
- La unión: con `DryRun` no usa la unidad de trabajo y devuelve los nombres en conflicto. Sin él y con conflictos, `409`. `TargetContactCount` es el actual con `DryRun` y el final sin él. Mueve cada contacto con `MoveTo` (un `contacts.contact.updated` cada uno) y elimina el origen con `contacts.customer.merged`: antes `{ name }`, después `{ mergedIntoId, mergedIntoName, movedContacts }`. No registra `customer.deleted`.
- Mensajes `409`: los del §8.3 de la spec. El de la unión nombra hasta 10 contactos y sigue con `" y N más"`. Mensaje `412`: `"Otra persona modificó este contacto. Recarga los datos e inténtalo de nuevo."`, o `este cliente`.

- [ ] **Step 1: Escribir los dobles y las pruebas que fallan.** `ContactFakes.cs` tiene repositorios en memoria y una unidad de trabajo que expone `AuditTrail.Entries`, como `AgendaFakes.cs`.

Pruebas y su comprobación esencial:
- `CA08_a_repeated_customer_is_a_conflict`: "Acme SAS" con "ACME S.A.S." → `ConflictException` con `«ACME S.A.S.»`; "Acme" se crea.
- `CA27_renaming_to_another_spelling_of_itself_is_allowed`; `Renaming_to_another_customer_is_a_conflict_and_moves_nothing`.
- `CA12_a_customer_with_contacts_is_not_deleted`: el mensaje contiene `5 contactos`; con uno solo, `1 contacto`.
- `CA25_merging_moves_every_contact_and_deletes_the_source`: 5 + 3 → `MovedContacts == 5`, `TargetContactCount == 8`, 5 `contact.updated`, 1 `customer.merged`, 0 `customer.deleted`; correo, teléfonos y notas intactos.
- `CA25_a_dry_run_changes_nothing`: sin entradas de auditoría y con los contactos en su cliente.
- `CA26_a_shared_contact_name_stops_the_merge`: "Ana Ruiz" y "ana ruíz" → `ConflictException` con `Ana Ruiz`; con `DryRun`, en `ConflictingContacts`.
- `CA09_a_repeated_name_in_the_customer_is_a_conflict_and_is_valid_in_another`; `CA09_moving_a_contact_to_a_customer_with_the_same_name_is_a_conflict`.
- `CA10_creating_uses_the_existing_spelling_of_the_area`; `CA10_updating_keeps_what_was_written`.
- `CA11_an_old_revision_is_rejected` para renombrar, unir y modificar.
- `CA19_every_change_records_the_fields_before_and_after`; `CA19_saving_without_changes_records_nothing`.

- [ ] **Step 2: Comprobar que fallan** — `cd backend && dotnet test --project tests/Itmas3.UnitTests --filter-namespace "*Application.Contacts"`. Expected: error de compilación.
- [ ] **Step 3: Implementar y registrar** los casos de uso y `ContactPermissionDefinitions` en `AddApplication`. Nombres: "Consultar los contactos de emergencia" y "Gestionar los contactos de emergencia"; las descripciones salen de la columna "Concede" del §7.
- [ ] **Step 4: Comprobar que pasan** — `cd backend && dotnet test --project tests/Itmas3.UnitTests`. Expected: PASS, con `PermissionCatalogConventionTests`.
- [ ] **Step 5: Commit** — `SPEC-0013: use cases of customers and contacts`

---

### Task 3: Persistencia, consultas y API

**Files:**
- Create: `Infrastructure/Contacts/{Repositories,ContactsUnitOfWork,ContactQueries}.cs`, `Configurations/ContactsConfiguration.cs`, migración `AddEmergencyContacts`
- Create: `Api/Contracts/Contacts/ContactContracts.cs`, `Api/Controllers/Contacts/{ContactsController,ContactAreasController,CustomersController}.cs`
- Modify: `AppDbContext.cs` (`Customers`, `Contacts`), `Infrastructure/DependencyInjection.cs`
- Test: `backend/tests/Itmas3.IntegrationTests/Api/Contacts/{ContactsTestBase,ContactsTests,CustomersTests,ContactSearchTests,ContactsAuthorizationTests}.cs`

**Interfaces — Consumes:** Tarea 2; `LikePattern`, `EntityTags`, `[RequirePermission]`.
**Produces:** los endpoints del §12.1 de la spec, salvo `contact-imports`, con estos DTO:

```csharp
public sealed record ContactRequest(Guid CustomerId, [StringLength(120)] string? Name, [StringLength(120)] string? Position, [StringLength(80)] string? Area,
    [StringLength(254)] string? Email, [StringLength(40)] string? PrimaryPhone, [StringLength(40)] string? SecondaryPhone, [StringLength(60)] string? WhatsApp, [StringLength(1000)] string? Notes);
public sealed record PhoneResponse(string Number, string Dial);
public sealed record ContactResponse(Guid Id, Guid CustomerId, string CustomerName, string Name, string? Position, string? Area, string? Email,
    PhoneResponse? PrimaryPhone, PhoneResponse? SecondaryPhone, string? WhatsApp, string? Notes, int Revision);
public sealed record CustomerRequest([StringLength(150)] string? Name);
public sealed record CustomerResponse(Guid Id, string Name, int ContactCount, int Revision);
public sealed record MergeCustomersRequest(Guid TargetCustomerId);
public sealed record CustomerMergeResponse(bool DryRun, CustomerResponse Target, int MovedContacts, IReadOnlyList<string> ConflictingContacts);
public sealed record ContactAreasResponse(IReadOnlyList<ContactAreaResponse> Items, int WithoutArea);   // ContactAreaResponse(string Name, int Count)
```

Decisiones:
- Los nombres no llevan `[Required]`: su mensaje saldría en inglés. Que falten lo resuelve el dominio con `422`.
- Tablas según el §13, con `xmin` (`RowVersion`). Índice único `ux_customers_name_key`, único `ux_contacts_customer_name` sobre `(customer_id, name_key)`, índice `ix_contacts_area_key` y FK con `DeleteBehavior.Restrict` y relación mapeada, para que EF ordene bien la unión. Sin `CHECK` de medio de contacto.
- `ContactsUnitOfWork` copia `AgendaUnitOfWork` sin el reintento de etiquetas. Además de la concurrencia y de `UniqueViolation`, traduce `ForeignKeyViolation` a `ConflictException("Los datos cambiaron mientras se guardaban. Inténtalo de nuevo.")`.
- Búsqueda: `search` (máx. 100) se parte por espacios. Cada palabra `w` se cumple si `search_text LIKE %Fold(w)%`, **o** `customers.name_key LIKE %TextKeys.Customer(w)%` cuando esa clave no está vacía, **o**, si `w` solo tiene caracteres de teléfono y algún dígito, `search_text LIKE %Digits(w)%`. Patrones siempre con `LikePattern`.
- Orden: cliente → `(customers.name_key, contacts.name_key)`; nombre → `(name_key, customers.name_key)`; área → primero `area_key IS NULL`, siempre ascendente, para que los vacíos vayan al final en los dos sentidos. Siempre desempata `id`.
- `area` se compara con `TextKeys.Compact`. `area` y `withoutArea=true` juntos, un `sort` desconocido o `pageSize` fuera de 1–100 → `400`.
- Las áreas se agrupan por clave, con la escritura de RN-5, y se ordenan por clave.

- [ ] **Step 1: Escribir las pruebas que fallan.** `ContactsTestBase` hereda de `ApiTestBase`, con `AdminAsync()` (los dos permisos), `CreateCustomerAsync(client, name)`, `CreateContactAsync(client, customerId, name, …)` y `AuditAsync`, como `AgendaTestBase`. La base de datos se comparte: los nombres de cliente llevan un sufijo único y las comprobaciones filtran por cliente.

```csharp
// ContactSearchTests (a customer with "Ana Ruiz", area "Operación", phone "300 000 0001", email "ana_r@a.example"; another contact "Luis Mora" without area)
[Theory]
[InlineData("ruiz operacion", true)] [InlineData("ruiz compras", false)]        // CA-1
[InlineData("300-000-0001", true)] [InlineData("3000000001", true)] [InlineData("300 000 0001", true)] [InlineData("(300) 000", true)]   // CA-2
[InlineData("ana_r@a", true)] [InlineData("anaxr@a", false)] [InlineData("%", false)]      // Review Focus 4
public async Task CA01_CA02_search_finds_the_contact(string search, bool found) { … Assert.Equal(found, names.Contains("Ana Ruiz")); }
```

Más: `CA01_search_by_the_customer_name_ignores_dots` ("s.a.s." encuentra los de "Acme SAS …"); `CA03_filters_combine_and_areas_are_the_ones_of_the_customer`; `CA24_contacts_without_area_are_listed_and_filtered`; `Contacts_without_area_go_last_in_both_directions`; `CA10_areas_that_only_differ_in_accents_are_one_with_the_most_used_spelling`; `CA05_the_response_has_the_number_and_the_dial` (`{ number: "+57 (300) 000-0001 ext. 12", dial: "+573000000001" }`); `CA07_…` (sin nombre, `422`; nombre de 121, `400`; solo cliente y nombre, `201` con `ETag "1"`; propiedad desconocida, `400`); `CA08`, `CA09`, `CA11` (`412` y `428` en los dos `PUT` y en `merge`), `CA12`, `CA25`, `CA26` y `CA27` por HTTP; `CA19_events_have_the_person_and_the_values`; `Exact_name_finds_the_same_customer` (`GET /customers?name=`).
`CA25_a_contact_added_during_the_merge_is_not_lost`: lanza a la vez la unión y un `POST /contacts` al origen, 10 veces. En cada una, el contacto queda en el destino, o su `POST` devolvió `409`/`422`, o la unión devolvió `409`; nunca `500`.
`ContactsAuthorizationTests` copia `AgendaAuthorizationTests`: cada endpoint, `401` sin sesión, `403` sin permisos, y los de escritura `403` con solo `contacts.read` y con solo `contacts.manage` (CA-20).

- [ ] **Step 2: Comprobar que fallan** — `cd backend && dotnet test --project tests/Itmas3.IntegrationTests --filter-namespace "*Api.Contacts"`. Expected: error de compilación o `404`.
- [ ] **Step 3: Implementar la persistencia y crear la migración** con `--project`, `--startup-project` y `--output-dir` como en DEVELOPMENT.md §5:

```bash
cd backend && dotnet tool restore && dotnet ef migrations add AddEmergencyContacts --project src/Itmas3.Infrastructure --startup-project src/Itmas3.Infrastructure --output-dir Persistence/Migrations
```

Revisar el SQL: solo crea dos tablas e índices; el `Down` las elimina.

- [ ] **Step 4: Implementar los contratos y los controllers.**
- [ ] **Step 5: Comprobar que pasa todo el backend** — `cd backend && dotnet test`. Expected: PASS; y `dotnet ef migrations has-pending-model-changes …` sin cambios pendientes.
- [ ] **Step 6: Commit** — `SPEC-0013: persistence, queries and API of customers and contacts`

---

### Task 4: Clasificación de la importación

**Files:**
- Create: los cuatro archivos de `Application/Contacts/Import/`
- Modify: `Application/DependencyInjection.cs`
- Test: `backend/tests/Itmas3.UnitTests/Application/Contacts/{ContactColumnsTests,ContactImportClassifierTests,ImportContactsHandlerTests}.cs`

**Interfaces — Consumes:** Tareas 1 y 2.
**Produces:**

```csharp
public enum ContactField { Customer, Name, Position, Area, Email, PrimaryPhone, SecondaryPhone, WhatsApp, Notes }
public static class ContactColumns {
    static ContactField? Match(string header);              // table of §8.2, compared with TextKeys.Compact
    static string TemplateHeader(ContactField field);       // first accepted header
    static IReadOnlyList<ContactField> Required { get; }    // Customer, Name
}
public sealed record WorkbookRow(int Number, IReadOnlyDictionary<ContactField, string> Values, IReadOnlyList<ContactField> CellErrors);
public sealed record WorkbookContent(IReadOnlyList<WorkbookRow> Rows, IReadOnlyList<string> IgnoredColumns);
public interface IContactWorkbook {
    const int MaxRows = 2_000;
    WorkbookContent Read(Stream content, CancellationToken ct);   // DomainException when the file is not acceptable
    byte[] CreateTemplate();
}
public enum ImportRowStatus { New, Existing, Repeated, Invalid }
public sealed record ImportRow(int Number, ImportRowStatus Status, IReadOnlyDictionary<ContactField, string> Values, bool PossibleDuplicate,
    bool WithoutContactData, IReadOnlyList<ContactField> DifferentFields, IReadOnlyList<string> Messages);
public sealed record ImportSnapshot(IReadOnlyDictionary<string, Customer> Customers, IReadOnlyList<Contact> Contacts, IReadOnlyDictionary<string, string> AreaSpellings);
public sealed record NewContact(string CustomerKey, ContactDetails Details);
public sealed record ContactImportPlan(IReadOnlyList<ImportRow> Rows, IReadOnlyDictionary<string, string> NewCustomers /* key → name */, IReadOnlyList<NewContact> NewContacts);
public static class ContactImportClassifier { static ContactImportPlan Classify(WorkbookContent content, ImportSnapshot snapshot); }
public sealed record ImportContactsCommand(Stream Content, bool DryRun);
public sealed record ContactImportResult(bool DryRun, Guid? ImportId, int New, int Existing, int Repeated, int Invalid,
    IReadOnlyList<string> NewCustomers, IReadOnlyList<string> IgnoredColumns, IReadOnlyList<ImportRow> Rows);
public sealed class ImportContactsHandler { Task<ContactImportResult> HandleAsync(ImportContactsCommand command, CancellationToken ct); }
```

Decisiones:
- Orden por fila: **con errores** (todos los errores en `Messages`; también los del nombre del cliente) → **repetida** (una fila anterior válida tiene el mismo cliente y nombre) → **existente** → **nueva**. Una fila con errores no cuenta como "la primera" (RN-11).
- `DifferentFields` compara con el contacto de ITMas si existe y, si no, con la primera fila: teléfonos con `PhoneNumber.AreSame`, áreas por clave y lo demás por texto ya normalizado. Cliente y nombre nunca aparecen; un vacío en el archivo, tampoco.
- `PossibleDuplicate` se marca en cada fila nueva cuyo correo tenga otro contacto del mismo cliente, en ITMas o en otra fila nueva del archivo: las dos filas de CA-16 quedan marcadas. `WithoutContactData` solo en filas nuevas.
- Un cliente nuevo usa la primera escritura del archivo y solo se crea si tiene algún contacto nuevo. Un área nueva, también la primera escritura.
- El archivo se lee una sola vez, fuera de la unidad de trabajo (que puede repetir la operación). Al confirmar, la foto de datos se toma dentro de la transacción. El error de celda es `"La celda de {columna} tiene un error de Excel."`.
- Al confirmar: `ImportId = Guid.CreateVersion7(now)`, un evento por cliente y por contacto creado, con `importId`, y uno `contacts.import.completed` con los cuatro conteos y el de clientes. Con `DryRun`, ni unidad de trabajo ni auditoría.

- [ ] **Step 1: Escribir las pruebas que fallan**

```csharp
[Theory]
[InlineData("CLIENTE", ContactField.Customer)] [InlineData("Entidad", ContactField.Customer)] [InlineData("contacto (nombre)", ContactField.Name)]
[InlineData("Area a la que pertenece", ContactField.Area)] [InlineData("Teléfono", ContactField.PrimaryPhone)] [InlineData("Número  telefonico secundario", ContactField.SecondaryPhone)]
public void CA17_headers_ignore_case_accents_and_spaces(string header, ContactField field) => Assert.Equal(field, ContactColumns.Match(header));
```

- `CA15_each_row_is_classified_with_its_number_and_reason`: filas 2 nueva, 3 existente, 4 repetida de la 2 y 5 sin nombre y con correo inválido → conteos 1/1/1/1 y dos mensajes en la 5.
- `CA15_a_row_with_errors_does_not_make_the_next_one_repeated`.
- `CA14_an_existing_contact_reports_the_phone_that_differs`: `DifferentFields == [PrimaryPhone]`; `Other_separators_are_not_a_difference`; `An_empty_cell_is_not_a_difference`.
- `CA16_two_new_contacts_with_the_same_email_are_both_imported_and_flagged`; `CA16_the_same_email_in_another_customer_is_not_flagged`.
- `CA07_a_row_with_only_customer_and_name_is_new_and_flagged_without_contact_data`.
- `New_customers_are_listed_once_with_the_first_spelling`; `A_customer_with_only_invalid_rows_is_not_created`; `CA10_an_imported_area_uses_the_existing_spelling`.
- Del caso de uso: `CA13_a_dry_run_saves_and_records_nothing`; `CA14_confirming_does_not_touch_existing_contacts`; `CA19_confirming_records_one_event_per_contact_and_customer_and_one_summary`.

- [ ] **Step 2: Comprobar que fallan** — mismo comando de la Tarea 2. Expected: error de compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Comprobar que pasan** — `cd backend && dotnet test --project tests/Itmas3.UnitTests`. Expected: PASS.
- [ ] **Step 5: Commit** — `SPEC-0013: classify the rows of a contact import`

---

### Task 5: Lectura de Excel y API de importación

**Files:**
- Create: `Infrastructure/Contacts/OpenXmlContactWorkbook.cs`, `Api/Controllers/Contacts/ContactImportsController.cs`, `Api/Contracts/Contacts/ContactImportContracts.cs`
- Modify: `backend/Directory.Packages.props` (con un comentario que cite la spec §10.3), `Itmas3.Infrastructure.csproj`, `Infrastructure/DependencyInjection.cs`
- Test: `backend/tests/Itmas3.UnitTests/Infrastructure/Contacts/{WorkbookBuilder,OpenXmlContactWorkbookTests}.cs`; `backend/tests/Itmas3.IntegrationTests/Api/Contacts/{ContactImportTests,ContactsPerformanceTests}.cs`; `ContactsAuthorizationTests.cs`

**Interfaces — Consumes:** `IContactWorkbook`, `ContactColumns`, `ImportContactsHandler`.
**Produces:** `POST /api/v1/contact-imports?dryRun=` y `GET /api/v1/contact-imports/template` (archivo `plantilla-contactos.xlsx`), con el JSON del §12.2. Los campos de `differentFields` van en camelCase con los nombres del contrato (`primaryPhone`, `whatsApp`…); los de cada fila, como texto o `null`.

Decisiones de lectura:
- Antes de abrir con Open XML, se abre como ZIP: más de 200 entradas, o que no sea un ZIP, se rechaza. `OpenSettings.MaxCharactersInPart = 20_000_000`. El tipo de documento debe ser `Workbook` (no `.xlsm`). Se lee con `OpenXmlReader`, fila a fila, con `ct.ThrowIfCancellationRequested()`, y se detiene al pasar de 2 000 filas con datos.
- `InvalidDataException`, `OpenXmlPackageException`, `XmlException`, `FileFormatException` y las `ArgumentException` e `InvalidOperationException` del SDK se convierten en `DomainException` con el mensaje de archivo ilegible del §8.3. La cancelación no se convierte.
- Posición de las celdas por su referencia (`B7`) y, si no la tienen, consecutiva. Textos compartidos: `Text` y los `Run`, sin la guía fonética. Se decodifica `_xHHHH_` (Excel guarda así el retorno de carro).
- Números: `decimal.Parse` con cultura invariante y exponente, escritos con todos sus dígitos. Booleano: `VERDADERO` o `FALSO`. Fórmula: su valor guardado. Tipo `e`: `CellErrors` si la columna se reconoce.
- Mensajes: `"Falta la columna «Cliente». Los encabezados deben estar en la primera fila con datos."`, `"Las columnas «Correo» y «Correo electrónico» son el mismo dato. Deja solo una."`, `"El archivo tiene más de 2000 filas con datos. Divídelo en varios."`, `"El archivo no tiene datos."` (sin ninguna fila). Una columna sin encabezado y con datos se informa como `Columna K (sin encabezado)`.
- El controller lleva `[Consumes]` con el tipo MIME de `.xlsx` y `[RequestSizeLimit(1_048_576)]`, y copia el cuerpo a memoria contando los bytes: al pasarse, `BadHttpRequestException` con `413`, porque `TestServer` no aplica el límite de Kestrel.
- La plantilla: hoja "Contactos", encabezados en negrita, y las columnas de teléfonos y WhatsApp con formato de texto (`numFmtId` 49) en toda la columna.

- [ ] **Step 1: Añadir el paquete y comprobar que no arrastra vulnerabilidades**

Run: `cd backend && dotnet restore && dotnet list src/Itmas3.Infrastructure package --include-transitive --vulnerable`
Expected: sin paquetes vulnerables; `DocumentFormat.OpenXml 3.5.1` resuelto.

- [ ] **Step 2: Escribir las pruebas que fallan.** `WorkbookBuilder` genera los archivos con el SDK y permite escribir a mano el XML de una hoja para los casos hostiles. Nunca se guarda un `.xlsx` en el repositorio.

- `CA17_reads_numbers_headers_in_any_order_and_variants`: número `3000000001` y `3.000000001E9` → `"3000000001"`; texto compartido, en línea y enriquecido; fórmula con su valor.
- `CA17_the_template_round_trips`: plantilla sin rellenar → 0 filas; rellenada → sus valores. Comprueba además el formato de texto.
- `Reads_the_first_visible_sheet`; `Row_numbers_are_the_ones_of_Excel` con filas vacías en medio; `An_error_cell_is_reported_for_its_field`.
- `Formatted_empty_rows_do_not_count_and_an_unnamed_column_is_reported` (3 000 filas vacías con estilo y 2 con datos → 2 filas, y `Columna D (sin encabezado)`) — Review Focus 5.
- `CA18_unreadable_files_are_rejected_with_the_same_message`: bytes al azar, vacío, cabecera OLE `D0 CF 11 E0` (protegido o `.xls`), ZIP que no es de Excel y `.xlsm`.
- `CA18_more_than_2000_rows_are_rejected` y `2000_rows_are_accepted`.
- `CA18_a_part_that_expands_too_much_is_rejected`: hoja con más de 20 millones de caracteres en menos de 1 MB comprimido.
- `CA18_a_document_type_definition_is_rejected`: hoja con `<!DOCTYPE … ENTITY>`.
- `A_missing_or_repeated_column_is_named_in_the_message`.

Integración: `CA13` y `CA15` completas por HTTP con un archivo generado; `CA14`; `CA18_a_body_over_1_MB_is_413`; `Another_content_type_is_415`; `CA19_the_import_event_has_counts_and_no_contents`; `RNF4_an_invalid_import_logs_no_contact_data` (captura los logs de la petición y comprueba que no está el nombre ni el correo); los dos endpoints en `ContactsAuthorizationTests`.
`ContactsPerformanceTests` (colección `PerformanceCollection`): 500 clientes y 10 000 contactos con SQL constante; mediana de tres búsquedas, filtros y áreas < 500 ms; importar 2 000 filas nuevas < 15 s (CA-21).

- [ ] **Step 3: Comprobar que fallan** — `dotnet test --project tests/Itmas3.UnitTests --filter-class "*OpenXmlContactWorkbookTests"`. Expected: error de compilación.
- [ ] **Step 4: Implementar.**
- [ ] **Step 5: Comprobar que pasa todo el backend** — `cd backend && dotnet test`. Expected: PASS.
- [ ] **Step 6: Commit** — `SPEC-0013: read the Excel file and import contacts`

---

### Task 6: Pantalla de contactos — buscar, copiar y llamar

**Files:**
- Create en `frontend/src/app/features/contacts/`: `contacts.routes.ts`, `contacts-page.scss`, `data/{contacts.models,contacts-api,contact-format,contacts-fixtures}.ts`, `components/{phone-actions,email-action,customer-field}.ts`, `list/{contacts-page.ts,contacts-page.html,contact-detail-dialog.ts}`
- Modify: `app.routes.ts`, `layout/navigation/navigation-items.ts`
- Create: `frontend/public/manual/consultar-contactos.md`, su entrada y la categoría `contactos` en `index.json`: `manual-consistency.spec.ts` exige una página por entrada del menú. Aquí lleva su título y un párrafo correcto; el resto es la Tarea 9
- Test: `data/{contact-format,contacts-api}.spec.ts`, `components/{phone-actions,customer-field}.spec.ts`, `list/{contacts-page,contact-detail-dialog}.spec.ts`, `contacts-safety.spec.ts`

**Interfaces — Consumes:** API de las Tareas 3 y 5. **Produces:**

```ts
export interface Phone { readonly number: string; readonly dial: string }
export interface Contact { id; customerId; customerName; name: string; position, area, email: string | null; primaryPhone, secondaryPhone: Phone | null; whatsApp, notes: string | null; revision: number }
export interface Customer { id: string; name: string; contactCount: number; revision: number }
export interface ContactInput { customerId: string; name: string; position, area, email, primaryPhone, secondaryPhone, whatsApp, notes: string | null }
export const LIMITS = { customer: 150, name: 120, position: 120, area: 80, email: 254, phone: 40, whatsApp: 60, notes: 1000, importBytes: 1_048_576 } as const;
export function outlookAddress(name: string, email: string): string;   // contact-format.ts
export function telHref(phone: Phone): string;                          // `tel:${dial}`
export class ContactsApi {
  searchContacts(query: ContactQuery): Observable<Paged<Contact>>; getContact(id): Observable<Versioned<Contact>>;
  createContact(input: ContactInput): Observable<Contact>; updateContact(id, etag, input): Observable<Contact>; deleteContact(id): Observable<void>;
  listAreas(customerId?: string): Observable<ContactAreas>;
  searchCustomers(query: { search?: string; name?: string; page: number; pageSize: number }): Observable<Paged<Customer>>;
  createCustomer(name): Observable<Customer>; renameCustomer(id, etag, name): Observable<Customer>; deleteCustomer(id): Observable<void>;
  mergeCustomers(sourceId, etag, targetId, dryRun: boolean): Observable<CustomerMerge>;
  importContacts(content: ArrayBuffer, dryRun: boolean): Observable<ImportResult>; downloadTemplate(): Observable<Blob>;
}
// <app-customer-field [(customer)] [label] [allowCreate] [required]>: server autocomplete (300 ms debounce, 20 results) over Customer | null
```

`Versioned<T> = { value: T; etag: string }`; el ETag de un cliente de la lista es `"${revision}"` entre comillas. `ContactAreas`, `CustomerMerge` e `ImportResult` son los JSON de la spec §12.

Decisiones:
- Columnas: cliente, contacto, cargo, área, teléfono, correo y acciones. Por debajo de 720 px (`BreakpointObserver`), una sola columna con contacto, cliente, área y los botones en una línea que puede partirse.
- El nombre es un `mat-button` que abre el detalle; pulsar la fila también. Los botones y enlaces de la fila detienen la propagación.
- Editar, eliminar, importar y nuevo solo con `contacts.manage`. Los dos primeros y "Nuevo contacto" se conectan en la Tarea 7; "Importar Excel", en la Tarea 8. **No se muestran hasta entonces.**
- El filtro de área usa un valor interno que no puede coincidir con un área real para "Sin área". Al cambiar de cliente se recargan las áreas y se quita la elegida si no está.
- Copiar usa `Clipboard.copy()` del CDK; según devuelva `true` o `false`, `NotificationService.info` o `.error('No se pudo copiar. Selecciona el texto y cópialo a mano.')`.
- El menú gana el grupo "Contactos" con "Contactos de emergencia" (`/contacts`, icono `contact_phone`, `contacts.read`). "Clientes" se añade en la Tarea 7.

- [ ] **Step 1: Escribir las pruebas que fallan**

```ts
it.each([
  ['Ana Ruiz', 'Ana Ruiz <ana@a.example>'],
  ['Ruiz, Ana', '"Ruiz, Ana" <ana@a.example>'],
  ['Ana Ruiz (Contabilidad)', '"Ana Ruiz (Contabilidad)" <ana@a.example>'],
  ['Ana "La Jefa" \\ Ruiz', '"Ana \\"La Jefa\\" \\\\ Ruiz" <ana@a.example>'],
  ['Dr. Mora', '"Dr. Mora" <ana@a.example>'],
])('CA-4: formats %s for Outlook', (name, expected) => expect(outlookAddress(name, 'ana@a.example')).toBe(expected));
```

- `CA-5: calls with tel: and copies the original text`: el `href` es `tel:+573000000001` y se copia `+57 (300) 000-0001 ext. 12`.
- `CA-6: shows no button without its datum, and the secondary phone when there is no primary`.
- `RF-10: tells when the browser does not allow copying`.
- `CA-3: changing the customer reloads the areas and drops the one it does not have`; `CA-24: filters by "Sin área"` (la API recibe `withoutArea=true` y no `area`).
- `RNF-3: every icon button names the action and the person` (`Llamar a Ana Ruiz`, `Copiar el teléfono de Ana Ruiz`, `Copiar el correo de Ana Ruiz`).
- `hides management without contacts.manage`; vacíos, sin resultados con **Limpiar filtros**, y error con **Reintentar**.
- `contacts-safety.spec.ts`, como `agenda-safety.spec.ts`: sin `innerHTML` ni navegación por código.

- [ ] **Step 2: Comprobar que fallan** — `cd frontend && npm test -- --watch=false --include='src/app/features/contacts/**/*.spec.ts'`. Expected: FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Comprobar que pasa todo el frontend y compila** — `npm test -- --watch=false && npm run build && npx prettier --check src/app/features/contacts`. Expected: PASS.
- [ ] **Step 5: Commit** — `SPEC-0013: contact list with filters, copy and call`

---

### Task 7: Formulario de contacto y pantalla de clientes

**Files:**
- Create: `list/contact-form-dialog.ts`, `customers/{customers-page.ts,customers-page.html,customer-name-dialog.ts,merge-customers-dialog.ts}`
- Modify: `components/customer-field.ts` (crear cliente), `list/contacts-page.{ts,html}`, `contacts.routes.ts`, menú, `index.json`
- Create: `frontend/public/manual/gestionar-clientes.md`
- Test: un `.spec.ts` por cada diálogo y página

**Interfaces — Consumes:** Tarea 6. **Produces:** `ContactFormDialog` (datos `{ contact: Contact | null; etag: string; customer: Customer | null }`, devuelve `Contact | undefined`); `CustomerNameDialog` (datos `{ customer: Customer | null }`, devuelve `Customer | undefined`); `MergeCustomersDialog` (datos `{ source: Customer; target: Customer; preview: CustomerMerge }`, devuelve `boolean`).

Decisiones:
- Los diálogos guardan ellos mismos y muestran el error junto al formulario, como `type-dialog.ts`. Editar pide primero `GET` para tener el `ETag`.
- En el campo de cliente, si ningún resultado es el mismo nombre, la última opción es **Crear el cliente «X»**. Si al crear responde `409`, se busca con `name=` y se elige el que ya existe.
- Al crear un contacto con un cliente filtrado, el formulario lo trae elegido.
- Renombrar: ante un `409`, se busca con `searchCustomers({ name })`; si aparece otro cliente, se pide la unión con `dryRun` y se abre `MergeCustomersDialog`. Si no aparece, se muestra el error recibido. Con `conflictingContacts`, el diálogo muestra los nombres y solo **Cerrar**. Al **crear**, un `409` solo muestra el mensaje.
- Ayuda bajo las notas: "No escribas contraseñas ni datos sensibles." Bajo los teléfonos: "Incluye el indicativo del país, por ejemplo +57 300 000 0001."
- Eliminar un contacto: `confirm()` con "Se eliminará a Ana Ruiz de Cliente A. No se puede deshacer."

- [ ] **Step 1: Escribir las pruebas que fallan:** `CA-7: only the customer and the name are required`; `creates the customer from the form`; `selects the existing customer when somebody created it first`; `CA-11: shows the conflict when somebody else changed the contact` sin cerrar el diálogo ni perder lo escrito; `suggests the existing areas`; `CA-25: offers to merge, shows both names and the count, and merges only after confirming`; `CA-26: lists the shared contacts and does not offer to merge`; `CA-27: renames without offering to merge`; `creating a repeated customer does not offer to merge`; `CA-12: shows why a customer with contacts is not deleted`; `deleting a contact asks first`.
- [ ] **Step 2: Comprobar que fallan** — comando de la Tarea 6. Expected: FAIL.
- [ ] **Step 3: Implementar**, con la entrada "Clientes" del menú (`/contacts/customers`, icono `apartment`, `contacts.manage`), su ruta, que exige los dos permisos, y su página del manual, breve como en la Tarea 6.
- [ ] **Step 4: Comprobar que pasa** — comando del paso 4 de la Tarea 6. Expected: PASS.
- [ ] **Step 5: Commit** — `SPEC-0013: manage contacts and customers, and merge repeated customers`

---

### Task 8: Pantalla de importación y etiquetas de auditoría

**Files:**
- Create: `import/{import-page.ts,import-page.html,import-labels.ts}`
- Modify: `contacts.routes.ts` (`/contacts/import`, los dos permisos), `list/contacts-page.html` (botón **Importar Excel**), `features/authorization/data/authorization.models.ts` (`AUDIT_ACTION_LABELS`), `features/authorization/audit/audit-page.html` (tipos de recurso)
- Test: `import/import-page.spec.ts`, `features/authorization/data/audit-labels.spec.ts`

**Interfaces — Consumes:** `ContactsApi.importContacts`, `downloadTemplate`, `FileDownload`.

Decisiones:
- Tres estados: elegir archivo, vista previa y resultado. Al elegirlo se lee a un `ArrayBuffer`; **la vista previa y la confirmación envían ese mismo contenido**. Después de leerlo se vacía el `<input type="file">`, para que elegir otra vez el mismo archivo vuelva a leerlo.
- Antes de subir: más de 1 MB → "El archivo supera 1 MB. Divídelo en varios."; nombre que no termina en `.xlsx` → el mensaje de archivo ilegible del §8.3.
- La tabla muestra número de fila, estado, los nueve datos y los motivos, paginada en el navegador (50 por página), con los filtros del §8.2. Abre en "Con errores" si los hay y, si no, en "Nuevos". Los campos distintos se marcan con texto ("distinto"), no solo con color.
- Botón: "Importar 1 contacto" o "Importar N contactos"; desactivado con 0 nuevos. Un `409` al confirmar muestra el mensaje y permite repetir.
- Etiquetas: "Contacto creado", "Contacto modificado", "Contacto eliminado", "Cliente creado", "Cliente modificado", "Cliente eliminado", "Clientes unidos", "Contactos importados". Tipos de recurso: `contact` "Contacto", `customer` "Cliente", `contact-import` "Importación de contactos".

- [ ] **Step 1: Escribir las pruebas que fallan:** `CA-13: the preview asks for dryRun and nothing is imported without confirming`; `CA-15: shows counts, new customers, ignored columns and each row with its number and reason`; `CA-14: marks which data differ`; `CA-16: filters the possible duplicates`; `confirms with the same bytes that were previewed` y `reads the same file again when it is chosen twice` (Review Focus 3); `CA-18: rejects a file over 1 MB without uploading it`; `disables the import without new contacts`; `shows the final result`. En `audit-labels.spec.ts`, un bloque para las ocho acciones `contacts.*`, igual que el de la agenda.
- [ ] **Step 2: Comprobar que fallan.** Expected: FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Comprobar que pasa** — comando del paso 4 de la Tarea 6. Expected: PASS.
- [ ] **Step 5: Commit** — `SPEC-0013: import contacts from Excel with a preview`

---

### Task 9: Manual de uso y documentación

**Files:**
- Create/Modify en `frontend/public/manual/`: los seis procesos del §17 de la spec e `index.json` (`specs: ["SPEC-0013"]`, `updated` con la fecha del día)
- Modify: `README.md` (lista de módulos), `ARCHITECTURE.md` (§2, §3 y §4), `SECURITY.md` (apartado nuevo en §1 y revisión de `audit.read` en §8), `specs/security/threat-model-baseline.md` (tabla del §14.2 y riesgo residual de la auditoría)

- [ ] **Step 1: Escribir el manual** con la forma de `gestionar-tipos-de-actividad.md`: quién puede hacerlo, pasos, resultado y problemas frecuentes. Los nombres de botones y mensajes se copian de las pantallas. Debe decir: qué hacer si al pulsar **Llamar** no se abre nada; que se use el indicativo del país; que las notas no llevan contraseñas; por qué la importación no actualiza a los existentes; que corregir un cliente mal escrito exige corregir también el Excel; que unir no se puede deshacer; y que la auditoría conserva los datos de un contacto eliminado y los ve quien tiene `audit.read`.
- [ ] **Step 2: Actualizar los cuatro documentos.** SECURITY.md recoge los datos personales, `audit.read`, la lectura de archivos y los riesgos aceptados (P-6 y P-7).
- [ ] **Step 3: Comprobar** — `cd frontend && npm test -- --watch=false --include='src/app/features/manual/**/*.spec.ts'`. Expected: PASS (CA-23).
- [ ] **Step 4: Commit** — `SPEC-0013: user manual and documentation`

---

### Task 10: Validación y cierre

- [ ] **Step 1: Ejecutar todas las comprobaciones**

```bash
(cd backend && dotnet test) && (cd frontend && npm test -- --watch=false && npm run build && npm audit --audit-level=high)
```

Expected: todo PASS, sin vulnerabilidades altas.

- [ ] **Step 2: Probar en la aplicación real** con `docker compose up --build` (nunca `down -v`; la aplicación responde en el puerto 8088). La migración se aplica sola. Recorrer con datos ficticios: crear la política y asignarla, crear un contacto, copiar y pegar en Outlook, llamar, importar la plantilla rellenada en **Excel de verdad**, renombrar y unir dos clientes, y ver la auditoría. Si hace falta iniciar sesión, la hace la persona usuaria.
- [ ] **Step 3: Verificar CA-22** en 360 px y en los dos temas: sin desplazamiento horizontal, orden de foco, nombres accesibles y contraste. Anotar el resultado.
- [ ] **Step 4: Pedir revisiones independientes de solo lectura**, una por rol de `agents/README.md`: `architecture`, `security` (obligatoria, §14.3), `database` con `backend`, y `testing`. Corregir los hallazgos; los que cambien la spec los decide la persona solicitante.
- [ ] **Step 5: Cerrar la spec:** marcar los CA verificados, completar el §18 y, si no queda ninguno pendiente, pasar a `Implemented` en sus tres sitios. Lo no verificado se dice; no se marca.
- [ ] **Step 6: Commit** — `SPEC-0013: validation and traceability`. Preguntar a la persona solicitante antes de llevarlo a `main` y antes de publicarlo.
