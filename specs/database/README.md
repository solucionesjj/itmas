# Specs de base de datos

Cambios de esquema, roles o datos que no forman parte de una spec de funcionalidad (o que por su riesgo
merecen una spec propia). Plantilla: [`_templates/database-change.md`](../_templates/database-change.md).

## Estado actual del esquema

| Esquema | Dueño | Acceso de la API | Contenido |
|---|---|---|---|
| `app` | `itmas3_migrator` | DML (default privileges) | `data_protection_keys` (técnica); autorización: `users`, `user_external_identities`, `policies`, `policy_statements`, `policy_assignments`, `permissions`, `authorization_state` |
| `app` → `audit_events` | `itmas3_migrator` | **Solo INSERT/SELECT** | Auditoría de autorización y del inventario de equipos (*append-only*, SPEC-0001/0002/0003) |
| `app` (inventario) | `itmas3_migrator` | DML (default privileges) | `devices` (registro: nombre único entre no eliminados, tipo, correo del propietario, estado, hash del código de enrolamiento; enrolamiento: identificador de hardware único entre no eliminados, hash de la API key; resumen del último inventario), `inventory_reports` (inventario `jsonb`, versión del agente, secciones no disponibles, IP declarada e IP de conexión; histórico de 90 días) — SPEC-0002/0003 |
| `app` (auditoría SQL) | `itmas3_migrator` | DML (default privileges) | `sql_instances` (única por equipo + motor + *host* normalizado + puerto + instancia, `NULLS NOT DISTINCT`; bases de datos y partes no disponibles en `jsonb`; versión del catálogo de riesgo), `sql_accounts` (identidad SHA-256 única por instancia, atributos, huella, riesgo propio y heredado `smallint`, validación), `sql_access_items` (identidad única por cuenta, pertenencia o permiso con su objeto asegurable, riesgo, validación; índices parciales `removed_at IS NULL`; sin `xmin` para insertar por lotes), `sql_access_changes` (registro de cambios `jsonb`, 1 año), `sql_snapshot_receipts` (`submission_id` único por equipo, duración) — SPEC-0005, migración `AddSqlAudit` |
| `app` (agenda) | `itmas3_migrator` | DML (default privileges) | `agenda_event_types` (catálogo de tipos de actividad, nombre único sin distinguir mayúsculas; 12 tipos sembrados; `revision` y `xmin`), `agenda_series` (regla de repetición `jsonb`, solo para describirla), `agenda_events` (eventos y ocurrencias de series: hora local `timestamp`, zona y instante UTC `timestamptz`; participantes y enlaces de evidencia `jsonb`; estado de la publicación en Outlook; con SMTP, `outlook_sent_recipients` `jsonb` nulable con quién puede tener la reunión, que se vacía al confirmar la cancelación o al completar y nunca sale en la API, el `.ics` ni la auditoría, con `CHECK` de lista no vacía y con `UID` — SPEC-0008, migración `AddAgendaOutlookSentRecipients`; `CHECK` de estados, resultado, motivo y fechas; `revision` y `xmin`), `agenda_tags` (etiquetas, nombre único sin distinguir mayúsculas) y `agenda_event_tags` (unión; `ON DELETE CASCADE` solo del evento) — SPEC-0006, migración `AddInfrastructureAgenda`. Sin purga: los eventos se conservan |
| `app` (contactos) | `itmas3_migrator` | DML (default privileges) | `customers` (clientes; `name_key` única: el nombre sin mayúsculas, tildes, espacios, puntos ni comas, `ux_customers_name_key`) y `contacts` (contactos de emergencia; `customer_id` con `ON DELETE RESTRICT`; única `(customer_id, name_key)`, `ux_contacts_customer_name`; `area_key` agrupa las escrituras de un área, `ix_contacts_area_key`; `search_text` con los datos sin tildes y los teléfonos en dígitos). Las claves las calcula el dominio; `revision` para el `ETag` y `xmin` para la concurrencia. Contiene datos personales de terceros. Sin purga ni índice de trigramas: la búsqueda recorre la tabla (SPEC-0013 §13) |
| `app` (alertas) | `itmas3_migrator` | DML (default privileges) | `alerts` (fuente, tipo, severidad, título, mensaje, enlace relativo opcional, clave de deduplicación, `notified_at`, `notify_count` ≥ 1, `resolved_at`; índice único parcial por fuente y clave mientras no esté resuelta; índices por fuente y fecha del último aviso, y por fecha de resolución; `CHECK` de severidad: `critical`, `high`, `medium`, `low` o `info`, `ck_alerts_severity`, migración `AddAlertSeverityCheck`) y `alert_reads` (clave compuesta alerta y persona: solo el identificador de quien leyó; `ON DELETE CASCADE` desde la alerta y desde `users`). Las resueltas se borran a los `ALERTS_RETENTION_DAYS` días (180 por defecto) — SPEC-0012 |
| `app_migrations` | `itmas3_migrator` | Ninguno | `__ef_migrations_history` |
| `public` | — | Ninguno (`REVOKE ALL FROM PUBLIC`) | — |

Migraciones: `backend/src/Itmas3.Infrastructure/Persistence/Migrations/`. Roles: `database/init/01-create-roles.sh`.
Decisión: [ADR-0004](../architecture/adr-0004-database-roles-and-migrations.md).

## Convenciones

- Nombres en `snake_case` (aplicado automáticamente por la convención de EF Core).
- Claves primarias `id`; claves foráneas `<entidad>_id`; índices `ix_<tabla>_<columnas>`.
- Fechas en `timestamp with time zone` (UTC). Identificadores públicos preferentemente `uuid`.
- Una configuración `IEntityTypeConfiguration<T>` por tipo.
