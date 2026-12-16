# Seguridad

Este documento describe los controles de seguridad de la fundación. Las reglas obligatorias están en
[`constitution.md` §3–§4](constitution.md). Cualquier cambio que afecte a estos controles requiere revisión
del agente de seguridad ([`agents/security.md`](agents/security.md)).

## 1. Autenticación

**Proveedor:** Microsoft Entra ID (OpenID Connect) mediante `Microsoft.Identity.Web`.

**Patrón:** Backend-for-Frontend (BFF), [ADR-0002](specs/architecture/adr-0002-authentication-bff.md).

| Aspecto | Implementación |
|---|---|
| Cliente OIDC | La API, como **cliente confidencial** (client secret hoy; certificado o identidad administrada recomendados en producción). |
| Flujo | *Authorization code* + **PKCE (S256)**, `response_mode=form_post`. Sin flujo implícito. |
| Tokens | No se guardan (`SaveTokens=false`) y **nunca llegan al navegador**. |
| Sesión | Cookie `__Host-itmas3-session`: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, cifrada con ASP.NET Core Data Protection. |
| Expiración | 60 min de inactividad (deslizante) y 8 h absolutas (`Authentication:Session`). Al expirar, la API responde `401` y la SPA redirige a `/login?reason=expired`. |
| Inicio de sesión | `GET /auth/login?returnUrl=` (navegación). `returnUrl` debe ser local: se rechazan URLs absolutas y `//host` (*open redirect*). Limitado a 20 intentos/min por IP. |
| Cierre de sesión | `POST /auth/logout` (form del mismo origen): borra la cookie y cierra la sesión en Entra ID. |
| Identidad | `GET /auth/session` devuelve solo `displayName` y `username`. Identificador estable: `oid` (+ `tid`); `preferred_username` es solo para mostrar. |
| Fail-fast | Fuera de `Development` la API **no arranca** sin `TenantId`, `ClientId` y una credencial. |

**Manual de uso público** (SPEC-0004, ADR-0013). `/manual` se lee sin sesión. No da acceso a nada (cada permiso lo
evalúa la API), pero cualquiera en Internet puede leer los procesos y los nombres de los permisos: por eso no puede
contener secretos, datos personales reales ni detalles internos de infraestructura (constitución §10.4) y `security`
revisa cada cambio de `frontend/public/manual/`. El HTML que se genera a partir del Markdown se sanea en Angular y la
CSP (`script-src 'self'`) impide ejecutar scripts aunque se colaran en un archivo.

**Secretos en el frontend: ninguno.** La SPA no contiene tenant, client ID, secretos ni tokens; tampoco los necesita.

### Dispositivos (agente de inventario, ADR-0009, ADR-0012)

| Aspecto | Implementación |
|---|---|
| Código de enrolamiento | Uno por equipo registrado (SPEC-0003): 100 bits aleatorios en Base32 de Crockford (`XXXXX-XXXXX-XXXXX-XXXXX`). Se muestra una sola vez al crear el equipo o al regenerarlo (`Cache-Control: no-store`; la SPA no lo guarda). En la BD solo está su SHA-256. Es de un solo uso: se consume al enrolar y deja de servir al regenerarlo o al eliminar el equipo. |
| Enrolamiento | `Authorization: Enrollment <código>` → se busca el equipo por el hash del código. Código desconocido, usado, regenerado o de un equipo eliminado → `401` sin motivo. Hardware ya registrado en otro equipo → `409` auditado (`device.enrollment.rejected`). 10 intentos/min por IP. Los fallos se registran en el log, sin el código. |
| Credencial del dispositivo | 256 bits aleatorios, entregados una sola vez. En la BD solo se guarda su SHA-256 (único). Reenrolar el equipo con un código regenerado la sustituye e invalida la anterior (`device.relinked`). Eliminar el equipo la invalida (`device.deleted`) y el autenticador solo acepta equipos activos. |
| Uso | `Authorization: Device <apiKey>` solo en `POST /api/v1/inventory-reports` y `POST /api/v1/sql-audit-snapshots` (política `EnrolledDevice`). Un dispositivo no tiene permisos de usuario ni sesión. |
| En el equipo | Windows: DPAPI (máquina) + ACL de `SYSTEM`/Administradores. Linux y macOS: archivos `0600` de `root`. El código de autorización no se guarda. |
| Entrada no confiable | Contrato estricto: propiedades desconocidas → `400`, límites por colección y longitud, sin caracteres de control, IPs validadas, cuerpo < 1 MB. |
| Auditoría | `device.created`, `device.updated`, `device.enrollment-code.regenerated`, `device.deleted` (actor: el usuario) y `device.enrolled`, `device.relinked`, `device.enrollment.rejected` (actor: el agente, con IP de origen, *hostname* y versión de los términos) en `app.audit_events`. Nunca contienen códigos, API keys ni sus hashes. |
| Consulta del inventario | `devices.read` (registro) y `devices.reports.read` (historial e informes, que contienen cuentas locales, IPs y ubicación) por separado. La SPA muestra todo dato del equipo como texto (sin `innerHTML`). |

### Auditoría de motores SQL (SPEC-0005, ADR-0014, ADR-0015)

Los datos recolectados son un **mapa de las cuentas privilegiadas** de los motores de la organización.

| Aspecto | Implementación |
|---|---|
| Lectura y validación | Permisos propios: `sql-audit.read` (consultar) y `sql-audit.accesses.validate` (marcar y desmarcar; exige también el de lectura). Cada validación queda en `app.audit_events` (`sql-audit.account.validated`, `sql-audit.account.unvalidated`, `sql-audit.item.validated`, `sql-audit.item.unvalidated`) con la instancia, la cuenta, el elemento y la huella validada. |
| Recepción | `POST /api/v1/sql-audit-snapshots` con la API key del equipo; la instancia se asocia al equipo autenticado, nunca a datos de la instantánea (RN-1). Contrato estricto (propiedades desconocidas, enumeraciones cerradas, referencias que existen, identidades sin repetir, sin caracteres de control) validado antes de procesar. 120 instantáneas/h por equipo. |
| Tamaño | 16 MB **solo** en esa ruta: `location` exacta en nginx y `[RequestSizeLimit]` en la acción. El resto de la API sigue en 1 MB. Límites por colección: 1 000 bases de datos, 20 000 cuentas, 100 000 pertenencias y 200 000 permisos. |
| Datos | Sin hashes, contraseñas, datos de tablas ni texto de procedimientos (el agente no los lee). Nombres de cuentas, bases y objetos tratados como no confiables: nunca en los logs (solo ids), mostrados como texto en la SPA (sin `innerHTML`; una prueba estática lo vigila). Retención del registro de cambios: 1 año. |
| Agente | Cuenta de solo lectura por motor, credencial protegida como la API key (DPAPI de máquina / `0600` de `root`), nunca en argumentos, logs ni la API. Consultas de catálogo de texto fijo, una conexión por base de datos, tiempo máximo por consulta y por conexión. Siempre TLS; `unverified` solo por elección expresa del administrador del equipo, por conexión, y señalado en ITMas con el aviso *Certificado sin verificar* (riesgo aceptado, ADR-0015). |
| SQL en el servidor | Sin SQL escrito a mano: EF Core para consultas y `ExecuteUpdate`/`ExecuteDelete`. La inserción masiva usa `COPY ... FROM STDIN (FORMAT BINARY)` de Npgsql con el texto del comando derivado del modelo de EF Core (nombres de tabla y columnas entrecomillados) y los valores en el flujo binario, nunca en el texto (constitución §5.2, justificado en SPEC-0005 §13). |

### Agenda de infraestructura y Outlook (SPEC-0006, SPEC-0008, ADR-0023, ADR-0016)

La agenda guarda *cuándo* y *quién* de las actividades de seguridad e infraestructura (pruebas de penetración, rotaciones,
congelamientos): su calendario es, en sí mismo, información sobre la postura de seguridad. **No debe contener valores de claves ni
hallazgos**; la ayuda del formulario y del manual lo dicen, y no se puede impedir técnicamente.

| Aspecto | Implementación |
|---|---|
| Permisos | Seis, separados por acción: `agenda.read`, `agenda.create`, `agenda.update`, `agenda.publish` (programar, cancelar y sincronizar con Outlook), `agenda.complete` y `agenda.types.manage`. Cada endpoint declara el suyo y la matriz de `401`/`403` está probada. Todo lo que avisa a otras personas exige `agenda.publish`: también **modificar un evento Programado o una serie con ocurrencias Programadas**, que se comprueba en el caso de uso, en la misma transacción que lee el estado (`403` si falta; enmienda del 2026-10-21). Las operaciones de escritura llevan `ETag`/`If-Match`. |
| Publicación | Con `AGENDA_OUTLOOK_ENABLED=false` (por defecto) la API no hace ninguna llamada externa. **No se activa en producción hasta que SPEC-0008 esté `Implemented`.** Con el transporte por defecto, `smtp` (ADR-0023), ITMas envía **invitaciones iCalendar por correo** desde una **cuenta de servicio** de Microsoft 365 con usuario y contraseña; el calendario de cada destinatario recibe la reunión, y quien se quita recibe una **cancelación neutra**, sin el título ni los datos de la actividad tal como quedó. Con `graph` (ADR-0016), una aplicación de Entra ID propia publica en un solo buzón con un permiso acotado por *RBAC for Applications*. Runbook en [DEVELOPMENT.md §11](DEVELOPMENT.md#11-agenda-de-infraestructura-outlook-y-el-tenant-spec-0006-spec-0008-adr-0023-adr-0016). |
| Credencial | **`smtp`:** `AGENDA_SMTP_PASSWORD`, variable de entorno solo del contenedor `api`, nunca en el repositorio, en logs, en la línea de comandos ni en un ticket. Es una identidad de Entra ID **sin MFA, sin acceso condicional y sin límite por IP**: **excepción de la constitución §3.8 (c)**, declarada en ADR-0023 (alcance real, controles, alternativas descartadas, custodia, retirada) y aceptada hasta el **2027-05-05** (R-11). Ese día ITMas deja de enviar solo, y el tenant debe bloquear la cuenta. Controles de la cuenta y del tenant: DEVELOPMENT.md §11.2. **`graph`:** `AGENDA_OUTLOOK_CLIENT_SECRET`, secreto de caducidad corta (el código solo admite secreto); el token vive en la memoria de MSAL. |
| Destinos | **`smtp`:** solo `smtp.office365.com:587`, fijo en el código (no hay variable para el host ni el puerto), con STARTTLS obligatorio, TLS 1.2 o 1.3, validación estricta del certificado, del nombre y de la revocación (OCSP/CRL), y `AUTH` solo después de TLS. Una conexión y una autenticación por lote, como máximo 25 mensajes por minuto y 2 conexiones en todo el proceso, 15 s por mensaje y un presupuesto de 45 s por petición; tras un fallo de autenticación, una pausa de 15 minutos para no bloquear la cuenta. **`graph`:** solo `login.microsoftonline.com` y `graph.microsoft.com`, con rutas fijas; sin redirecciones ni cookies, 10 s y `Retry-After`. Ninguna dirección de destino procede de la entrada. |
| Contenido enviado | Texto plano (el marcado se entrega literal), solo los campos del evento y un enlace a ITMas; las etiquetas no viajan. Invitados: el responsable (solo si su dirección es de un dominio permitido) y los participantes (30 como máximo, de los dominios permitidos), y, opcional, la lista del equipo. Con `smtp`, toda dirección cumple una **regla estricta** (antes de la `@`, solo `a-z`, `0-9` y `. _ + -`), que se exige al guardar los participantes y que el escritor vuelve a aplicar, de modo que nada puede inyectar cabeceras MIME, propiedades iCalendar ni parámetros `CAL-ADDRESS`. |
| Destinatarios guardados | Con `smtp`, `app.agenda_events.outlook_sent_recipients` guarda quién puede tener la reunión, para cancelar a quien se quite (se escribe **antes** de enviar). Se vacía al confirmar la cancelación o al completar la actividad; nunca sale en la API, en el `.ics` ni en la auditoría; las copias lo conservan durante su retención. |
| Errores y logs | Solo se guarda y muestra un código de un conjunto cerrado (`smtp_*`, `graph_*`, `outlook_*`, `not_configured`). Ni el texto del servidor SMTP, ni el diálogo, ni las excepciones de MailKit, ni el cuerpo de las respuestas de Graph se registran o se devuelven; MailKit no tiene registro de protocolo ni telemetría. La auditoría de Outlook guarda el código y recuentos (destinatarios, quitados, omitidos), nunca direcciones. Con `graph`, los logs llevan el `request-id` (si es un GUID) y los *spans* HTTP no se exportan. |
| Abuso | Un máximo global por hora de operaciones que avisan: `schedule`, `cancel`, `outlook-sync` y modificar lo Programado (`AGENDA_PUBLISH_REQUESTS_PER_HOUR`, 60 por defecto; `429` con `Retry-After` al excederlo). Se gasta **después** de la sesión, la cabecera anti-CSRF y los permisos, así que una petición rechazada no lo toca (antes, 60 peticiones anónimas bloqueaban a todos). Lotes de hasta 50, series de hasta 60 ocurrencias, rango de consulta de 366 días y 1 000 resultados. Un fallo de Outlook nunca impide guardar, programar ni cancelar. **Riesgos aceptados** (SPEC-0006 §19.8): el límite cuenta peticiones, no destinatarios (50 eventos × ~32 invitados por petición pueden superar el límite de envío del buzón en Exchange Online), y vive en la memoria de cada proceso (se reinicia con la API y se multiplica con varias réplicas). |
| Entrada | Contrato estricto (propiedades desconocidas → `400`); enlaces de evidencia solo `http`/`https`, sin credenciales y hasta 10; etiquetas de 1 a 30 caracteres sin controles. La SPA muestra todo como texto (sin `innerHTML` ni `bypassSecurityTrust*`) y los enlaces llevan `rel="noopener noreferrer"`. |
| Exportación `.ics` | `GET /api/v1/agenda-events/export.ics` con `agenda.read`: solo eventos Programados, rango y cantidad acotados, escape y plegado RFC 5545 (probados contra la inyección de propiedades), sin personas (ni responsable ni correos), `Cache-Control: no-store`, `nosniff` y adjunto. La descarga la hace el navegador con un `Blob` del mismo origen. |
| Auditoría | Un evento de `app.audit_events` por operación (`agenda.*`), incluidos los resultados de Outlook, sin secretos ni respuestas de Graph. Editar una serie guarda el antes de cada ocurrencia cambiada. |
| Riesgos aceptados | Además de los de **Abuso** (SPEC-0006 §19.8): con `smtp`, R-11 a R-15 (abajo, SPEC-0008 §14.4); con `graph`, el secreto y el acotamiento a un buzón, que depende del tenant y no está verificado; la cadena de suministro de FullCalendar (ADR-0017); lo enviado a Microsoft 365 queda fuera del control de `agenda.read` y cancelar no lo borra; secretos o enlaces con *tokens* escritos por error en el texto o la evidencia, que quedan también en la auditoría; y el abuso de personas con permisos dentro de los dominios permitidos. |

### Contactos de emergencia (SPEC-0013)

Guarda nombres, correos y teléfonos de **personas ajenas a la organización**.

| Aspecto | Medida |
|---|---|
| Acceso | `contacts.read` para consultar; `contacts.manage`, que exige también el de lectura, para crear, modificar, eliminar, unir e importar. Páginas de hasta 100 y sin exportación |
| **`audit.read` también los deja ver** | Los eventos `contacts.*` guardan los datos anteriores y posteriores de cada contacto. La auditoría es común a todos los módulos y no filtra por recurso: quien tiene `audit.read` los ve aunque no tenga `contacts.read`. Es un permiso de administración: concédelo a pocas personas |
| Lectura de archivos | Solo `.xlsx` y 1 MB, sin cambiar los límites de nginx ni de Kestrel. `DocumentFormat.OpenXml` lo lee de forma secuencial y se detiene al pasar de 2 000 filas, de 200 partes, de 20 millones de caracteres por parte, de 5 millones de caracteres conservados, de 32 767 por celda (los que admite Excel), de 16 384 celdas por fila o de 64 niveles de elementos anidados. La lista de partes y sus relaciones, que la biblioteca carga enteras, no pueden pasar de 1 MB en total, y no se aceptan partes divididas en trozos (`.piece`). La lectura se interrumpe si se cancela la solicitud. Sin DTD ni entidades externas. Las macros, las fórmulas y los vínculos nunca se ejecutan, calculan ni siguen. El archivo no se guarda |
| Salida | La SPA muestra los datos como texto (sin `innerHTML`, con una prueba). El enlace `tel:` solo lleva `+` y dígitos. El nombre que se copia para Outlook va entrecomillado y escapado, para que no pueda añadir destinatarios |
| Logs | La API no registra lo que se busca ni los datos. Los filtros no van en la dirección de la página, pero sí en la de la petición a la API, que nginx registra |
| Riesgos aceptados (2026-12-15) | **Eliminar un contacto no borra sus datos de la auditoría**, que es de solo inserción y no tiene retención definida (§8): una solicitud de supresión exigiría una operación aparte (P-6). Una importación no se deshace de una vez: la vista previa muestra todos los datos antes de guardar (P-7). Unir clientes no se puede deshacer: los eventos guardan el cliente anterior de cada contacto |

### Centro de alertas (SPEC-0012)

Las alertas de un módulo pueden revelar debilidades (por ejemplo, las de escaneos), así que su visibilidad es por permiso.

| Aspecto | Medida |
|---|---|
| Acceso | Los endpoints de `/api/v1/alerts` usan la política `AuthenticatedUser`: no hay un permiso `alerts.read`, sino uno por fuente, `alerts.<fuente>.read`, que declara cada módulo al registrar su fuente (`AddAlertSource`). En cada consulta se evalúan los permisos de las fuentes registradas y solo se devuelven, cuentan o modifican las alertas de las que la persona puede ver. Cumple §3.3 (el endpoint declara su autorización; el resultado depende solo de los permisos efectivos de quien consulta y de su propio estado de lectura, no escribe sobre recursos compartidos y, sin permisos, todo es vacío o 404, con pruebas) y §3.4 (permisos y políticas, sin roles): la política `AuthenticatedUser` solo exige sesión y el permiso se evalúa dentro del caso de uso, en el servidor y con los permisos efectivos del momento |
| Alertas ajenas | Una alerta de una fuente sin permiso responde 404, igual que una inexistente; leer, no leer y «marcar todas» solo afectan a las lecturas propias de alertas visibles. El recuento también filtra |
| Publicación | No hay endpoint de publicación: solo los módulos, desde el servidor, por `IAlertPublisher`. El texto es plano (la SPA no usa `innerHTML`) y el enlace solo puede ser una ruta relativa de ITMas. El aviso repetido tiene un mínimo de 1 hora y es atómico |
| Datos personales | `alert_reads` guarda solo el identificador de quien leyó; se borra con la alerta al purgarla |
| Logs y auditoría | Las lecturas no se auditan (estado personal sin efecto en otras personas). La publicación queda en el log estructurado con la fuente, el tipo y la clave, nunca con el mensaje |

## 2. Autorización

Modelo basado en políticas, inspirado en AWS IAM: **Usuario → Políticas → Permisos → Recurso/Acción**, sin roles
([SPEC-0001](specs/features/SPEC-0001-policy-based-authorization.md), [ADR-0008](specs/architecture/adr-0008-policy-based-authorization.md);
base *default deny* en [ADR-0003](specs/architecture/adr-0003-authorization-default-deny.md)).

**Declaración por endpoint**
- **Fallback policy**: todo endpoint que no declare autorización se deniega a todos, incluido el Root.
- Cada endpoint declara explícitamente una de estas opciones:
  - `[AllowAnonymous]`: público (health, sesión, login/logout).
  - `[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]`: **solo** para operaciones sobre la propia identidad, como la bandeja
    personal de alertas (SPEC-0012 §10.4), que filtra por el permiso de cada fuente.
  - `[RequirePermission("<recurso>.<acción>")]`: cualquier recurso de la aplicación.
- Pruebas de convención: `EndpointAuthorizationConventionTests` (todo endpoint declara su autorización, sin `[Authorize]`
  sin política) y `PermissionCatalogConventionTests` (todo permiso usado está en el catálogo).

**Evaluación** (`PolicyPermissionEvaluator`, en cada solicitud y siempre en el servidor)
1. Usuario de la aplicación inexistente o **inactivo** → denegar.
2. **Root** → permitir.
3. Si no → permitir solo si alguna política **activa** asignada al usuario contiene el permiso, y ese permiso es
   otorgable y no está obsoleto (unión de políticas).

**Usuarios y Root**
- Alta automática en el primer inicio de sesión, **sin políticas** (cero privilegios). La identidad se vincula por
  `(proveedor, tenant, oid)`, nunca por correo. Las cuentas invitadas B2B se rechazan salvo `AUTHZ_ALLOW_GUEST_USERS=true`.
- Root: `AUTHZ_BOOTSTRAP_ROOT_OIDS` convierte en Root a las cuentas listadas **solo si no existe ningún Root activo**
  (instalación inicial y recuperación de emergencia). Después, solo un Root puede promover o revocar Root, y siempre debe quedar al menos uno activo.
- Desactivar un usuario rota su marca de seguridad: `SessionValidationMiddleware` termina su sesión en la siguiente solicitud.

**Salvaguardas anti-escalada** para administradores delegados (no Root):
- No pueden modificar sus propias asignaciones ni su propio estado.
- No pueden otorgar, ni en políticas ni mediante asignaciones, permisos que ellos mismos no tienen.
- No pueden modificar a un Root.
- No pueden gestionar Root: el permiso `authorization.root.manage` no es otorgable.

**Propagación inmediata.** Los permisos efectivos se cachean por `(versión de autorización, usuario)`. Cada cambio
incrementa la versión en la misma transacción, así que las revocaciones se aplican en la siguiente solicitud, también con varias réplicas.

**Auditoría.** Cada operación de administración (y cada intento rechazado o denegado) se registra en `app.audit_events`
con actor, acción, recurso, fecha, resultado y valores anterior y posterior. La tabla es *append-only*: el rol de la API solo
tiene `INSERT` y `SELECT`. Consulta: permiso `audit.read`.

El frontend usa los permisos de `/auth/session` solo para ocultar menús y botones: **nunca es una frontera de seguridad**.

Los endpoints de dispositivos usan las políticas `DeviceEnrollment` y `EnrolledDevice` (constitución §3.3, ADR-0009).
`EndpointAuthorizationConventionTests` verifica que solo `DeviceEnrollmentsController` e `InventoryReportsController`
las usan.

## 3. Manejo de secretos y variables de entorno

```text
Código fuente → Configuración (appsettings, sin secretos) → Variables de entorno → Runtime del contenedor
```

- Ningún secreto en el repositorio: ni en código, ni en `appsettings*.json`, ni en Dockerfiles, ni en `docker-compose.yml`.
- `.env` (local) está en `.gitignore`; [`.env.example`](.env.example) solo documenta nombres.
- `scripts/init-env.sh` genera contraseñas aleatorias y crea `.env` con permisos `600`.
- La cadena de conexión se construye en memoria desde `Database__*`; no se escribe en ningún archivo ni en logs
  (`DatabaseOptions.ToString()` omite la contraseña). El migrador lee las mismas variables: ninguna contraseña
  viaja por la línea de comandos.
- El script de roles de PostgreSQL lee contraseñas con `\getenv` (no aparecen en el proceso ni en el archivo).
- Archivos ignorados por Git: `.env*` (excepto `.env.example`), `*.pfx`, `*.p12`, `*.pem`, `*.key`, `*.crt`, `*.cer`,
  `secrets/`, `appsettings.*.local.json`, `docker-compose.override.yml`.

> **Limitación conocida:** las variables de entorno de un contenedor son visibles con `docker inspect` para quien
> controle el daemon. En producción, inyéctalas desde un gestor de secretos (Azure Key Vault, AWS Secrets Manager,
> secretos de Kubernetes/ACA) y usa credenciales sin secreto (certificado o identidad administrada) para Entra ID.

## 4. Protección de la API

| Control | Implementación |
|---|---|
| Entrada | `[ApiController]` + DataAnnotations → `400` Problem Details. JSON estricto: propiedades desconocidas rechazadas (`UnmappedMemberHandling.Disallow`); mensajes del serializador ocultos. Cuerpo máximo 1 MB (16 MB solo en `POST /api/v1/sql-audit-snapshots`). |
| Inyección | Solo EF Core / consultas parametrizadas. Prohibido concatenar SQL (constitution §5). |
| CSRF | Cookie `SameSite=Strict` + cabecera `X-CSRF` obligatoria en métodos mutantes de `/api` + validación de `Origin`. |
| CORS | Cerrado por defecto (mismo origen vía proxy). Solo se abre con `Cors:AllowedOrigins` explícito. |
| Cabeceras API | `X-Content-Type-Options`, `X-Frame-Options: DENY`, `CSP: default-src 'none'`, `Referrer-Policy: no-referrer`, `Cross-Origin-Resource-Policy`, `Permissions-Policy`, `Cache-Control: no-store`. Sin cabecera `Server`. |
| Cabeceras SPA (nginx) | CSP estricta (`script-src 'self'`, `font-src 'self'`, `frame-ancestors 'none'`, `form-action` limitado a Entra ID), `nosniff`, `DENY`, `COOP`. `server_tokens off`. Ningún tercero en la CSP: las fuentes (Poppins y Material Symbols) se sirven desde el propio origen con procedencia y sumas comprobadas (SPEC-0010 RF-15, `fonts-provenance.spec.ts`), nunca como `data:`. |
| Rate limiting | 300 req/min por usuario (o IP si anónimo); 20/min por IP en `/auth/login`; por credencial de equipo, 12 inventarios/h y 120 instantáneas SQL/h; 60 operaciones/h, globales en el proceso y contadas después de autorizar, a programar, cancelar, sincronizar y modificar lo programado de la agenda. `429` + `Retry-After`. |
| Concurrencia | Políticas con `ETag`/`If-Match` (`412` si cambió, `428` si falta); cambios de autorización serializados en la base de datos. |
| Host / proxy | `AllowedHosts` restringido; `X-Forwarded-*` solo se aceptan desde la subred del proxy. |
| Errores | Problem Details uniformes con `traceId`. Nunca stack traces, mensajes internos, datos de infraestructura ni secretos (verificado por pruebas). |
| Health checks | `/health*` solo en la red interna; nginx responde `404` desde fuera. Exponen estado, no detalles. |

### Excepción documentada de CSP

`style-src 'unsafe-inline'` es necesario para los estilos que Angular/Material insertan en tiempo de ejecución.
No existen scripts inline (`script-src 'self'`); por eso el *inline critical CSS* está desactivado en `angular.json`.

## 5. Base de datos

- Mínimo privilegio: la API se conecta con un rol sin DDL ni acceso al historial de migraciones; el superusuario
  solo lo usa el contenedor `postgres` para inicializarse.
- `REVOKE ALL ... FROM PUBLIC` en la base de datos y el esquema `public`.
- PostgreSQL en una red Docker `internal` (sin salida) y sin puertos publicados.
- `IncludeErrorDetail=false`: los errores del servidor no se copian en excepciones ni logs.
- Producción con un servidor administrado: `Database__SslMode=VerifyFull`. En el **servidor único** PostgreSQL es un contenedor de la red `data` interna y se acepta
  `Database__SslMode=Disable` (desviación aceptada el 2026-10-25, SPEC-0009 R-3), con las copias cifradas fuera del servidor como compensación.

## 6. Logging seguro

- Logs estructurados JSON (`Information`, `Warning`, `Error`, `Critical`) con `TraceId`/`SpanId`.
- El log HTTP registra solo método, ruta, estado y duración: **sin query strings, cabeceras, cookies ni cuerpos**.
- Nunca se registran contraseñas, secretos, tokens, cookies, cadenas de conexión ni datos personales.
  Los denegados de autorización registran el `oid` (identificador seudónimo), nunca nombre ni correo.
- `IdentityModelEventSource.ShowPII` permanece en su valor por defecto (`false`).

## 7. HTTPS y TLS

- La terminación TLS se hace en el borde. En el servidor de producción es un proxy inverso del host delante de `frontend`
  (Caddy como referencia, [ADR-0018](specs/architecture/adr-0018-host-tls-reverse-proxy.md)); en otros despliegues puede ser un
  balanceador o el propio nginx con certificado. La API está preparada: `UseHsts` fuera de Development,
  `UseHttpsRedirection` activable con `Security:UseHttpsRedirection`, y respeta `X-Forwarded-Proto` del proxy confiable.
- Con el proxy del host, `frontend` solo escucha en `127.0.0.1`. nginx toma la IP del cliente de la última dirección de
  `X-Forwarded-For` solo cuando la conexión llega desde la red `edge`, y da por bueno `X-Forwarded-Proto` solo si vale `https`.
  Ese rango es `EDGE_TRUSTED_PROXY_FROM` (toda la subred de `edge` por defecto; se acota a la puerta de enlace tras comprobar en Linux el origen que ve nginx). **Modelo de confianza:**
  cualquier proceso del servidor que alcance el puerto de loopback es de confianza para esas cabeceras y podría fijar su IP y el esquema (riesgo residual R-5, aceptado en ADR-0018); la seguridad de ambos
  depende además de que `frontend` no se publique en otra interfaz (si se hiciera, un cliente remoto podría falsearlos). Si el origen no cae en el rango, todos los clientes comparten la IP de la puerta de enlace y sus límites por IP.
- Las cookies se emiten siempre con `Secure`. En local funciona sobre `http://localhost` porque los navegadores
  tratan `localhost` como contexto seguro; cualquier otro host exige HTTPS.

## 8. Consideraciones para producción (checklist)

- [ ] `ASPNETCORE_ENVIRONMENT=Production`, `APP_ALLOWED_HOSTS` con el dominio real.
- [ ] TLS en el borde y Redirect URIs `https://` en Entra ID.
- [ ] Credencial de Entra ID por certificado o identidad administrada (sin client secret).
- [ ] Secretos inyectados desde un gestor de secretos; rotación definida. **Desviación aceptada en el servidor único (SPEC-0009 R-4):** los secretos están en un `.env` de modo 600 del host,
      visible con `docker inspect` para quien controle el daemon; la persona administradora guarda una copia sellada fuera de línea.
- [ ] Cifrado en reposo del key ring de Data Protection (`ProtectKeysWithCertificate` / Azure Key Vault):
      hoy las claves se guardan sin cifrar en `app.data_protection_keys` (la API lo advierte al arrancar).
- [ ] PostgreSQL. Con un servidor administrado: TLS (`SslMode=VerifyFull`), backups y cifrado en reposo. **En el servidor único (SPEC-0009):** sin TLS dentro de la red `data` interna (R-3 aceptado);
      copia diaria **cifrada con `age` y copiada fuera del servidor** a un bucket de S3 de la misma cuenta, sin versionado ni vencimiento, con un rol que puede borrar (ADR-0022, R-8 y R-10); restauración probada antes de publicar y cada trimestre (`scripts/restore-db.sh`);
      volumen EBS cifrado (`aws ec2 describe-volumes`).
- [ ] Imágenes fijadas por digest y escaneadas; `npm audit` / NuGet audit en CI. Implementado en SPEC-0009 (ADR-0020): el CI ejecuta `npm audit`, NuGet Audit y Trivy (bloquea alta o crítica con corrección) y `deploy.sh` despliega por digest. Verificar con la primera publicación.
- [ ] `AUTHZ_BOOTSTRAP_ROOT_OIDS` vacío una vez creado el Root (dejarlo solo como procedimiento de emergencia documentado).
- [ ] Política de retención y exportación de `app.audit_events`.
- [ ] Exportación de telemetría (`OTEL_EXPORTER_OTLP_ENDPOINT`) y alertas sobre `Error`/`Critical`.
- [ ] **IP real del cliente y esquema (SPEC-0002, ADR-0011, ADR-0018).** Con el proxy TLS del host, nginx usa `set_real_ip_from` con `EDGE_TRUSTED_PROXY_FROM` (toda la subred de `edge` por defecto; acótalo a
      `EDGE_NETWORK_GATEWAY/32` solo tras comprobar el origen en Linux, SPEC-0009 CA-22). Tras desplegar, comprueba en **Inventario** que la IP de conexión es la del cliente (no una `172.x`) y que el `POST` a
      `/api/v1/device-enrollments` con un `X-Forwarded-For` falsificado desde fuera da `401` con la IP real en el log de `api` (DEVELOPMENT.md §12.7, paso 5). `./scripts/test-nginx-realip.sh` ejecuta la tabla de ADR-0018.
- [ ] **`frontend` solo en loopback (ADR-0018).** Publícalo únicamente en `127.0.0.1` (`FRONTEND_PORT`). El cortafuegos del
      host debe abrir solo 22, 80 y 443 (el *security group* de AWS abre los mismos); Docker publica puertos saltándose `ufw`, así que no publiques nada más: `scripts/deploy.sh` se detiene si Compose publica algo distinto de
      `127.0.0.1:${FRONTEND_PORT}`. **SSH (22) está abierto a Internet** por decisión del solicitante (SPEC-0009 R-1: solo clave, sin `root` y `fail2ban`), no «restringido».
- [ ] Entregar los códigos de enrolamiento por un canal interno y seguro, solo a quien instala el agente. Si un código
      no usado pudo filtrarse, regenerarlo (o eliminar el equipo).
- [ ] **Revocar un dispositivo comprometido (SPEC-0003).** En **Inventario → Equipos**, *Eliminar* el equipo (permiso
      `devices.delete`): su código y su API key dejan de servir de inmediato y el historial se conserva. Para volver a
      inventariar esa máquina, regístrala como equipo nuevo. Registra la acción en el gestor de incidentes.
- [ ] **Auditoría SQL (SPEC-0005).** Revisar periódicamente las instancias con el aviso *Certificado sin verificar* y
      pasarlas a `verify` o `pinned` (ADR-0015). Comprobar con `itmas-agent sql test` que las cuentas del agente siguen
      con el mínimo privilegio. Revisar quién tiene `sql-audit.read` (expone las cuentas privilegiadas de los motores).
- [ ] **Agenda y Outlook con `smtp` (SPEC-0008, ADR-0023).** **No** se pone `AGENDA_OUTLOOK_ENABLED=true` hasta que **SPEC-0008** esté `Implemented`. Antes de activarlo:
      - la condición previa (valores predeterminados de seguridad ya desactivados) y los controles de la cuenta y del tenant (DEVELOPMENT.md §11.2), verificados y anotados en SPEC-0008 (CA-6);
      - la consulta de participantes que no cumplen la regla, a cero (§11.1);
      - la prueba de §11.3 y la contraseña rotada después;
      - la rotación, la comprobación de CA-7 y el vencimiento del 2027-05-05 programados en la agenda (sin revisión periódica de los inicios de sesión: SPEC-0008 §19.4).
      Revisar quién tiene `agenda.publish`.
- [ ] **Agenda y Outlook con `graph` (SPEC-0006, ADR-0016).** Solo si se vuelve a Graph: hacer los prerrequisitos del tenant y
      verificar el alcance (DEVELOPMENT.md §11.9: `Test-ServicePrincipalAuthorization` dentro del ámbito solo para el buzón de la agenda),
      confirmar que **no** hay consentimiento global de `Calendars.ReadWrite` en Entra ID y decidir la credencial: certificado, o secreto de
      caducidad corta aceptado de forma explícita (`security`). Repetir la verificación del alcance de forma periódica. Revisar quién tiene
      `agenda.publish` (envía invitaciones, actualizaciones y cancelaciones desde el buzón corporativo) y `agenda.types.manage`. Configurar `AGENDA_PUBLIC_URL` y los dominios
      permitidos. Anotar el vencimiento de la credencial en la agenda. Comprobar en Entra ID (Aplicaciones empresariales → Permisos) que **no**
      hay ninguna concesión de `Calendars.ReadWrite` para la aplicación, y limitar sus propietarios y quién puede añadirle credenciales: quien
      pueda hacerlo hereda el acceso al buzón de la agenda.
- [ ] **Contactos de emergencia (SPEC-0013).** Revisar periódicamente quién tiene `contacts.read` y `contacts.manage`, y también `audit.read`: deja ver los datos de los
      contactos en los eventos, incluidos los eliminados.
- [ ] Revisar periódicamente quién tiene `devices.update` (puede regenerar códigos) y `devices.reports.read` (datos personales).
- [ ] Publicar solo paquetes del agente generados por `scripts/build-agent.sh` y su `SHA256SUMS`: el *workflow* `Release` los construye y `deploy.sh` los verifica y no sobrescribe una versión publicada. Los binarios no están
      firmados (SPEC-0002 P-11, riesgo aceptado): la integridad depende de HTTPS y de que los usuarios verifiquen la suma.
- [ ] **Operación del servidor único (SPEC-0009, constitución §8.7).** `sudo ./scripts/harden-host.sh check` e `install-host-tasks.sh check` sin diferencias respecto a `deploy/**`.
      Caddy: administración desactivada (`admin off`), actualizado al menos cada 7 días (no lo actualiza `unattended-upgrades`), `/var/lib/caddy` en modo 700, huella de su clave GPG comprobada, HSTS escalonado
      (300 s, 86 400 s y 31 536 000 s tras una renovación real) y emisor fijado a Let's Encrypt.
- [ ] **Credenciales de despliegue.** El repositorio es público: el servidor clona por HTTPS **sin credencial** (no hay *deploy key*). Con los paquetes de GHCR públicos (recomendado, ADR-0020 §8) el servidor no guarda
      **ninguna** credencial de GitHub; si se dejan privados, solo un token personal clásico con `read:packages` de una cuenta de servicio, en el `docker login` de `root`, modo 600, rotado al caducar y sin acceso al código. El CI no
      tiene ninguna credencial hacia el servidor. En GitHub: entorno `production` con revisores obligatorios y limitado a las etiquetas `v*`, protección de `main` y de las etiquetas `v*`, y aprobación obligatoria de los
      *workflows* de colaboradores externos. Todo lo del servidor lo ejecuta `root` con `sudo` (nadie en el grupo `docker`, que equivale a `root`).
- [ ] **Repositorio público (decisión del solicitante, 2026-10-27).** Nada confidencial en el repositorio, en los *workflows* ni en las imágenes (§4 de la constitución): ni identificadores de cuentas de AWS, direcciones, *buckets* ni claves.
      La topología (un servidor, SSH con clave y `fail2ban`) y los riesgos aceptados de abajo son legibles por cualquiera: la seguridad no depende de ocultarlos, y las vulnerabilidades se reportan por un canal privado (§9; activa el
      reporte privado de vulnerabilidades de GitHub).
- [ ] **Recursos de AWS (SPEC-0009 §10.6, ADR-0022).** IMDSv2 obligatorio con *hop limit* 1; *security group* con solo 22, 80 y 443 (`deploy/aws/README.md`).
      Bucket de destino de la misma cuenta, con bloqueo de acceso público, sin política propia y sin versionado, *Object Lock* ni vencimiento.
      Rol de instancia compartido con otras instancias, que sube, lista, lee y borra en todo el bucket y alcanza un segundo bucket, y que **no puede cambiar la configuración del bucket** (comprobado con `simulate-principal-policy`).
      El servidor también se administra por SSM Session Manager, State Manager y la consola serie de EC2: quien pueda usarlos sobre la instancia equivale a `root` (R-9).
- [ ] **Clave de las copias y URL de latido.** La clave privada de `age` nunca está en el servidor (gestor de contraseñas y copia sellada); la URL de latido del servicio de monitoreo es un secreto que solo vive en
      `/etc/itmas3/host.conf` (modo 600, `root`).

### Riesgos residuales aceptados en el servidor único (SPEC-0009, 2026-10-25; R-8 a R-10, 2026-11-05)

Los acepta el solicitante (`jmartinez`) con las mitigaciones de la columna de decisión; se revisan al cambiar la topología o el número de personas administradoras (constitución §8.7 c).
R-8 y R-10 llevan además una **fecha de revisión**: si vence sin revisión, la aceptación caduca (constitución §8.7 e). `security` la mantiene aquí, y la prueba trimestral de restauración comprueba que no ha vencido.

| ID | Riesgo | Decisión |
|---|---|---|
| R-1 | SSH abierto a Internet | Aceptado con solo clave, sin `root` y `fail2ban` |
| R-2 | Una sola persona administradora (RTO, custodia de la clave y aprobación del entorno; sin separación de funciones) | Aceptado, con copia sellada de la clave y del `.env` |
| R-3 | `Database__SslMode=Disable` (el checklist pide `VerifyFull`) | Aceptado: red `data` interna de un solo host y copias cifradas |
| R-4 | Secretos en un `.env` modo 600 del host | Aceptado |
| R-5 | El loopback del host es de confianza total para `X-Forwarded-*` | Aceptado (ADR-0018, decisión 3), con el endurecimiento de la plantilla de nginx |
| R-7 | El repositorio es público: la topología y estos riesgos los puede leer cualquiera | Aceptado (decisión del solicitante, 2026-10-27): sin identificadores ni secretos, reporte privado de vulnerabilidades y aprobación de los *workflows* de colaboradores externos |
| R-8 | Copias no inmutables: bucket de la misma cuenta, sin versionado ni vencimiento, con un rol que puede borrar y sobrescribir. Un compromiso del servidor, de una instancia que comparta el rol, del acceso de SSM o de la cuenta destruye o altera todas las copias, sin recuperación; los datos eliminados se conservan sin plazo | Aceptado sin control compensatorio (ADR-0022). **Revisión: 2027-05-05** |
| R-9 | SSM Session Manager, State Manager y la consola serie de EC2 son accesos de `root` fuera de SSH y de `fail2ban` | Aceptado con lo que muestra CloudTrail; la lista completa de identidades se obtiene en la revisión (ADR-0022) |
| R-10 | Rol de instancia compartido con otras instancias, con alcance sobre todo el bucket y un segundo bucket: un compromiso de ITMas llega a datos de otros sistemas, y un compromiso de cualquiera de esas instancias llega a las copias de ITMas | Aceptado por el solicitante, que responde también de esos datos (ADR-0022). **Revisión: 2027-05-05** |

### Riesgos residuales aceptados de las invitaciones por SMTP (SPEC-0008 §14.4, ADR-0023; 2026-11-05 y 2026-11-06)

Rigen solo con `AGENDA_OUTLOOK_TRANSPORT=smtp` y Outlook activo. R-11 es la excepción de la constitución §3.8 (c): si su revisión vence, la aceptación caduca, ITMas deja de enviar solo y la cuenta se bloquea (DEVELOPMENT.md §11.5).

| ID | Riesgo (en SPEC-0008) | Decisión |
|---|---|---|
| R-11 (R-1) | Una identidad de Entra ID **sin MFA, sin acceso condicional y sin límite por IP**: su contraseña envía correo corporativo como la agenda desde cualquier lugar, inicia sesión en el portal, en ITMas (sin permisos) y en aplicaciones sin asignación, lee el directorio y el propio buzón y pide tokens de Graph; sin grupo de exclusión (2026-11-10), puede registrar métodos, que sobreviven a la rotación. Es un blanco visible para *password spraying*, que además puede bloquear la cuenta | Aceptado (2026-11-06) con los controles de DEVELOPMENT.md §11.2; se descartaron OAuth 2.0 y el *relay* por IP. Desde el 2026-11-10, sin revisión periódica de los inicios de sesión: las alertas solo detectan un envío anómalo en volumen o patrón; un inicio de sesión, un envío dirigido de pocos mensajes o una persistencia pasan inadvertidos (SPEC-0008 §19.4; aceptado de nuevo el 2026-11-10, Q-14). **Revisión: 2027-05-05** |
| R-12 (R-2) | La autenticación básica de SMTP sale desactivada por defecto a finales de diciembre de 2026 y se retirará en 2027 (`smtp_basic_auth_disabled`) | Aceptado (2026-11-05); comprobación antes de diciembre y migración antes de la retirada. **Revisión: 2027-05-05** |
| R-13 (R-3) | Publicado significa enviado, no entregado; ITMas no lee rebotes; quien sale del filtro de dominios no recibe la cancelación; alguien cuyo `REQUEST` no se aceptó puede recibir un `CANCEL` | Aceptado (2026-11-05). **Revisión: 2027-05-05** |
| R-14 (R-4) | Dependencia nueva: MailKit/MimeKit | Aceptado (2026-11-05), bajo NuGet Audit. **Revisión: 2027-05-05** |
| R-15 (R-5) | El envío y sus controles dependen de la configuración del tenant (SMTP AUTH en el buzón, valores predeterminados de seguridad desactivados por una decisión previa y ajena a ITMas, ajustes de §11.2) | Aceptado (2026-11-06). Sin revisión periódica (2026-11-10), un cambio que rompa el envío se ve como `smtp_*`, y uno que solo debilite los controles no se detecta (aceptado de nuevo el 2026-11-10, Q-14). **Revisión: 2027-05-05** |

## 9. Reportar una vulnerabilidad

No abras un issue público. Contacta al responsable de seguridad del proyecto por un canal privado con
la descripción, el impacto y los pasos para reproducirla.
