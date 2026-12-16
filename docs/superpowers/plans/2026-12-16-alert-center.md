# Centro de alertas unificado — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Un centro de alertas de ITMas donde cada persona ve, en una campana y en `/alerts`, las alertas de los módulos para los que tiene permiso, las marca como leídas y recibe de nuevo las que un módulo vuelve a avisar.

**Architecture:** Dominio `Alerts` con las reglas de contenido (RN-1, RN-5). Los módulos publican y resuelven por el puerto `IAlertPublisher`, que Infrastructure implementa con SQL sobre el mismo `AppDbContext`, así que entra en la transacción abierta por la unidad de trabajo del módulo (RF-4). La deduplicación y el aviso repetido se resuelven en una sola sentencia `INSERT … ON CONFLICT` sobre el índice único parcial. La visibilidad se calcula en cada consulta evaluando `alerts.<fuente>.read` de cada fuente registrada. En Angular, el estado de la campana vive en `core/alerts/` (para que `layout` no dependa de `features`) y la página en `features/alerts/`.

**Tech Stack:** .NET 10, EF Core 10 + Npgsql + PostgreSQL 18, xUnit v3 + Testcontainers, Angular 22 + Material, Vitest. Sin dependencias nuevas.

**Spec:** [`specs/features/SPEC-0012-alert-center.md`](../../../specs/features/SPEC-0012-alert-center.md) (Approved, 2026-12-16). Quien ejecute lee los dos documentos; `RF-`, `RN-`, `RNF-` y `CA-` remiten a la spec.

## Global Constraints

- `constitution.md` y `AGENTS.md` prevalecen. Código, nombres y comentarios en inglés; textos de pantalla, mensajes de la API, manual y documentos en español.
- Los seis endpoints del §12.1 llevan `[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]` y filtran por los permisos de fuente (§10.4, opción A). No hay permiso `alerts.read`. Sin roles.
- Permiso de cada fuente: exactamente `alerts.<clave>.read`. Este cambio **no registra ninguna fuente real**; `security-scans` llega con SPEC-0011 (RF-7).
- Severidades: `Crítica`, `Alta`, `Media`, `Baja`, `Informativa` (código `Critical`, `High`, `Medium`, `Low`, `Info`; JSON `critical`, `high`, `medium`, `low`, `info`).
- Longitudes: título 200, mensaje 2 000 (texto plano), clave de deduplicación 300. Enlace: ruta relativa que empieza por `/` y no por `//` (RN-1).
- Volver a avisar: intervalo opcional, mínimo 1 hora (RN-5).
- Campana: "99+" desde 100; menú con 10; sondeo cada 60 s solo con la pestaña visible. Página: `pageSize` máximo 100.
- Retención: `ALERTS_RETENTION_DAYS` → `Alerts__RetentionDays`, por defecto 180; solo se purgan las **resueltas**.
- Nada de EF Core fuera de Infrastructure; controllers sin lógica; nunca `innerHTML`; el mensaje de una alerta no va a los logs.
- Estilos: solo layout con `--mat-sys-*`/`--itmas-*`, sin clases internas de Material (`styles-guard.spec.ts`); severidades con `statusClasses()`.
- Reglas de dependencia del frontend (ARCHITECTURE.md §2): `layout` → `core`, `auth`; `features` → `shared`, `core`, `auth`.
- Pruebas y manual con datos ficticios (`example.com`). Nunca leer ni modificar `.env`.
- Los nombres de las pruebas empiezan por su criterio: `CA14_…` en C#, `CA-14: …` en Vitest.

**Entorno:** Docker Desktop abierto para las pruebas de integración. Para `npm` y `ng`: `export PATH=~/.nvm/versions/node/v24.21.0/bin:$PATH`. La aplicación local responde en el puerto 8088.

**Ramas y commits:** rama `spec-0012-alert-center` desde `main`, un commit `SPEC-0012: …` por tarea, terminado en `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Al cerrar se juntan en uno sobre `main`. Nada se publica (`push`) sin que la persona solicitante lo pida.

## Review Focus

1. **Una alerta resuelta mientras alguien tiene abierto el menú o la página:** al pulsar **Ver** o **Marcar como leída** la acción funciona (`204`), no da error; la alerta sigue en `Todas` con "Resuelta". → Tarea 3.
2. **Un módulo publica la misma clave con otra severidad o título sin pedir volver a avisar:** la alerta existente no cambia (RF-2); solo cambia al volver a avisar. → Tarea 2.
3. **La persona pierde el último permiso de alertas con la página abierta:** el siguiente sondeo devuelve 0 y la lista vacía, sin errores emergentes; la campana desaparece al recargar las fuentes. → Tareas 3 y 4.
4. **Enlace con consulta o fragmento (`/security-scans/runs/1?tab=ports#cert`):** se abre en esa pantalla con su consulta, no codificado como ruta. Un enlace `//otro.example.com` o `/\otro.example.com` se rechaza al publicar. → Tareas 1 y 4.
5. **Texto con marcado (`<img src=x onerror=…>`) en título o mensaje, que puede venir de un servidor escaneado:** se ve como texto literal en el menú y en la página. → Tareas 4 y 5.

## Estructura de archivos

| Archivo | Responsabilidad |
|---|---|
| `backend/src/Itmas3.Domain/Alerts/{AlertSeverity,AlertContent,AlertRules,Alert,AlertRead}.cs` | Escala, contenido validado (RN-1), claves e intervalo (RN-5), entidades de lectura |
| `backend/src/Itmas3.Application/Alerts/` | `AlertSources.cs` (registro y permisos), `IAlertPublisher.cs`, `AlertVisibility.cs`, `Queries/IAlertQueries.cs`, `ReadAlertsHandlers.cs`, `PurgeResolvedAlertsHandler.cs`, `AlertSettings.cs` |
| `backend/src/Itmas3.Infrastructure/Alerts/{SqlAlertPublisher,AlertQueries,AlertReadStore}.cs` | SQL de publicar, resolver, listar, contar, leer y purgar |
| `backend/src/Itmas3.Infrastructure/Persistence/Configurations/AlertsConfiguration.cs` | Tablas `alerts` y `alert_reads` |
| `backend/src/Itmas3.Api/Alerts/{AlertsModuleSetup,AlertsOptions,AlertsRetentionService}.cs` | Configuración y purga diaria |
| `backend/src/Itmas3.Api/{Contracts,Controllers}/Alerts/` | DTO y `AlertsController` |
| `frontend/src/app/core/alerts/` | `alerts.models.ts`, `alerts-api.ts`, `alert-inbox.ts` (fuentes, recuento y sondeo), `alert-format.ts` (severidad, tiempo relativo, enlace) |
| `frontend/src/app/layout/alert-bell/` | Campana y su menú |
| `frontend/src/app/features/alerts/` | `alerts.routes.ts`, `alerts-page.{ts,html,scss}` |

Patrones que se copian: `Application/Contacts/ContactPermissions.cs` (declaración de permisos), `Infrastructure/Contacts/ContactQueries.cs` (consultas paginadas), `Api/Inventory/InventoryHistoryPurgeService.cs` e `InventoryOptions.cs` (purga y opciones), `Controllers/Contacts/ContactAreasController.cs`, `features/contacts/` (API, rutas, página y `contacts-safety.spec.ts`).

---

### Task 1: Dominio de alertas

**Files:**
- Create: los cinco archivos de `Domain/Alerts/` de la tabla
- Modify: estado a `In Progress` en la spec, `specs/README.md` (si lista las specs) y `specs/features/README.md`
- Test: `backend/tests/Itmas3.UnitTests/Domain/Alerts/{AlertContentTests,AlertRulesTests}.cs`

**Interfaces — Produces** (en `Itmas3.Domain.Alerts`):

```csharp
public enum AlertSeverity { Critical, High, Medium, Low, Info }
public sealed record AlertContent {                       // only built by Create
    const int MaxTitleLength = 200, MaxMessageLength = 2000, MaxLinkLength = 500, MaxTypeLength = 80;
    string Type; AlertSeverity Severity; string Title; string Message; string? Link;
    static AlertContent Create(string? type, AlertSeverity severity, string? title, string? message, string? link); // DomainException
}
public static class AlertRules {
    const int MaxDedupKeyLength = 300;
    static readonly TimeSpan MinimumRenotifyInterval;     // 1 hour
    static string SourceKey(string key);                  // ^[a-z][a-z0-9-]{1,40}$ or ArgumentException (programming error, RF-5)
    static string DedupKey(string? key);                  // trimmed, 1..300, no control characters; DomainException
    static TimeSpan? RenotifyInterval(TimeSpan? value);   // null stays null; < 1 h → DomainException
}
public sealed class Alert : Entity<Guid> {                // read model of the table; written by SQL (Task 2)
    string Source, Type, Title, Message, DedupKey; string? Link; AlertSeverity Severity;
    DateTimeOffset CreatedAt, NotifiedAt; int NotifyCount; DateTimeOffset? ResolvedAt;
}
public sealed class AlertRead { Guid AlertId; Guid UserId; DateTimeOffset ReadAt; }
```

Decisiones:
- `Type`: `^[a-z][a-z0-9.-]{0,79}$` (ej. `certificate.expiring`). Título: recortado, obligatorio, una línea, sin caracteres de control. Mensaje: recortado, obligatorio, admite `\n` y `\t`, sin otros de control.
- Enlace (RN-1): vacío → `null`; si no, empieza por `/`, el segundo carácter no es `/` ni `\`, sin `\`, sin espacios ni caracteres de control, máx. 500. No se valida que la ruta exista.
- Mensajes: `"El título de la alerta es obligatorio."`, `"{campo} supera la longitud máxima de {n} caracteres."`, `"{campo} contiene caracteres no permitidos."`, `"El enlace de la alerta debe ser una ruta de ITMas que empiece por /."`, `"El intervalo para volver a avisar debe ser de al menos 1 hora."`. Son para el log del módulo: el puerto no recibe datos de personas.

- [ ] **Step 1: Crear la rama y pasar la spec a `In Progress`** en sus sitios.

```bash
git switch -c spec-0012-alert-center main
```

- [ ] **Step 2: Escribir las pruebas que fallan**

```csharp
// AlertContentTests
[Fact] public void CA01_a_valid_alert_is_created()
    => Assert.Equal("Certificado vencido", AlertContent.Create("certificate.invalid", AlertSeverity.Critical, " Certificado vencido ", "app.example.com", "/security-scans/targets/1").Title);
[Theory]
[InlineData("https://otro.example.com")] [InlineData("//otro.example.com")] [InlineData("/\\otro.example.com")]   // CA-1, Review Focus 4
[InlineData("security-scans")] [InlineData("/a b")] [InlineData("javascript:alert(1)")]
public void CA01_a_link_outside_itmas_is_rejected(string link)
    => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "T", "M", link));
[Fact] public void CA01_a_title_of_201_characters_is_rejected()
    => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, new string('a', 201), "M", null));
[Fact] public void CA01_an_undefined_severity_is_rejected()
    => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", (AlertSeverity)42, "T", "M", null));
[Fact] public void A_link_with_query_and_fragment_is_accepted()                                                    // Review Focus 4
    => Assert.Equal("/s/runs/1?tab=ports#cert", AlertContent.Create("t.x", AlertSeverity.Low, "T", "M", "/s/runs/1?tab=ports#cert").Link);
```

Más: `A_title_with_a_line_break_is_rejected_and_a_message_accepts_it`; `A_message_of_2001_characters_is_rejected`; `An_empty_link_is_null`; `An_invalid_type_is_rejected` (`"Cert"`, `""`, `"1x"`). En `AlertRulesTests`: `CA14_an_interval_under_one_hour_is_rejected` (59 min → excepción; 1 h y `null` válidos); `A_dedup_key_of_301_characters_is_rejected`; `An_invalid_source_key_is_a_programming_error` (`"Security"`, `"x"`, `"a_b"` → `ArgumentException`).

- [ ] **Step 3: Comprobar que fallan** — `cd backend && dotnet test --project tests/Itmas3.UnitTests --filter-namespace "*Domain.Alerts"`. Expected: error de compilación.
- [ ] **Step 4: Implementar los tipos.**
- [ ] **Step 5: Comprobar que pasan** — `cd backend && dotnet test --project tests/Itmas3.UnitTests`. Expected: PASS.
- [ ] **Step 6: Commit** — `SPEC-0012: domain of alerts`

---

### Task 2: Fuentes, puerto de publicación y persistencia

**Files:**
- Create: `Application/Alerts/{AlertSources,IAlertPublisher}.cs`, `Infrastructure/Alerts/SqlAlertPublisher.cs`, `Configurations/AlertsConfiguration.cs`, migración `AddAlertCenter`
- Modify: `AppDbContext.cs` (`Alerts`, `AlertReads`), `Application/DependencyInjection.cs`, `Infrastructure/DependencyInjection.cs`, `tests/Itmas3.IntegrationTests/Infrastructure/ApiFactory.cs` (fuente de prueba)
- Test: `backend/tests/Itmas3.IntegrationTests/Api/Alerts/{AlertsTestBase,AlertPublisherTests}.cs`

**Interfaces — Consumes:** Tarea 1; `IPermissionDefinitionProvider`, `PermissionDeclaration`, `TimeProvider`.
**Produces:**

```csharp
// Itmas3.Application.Alerts
public sealed record AlertSource(string Key, string DisplayName, string Description) { string Permission => $"alerts.{Key}.read"; }
public static class AlertSourceRegistration {
    const string PermissionCategory = "Alertas";
    static IServiceCollection AddAlertSource(this IServiceCollection services, string key, string displayName, string description);
}
public interface IAlertSourceRegistry { IReadOnlyList<AlertSource> All { get; } AlertSource? Find(string key); }
public sealed record AlertDraft(string Source, string DedupKey, AlertContent Content);
public enum AlertPublication { Created, Renotified, Unchanged }
public sealed record PublishedAlert(Guid Id, AlertPublication Outcome);
public interface IAlertPublisher {
    Task<PublishedAlert> PublishAsync(AlertDraft draft, TimeSpan? renotifyAfter, CancellationToken ct);
    Task<bool> ResolveAsync(string source, string dedupKey, CancellationToken ct);   // false when there was nothing unresolved
}
```

Decisiones:
- `AddAlertSource` registra la fuente como singleton. Un único `AlertSourcePermissionDefinitions : IPermissionDefinitionProvider` declara el permiso de cada fuente registrada (nombre `"Ver las alertas de {DisplayName}"`, la descripción recibida, categoría `Alertas`). El registro falla al arrancar con una clave repetida o inválida.
- `ApiFactory` registra en `ConfigureTestServices`, para todas las pruebas, la fuente `test` ("Fuente de prueba") y la fuente `other` ("Otra fuente de prueba"). Así todas las instancias declaran los mismos permisos y la sincronización del catálogo no los da de baja.
- `PublishAsync` lanza `InvalidOperationException` con una fuente no registrada (RF-5) y valida `DedupKey` y el intervalo con `AlertRules`. Usa `db.Database` del `AppDbContext` del ámbito, así que comparte la transacción que haya abierto la unidad de trabajo del módulo (RF-4); sin transacción abierta, la sentencia se confirma sola. La hora sale de `TimeProvider`.
- Algoritmo de `PublishAsync` (una sentencia; dos llamadas simultáneas avisan una sola vez, CA-2 y CA-14):

```sql
INSERT INTO app.alerts (id, source, type, severity, title, message, link, dedup_key, created_at, notified_at, notify_count)
VALUES (@id, @source, @type, @severity, @title, @message, @link, @key, @now, @now, 1)
ON CONFLICT (source, dedup_key) WHERE resolved_at IS NULL DO UPDATE
   SET type = EXCLUDED.type, severity = EXCLUDED.severity, title = EXCLUDED.title, message = EXCLUDED.message,
       link = EXCLUDED.link, notified_at = EXCLUDED.notified_at, notify_count = app.alerts.notify_count + 1
 WHERE @renotify_after IS NOT NULL AND app.alerts.notified_at <= EXCLUDED.notified_at - @renotify_after
RETURNING id, (xmax = 0) AS inserted;
```

  Fila con `inserted` → `Created`. Fila sin `inserted` → borrar `alert_reads` de ese `id` y `Renotified`. Sin fila → `SELECT id` de la alerta sin resolver con esa fuente y clave → `Unchanged`.
- `ResolveAsync`: `UPDATE … SET resolved_at = @now WHERE source = @s AND dedup_key = @k AND resolved_at IS NULL`.
- Tablas del §13 en el esquema `app`, con `severity` como texto (`critical`…`info`), `CHECK` de `notify_count >= 1` y los tres índices del §13: `ux_alerts_open_dedup`, `ix_alerts_source_notified`, `ix_alerts_resolved`. `alert_reads`: FK a `alerts` con `ON DELETE CASCADE` y a `users` con `ON DELETE CASCADE`.
- Log estructurado al publicar: fuente, tipo, clave y resultado; nunca el título ni el mensaje (§14 R).

- [ ] **Step 1: Escribir las pruebas que fallan.** `AlertsTestBase` hereda de `ApiTestBase` con `PublishAsync(string source, string key, AlertSeverity severity = Low, string title = "T", TimeSpan? renotifyAfter = null)` (en un ámbito del `Factory`), `Clock` (un `MutableClock : TimeProvider` propio de las pruebas, con `Now` modificable, registrado en un `Factory.WithWebHostBuilder`; como `FixedClock` de `AgendaSmtpIntegrationTests`, sin paquetes nuevos) y `ReadByAsync(TestUser, Guid alertId)` (inserta la lectura directamente). Las claves llevan un sufijo único: la base de datos se comparte.

```csharp
[Fact] public async Task CA02_publishing_twice_returns_the_same_alert()
{ var a = await PublishAsync("test", Key()); var b = await PublishAsync("test", Key(), title: "Otro");
  Assert.Equal(a.Id, b.Id); Assert.Equal(AlertPublication.Unchanged, b.Outcome); Assert.Equal("T", (await LoadAsync(a.Id)).Title); }   // Review Focus 2
[Fact] public async Task CA02_concurrent_publications_create_one_alert() { /* 10 in parallel, each in its own scope → one distinct Id, one Created */ }
[Fact] public async Task CA03_after_resolving_the_same_key_creates_a_new_alert() { /* Resolve → true; Publish → Created with another Id; Resolve again on nothing → false */ }
[Fact] public async Task CA04_a_rolled_back_transaction_leaves_no_alert() { /* BeginTransaction, Publish, Rollback → no row with that key */ }
[Fact] public async Task CA14_renotify_respects_the_interval()
{ /* t0 publish, two users read it; t0+3d publish(7d) → Unchanged, NotifyCount 1, still read;
     t0+8d publish(7d, severity High, title "Nuevo") → Renotified, NotifyCount 2, NotifiedAt = t0+8d, Title "Nuevo", no reads */ }
[Fact] public async Task CA14_concurrent_renotifications_count_once() { /* at t0+8d, 5 in parallel → NotifyCount 2, exactly one Renotified */ }
[Fact] public async Task An_unregistered_source_is_a_programming_error() => await Assert.ThrowsAsync<InvalidOperationException>(() => PublishAsync("nope", Key()));
```

- [ ] **Step 2: Comprobar que fallan** — `cd backend && dotnet test --project tests/Itmas3.IntegrationTests --filter-namespace "*Api.Alerts"`. Expected: error de compilación.
- [ ] **Step 3: Implementar el registro, el puerto y la persistencia, y crear la migración** como en DEVELOPMENT.md §5:

```bash
cd backend && dotnet tool restore && dotnet ef migrations add AddAlertCenter --project src/Itmas3.Infrastructure --startup-project src/Itmas3.Infrastructure --output-dir Persistence/Migrations
```

Revisar el SQL: dos tablas, el índice único **parcial** con `WHERE resolved_at IS NULL` y el `Down` que las elimina.

- [ ] **Step 4: Comprobar que pasan** — `cd backend && dotnet test`. Expected: PASS, incluidas `PermissionCatalogConventionTests` y `PermissionCatalogTests`.
- [ ] **Step 5: Commit** — `SPEC-0012: alert sources, publisher port and persistence`

---

### Task 3: Lectura, endpoints y purga

**Files:**
- Create: `Application/Alerts/{AlertVisibility,ReadAlertsHandlers,PurgeResolvedAlertsHandler,AlertSettings}.cs`, `Application/Alerts/Queries/IAlertQueries.cs`, `Infrastructure/Alerts/{AlertQueries,AlertReadStore}.cs`
- Create: `Api/Alerts/{AlertsModuleSetup,AlertsOptions,AlertsRetentionService}.cs`, `Api/Contracts/Alerts/AlertContracts.cs`, `Api/Controllers/Alerts/AlertsController.cs`
- Modify: composición de la API (llamar a `AddAlertsModule`), `docker-compose.yml` (`Alerts__RetentionDays: ${ALERTS_RETENTION_DAYS:-180}`), `.env.example` (`ALERTS_RETENTION_DAYS=180`)
- Test: `backend/tests/Itmas3.IntegrationTests/Api/Alerts/{AlertsEndpointsTests,AlertsAuthorizationTests,AlertsPurgeTests,AlertsPerformanceTests}.cs`

**Interfaces — Consumes:** Tareas 1 y 2; `ICurrentUser.ApplicationUserId`, `IPermissionEvaluator.IsGrantedAsync`, `PageRequest`, `PagedResult<T>`, `NotFoundException`.
**Produces:**

```csharp
public enum AlertState { Unread, All, Resolved }
public sealed record AlertFilter(string? Source, AlertSeverity? Severity, AlertState State);
public sealed record AlertView(Guid Id, string Source, string SourceName, string Type, AlertSeverity Severity, string Title, string Message,
    string? Link, DateTimeOffset CreatedAt, DateTimeOffset NotifiedAt, int NotifyCount, bool Read, DateTimeOffset? ResolvedAt);
public interface IAlertVisibility { Task<IReadOnlyList<AlertSource>> VisibleSourcesAsync(CancellationToken ct); }   // evaluated on every call (RF-8)
public interface IAlertQueries {
    Task<PagedResult<AlertView>> ListAsync(IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter, PageRequest page, CancellationToken ct);
    Task<int> CountUnreadAsync(IReadOnlyCollection<string> sources, Guid userId, CancellationToken ct);
    Task<bool> IsVisibleAsync(Guid alertId, IReadOnlyCollection<string> sources, CancellationToken ct);
}
public interface IAlertReadStore {
    Task MarkReadAsync(Guid alertId, Guid userId, DateTimeOffset now, CancellationToken ct);      // idempotent
    Task MarkUnreadAsync(Guid alertId, Guid userId, CancellationToken ct);                       // idempotent
    Task<int> MarkAllReadAsync(IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter, DateTimeOffset now, CancellationToken ct);
    Task<int> DeleteResolvedBeforeAsync(DateTimeOffset limit, CancellationToken ct);
}
// Handlers (HandleAsync(…, CancellationToken)): ListAlertsHandler(AlertFilter, PageRequest) → PagedResult<AlertView> · CountUnreadAlertsHandler → int
// ListAlertSourcesHandler → IReadOnlyList<AlertSource> · MarkAlertReadHandler(Guid, bool read) · MarkAllAlertsReadHandler(AlertFilter) → int
// PurgeResolvedAlertsHandler → int (uses AlertSettings.RetentionDays)
```

Decisiones:
- Cada caso de uso pide primero `VisibleSourcesAsync`. Sin fuentes visibles: página vacía, recuento 0, `{ marked: 0 }`, y `404` al marcar una. Un `source` del filtro que no es visible da página vacía (no `403`), para no revelar fuentes.
- `Unread` = sin lectura de la persona **y** `resolved_at IS NULL`; `Resolved` = `resolved_at IS NOT NULL`; `All` sin condición. Orden `notified_at DESC, id DESC` (RF-14). El recuento usa la misma condición que `Unread` (CA-7).
- Marcar una alerta (RN-4): invisible o inexistente → `NotFoundException`. Una alerta **resuelta** visible se puede marcar (Review Focus 1). Leer: `INSERT … ON CONFLICT DO NOTHING`. `MarkAllReadAsync` inserta las lecturas que faltan de las alertas que cumplen el filtro y devuelve cuántas insertó.
- Contratos: `severity` y `state` como texto (`critical`…, `unread|all|resolved`); un valor desconocido o `pageSize` fuera de 1–100 → `400`. `AlertResponse` con los campos de `AlertView` (`severity` en texto). Página con la misma forma que `GET /api/v1/contacts`. `GET /alerts/sources` → `[{ key, name }]`. `PUT`/`DELETE /alerts/{id}/read` → `204`. `POST /alerts/read-all` con cuerpo `{ source?, severity?, state? }` (por defecto `unread`) → `{ marked }`.
- `AlertsOptions` (`Alerts`, `[Range(1, 3650)] RetentionDays = 180`) con `ValidateOnStart`, como `InventoryOptions`. `AlertsRetentionService` copia `InventoryHistoryPurgeService` con espera inicial de 5 min e intervalo de 24 h; borra `resolved_at < now - RetentionDays` (las lecturas caen en cascada).
- El controller solo traduce: la lógica está en los handlers.

- [ ] **Step 1: Escribir las pruebas que fallan.** Usuarios con `Factory.CreateUserAsync(false, "alerts.test.read")`, con `"alerts.other.read"` y sin permisos.

```csharp
[Fact] public async Task CA05_visibility_follows_the_permission_at_query_time()
{ /* alert in "other"; user with only alerts.test.read does not list it and GET /alerts?source=other is empty;
     add a policy with alerts.other.read (BumpAuthorizationVersionAsync) → lists it, older ones included; remove it → gone */ }
[Fact] public async Task CA06_reading_is_personal_and_invisible_alerts_are_404()
{ /* A marks read → B still unread; PUT read on an "other" alert by a test-only user → 404; on a random id → 404;
     read-all with source=test marks only visible test alerts and returns their number */ }
[Fact] public async Task CA07_the_count_has_only_unread_and_unresolved_alerts_of_allowed_sources() { /* 3 test (1 read, 1 resolved) + 1 other → 1 */ }
[Fact] public async Task CA09_filters_and_pages() { /* severity=critical, state=resolved, source=test, page 2 of pageSize 2; ordered by notifiedAt desc */ }
[Fact] public async Task CA14_a_renotified_alert_comes_first_and_unread_again() { /* via the API after a renotify at t0+8d */ }
[Fact] public async Task A_resolved_alert_can_still_be_marked() { /* resolve, then PUT read → 204; listed in all with resolvedAt */ }   // Review Focus 1
[Fact] public async Task A_person_without_alert_permissions_gets_empty_results() { /* sources [], count 0, list empty, read-all 0 */ }      // Review Focus 3
[Theory][InlineData("state=nope")][InlineData("severity=x")][InlineData("pageSize=101")]
public async Task Invalid_query_is_400(string query) { … }
```

`AlertsAuthorizationTests`: `CA12_every_endpoint_answers_401_without_session` (los seis). `AlertsPurgeTests`: `CA11_purge_deletes_only_alerts_resolved_over_180_days_ago` (resuelta hace 181 días con una lectura → se borran las dos; resuelta hace 179 → queda; sin resolver de hace 400 → queda), llamando al handler con el reloj controlado. `AlertsPerformanceTests` (en `PerformanceCollection`, como `SqlAuditPerformanceTests`): con 100 000 alertas y 50 personas con lecturas, `GET /alerts/unread-count` responde en menos de 200 ms tras calentar (RNF-1).

- [ ] **Step 2: Comprobar que fallan** — `cd backend && dotnet test --project tests/Itmas3.IntegrationTests --filter-namespace "*Api.Alerts"`. Expected: FAIL (`404` o compilación).
- [ ] **Step 3: Implementar** visibilidad, consultas, handlers, contratos, controller, opciones y purga.
- [ ] **Step 4: Comprobar que pasa todo el backend** — `cd backend && dotnet test`. Expected: PASS, incluida `EndpointAuthorizationConventionTests`; y `dotnet ef migrations has-pending-model-changes --project src/Itmas3.Infrastructure --startup-project src/Itmas3.Infrastructure` sin cambios.
- [ ] **Step 5: Revisar `docker compose config -q`.** Expected: sin errores.
- [ ] **Step 6: Commit** — `SPEC-0012: alert endpoints, read state and purge`

---

### Task 4: Estado de las alertas en `core` y campana

**Files:**
- Create: `frontend/src/app/core/alerts/{alerts.models.ts,alerts-api.ts,alert-inbox.ts,alert-format.ts}`, `frontend/src/app/shared/models/alert-severity.ts` y sus `.spec.ts`
- Create: `frontend/src/app/layout/alert-bell/{alert-bell.ts,alert-bell.html,alert-bell.scss,alert-bell.spec.ts}`
- Modify: `frontend/src/app/layout/shell/shell.html` (`<app-alert-bell />` antes del enlace al manual), `shell.ts`

**Interfaces — Produces:**

```ts
export type AlertSeverity = 'critical' | 'high' | 'medium' | 'low' | 'info';
export type AlertState = 'unread' | 'all' | 'resolved';
export interface AlertItem { id: string; source: string; sourceName: string; type: string; severity: AlertSeverity; title: string; message: string;
  link: string | null; createdAt: string; notifiedAt: string; notifyCount: number; read: boolean; resolvedAt: string | null; }
export interface AlertSourceItem { key: string; name: string; }
export interface AlertFilter { source?: string; severity?: AlertSeverity; state: AlertState; }
@Injectable({ providedIn: 'root' }) export class AlertsApi {
  list(filter: AlertFilter, page: number, pageSize: number): Observable<Page<AlertItem>>;   // same Page<T> as the contacts API
  unreadCount(): Observable<number>; sources(): Observable<AlertSourceItem[]>;
  markRead(id: string): Observable<void>; markUnread(id: string): Observable<void>; readAll(filter: AlertFilter): Observable<number>;
}
@Injectable({ providedIn: 'root' }) export class AlertInbox {
  readonly sources: Signal<AlertSourceItem[]>; readonly unreadCount: Signal<number>; readonly enabled: Signal<boolean>;  // sources().length > 0
  start(): void;      // loads sources once; if any, counts now and every 60 s while document.visibilityState === 'visible'
  stop(): void; refresh(): void;   // refresh: count now (after the person's own actions, RF-15)
}
// core/alerts/alert-format.ts
export function badgeText(count: number): string;          // '' for 0, '99+' from 100
export function relativeTime(iso: string, now: Date): string;   // Intl.RelativeTimeFormat('es'): 'hace 2 horas'
export function linkTree(router: Router, link: string): UrlTree;  // router.parseUrl: keeps query and fragment
// shared/models/alert-severity.ts (next to status-tone.ts)
export function severityLabel(s: AlertSeverity): string;   // 'Crítica' | 'Alta' | 'Media' | 'Baja' | 'Informativa'
export function severityTone(s: AlertSeverity): StatusTone; export function severityIcon(s: AlertSeverity): string;
```

Decisiones:
- `core` no importa `auth` ni `shared`: la campana decide si aparece por `AlertInbox.enabled`, es decir, por `GET /alerts/sources` (sirve también para root y refleja el registro real de fuentes). Etiqueta, tono e icono de la severidad viven en `shared/models/alert-severity.ts`, junto a `StatusTone`; `layout` ya usa `shared` (el logo del `shell`).
- Tonos: `critical`, `high` → `risk`; `medium` → `warning`; `low`, `info` → `neutral`. Iconos: `report`, `error`, `warning`, `arrow_downward`, `info`. Siempre con el texto de la severidad (RNF-2).
- Errores del sondeo: se conservan el último valor y el ciclo, sin `NotificationService` (RNF-3).
- Campana: `mat-icon-button` con `matBadge` (`badgeText`, oculto en 0), `aria-label` `"N alertas sin leer"` (`"Alertas, ninguna sin leer"` en 0) y una región `aria-live="polite"` con el mismo texto. El menú pide `list({ state: 'unread' }, 1, 10)` al abrirse; cada alerta es un `<a mat-menu-item [routerLink]="linkTree(...)">` (o `/alerts` si no tiene enlace) que marca como leída al pulsarse (RF-11), y debajo **Marcar todas como leídas** (`readAll({ state: 'unread' })`) y **Ver todas** (`/alerts`). Sin alertas: "No tienes alertas sin leer.".

- [ ] **Step 1: Escribir las pruebas que fallan:** en `alert-inbox.spec.ts`, `CA-10: polls every 60 s only while the tab is visible and resumes when it is shown`, `CA-10: keeps the last count and shows no notification on an error`, `does not poll without sources`; en `alert-format.spec.ts`, `badgeText` (0, 5, 99, 100 → `'99+'`), las cinco etiquetas y `linkTree` con `/s/runs/1?tab=ports#cert` (consulta y fragmento conservados, Review Focus 4); en `alert-bell.spec.ts`, `CA-8: is hidden without alert sources`, `CA-8: shows the count and its accessible label`, `CA-8: lists the 10 latest unread alerts`, `RF-11: opening an alert marks it read and refreshes the count`, `shows markup in a title as text` (`<img src=x onerror=alert(1)>` aparece literal, sin elemento `img`; Review Focus 5).
- [ ] **Step 2: Comprobar que fallan** — `cd frontend && npm test -- --watch=false --include='src/app/{core/alerts,layout/alert-bell}/**/*.spec.ts'`. Expected: FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Comprobar que pasa todo el frontend** — `cd frontend && npm test -- --watch=false && npm run build`. Expected: PASS, incluidas `layout-safety.spec.ts` y `styles-guard.spec.ts`.
- [ ] **Step 5: Commit** — `SPEC-0012: alert inbox and bell`

---

### Task 5: Página de alertas

**Files:**
- Create: `frontend/src/app/features/alerts/{alerts.routes.ts,alerts-page.ts,alerts-page.html,alerts-page.scss,alerts-page.spec.ts,alerts-safety.spec.ts}`
- Modify: `frontend/src/app/app.routes.ts` (`path: 'alerts'`, perezosa, con `authGuard`)

**Interfaces — Consumes:** `AlertsApi`, `AlertInbox`, `alert-format` (Tarea 4).

Decisiones:
- Filtros: **Fuente** (`mat-select` con "Todas" y `AlertInbox.sources`), **Severidad** (`mat-select`), **Estado** (`mat-button-toggle-group`: `Sin leer`, `Todas`, `Resueltas`; por defecto `Sin leer`). Los filtros no van en la dirección del navegador. Paginador de 25 por página (opciones 25, 50, 100).
- Cada alerta: severidad (texto, icono y tono), fuente, título, mensaje (texto, con saltos de línea por CSS `white-space: pre-line`), "hace X" del último aviso; si `notifyCount > 1`, "Avisada N veces · primer aviso el {fecha}"; si está resuelta, "Resuelta el {fecha}". Acciones: **Ver** (si hay enlace; marca como leída, RF-11), **Marcar como leída** / **Marcar como no leída**, y arriba **Marcar todas como leídas** con los filtros aplicados. Tras cada acción, recargar la página y `AlertInbox.refresh()`.
- Mensajes (§8.3): sin fuentes → "No tienes permiso para ver alertas de ningún módulo."; `Sin leer` vacío → "No tienes alertas sin leer."; otros vacíos → "No hay alertas con estos filtros."; error → mensaje con **Reintentar**.
- Sin entrada en el menú lateral: se llega por la campana y por **Ver todas** (la spec no pide más).

- [ ] **Step 1: Escribir las pruebas que fallan:** `CA-9: filters by source, severity and state and pages` (la API recibe los valores), `CA-6: mark all read sends the current filters`, `shows how many times it was notified and when it was resolved`, `CA-14: a renotified alert shows "Avisada 2 veces"`, `shows the message without sources`, `shows markup as text` (Review Focus 5); `alerts-safety.spec.ts` como `contacts-safety.spec.ts`.
- [ ] **Step 2: Comprobar que fallan** — `cd frontend && npm test -- --watch=false --include='src/app/features/alerts/**/*.spec.ts'`. Expected: FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Comprobar que pasa todo el frontend** — `cd frontend && npm test -- --watch=false && npm run build && npx prettier --check src/app/features/alerts src/app/core/alerts src/app/layout/alert-bell`. Expected: PASS.
- [ ] **Step 5: Commit** — `SPEC-0012: alerts page`

---

### Task 6: Manual de uso y documentación

**Files:**
- Create: `frontend/public/manual/consultar-alertas.md`
- Modify: `frontend/public/manual/index.json` (categoría nueva `alertas` "Alertas"; proceso `consultar-alertas`, `permissions: []` porque depende de la fuente y el texto lo explica, `specs: ["SPEC-0012"]`, `updated` del día, `routes: ["/alerts"]`)
- Modify: SPEC-0012 §17, el `id` del proceso pasa de `alertas-consultar` a `consultar-alertas`: en el manual el `id` coincide con el nombre del archivo, como `consultar-contactos`
- Modify: `README.md` (módulos), `ARCHITECTURE.md` (§2 `core/alerts`, `layout/alert-bell`, `features/alerts`; §3 y §4 el módulo y sus tablas), `SECURITY.md` (endpoints con `AuthenticatedUser` filtrados por permiso de fuente, y por qué cumple §3.3/§3.4), `specs/security/threat-model-baseline.md` (amenazas del §14), `DEVELOPMENT.md` (cómo registra un módulo su fuente con `AddAlertSource` y publica con `IAlertPublisher`, con el intervalo de volver a avisar)

- [ ] **Step 1: Escribir el manual** con la forma de `consultar-contactos.md`: qué es una alerta; que se ven las de los módulos para los que la política da permiso y a quién pedirlo; la campana y su número; leer y no leer, que es personal; qué significa "Resuelta"; qué significa "Avisada N veces"; que las resueltas se borran a los 180 días. Nombres de botones y mensajes copiados de las pantallas. Sin detalles de infraestructura.
- [ ] **Step 2: Actualizar los documentos** de la lista.
- [ ] **Step 3: Comprobar** — `cd frontend && npm test -- --watch=false --include='src/app/features/manual/**/*.spec.ts'`. Expected: PASS (CA-13).
- [ ] **Step 4: Commit** — `SPEC-0012: user manual and documentation`

---

### Task 7: Validación y cierre

- [ ] **Step 1: Ejecutar todas las comprobaciones**

```bash
(cd backend && dotnet test) && (cd frontend && npm test -- --watch=false && npm run build && npm audit --audit-level=high)
```

Expected: todo PASS, sin vulnerabilidades altas.

- [ ] **Step 2: Probar en la aplicación real** con `docker compose up --build` (nunca `down -v`; puerto 8088). Como no hay fuentes reales, comprobar que la campana **no aparece** para una persona normal y que `/alerts` muestra "No tienes permiso para ver alertas de ningún módulo."; el resto lo cubren las pruebas con la fuente de prueba. Si hace falta iniciar sesión, la hace la persona usuaria.
- [ ] **Step 3: Verificar RNF-2** en 360 px y en los dos temas sobre los componentes (pruebas y, si hay una fuente disponible en local, en pantalla): nombre accesible de la campana, anuncio `aria-live`, foco del menú y contraste de las severidades. Anotar lo que no se pudo ver en pantalla.
- [ ] **Step 4: Pedir revisiones independientes de solo lectura**, una por rol de `agents/README.md`: `architecture`, `security` (obligatoria; confirma la lectura de §3.3 del §10.4 y, si la rechaza, se detiene y se plantea la enmienda PATCH), `database` con `backend`, `frontend` y `testing`. Corregir los hallazgos; los que cambien la spec los decide la persona solicitante.
- [ ] **Step 5: Cerrar la spec:** marcar los CA verificados, completar el §18 y, si no queda ninguno pendiente, pasar a `Implemented` en sus sitios. Lo no verificado se dice; no se marca.
- [ ] **Step 6: Commit** — `SPEC-0012: validation and traceability`. Preguntar a la persona solicitante antes de llevarlo a `main` y antes de publicarlo.
