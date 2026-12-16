---
id: SPEC-0012
title: Centro de alertas unificado
type: feature
status: Implemented
owner: jmartinez
created: 2026-12-16
approved-by: jmartinez (2026-12-16)
agents: [architecture, security, backend, database, frontend, testing]
related: [SPEC-0001, SPEC-0011, ADR-0008]
---

# SPEC-0012 — Centro de alertas unificado

> **Convención de este documento.** Lo marcado como **(solicitante)** lo decidió la persona solicitante en la conversación
> de diseño del 2026-12-14 al 2026-12-16. Lo marcado como **(propuesta)** es una decisión de diseño que puede corregirse al
> revisar la spec.

## 1. Objetivo

Que todas las alertas de ITMas lleguen a **un mismo lugar** y que cada persona usuaria se entere ahí de todo lo que requiere
su atención, sin depender de abrir la pantalla de cada módulo.

## 2. Contexto

### 2.1 Origen

SPEC-0011 (escaneos de seguridad) necesita avisar de certificados por vencer, hallazgos nuevos graves y escaneos fallidos.
El solicitante decidió que esos avisos no vayan por correo, sino a un **centro de alertas unificado de ITMas** que reciba
alertas de todos los módulos, y que este centro se implemente **antes** que SPEC-0011 (SPEC-0011 §2.2).

### 2.2 Decisiones de la conversación de diseño (solicitante)

- **Estado personal.** Cada persona revisa las alertas y las **marca como leídas**. Que una persona la lea no la marca como
  leída para las demás.
- **Visibilidad por módulo con políticas.** Las alertas de cada módulo se ven con un permiso propio, que se asigna mediante
  las políticas de SPEC-0001. Por ejemplo, quien tenga el permiso de ver las alertas de los escaneos de seguridad ve esas
  alertas.
- **Alcance.** Solo el centro y las alertas de los escaneos (SPEC-0011 §8.7). Las alertas de la agenda, la auditoría SQL y el
  inventario quedan para specs posteriores de cada módulo.
- **Enfoque A: una sola alerta y las lecturas aparte** (§10.1), con la visibilidad calculada al consultar.
- **Funcionamiento propuesto y aceptado:** campana con el número de alertas sin leer, página con filtros, marcar como
  leídas una o todas, alertas resueltas por su módulo y retención de 180 días.
- **Entrada al centro solo con los permisos por módulo** (opción A, §10.4): sin un permiso de entrada aparte.
- **Volver a avisar.** Si un problema persiste, el módulo puede pedir que su alerta vuelva a avisar: queda otra vez sin leer
  para todas las personas y sube al principio, sin crear una alerta nueva (RF-2a). Los escaneos lo usan solo en lo crítico y
  como mucho una vez por semana (SPEC-0011 §8.7).

### 2.3 Situación actual en ITMas

- Solo existen avisos emergentes (`NotificationService`), sin historial ni bandeja.
- Los permisos se declaran por módulo en el catálogo (`IPermissionDefinitionProvider`) y se evalúan con
  `IPermissionEvaluator` (SPEC-0001, ADR-0008). No hay roles.
- La agenda (vencidas), la auditoría SQL (riesgo, validación) y el inventario (último informe) tienen señales que podrían
  convertirse en alertas más adelante.

## 3. Alcance

- **Incluye:**
  - Modelo de alertas, estado leído por persona y resolución por el módulo que la publicó.
  - Un puerto de aplicación para que los módulos publiquen y resuelvan alertas, con prevención de duplicados.
  - Un registro de **fuentes** de alertas (módulos) con su permiso `alerts.<fuente>.read`.
  - La campana en la barra superior y la página de alertas.
  - Retención y purga.
  - El manual de uso del proceso nuevo.
- **Excluye:**
  - Correo, Teams, notificaciones del navegador u otros canales (solicitante: por ahora no).
  - Alertas de la agenda, la auditoría SQL y el inventario (solicitante: specs posteriores).
  - Asignar una alerta a una persona, comentarla o cerrarla a mano para todo el equipo.
  - Preferencias personales (silenciar fuentes o severidades).
  - Actualización en tiempo real por conexiones persistentes (propuesta: sondeo, §10.3).

## 4. Actores

| Actor | Descripción |
|---|---|
| Persona usuaria | Ve las alertas de las fuentes para las que tiene permiso, las marca como leídas o no leídas. |
| Módulo publicador | Código de la API de un módulo (el primero, SPEC-0011) que publica y resuelve alertas por el puerto. |
| Administración de autorización | Asigna los permisos `alerts.<fuente>.read` mediante políticas (SPEC-0001). |

## 5. Requerimientos

### 5.1 Funcionales

**Publicación**

- **RF-1** Un módulo publica una alerta por el puerto `IAlertPublisher` con: fuente, tipo (identificador estable del
  módulo, por ejemplo `certificate.expiring`), severidad (`Crítica`, `Alta`, `Media`, `Baja`, `Informativa`, la misma escala
  que SPEC-0011), título (máx. 200 caracteres), mensaje (texto plano, máx. 2 000), enlace opcional a una pantalla de ITMas y
  **clave de deduplicación** (máx. 300 caracteres).
- **RF-2** Si ya existe una alerta **sin resolver** de la misma fuente con la misma clave de deduplicación, no se crea otra:
  el puerto devuelve la existente sin cambiarla (propuesta). Ejemplo: "escáner sin contacto" no se repite cada minuto
  mientras dure.
- **RF-2a** **Volver a avisar** (solicitante). Al publicar, el módulo puede indicar un intervalo para volver a avisar. Si ya
  existe la alerta sin resolver y su último aviso es más antiguo que ese intervalo, la alerta:
  - se actualiza con el título, el mensaje, la severidad y el enlace de la nueva publicación (propuesta);
  - registra la fecha del nuevo aviso y suma uno a su número de avisos;
  - vuelve a estar **sin leer para todas las personas** (se borran sus lecturas), así que suma de nuevo en la campana y sube
    al principio de la lista.

  Si el último aviso es más reciente que el intervalo, se comporta como RF-2. Sin intervalo, nunca vuelve a avisar. El módulo
  decide en qué alertas lo usa.
- **RF-3** El módulo puede **resolver** una alerta por su fuente y su clave cuando la condición desaparece (por ejemplo, el
  certificado se renovó). Una alerta resuelta conserva su historial y muestra "Resuelta" con la fecha. Si la condición vuelve
  a darse después, se crea una alerta nueva.
- **RF-4** La publicación y la resolución ocurren en la misma transacción que el cambio del módulo que las origina
  (propuesta): una alerta no existe si el cambio que la causa no se guardó.
- **RF-5** La fuente debe estar registrada (RF-6); publicar con una fuente desconocida es un error de programación (excepción,
  no 4xx).

**Fuentes y permisos**

- **RF-6** Cada módulo que publica alertas registra una **fuente**: clave (`security-scans`), nombre visible ("Escaneos de
  seguridad") y permiso `alerts.<clave>.read`, que se declara en el catálogo de permisos y se asigna con políticas
  (solicitante).
- **RF-7** Este cambio entrega el registro de fuentes sin fuentes reales. La primera fuente, `security-scans`, con el permiso
  `alerts.security-scans.read`, la registra la implementación de SPEC-0011 (propuesta: así el catálogo no anuncia un permiso
  de un módulo que aún no existe).
- **RF-8** Una persona ve solo las alertas de las fuentes cuyo permiso tiene **en el momento de consultar** (enfoque A):
  si recibe el permiso, ve también las alertas anteriores; si lo pierde, deja de verlas en la siguiente consulta.
- **RF-9** El permiso de alertas es independiente del permiso del módulo (propuesta). El enlace de una alerta abre la pantalla
  del módulo, que exige su propio permiso; sin él, la persona ve la alerta completa pero la pantalla le responde "sin acceso".

**Lectura**

- **RF-10** Cada persona marca una alerta como **leída** o de nuevo como **no leída**, y puede marcar como leídas **todas**
  las que ve con los filtros aplicados. El estado es personal (solicitante).
- **RF-11** Abrir el enlace de una alerta desde el centro la marca como leída (propuesta).

**Interfaz**

- **RF-12** La barra superior muestra una **campana** con el número de alertas sin leer y sin resolver que la persona puede
  ver ("99+" a partir de 100). Si la persona no tiene ningún permiso de alertas, la campana no aparece.
- **RF-13** Al pulsar la campana se abre un menú con las 10 alertas sin leer de aviso más reciente (severidad, fuente,
  título, hace cuánto se avisó) y los accesos "Marcar todas como leídas" y "Ver todas".
- **RF-14** La página **Alertas** (`/alerts`) lista las alertas visibles por su último aviso, de la más reciente a la más
  antigua, paginadas, con filtros por fuente, severidad y estado (por defecto `Sin leer`), y las acciones de RF-10. Una alerta
  que volvió a avisar muestra "Avisada N veces" y la fecha de su primer aviso (propuesta). Los estados son:
  - `Sin leer`: sin leer **y** sin resolver, lo mismo que cuenta la campana (propuesta);
  - `Todas`: todas las visibles, leídas o no, resueltas o no;
  - `Resueltas`: solo las resueltas.

  "Marcar todas como leídas" afecta a las que muestran los filtros aplicados, estado incluido.
- **RF-15** El número de la campana se actualiza cada 60 segundos mientras la pestaña está visible, y al instante tras una
  acción de la propia persona (propuesta).

**Retención**

- **RF-16** Una tarea diaria borra las alertas **resueltas** hace más de 180 días (propuesta, configurable) y sus lecturas.
  Las alertas sin resolver no se purgan: una condición que dura sigue en la bandeja hasta que su módulo la resuelva.

### 5.2 No funcionales

- **RNF-1** (Rendimiento) El recuento de no leídas responde en menos de 200 ms con 100 000 alertas y 50 personas (índices
  de §13).
- **RNF-2** (Accesibilidad) La campana tiene etiqueta ARIA con el número ("5 alertas sin leer") y se anuncia con una región
  `aria-live` educada al cambiar. Las severidades usan texto e icono además del color (`status-tone`), con contraste
  WCAG 2.2 AA en ambos temas.
- **RNF-3** (Robustez) Un fallo al consultar el recuento no muestra errores emergentes cada minuto: la campana conserva el
  último valor y reintenta en el siguiente ciclo.

## 6. Reglas de negocio

- **RN-1** Severidad, longitudes y formato de RF-1. El enlace, si existe, es una ruta relativa de ITMas: empieza por `/`, no
  por `//`, sin esquema ni host.
- **RN-2** Como mucho una alerta sin resolver por fuente y clave de deduplicación (índice único parcial).
- **RN-3** Una alerta resuelta no vuelve a estar sin resolver.
- **RN-4** Una persona solo puede leer, marcar o desmarcar alertas que puede ver (RF-8). Una alerta que no puede ver
  responde 404, igual que una inexistente.
- **RN-5** El intervalo para volver a avisar (RF-2a), si se indica, es de al menos 1 hora (propuesta: evita que un error del
  módulo llene la campana). El aviso repetido se aplica de forma atómica: dos publicaciones simultáneas avisan una sola vez.

## 7. Permisos

| Permiso | Concede | Endpoints / pantallas |
|---|---|---|
| `alerts.<fuente>.read` (uno por fuente; el primero, `alerts.security-scans.read`, llega con SPEC-0011) | Ver las alertas de esa fuente y marcarlas como leídas o no leídas. | Todos los de §12.1 (filtrados por fuente); campana y `/alerts` |

No hay permiso de entrada al centro (solicitante, opción A): los endpoints usan la política `AuthenticatedUser` y el caso
de uso filtra por los permisos de fuente (§10.4).

## 8. Comportamiento esperado

### 8.1 Campana y página (boceto aceptado)

```text
[barra superior]                         🔔 5      (no leídas)
┌ Alertas ───────────────────────────────────────────────────┐
│ [Todas ▾] [Solo no leídas ☑]              Marcar todas leídas │
│ ● CRÍTICA  Escaneos · Certificado vencido · app.example.com  │
│            hace 2 h                              [Ver ›] [✓] │
│ ● ALTA     Escaneos · Nuevo hallazgo Nikto · api.example.com │
│ ○ MEDIA    Escaneos · Ejecución fallida · portal.example.com │
└──────────────────────────────────────────────────────────────┘
```

### 8.2 Ciclo de vida de una alerta

```text
Módulo publica ──▶ Sin resolver ──(módulo resuelve)──▶ Resuelta
                     │      ▲                              │
                     │      └─ volver a avisar (RF-2a):    (se sigue viendo hasta la purga)
                     │         sin leer para todas
         por persona:   Sin leer ⇄ Leída
```

La campana cuenta las alertas **sin leer y sin resolver**. Una alerta resuelta que la persona no había leído sale de `Sin leer`
y de la campana, y sigue en `Todas` y `Resueltas` con la etiqueta "Resuelta" (propuesta).

### 8.3 Mensajes (propuesta)

- Sin alertas: "No tienes alertas sin leer."
- Sin permisos de alertas (acceso directo a `/alerts`): "No tienes permiso para ver alertas de ningún módulo."

## 9. Criterios de aceptación

- [x] **CA-1** (RF-1, RN-1) Publicar con un título de 201 caracteres, una severidad inexistente o el enlace
  `https://otro.example.com` falla la validación; con datos válidos se crea la alerta.
- [x] **CA-2** (RF-2, RN-2) Publicar dos veces la misma fuente y clave sin resolver devuelve la misma alerta; también con
  dos publicaciones concurrentes (índice único).
- [x] **CA-3** (RF-3, RN-3) Tras resolver, una nueva publicación con la misma clave crea una alerta nueva.
- [x] **CA-4** (RF-4) Si la transacción del módulo se revierte, la alerta no existe.
- [x] **CA-5** (RF-8) Una persona sin `alerts.test.read` no ve las alertas de la fuente `test`; al recibir el permiso por una
  política, ve también las anteriores; al perderlo, deja de verlas (prueba con una fuente de prueba registrada solo en los
  tests).
- [x] **CA-6** (RF-10, RN-4) Marcar como leída una alerta no la marca para otra persona; marcar una alerta de una fuente sin
  permiso responde 404; "marcar todas" solo afecta a las visibles con los filtros enviados.
- [x] **CA-7** (RF-12, §8.2) El recuento cuenta solo las sin leer y sin resolver de las fuentes permitidas.
- [x] **CA-8** (RF-12, RF-13, RNF-2) La campana no aparece sin permisos de alertas; con alertas muestra el número y su
  etiqueta accesible; el menú lista las 10 más recientes sin leer.
- [x] **CA-9** (RF-14) La página filtra por fuente, severidad y estado, y pagina.
- [x] **CA-10** (RF-15, RNF-3) El sondeo se detiene con la pestaña oculta, se reanuda al volver y un error no muestra avisos.
- [x] **CA-11** (RF-16) La purga borra las alertas resueltas hace más de 180 días y sus lecturas, y conserva las recientes y
  todas las sin resolver, por antiguas que sean.
- [x] **CA-12** (§12.1) Los endpoints responden 401 sin sesión.
- [x] **CA-13** (§17) El manual describe el proceso de consulta de alertas.
- [x] **CA-14** (RF-2a, RN-5) Con una alerta leída por dos personas y un intervalo de 7 días: publicar de nuevo al día 3 no la
  cambia; publicar al día 8 actualiza su contenido, suma un aviso, la deja sin leer para las dos y la pone primera en la lista
  y en el menú de la campana. Dos publicaciones simultáneas al día 8 suman un solo aviso. Un intervalo menor de 1 hora falla
  la validación.

## 10. Análisis arquitectónico

### 10.1 Enfoques considerados

| Enfoque | A favor | En contra | Decisión |
|---|---|---|---|
| **A.** Una sola alerta y las lecturas aparte; visibilidad calculada al consultar | Respeta los permisos vigentes en cada momento, como el resto de ITMas; una escritura por alerta. | El recuento combina permisos y lecturas en la consulta (suficiente para el volumen de ITMas, RNF-1). | **Elegido (solicitante)** |
| **B.** Una copia por persona al crear la alerta | Recuento inmediato. | Los cambios de permisos no se reflejan sin sincronizar las bandejas; escrituras proporcionales al número de personas. | Descartado |

### 10.2 Publicación en el mismo proceso

El puerto `IAlertPublisher` (Application) lo implementa `Infrastructure` con SQL explícito sobre la conexión del mismo `DbContext` del
caso de uso, así que comparte su transacción (RF-4). Sin eventos de dominio ni colas: ITMas es una sola API. Si en el futuro hay
publicadores fuera de la API, se añade un endpoint, sin cambiar el modelo.

**SQL explícito (constitución §5.2).** El deduplicado y el aviso repetido son una sola sentencia `INSERT … ON CONFLICT` sobre el índice
único parcial (con una CTE que modifica datos y borra las lecturas), de modo que son atómicos sin transacción ambiental (RN-2, RN-5,
CA-2, CA-14) y, cuando la hay, se unen a la del módulo (RF-4); EF Core no expresa esto en una sola sentencia. «Marcar todas» es una
única inserción por conjuntos. Todos los valores viajan como parámetros y los únicos fragmentos interpolados son constantes. Hay
precedentes en SPEC-0005 (COPY) y SPEC-0006.

### 10.3 Sondeo en lugar de tiempo real

La campana consulta el recuento cada 60 segundos con la pestaña visible. SignalR o *Server-Sent Events* necesitarían un
canal nuevo a través de nginx y del proxy del host, y un ADR (§2.5), para un beneficio pequeño: las alertas de los escaneos
llegan de noche. Señal para revisarlo: una fuente que necesite avisar en segundos.

### 10.4 Autorización de los endpoints

**Decisión (solicitante): opción A.** Los endpoints son la **bandeja propia** de la persona (sus alertas y su estado de
lectura), así que usan la política `AuthenticatedUser` (constitución §3.3). No conceden nada por estar autenticado (§3.4): el
caso de uso evalúa con `IPermissionEvaluator` cada permiso `alerts.<fuente>.read` registrado y solo devuelve, cuenta o
modifica alertas de esas fuentes. Sin ningún permiso de fuente, la persona recibe listas vacías y un recuento de cero.

Opción descartada: un permiso de entrada `alerts.read` además de los de fuente. Encaja en §3.3 sin interpretación, pero
obliga a conceder dos permisos para ver algo y, si falta uno, el centro aparece vacío sin explicación.

La revisión de `security` del plan confirma esta lectura de §3.3. Si la rechazara, se detiene la implementación y se plantea
una enmienda PATCH que aclare §3.3, sin cambiar el diseño.

### 10.5 ¿Requiere ADR?

No (propuesta): no hay librerías, servicios ni patrones transversales nuevos, y el puerto sigue Clean Architecture.

## 11. Cambios de frontend

- `layout/`: componente de la campana en la barra superior (`mat-icon-button` con `matBadge` y `mat-menu`), visible solo si
  la sesión tiene algún permiso `alerts.*.read`. El servicio de recuento vive en `core/` o en `features/alerts/data/` con un
  punto de extensión consumido por `layout/` sin que `layout` dependa de `features` (a resolver en el plan respetando las
  reglas de dependencia de ARCHITECTURE.md §2).
- `features/alerts/`: ruta perezosa `/alerts` con `authGuard`; tabla o lista Material con filtros (`mat-select`,
  `mat-button-toggle`), paginador, acciones de leer y no leer, "Marcar todas como leídas" y enlace "Ver".
- Severidades con `shared/models/status-tone.ts` y etiqueta de texto; estados de carga, vacío y error; solo CSS de layout.

## 12. Cambios de backend

### 12.1 Endpoints

| Método | Ruta | Autorización | Request | Response | Errores |
|---|---|---|---|---|---|
| GET | `/api/v1/alerts` | `AuthenticatedUser` + filtro por fuente | `source`, `severity`, `state` (`unread`, `all`, `resolved`), `page`, `pageSize` (máx. 100) | página de alertas con `read` y `resolvedAt` | 400, 401 |
| GET | `/api/v1/alerts/unread-count` | ídem | — | `{ count }` | 401 |
| GET | `/api/v1/alerts/sources` | ídem | — | fuentes que la persona puede ver (clave y nombre) | 401 |
| PUT | `/api/v1/alerts/{id}/read` | ídem | — | 204 | 401, 404 |
| DELETE | `/api/v1/alerts/{id}/read` | ídem | — | 204 | 401, 404 |
| POST | `/api/v1/alerts/read-all` | ídem | `source`, `severity`, `state` opcionales | `{ marked }` | 400, 401 |

Casos de uso en `Application/Alerts/`; dominio `Domain/Alerts/` (`Alert`, `AlertSeverity`, `AlertRead`, reglas RN-1 a RN-3
y RN-5); puerto `IAlertPublisher` y registro `IAlertSourceDefinition` en `Application`; purga como `BackgroundService` en
`Api`, como las existentes.

El puerto ofrece publicar (con el intervalo opcional para volver a avisar de RF-2a) y resolver por fuente y clave de
deduplicación. Devuelve la alerta y si se creó, se volvió a avisar o ya existía, para que el módulo lo registre en su log.

### 12.2 Configuración

| Variable (`.env`) | Clave | Por defecto |
|---|---|---|
| `ALERTS_RETENTION_DAYS` | `Alerts__RetentionDays` | 180 |

## 13. Cambios de base de datos

- `alerts`: `id`, `source`, `type`, `severity`, `title`, `message`, `link`, `dedup_key`, `created_at`, `notified_at`
  (último aviso; al crear, igual a `created_at`), `notify_count` (1 al crear), `resolved_at`.
  Índices: único parcial `(source, dedup_key) WHERE resolved_at IS NULL`; `(source, notified_at DESC)` para listas y menú;
  `(resolved_at) WHERE resolved_at IS NOT NULL` para la purga.
- `alert_reads`: `alert_id` (FK con borrado en cascada), `user_id` (FK a usuarios), `read_at`; clave primaria
  `(alert_id, user_id)`.
- Migración nueva y reversible. La API necesita `SELECT`, `INSERT`, `UPDATE` y `DELETE` sobre ambas tablas, sin DDL.

## 14. Consideraciones de seguridad

| Amenaza | Control |
|---|---|
| **I** Una persona ve alertas de un módulo al que no tiene acceso (las de escaneos revelan debilidades) | Permiso por fuente evaluado en cada consulta (RF-8); 404 para alertas no visibles (RN-4); el recuento también filtra. |
| **T** Texto de la alerta con marcado o enlaces maliciosos (por ejemplo, datos que vienen de un servidor escaneado) | Texto plano, interpolado por Angular (sin `innerHTML`); enlace solo relativo y validado (RN-1). |
| **E** Escalada por "marcar todas" o IDs ajenos | El caso de uso solo modifica lecturas propias de alertas visibles. |
| **D** El sondeo de muchas pestañas sobrecarga la API | 60 s, solo con la pestaña visible, consulta indexada (RNF-1); el límite global por IP existente sigue aplicando. |
| **D** Un módulo con un fallo vuelve a avisar sin parar y la campana deja de ser útil | Intervalo mínimo de 1 hora y aviso repetido atómico (RN-5); solo los módulos publican, no hay endpoint de publicación. |
| **R** | Las lecturas no se auditan en `audit_events` (estado personal, sin efecto sobre otros); la publicación queda en el log estructurado con fuente, tipo y clave, sin el mensaje. |

Datos personales: solo el identificador de la persona en `alert_reads`; se borra con la purga.

## 15. Pruebas

| Criterio | Tipo | Prueba |
|---|---|---|
| CA-1, CA-3, CA-14 (intervalo) | unit (dominio) | validación y ciclo de vida de `Alert` |
| CA-2, CA-4 a CA-7, CA-11, CA-12, CA-14 | integration (HTTP + PostgreSQL) | `AlertsEndpointsTests`, `AlertPublisherTests` (con una fuente de prueba y reloj controlado), purga |
| CA-8 a CA-10 | frontend | campana, página, servicio de sondeo |
| CA-13 | verificación documentada | revisión del manual |

## 16. Plan de implementación (resumen)

| # | Tarea | Agente | Archivos |
|---|---|---|---|
| 1 | Dominio de alertas | backend | `Itmas3.Domain/Alerts/**` |
| 2 | Persistencia y migración | database (backend, security) | `Itmas3.Infrastructure/Persistence/**` |
| 3 | Puerto, registro de fuentes, casos de uso, endpoints, purga | backend (security) | `Itmas3.Application/Alerts/**`, `Itmas3.Infrastructure/**`, `Itmas3.Api/**` |
| 4 | Campana y página | frontend | `frontend/src/app/layout/**`, `frontend/src/app/features/alerts/**` |
| 5 | Manual, README, ARCHITECTURE, `.env.example` | architecture | documentación |

## 17. Manual de uso

| Proceso (`id`) | Acción | Permiso | Pantallas (`routes`) |
|---|---|---|---|
| `consultar-alertas` | nuevo | `alerts.<fuente>.read` | campana, `/alerts` |

Explica qué es una alerta, cómo se reciben según los permisos (políticas), leer y no leer, alertas resueltas y retención.
SPEC-0011 añadirá al manual qué alertas produce el módulo de escaneos.

## 18. Trazabilidad (al implementar)

- **Commits/PRs:** rama `spec-0012-alert-center`, commits `SPEC-0012: …` (2026-12-16); los hallazgos de las revisiones, en
  `SPEC-0012: address the role reviews` (`1de4f94`).
- **Archivos principales:** `Alerts/**` en `Domain`, `Application`, `Infrastructure` y `Api`; migraciones `AddAlertCenter` y
  `AddAlertSeverityCheck`; `frontend/src/app/core/alerts/**`, `frontend/src/app/features/alerts/**`,
  `frontend/src/app/layout/alert-bell/**`.
- **Revisiones (2026-12-16):** `architecture`, `security`, `database` con `backend`, `frontend` y `testing`. `security` aceptó la
  lectura del §10.4 de los apartados 3.3 y 3.4 de la constitución, por lo que no hay enmienda PATCH. Los hallazgos se resolvieron en
  `1de4f94`.
- **Manual de uso actualizado:** proceso `consultar-alertas` (§17).

Rutas abreviadas: `UT` = `backend/tests/Itmas3.UnitTests`, `IT` = `backend/tests/Itmas3.IntegrationTests/Api/Alerts`,
`FE` = `frontend/src/app`.

| Criterio | Pruebas principales |
|---|---|
| CA-1 | `UT/Domain/Alerts/AlertContentTests.cs` (`CA01_a_valid_alert_is_created`, `CA01_a_link_outside_itmas_is_rejected`, `CA01_a_title_of_201_characters_is_rejected`, `CA01_an_undefined_severity_is_rejected`, `A_properly_encoded_link_is_accepted`); `UT/Domain/Alerts/AlertRulesTests.cs` (`A_dedup_key_of_301_characters_is_rejected`) |
| CA-2 | `IT/AlertPublisherTests.cs` (`CA02_publishing_twice_returns_the_same_alert`, `CA02_concurrent_publications_create_one_alert`) |
| CA-3 | `IT/AlertPublisherTests.cs` (`CA03_after_resolving_the_same_key_creates_a_new_alert`); `FE/features/alerts/alerts-page.spec.ts` |
| CA-4 | `IT/AlertPublisherTests.cs` (`CA04_a_rolled_back_transaction_leaves_no_alert`) |
| CA-5 | `IT/AlertsEndpointsTests.cs` (`CA05_visibility_follows_the_permission_at_query_time`); `UT/Application/Alerts/AlertSourceTests.cs` |
| CA-6 | `IT/AlertsEndpointsTests.cs` (`CA06_reading_is_personal_and_invisible_alerts_are_404`, `CA06_marking_as_unread_is_idempotent`); `FE/features/alerts/alerts-page.spec.ts` (`CA-6: mark all read sends the current filters`) |
| CA-7 | `IT/AlertsEndpointsTests.cs` (`CA07_the_count_has_only_unread_and_unresolved_alerts_of_allowed_sources`) |
| CA-8 | `FE/layout/alert-bell/alert-bell.spec.ts` (`CA-8: …`); `FE/core/alerts/alert-format.spec.ts` |
| CA-9 | `IT/AlertsEndpointsTests.cs` (`CA09_filters_and_pages`, `Invalid_query_is_400`); `FE/features/alerts/alerts-page.spec.ts` (`CA-9: …`) |
| CA-10 | `FE/core/alerts/alert-inbox.spec.ts` (`CA-10: …`, incluida la reintentada de las fuentes tras un fallo); `FE/core/interceptors/silent-errors.spec.ts` |
| CA-11 | `IT/AlertsPurgeTests.cs` (`CA11_purge_deletes_only_alerts_resolved_over_180_days_ago`) |
| CA-12 | `IT/AlertsAuthorizationTests.cs` (`CA12_every_endpoint_answers_401_without_session`) |
| CA-13 | `FE/features/manual/manual-consistency.spec.ts` (estructura); el contenido se revisó a mano |
| CA-14 | `UT/Domain/Alerts/AlertRulesTests.cs` (`CA14_an_interval_under_one_hour_is_rejected`); `IT/AlertPublisherTests.cs` (`CA14_renotify_respects_the_interval`, `CA14_without_an_interval_a_later_publication_never_renotifies`, `CA14_concurrent_renotifications_count_once`); `IT/AlertsEndpointsTests.cs` (`CA14_a_renotified_alert_comes_first_and_unread_again`); `FE/features/alerts/alerts-page.spec.ts` (`CA-14: …`) |
| RNF-1 | `IT/AlertsPerformanceTests.cs` (`RNF1_the_unread_count_answers_within_the_budget_with_100000_alerts`, con la mediana) |
| RNF-2 | `FE/layout/alert-bell/alert-bell.spec.ts` (etiqueta accesible, región `aria-live`); `FE/shared/models/alert-severity.spec.ts` (`labels, tones and icons of the five severities`); contraste y lector de pantalla, sin automatizar (ver abajo) |
| RNF-3 | las de CA-10 |

Otras pruebas añadidas al resolver las revisiones: `A_properly_encoded_link_is_accepted` (UT), `Resolving_an_unregistered_source_is_a_programming_error`
(IT, `AlertPublisherTests`), `linkTree falls back to /alerts when the link has a malformed escape` y `relativeTime treats a future instant
(clock skew) as just now` (`alert-format.spec.ts`), `retries the sources after a failure…` (`alert-inbox.spec.ts`) y `reloads the list and the
count when an action fails, e.g. the alert is gone (404)` (`alerts-page.spec.ts`).

**Comprobación en la aplicación (2026-12-16),** con `docker compose up --build`:

- Las migraciones `AddAlertCenter` y `AddAlertSeverityCheck` se aplicaron y la API arrancó sin ninguna fuente de alertas.
- Los endpoints responden `401` sin sesión.
- Con una sesión iniciada, la campana no aparece; `/alerts` muestra "No tienes permiso para ver alertas de ningún módulo."; `sources`
  devuelve `[]` y `unread-count`, `0`; sin errores en la consola. El proceso `consultar-alertas` del manual se muestra bien.

**Lo que no se pudo ver en pantalla** y solo cubren las pruebas: la campana, su menú y la lista con datos, porque aún no existe una fuente
real (llega con SPEC-0011); y el contraste del RNF-2 en ambos temas, el anuncio real del lector de pantalla y los 360 px con datos. Se
comprobarán en pantalla cuando SPEC-0011 registre `security-scans`.

**Aplazado a SPEC-0011,** antes de registrar la primera fuente real:

- Rechazar caracteres de formato Unicode y bidireccionales en el título y el mensaje (seguridad, M-2).
- La carrera del `SELECT` de la ruta `Unchanged` cuando no hay transacción del entorno.
- El temporizador de reintento de la bandeja, que puede quedar huérfano.
- Detalles de accesibilidad del menú de la campana: el foco al cargar de forma asíncrona y el mensaje de vacío dentro de `role=menu`.

## 19. Preguntas abiertas

- Ninguna por ahora.
