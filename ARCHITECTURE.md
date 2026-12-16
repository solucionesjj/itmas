# Arquitectura

Este documento describe la arquitectura de la fundación. Las decisiones de mayor impacto tienen su ADR
en [`specs/architecture/`](specs/architecture/); las reglas que no pueden romperse están en
[`constitution.md`](constitution.md).

## 1. Vista general

```text
                                   ┌──────────────────────────── red "edge" (bridge) ─────────────────────────────┐
 Navegador ── 127.0.0.1:8080 ──▶   │  frontend (nginx unprivileged)                 api (ASP.NET Core 10)         │ ──▶ Microsoft Entra ID
                                   │   /                → SPA estática               /auth/*   BFF (sesión)        │     (OIDC, salida HTTPS)
                                   │                                                                              │ ──▶ SMTP de Microsoft 365 (opcional,
                                   │                                                                              │     invitaciones de la agenda, STARTTLS)
                                   │   /api, /auth,                                  /api/*    API REST            │
                                   │   /signin-oidc, ... → proxy ─────────────────▶  /health*  (solo red interna)  │
                                   └───────────────────────────────────────────────────────┬──────────────────────┘
                                                                                           │
                                   ┌──────────────────── red "data" (internal: sin salida a Internet) ───────────┐
                                   │  migrator (one-shot, EF bundle) ──▶ postgres (PostgreSQL 18) ◀── api        │
                                   └─────────────────────────────────────────────────────────────────────────────┘
```

| Componente | Responsabilidad | Publicado |
|---|---|---|
| Proxy TLS del host (fuera de Docker, solo en producción) | Termina TLS con Let's Encrypt, redirige HTTP a HTTPS, añade HSTS y reenvía a `127.0.0.1:${FRONTEND_PORT}` (ADR-0018). | Sí, 80 y 443 |
| `frontend` | Sirve la SPA y actúa como **reverse proxy** (único origen público de la aplicación). Aplica CSP y cabeceras de seguridad de los documentos. | Sí, solo en `127.0.0.1` |
| `api` | API REST, Backend-for-Frontend de autenticación, autorización, health checks y, si se activa, invitaciones de la agenda a Outlook por SMTP de Microsoft 365 (ADR-0023) o, como camino de vuelta, con Microsoft Graph (ADR-0016). | No |
| `migrator` | Aplica migraciones EF Core y termina. Único proceso con privilegios DDL. | No |
| `postgres` | Persistencia. Red interna sin salida. | No |
| `itmas-agent` (fuera de Docker) | Agente de inventario instalado como servicio en los equipos (SPEC-0002). Envía su inventario por HTTPS al mismo origen público. | No (solo conexiones salientes) |

nginx también sirve los paquetes del agente en `/downloads/agent/` desde un volumen de solo lectura (`AGENT_DOWNLOADS_DIR`).

**Producción (ADR-0018).** En el servidor único, delante de `frontend` hay un proxy inverso instalado en el host (Caddy como
referencia). `frontend` sigue publicándose solo en `127.0.0.1`: es el proxy quien escucha en 80 y 443. nginx toma la IP del
cliente de la última dirección de `X-Forwarded-For` solo cuando la conexión llega desde la red `edge` (`set_real_ip_from`), y
reenvía a la API `X-Forwarded-Proto: https` solo si la conexión viene de ese rango y el proxy lo envió con ese valor. El rango es `EDGE_TRUSTED_PROXY_FROM` (toda la subred de `edge` por defecto; se acota a la puerta de enlace tras
comprobar el origen en Linux). El modelo de confianza real es que cualquier proceso del servidor que alcance el puerto de loopback es de confianza para esas cabeceras (ADR-0018, decisión 3). Sin proxy (desarrollo) todo funciona como antes.

**Operación del servidor único (SPEC-0009, ADR-0019, ADR-0020).** Fuera de Compose, en el host, y regido por el §8.7 de la constitución:

```text
 etiqueta vX.Y.Z ─▶ GitHub Actions (CI, aprobación del entorno "production", Trivy) ─▶ GHCR (imágenes y paquetes del agente)
                                                                                          │ (credencial de solo lectura)
 persona administradora ── SSH ──▶ scripts/deploy.sh ── docker-compose.yml + docker-compose.prod.yml (imágenes por digest)
 itmas3-backup.timer ─▶ scripts/backup-db.sh ─▶ age (clave pública) ─▶ rclone ─▶ S3 de la misma cuenta (ADR-0022)
 itmas3-check.timer  ─▶ scripts/check-host.sh ─▶ latido / aviso ─▶ servicio externo (que también sondea /auth/session)
 deploy/**  configuración versionada: Caddy, ssh, fail2ban, actualizaciones, logs de Docker, unidades de systemd, plantillas de AWS
```

El CI no tiene ninguna credencial hacia el servidor. `harden-host.sh check` e `install-host-tasks.sh check` comparan lo instalado con `deploy/**`.

## 2. Frontend (Angular 22 + Angular Material con la identidad visual de ITMas)

Aplicación *standalone*, *zoneless*, con signals y carga diferida de rutas.

```text
frontend/src/app/
├── core/                    Servicios singleton y transversales (sin UI de features)
│   ├── config/              APP_CONFIG (valores públicos), TitleStrategy
│   ├── services/            ThemeService, NotificationService, BrowserNavigation, FileDownload
│   ├── interceptors/        csrfInterceptor, httpErrorInterceptor (el token SILENT_ERRORS calla los errores del sondeo)
│   ├── alerts/              Estado de las alertas (SPEC-0012): AlertInbox (recuento y lista de la campana, sondeo cada 60 s
│   │                        solo con la pestaña visible), AlertsApi, modelos y formato (número de la campana, tiempo relativo)
│   ├── error-handling/      GlobalErrorHandler
│   └── models/              ProblemDetails, ApiError
├── auth/                    Sesión BFF (sin tokens en el navegador) y permisos para UX
│   ├── services/            AuthService (sesión, isRoot, hasPermission en signals)
│   ├── guards/              authGuard, guestGuard, permissionGuard
│   ├── directives/          *appIfPermission
│   ├── interceptors/        sessionExpiryInterceptor (401 → re-login)
│   └── models/              SessionState, UserProfile
├── layout/                  Marco de la aplicación autenticada
│   ├── shell/               Fondo de producto + isla de navegación con el logotipo + barra superior + <router-outlet>
│   ├── public-layout/       Marco de las páginas públicas (manual): fondo de marca, barra con tema e "Iniciar sesión"
│   ├── navigation/          NAVIGATION_ITEMS (punto de extensión)
│   ├── alert-bell/          Campana de alertas de la barra superior (SPEC-0012): número de sin leer y menú con las últimas
│   ├── theme-toggle/        Selector Claro / Oscuro / Sistema
│   └── user-menu/           Cuenta y cierre de sesión
├── shared/                  Componentes de presentación reutilizables (sin estado global)
│   ├── components/          status-message, confirm-dialog, logo (logotipo tipográfico)
│   ├── models/              status-tone (tonos de los estados, SPEC-0010 RF-8)
│   └── pipes/               bytes (tamaños en unidades binarias)
├── features/                Una carpeta por área funcional, cargada de forma diferida
│   ├── home/  login/  errors/
│   ├── authorization/       Administración (SPEC-0001): users/, policies/, permissions/, audit/, data/ (API y modelos)
│   ├── inventory/           Inventario (SPEC-0003): devices/ (listado, alta, código), history/ (registros),
│                            report/ (informe por secciones), data/ (API, modelos, etiquetas)
│   ├── sql-audit/           Auditoría SQL (SPEC-0005): instances/ (listado), instance/ (pestañas Cuentas y Permisos),
│                            account/ (detalle, roles, permisos, historial), components/ (etiqueta de riesgo, estado,
│                            casilla "Válido" con actualización optimista), data/ (API, modelos, etiquetas)
│   ├── agenda/              Agenda de infraestructura (SPEC-0006): page/ (lista del año y vistas Año, Mes y Semana, con el estado
│   │                        en la dirección), calendar/ (FullCalendar bajo el tema Material, carga diferida), events/ y series/
│   │                        (formularios), detail/, types/, components/ (resumen, filtros, estados), data/ (API, modelos, tiempo)
│   ├── alerts/              Centro de alertas (SPEC-0012): página Alertas (lista con filtros por fuente, severidad y estado,
│   │                        paginación, marcar como leída o no leída y marcar todas); el estado compartido vive en core/alerts
│   ├── contacts/            Contactos de emergencia (SPEC-0013): list/ (listado, detalle, formulario), customers/ (clientes y
│   │                        unión de repetidos), import/ (vista previa e importación de Excel), components/ (botones de copiar y
│   │                        llamar, selector de cliente), data/ (API, modelos, formato de Outlook y portapapeles)
│   └── manual/              Manual de uso público (SPEC-0004): índice con búsqueda y página por proceso
├── app.routes.ts            Rutas (lazy), guards
└── app.config.ts            Providers: router, HttpClient + interceptores, inicializadores
```

**Reglas de dependencia del frontend:** `features` → `shared`, `core`, `auth`; `layout` → `core`, `auth`, `shared`;
`shared` no depende de `features` ni de `layout`; `core` no depende de nada de lo anterior.

**Flujo HTTP** (orden de interceptores): `csrfInterceptor` añade `X-CSRF: 1` a las peticiones del mismo origen →
`httpErrorInterceptor` normaliza errores a `ApiError` (Problem Details) y notifica los errores no recuperables →
`sessionExpiryInterceptor` convierte un `401` de `/api` en "sesión expirada" y redirige a `/login`.

**Temas e identidad visual** ([ADR-0021](specs/architecture/adr-0021-itmas-visual-identity.md), [SPEC-0010](specs/features/SPEC-0010-itmas-visual-identity.md)).
La identidad de ITMas vive solo en la **capa de tema**: `styles.scss` y sus parciales de `src/styles/`.
- `_theme-colors.scss`: paletas generadas con `ng generate @angular/material:theme-color` desde `#004AAD` (primaria) y `#1893F8`
  (terciaria). `styles.scss` define un único `mat.theme` con ellas, Poppins (300 a 700) y densidad 0.
- `_material-overrides.scss`: `mat.theme-overrides` (primario `#004AAD` exacto en claro y tono 80 en oscuro, neutros y pesos de los
  títulos) y `mat.<componente>-overrides` (tarjeta, *sidenav*, barra, tabla, botones, campos, diálogo, paginador y barra de progreso).
- `_tokens.scss`: los tokens `--itmas-*` (vidrio, degradados, sombras, tonos de los estados, radios, iconos), todos con `light-dark()`,
  y su alternativa opaca con `prefers-reduced-transparency` o sin `backdrop-filter`.
- `_surfaces.scss`, `_backgrounds.scss` y `_motion.scss`: las clases `itmas-*` (vidrio de tarjeta, vidrio oscuro, barra metálica, elemento
  anidado, botón principal, etiquetas de estado, logotipo, fondos de producto y de marca), el movimiento, `prefers-reduced-motion` y la
  impresión. Solo fijan lo que Material no expone como token, sin `!important` ni clases internas de Material.
- `_fonts.scss`: Poppins y una instancia estática de Material Symbols Outlined, servidas desde `public/fonts/` (mismo origen) con su
  licencia y su `SOURCE.md` de procedencia. Ya no se usa Google Fonts.

`mat.theme` y los tokens emiten valores `light-dark()`; `html { color-scheme: light dark }` sigue al sistema y `ThemeService` fija
`light` o `dark` con `<html data-theme>`. Fuera de la capa de tema, el CSS de los componentes es solo de layout (constitución §6.3): lo
comprueba `styles-guard.spec.ts`, con las dos excepciones de encapsulación de ADR-0021 (el `::ng-deep` del manual y el
`ViewEncapsulation.None` del calendario). Los estados (equipos, auditoría SQL y agenda) son etiquetas tintadas de cinco tonos
(`shared/models/status-tone.ts`).

**Calendarios de la agenda** ([ADR-0017](specs/architecture/adr-0017-fullcalendar-calendar-views.md)). Las vistas Año, Mes y
Semana las dibuja FullCalendar 7 (solo complementos estándar, versiones exactas) en `features/agenda/calendar/`. La página de la
agenda es la dueña del estado (vista, periodo y filtros, en la dirección) y del acceso a la API; `app-agenda-calendar` solo dibuja lo
que recibe y avisa cuando FullCalendar cambia de vista por sí mismo. Se carga con `@defer` solo al elegir un calendario; sus dos
hojas van en los estilos globales y el tema `classic` se somete a Material asignando sus variables a `--mat-sys-*` (no hay colores
propios). Las actividades toman los tonos de los estados (`--itmas-tone-*`, SPEC-0010 RF-8). Las fechas son las locales de la organización, sin pasar por la zona del navegador; el calendario es de solo lectura.

**Manual de uso** ([ADR-0013](specs/architecture/adr-0013-user-manual.md)). Su contenido son archivos estáticos en
`frontend/public/manual/` (`index.json` + un `.md` por proceso) que el build copia a `/manual/`. La ruta `/manual` es
pública y está fuera del `Shell`. El Markdown se convierte con `marked` y se inserta con `[innerHTML]`, que Angular sanea.
nginx sirve `/manual/*.md|json` como estáticos (`no-cache`, `404` si no existen) y cualquier otra ruta de `/manual/`
como la SPA.

**Configuración.** `src/environments/*.ts` solo contiene valores públicos. Como la API está en el mismo origen,
el frontend **no necesita ninguna configuración de Entra ID**.

## 3. Backend (ASP.NET Core 10, Clean Architecture)

```text
backend/
├── src/
│   ├── Itmas3.Domain/          Modelo de negocio puro. Sin dependencias. (Entity<TId>, DomainException)
│   │   ├── Authorization/      User, Policy, PolicyStatement, PermissionDefinition (SPEC-0001)
│   │   ├── Inventory/          Device (registro + enrolamiento, SPEC-0002/0003), InventoryReport
│   │   ├── Alerts/             modelos de lectura Alert y AlertRead, AlertSeverity y las reglas de contenido, de clave y de intervalo de aviso repetido; la unicidad y la resolución las aplica el SQL de Infrastructure (SPEC-0012)
│   │   ├── Contacts/           Customer, Contact, ContactDetails, PhoneNumber y las claves que comparan nombres (SPEC-0013)
│   │   └── Agenda/             EventType, AgendaEvent, EventSeries, AgendaTag, TagName, recurrencia y su generador, advertencias (SPEC-0006)
│   ├── Itmas3.Application/     Casos de uso y puertos. Depende solo de Domain.
│   │   ├── Abstractions/       ICurrentUser, IPermissionEvaluator (puertos)
│   │   ├── Authorization/      Convención de nombres de permisos
│   │   ├── Common/Exceptions/  NotFoundException
│   │   ├── Identity/GetCurrentUserProfile/   Caso de uso (handler + DTO)
│   │   ├── Authorization/      Catálogo de permisos, evaluador, salvaguardas, casos de uso
│   │   │                       (Users/, Policies/, Permissions/) y puerto de consultas (Queries/)
│   │   ├── Inventory/          EnrollDevice, SubmitInventoryReport, AuthenticateDevice, PurgeHistory, DeviceSecrets,
│   │                           ManageDevices/ (registro), Queries/ (listado, historial, informe), permisos
│   │   ├── SqlAudit/           SubmitSnapshot (diferencias, riesgo, registro de cambios), Validation/, Maintenance/
│   │   │                       (purga, recálculo del riesgo), Queries/, permisos, códigos del contrato
│   │   ├── Alerts/             Puerto IAlertPublisher (publicar y resolver), registro de fuentes (AddAlertSource) y sus permisos
│   │   │                       `alerts.<fuente>.read`, visibilidad, casos de uso de lectura y purga, consultas (SPEC-0012)
│   │   ├── Contacts/           People/ y Customers/ (casos de uso y unión), Import/ (puerto IContactWorkbook, columnas y
│   │   │                       clasificador de filas), Queries/, permisos `contacts.*`
│   │   └── Agenda/             Casos de uso de eventos, series, etiquetas y tipos; Outlook/ (puerto IOutlookCalendarGateway,
│   │                           publicación y sincronización en línea, escritor de invitaciones iCalendar, reglas de
│   │                           destinatarios); ExportCalendar/ (.ics); consultas y permisos `agenda.*`
│   ├── Itmas3.Infrastructure/  Adaptadores: EF Core/PostgreSQL, Data Protection, evaluador de permisos
│   │   ├── Persistence/        AppDbContext, DatabaseOptions, Configurations/, Migrations/
│   │   ├── Authorization/      Repositorios, unidad de trabajo auditada, instantáneas en caché, consultas
│   │   ├── Inventory/          Repositorios, consultas del inventario, unidad de trabajo con auditoría
│   │   ├── SqlAudit/           Repositorios y almacén de elementos por lotes (COPY binario, ExecuteUpdate), consultas
│   │   ├── Alerts/             SqlAlertPublisher (INSERT … ON CONFLICT en la transacción del módulo), lecturas y consultas (SPEC-0012)
│   │   ├── Contacts/           Repositorios, unidad de trabajo auditada (traduce las restricciones de la base a mensajes), consultas
│   │   │                       y OpenXmlContactWorkbook (única clase que usa Open XML: lectura secuencial con límites y plantilla)
│   │   └── Agenda/             Repositorios, unidad de trabajo auditada (repite la operación si dos peticiones crean a la vez la
│   │                           misma etiqueta nueva), consultas, Smtp/ (adaptador SMTP con MailKit: una conexión por petición,
│   │                           ritmo de todo el proceso; ADR-0023) y Graph/ (adaptador de Microsoft Graph con MSAL; ADR-0016)
│   └── Itmas3.Api/             Presentación y composition root
│       ├── Controllers/        Controllers delgados (Authorization/: users, policies, permissions, audit-events;
│       │                       Inventory/: devices, devices/{id}/reports, device-enrollments, inventory-reports;
│       │                       SqlAudit/: sql-audit-snapshots, sql-instances, sql-accounts, sql-access-items;
│       │                       Agenda/: agenda-events, agenda-series, agenda-event-types, agenda-tags, agenda-people;
│       │                       Contacts/: contacts, customers, contact-areas, contact-imports;
│       │                       Alerts/: alerts, con política AuthenticatedUser y filtro por permiso de fuente)
│       ├── Alerts/             Opciones (ALERTS_RETENTION_DAYS) y AlertsRetentionService (purga diaria de las resueltas)
│       ├── SqlAudit/           Opciones, límite de frecuencia por equipo, mantenimiento (purga y recálculo del riesgo)
│       ├── Agenda/             Opciones (validadas al arrancar) y registro del módulo; el puerto de Outlook se elige según
│       │                       AGENDA_OUTLOOK_ENABLED y AGENDA_OUTLOOK_TRANSPORT; fecha de caducidad de la excepción SMTP
│       ├── Inventory/          Esquemas de autenticación de dispositivos, políticas, rate limiting, purga del histórico
│       ├── Contracts/          DTOs HTTP (request/response)
│       ├── Authentication/     BFF OIDC + cookie de sesión
│       ├── Authorization/      Políticas, [RequirePermission], handler
│       ├── ErrorHandling/      GlobalExceptionHandler (Problem Details)
│       ├── Security/           Cabeceras, CSRF, CORS, rate limiting, forwarded headers
│       ├── HealthChecks/       /health, /health/live, /health/ready
│       ├── Observability/      Logging HTTP, OpenTelemetry opcional
│       └── Composition/        Registro de servicios y pipeline
└── tests/
    ├── Itmas3.UnitTests/         Dominio, aplicación, reglas de arquitectura y convenciones
    └── Itmas3.IntegrationTests/  Pipeline HTTP real + PostgreSQL desechable (Testcontainers)
```

**Regla de dependencias** (verificada por `LayerDependencyTests`): `Api → Infrastructure → Application → Domain`.
`Application` define puertos (interfaces) que `Infrastructure` implementa; `Api` solo los compone.

**Controllers delgados.** Un controller valida el contrato HTTP, invoca un caso de uso de `Application` y
traduce el resultado. No contiene lógica de negocio ni acceso a datos. Los casos de uso son clases *handler*
registradas en `Application/DependencyInjection.cs` (sin mediator: no aporta valor a este tamaño).

### Pipeline HTTP del backend

El orden importa y está en `Composition/RequestPipeline.cs`:

1. `UseForwardedHeaders`: confía en `X-Forwarded-*` solo desde la red del proxy (`ReverseProxy:KnownNetworks`).
2. `UseExceptionHandler` + `UseStatusCodePages`: todo error termina en Problem Details.
3. `UseHsts` (fuera de Development) y `UseHttpsRedirection` (opcional).
4. `SecurityHeadersMiddleware`: cabeceras defensivas, `Cache-Control: no-store`.
5. `UseHttpLogging`: método, ruta, estado y duración. Nada más.
6. `UseRouting` → `UseCors` → `UseAuthentication` → `SessionValidationMiddleware` (anula sesiones de usuarios
   inactivos o con marca de seguridad rotada) → `UseRateLimiter` → `UseAuthorization`.
7. `CsrfProtectionMiddleware`: exige `X-CSRF` en peticiones mutantes a `/api` y valida `Origin`.
8. Endpoints: controllers, health checks y OpenAPI (solo Development).

## 4. Base de datos (PostgreSQL 18 + EF Core 10)

- Un `AppDbContext` con esquema por defecto `app` y convención de nombres `snake_case`.
- Cada tipo persistido tiene su `IEntityTypeConfiguration<T>` en `Persistence/Configurations/`.
- **Roles** (creados por [`database/init/01-create-roles.sh`](database/init/01-create-roles.sh)):
  - `itmas3_migrator`: dueño de los esquemas `app` y `app_migrations`; solo lo usa el contenedor `migrator`.
  - `itmas3_app`: rol de la API; solo `SELECT/INSERT/UPDATE/DELETE` en `app` (por *default privileges*).
    No puede ejecutar DDL ni leer o alterar el historial de migraciones.
- **Migraciones**: EF Core *migration bundle* ejecutado por el servicio `migrator` antes de que arranque la API
  (`depends_on: service_completed_successfully`). Nunca se migra desde la API.
- **Entidad técnica**: `app.data_protection_keys` (key ring de ASP.NET Core Data Protection) para que la
  cookie de sesión sobreviva reinicios y réplicas.
- **Autorización (SPEC-0001)**: `users`, `user_external_identities`, `policies`, `policy_statements`,
  `policy_assignments`, `permissions`, `authorization_state` (versión para invalidar cachés) y `audit_events`
  (*append-only*). Detalle en [specs/database/README.md](specs/database/README.md).
- **Inventario (SPEC-0002, SPEC-0003)**: `devices` (registro del equipo, estado `pending`/`active`/`deleted`, hash del
  código de enrolamiento y de la API key, resumen del último inventario; nombre e identificador de hardware únicos
  entre equipos no eliminados mediante índices parciales; `xmin` como token de concurrencia) e `inventory_reports`
  (inventario completo en `jsonb`, histórico de 90 días).
- **Auditoría SQL (SPEC-0005)**: `sql_instances` (una por equipo + motor + *host* + puerto + instancia, con las bases de
  datos y las partes no disponibles de la última instantánea en `jsonb`), `sql_accounts` (atributos, huella, riesgo
  propio y heredado, validación), `sql_access_items` (pertenencias a roles y permisos con su objeto asegurable, riesgo y
  validación; hasta 200 000 por instancia, con índices parciales sobre los actuales), `sql_access_changes` (registro de
  cambios, 1 año) y `sql_snapshot_receipts` (idempotencia por `submissionId` y duración del procesamiento). No se guarda
  el JSON de las instantáneas: el estado actual y el registro de cambios bastan.
- **Agenda de infraestructura (SPEC-0006)**: `agenda_event_types` (catálogo con 12 tipos sembrados), `agenda_series` (la regla, solo
  para describirla), `agenda_events` (eventos y ocurrencias materializadas: hora local, zona e instante UTC, estado de la publicación
  en Outlook y, con SMTP, quién puede tener la reunión (`outlook_sent_recipients`, SPEC-0008); `xmin` y `revision` para la
  concurrencia), `agenda_tags` y `agenda_event_tags`. Los nombres de tipos y de etiquetas son únicos
  sin distinguir mayúsculas (`lower(name)`); si dos peticiones crean a la vez la misma etiqueta nueva, la unidad de trabajo repite la
  segunda y la reutiliza. Sin purga: los eventos se conservan. Detalle en [specs/database/README.md](specs/database/README.md).
- **Contactos de emergencia (SPEC-0013)**: `customers` y `contacts`. Los nombres son únicos por una clave sin mayúsculas, tildes ni espacios
  (en los clientes, tampoco puntos ni comas) que calcula el dominio, así que la regla es la misma a mano y al importar; `revision` para la
  concurrencia. Un cliente con contactos no se elimina (`ON DELETE RESTRICT`). El archivo importado no se guarda. Detalle en
  [specs/database/README.md](specs/database/README.md).

- **Centro de alertas (SPEC-0012)**: `alerts` y `alert_reads`. Una alerta es única por fuente y clave de deduplicación mientras no
  esté resuelta (índice único parcial), y `notify_count` y `notified_at` registran los avisos repetidos. `alert_reads` guarda solo
  quién la leyó (el lector y la alerta). Un módulo publica y resuelve por `IAlertPublisher`, que usa el mismo `AppDbContext` y por
  tanto la transacción abierta del módulo: la alerta existe solo si el cambio que la causó se guarda. Las resueltas se borran a los
  `ALERTS_RETENTION_DAYS` días (180 por defecto) con sus lecturas. Detalle en [specs/database/README.md](specs/database/README.md).

### Modelo de autorización

```text
Usuario ──(asignaciones)──▶ Políticas (activas) ──(statements Allow)──▶ Permisos (<recurso>.<acción>)
   │                                                                           ▲
   └── IsRoot ─────────────────────── acceso irrestricto ─────────────────────┘
```

`[RequirePermission]` → `PermissionAuthorizationHandler` → `IPermissionEvaluator` (`PolicyPermissionEvaluator`) →
`IAuthorizationSnapshotProvider`. La instantánea se guarda en caché con clave `(versión, usuario)`. Las mutaciones pasan por
`IAuthorizationUnitOfWork`, que en una sola transacción bloquea la versión, aplica el caso de uso, escribe la auditoría
e incrementa la versión ([ADR-0008](specs/architecture/adr-0008-policy-based-authorization.md)).

Hay una segunda vía, solo para la bandeja personal de alertas: la política `AuthenticatedUser` exige sesión y el permiso de cada fuente (`alerts.<fuente>.read`) se evalúa en el caso de uso (`AlertVisibility`); véase [SECURITY.md](SECURITY.md) y SPEC-0012 §10.4.

## 5. Autenticación y comunicación entre componentes

Patrón **Backend-for-Frontend** ([ADR-0002](specs/architecture/adr-0002-authentication-bff.md)):

```text
Navegador                 nginx                 API (BFF)                        Entra ID
   │  GET /home             │                      │                                  │
   │──────────────────────▶ │  index.html (SPA)    │                                  │
   │  GET /auth/session ──▶ │ ───────────────────▶ │ {isAuthenticated:false}          │
   │  (navegación) GET /auth/login?returnUrl=/home │                                  │
   │──────────────────────▶ │ ───────────────────▶ │ 302 authorize?code+PKCE ───────▶ │
   │◀──────────────────────────────────────────────────────────────────── login UI ───│
   │  POST /signin-oidc (form_post: code) ───────▶ │ canjea code + client secret ───▶ │
   │                        │                      │◀──────────── id_token (validado) │
   │◀── 302 /home + Set-Cookie __Host-itmas3-session (HttpOnly; Secure; SameSite=Strict)
   │  GET /api/... (cookie + X-CSRF) ────────────▶ │ autentica cookie → autoriza → responde
```

- El navegador nunca recibe *access*, *refresh* ni *id tokens*; la cookie está cifrada con Data Protection.
- Sesión: expiración por inactividad (60 min, deslizante) y absoluta (8 h). Configurables.
- Todas las respuestas no autenticadas son `401` (nunca redirecciones); solo `/auth/login` inicia OIDC.
- Comunicación interna: HTTP plano dentro de redes privadas de Docker; TLS en el borde (ver SECURITY.md).

### Dispositivos (SPEC-0002, SPEC-0003, ADR-0009, ADR-0012)

Los agentes no usan la cookie BFF. Hay dos esquemas de autenticación que no son por defecto, y cada uno solo lo evalúa
la política que lo nombra:

| Endpoint | Política | Credencial | Límite |
|---|---|---|---|
| `POST /api/v1/device-enrollments` | `DeviceEnrollment` | `Authorization: Enrollment <código del equipo>` (un solo uso; se busca por SHA-256) | 10/min por IP |
| `POST /api/v1/inventory-reports` | `EnrolledDevice` | `Authorization: Device <apiKey>` (se busca por SHA-256) | 12/h por credencial |
| `POST /api/v1/sql-audit-snapshots` | `EnrolledDevice` | `Authorization: Device <apiKey>` | 120/h por credencial; cuerpo de hasta 16 MB solo en esta ruta (nginx y la acción) |

Una sesión de usuario no satisface las políticas de dispositivo, y una API key no satisface las de usuario. El agente
envía `X-CSRF: 1`, así que la protección CSRF no cambia. Con cada inventario se guardan dos IPs (ADR-0011):

- La **IP pública declarada**, que el agente obtiene de ipinfo.io.
- La **IP de conexión**, que es `RemoteIpAddress` después de `UseForwardedHeaders`. nginx reconstruye `X-Forwarded-For` con
  `$remote_addr`: en producción es la IP del cliente que `real_ip` toma de la cabecera del proxy del host (ADR-0018), y sin
  proxy es la de la conexión. Un cliente remoto no puede falsearla (el proxy reemplaza la cabecera que envía; a comprobar en el despliegue), pero **el loopback del servidor es de confianza total**
  para `X-Forwarded-*`: un proceso local o un contenedor de `edge` podría fijar su IP y el esquema (riesgo aceptado R-5, ADR-0018 decisión 3).

Cada equipo se registra antes en el inventario (`/api/v1/devices`, permisos `devices.*`), que emite su código de
enrolamiento de un solo uso ([ADR-0012](specs/architecture/adr-0012-per-device-enrollment-codes.md)). El código
identifica el equipo: el enrolamiento lo vincula al identificador de hardware del agente, emite la API key y consume el
código. Eliminar el equipo invalida su código y su API key en la misma transacción.

**Auditoría SQL (SPEC-0005).** El agente envía una instantánea por conexión configurada. La API la procesa en la propia
petición y en una transacción (sin cola en el MVP; RNF-3 fija cuándo introducirla): registra la instancia, calcula el
riesgo con el catálogo del servidor (`SqlRiskCatalog`), compara por identidad (hash SHA-256 de la clave canónica de cada
cuenta y elemento) y escribe el registro de cambios. Responde `202` y un `submissionId` repetido no se procesa dos veces,
para que una cola futura no cambie el contrato. Las partes que el agente no pudo leer conservan su estado. Las
inserciones masivas usan `COPY` binario de Npgsql con el texto del comando derivado del modelo de EF Core, y las
actualizaciones, `ExecuteUpdate` por lotes. La duración se publica en la métrica
`itmas.sql_audit.snapshot.processing.duration` (medidor `Itmas3.SqlAudit`). `SqlAuditMaintenanceService` recalcula al
arrancar el riesgo de las instancias evaluadas con un catálogo anterior y purga cada 6 h el historial vencido.

`InventoryHistoryPurgeService` elimina cada 6 h los inventarios más antiguos que la retención configurada, conservando
siempre el último de cada equipo.

## 6. Docker

- Imágenes multi-stage: `backend/Dockerfile` (targets `api` y `migrator`), `frontend/Dockerfile` (targets
  `runtime` y `test`). Imágenes Alpine, usuarios no root, `read_only` + `tmpfs` para `api`/`migrator`,
  `cap_drop: ALL` y `no-new-privileges`.
- Health checks: `pg_isready` por TCP (no se da por lista a PostgreSQL mientras ejecuta la inicialización),
  `/health` de la API (incluye conectividad con PostgreSQL), `/healthz` de nginx.
- Redes: `edge` (proxy ↔ API, con salida para Entra ID) y `data` (`internal: true`). Con `AGENDA_OUTLOOK_ENABLED=true` la API
  también sale, con el transporte `smtp` (SPEC-0008, ADR-0023), a `smtp.office365.com:587`, fijo en el código, y a los servicios de
  revocación (OCSP/CRL, HTTP) de su certificado; con `graph` (ADR-0016), a `graph.microsoft.com` y a `login.microsoftonline.com`.
  Son los únicos destinos del adaptador de Outlook, y sin Outlook activo no hay llamada alguna.
- Perfil opcional `agent`: `agent-e2e` ejecuta el agente Linux en Ubuntu 24.04 y muestra su inventario, sin enviarlo.

## 6.1 Agente de dispositivo (ADR-0010)

```text
agent/  (solución independiente: no referencia backend/)
├── Itmas3.Agent.Collectors   Contrato v1 (records + JSON source-gen), InventoryCollector, ProcessRunner seguro,
│                             fuentes Windows (registro, WMI) / Linux (/proc, /etc, lsblk, lscpu, apt-mark, ufw, nft,
│                             iptables) / macOS (sw_vers, sysctl, diskutil, fdesetup, dscl, socketfilterfw), ipinfo.io
│                             SqlAudit/: colectores de SQL Server, PostgreSQL, MySQL y MariaDB (consultas fijas de
│                             catálogo, una conexión por base de datos) y mappers puros al contrato sql-audit v1
└── Itmas3.Agent              install / uninstall / status / collect / run / sql (add, update, list, test, remove);
                              AgentWorker + SchedulePolicy;
                              ItmasApiClient (HTTPS, proxy del sistema); API key protegida (0600 / DPAPI);
                              gestores de servicio: sc.exe, systemd (con sandbox), launchd
```

Se publica *self-contained* en un solo archivo por RID (`win-x64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`)
con `scripts/build-agent.sh`, dentro de Docker. Corre como `LocalSystem` o `root` porque lo necesita para leer el
sistema, con los controles compensatorios de la constitución §13. La auditoría SQL (§13.6, ADR-0014, ADR-0015) se
conecta solo a los motores configurados en el equipo, siempre con TLS y una cuenta de solo lectura por conexión, con
los controladores `Microsoft.Data.SqlClient`, `Npgsql` y `MySqlConnector` incluidos en el ejecutable.

## 7. Principios arquitectónicos

| Principio | Cómo se materializa |
|---|---|
| Clean Architecture / SoC | Cuatro proyectos con regla de dependencias verificada por pruebas. |
| SOLID | Puertos en `Application`, adaptadores en `Infrastructure`, DI en `Api`. |
| Secure by Design / Default Deny | BFF, *fallback policy* que deniega, permisos explícitos, mínimo privilegio en BD. |
| Configuration by Environment | `appsettings` sin secretos + variables de entorno con prioridad. |
| API-first | Contratos en `Contracts/`, Problem Details, documento OpenAPI (`/openapi/v1.json` en Development). |
| Container-first | Todos los servicios de la aplicación se levantan con `docker compose up --build`. En producción, el proxy TLS del host y las operaciones del servidor (copias, despliegue, monitoreo, endurecimiento) quedan fuera de Compose y se rigen por §8.7 de la constitución ([ADR-0019](specs/architecture/adr-0019-host-edge-operations-outside-compose.md)). |
| SDD | Ningún cambio relevante sin especificación (`specs/`); agentes con límites (`agents/`). |

## 8. Desviaciones respecto a la estructura de referencia

| Referencia | Implementado | Justificación |
|---|---|---|
| `backend/src/API`, `Application`, ... | `backend/src/Itmas3.Api`, `Itmas3.Application`, ... | Convención .NET: carpeta = proyecto = espacio de nombres raíz. |
| `backend/tests/UnitTests` | `backend/tests/Itmas3.UnitTests` | Ídem. |
| Carpetas `services/guards/interceptors/models` sueltas | Agrupadas por responsabilidad dentro de `core/` y `auth/` | Evita carpetas globales que crecen sin cohesión; cada concepto vive junto a su dominio técnico. |
| — | Servicio `migrator` adicional | Separa privilegios DDL de la API y evita migraciones concurrentes entre réplicas. |
| — | `specs/_templates/`, `AGENTS.md` | Plantillas para SDD y punto de entrada estándar para herramientas de IA. |
| Cada adaptador se registra en `Infrastructure/DependencyInjection.cs` con sus tipos `internal` | El cliente HTTP tipado del adaptador de Microsoft Graph de la agenda (`Infrastructure/Agenda/Graph/`) se registra en `Api/Agenda/AgendaModuleSetup.cs`, y por eso sus tipos son públicos | `Infrastructure` no referencia `Microsoft.Extensions.Http` y el registro elige el adaptador según la configuración ya validada de la agenda (SPEC-0006, decisiones 15 y 17). |

## 9. Cómo crece el sistema

Una especificación aprobada (p. ej. `specs/features/SPEC-0001-user-management.md`) se implementa así:

1. **Domain**: entidades y reglas (`Itmas3.Domain/<Módulo>/`).
2. **Application**: casos de uso y puertos (`Itmas3.Application/<Módulo>/<CasoDeUso>/`).
3. **Infrastructure**: configuración EF (`Persistence/Configurations/`), migración, adaptadores.
4. **Api**: contratos y controller delgado con `[RequirePermission("<recurso>.<acción>")]`; los permisos se declaran
   en un `IPermissionDefinitionProvider` del módulo (DEVELOPMENT.md §8).
5. **Frontend**: `features/<módulo>/` con su `*.routes.ts` lazy (`permissionGuard`), entrada en `NAVIGATION` con `permission`.
6. **Tests** en cada nivel y **documentación** actualizada.
