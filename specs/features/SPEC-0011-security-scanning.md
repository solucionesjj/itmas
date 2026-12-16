---
id: SPEC-0011
title: Escaneos de seguridad programados de aplicaciones expuestas a Internet
type: feature
status: Approved
owner: jmartinez
created: 2026-12-14
approved-by: jmartinez (2026-12-15)
agents: [architecture, security, backend, database, frontend, testing]
related: [ADR-0009, ADR-0018, ADR-0019, SPEC-0001, SPEC-0006, SPEC-0009, SPEC-0012]
---

# SPEC-0011 — Escaneos de seguridad programados de aplicaciones expuestas a Internet

> **Convención de este documento.** Lo marcado como **(solicitante)** lo decidió la persona solicitante en la conversación
> de diseño del 2026-12-14. Lo marcado como **(propuesta)** es una decisión de diseño que puede corregirse al revisar la spec.

## 1. Objetivo

Que la organización vigile de forma continua la **superficie de ataque HTTP/SSL/TLS** de sus aplicaciones visibles desde
Internet: ITMas escanea cada aplicación registrada con una programación recurrente y muestra, en un informe por ejecución, qué
está mal o se puede mejorar en su certificado, su configuración TLS, sus cabeceras de seguridad, sus vulnerabilidades web
(Nikto) y sus puertos abiertos (Nmap).

## 2. Contexto

### 2.1 Definición original (solicitante)

Un módulo que realiza escaneos de seguridad. La persona administradora registra una aplicación (una URL como
`https://app.example.com/ruta`) y el sistema:

1. Revisa el **certificado**: si es válido y cuánto falta para su vencimiento; en rojo o en alerta si queda menos de un mes.
2. Revisa la **configuración SSL/TLS**, de forma similar a SSL Labs (`ssllabs.com/ssltest`).
3. Revisa las **cabeceras de seguridad**, de forma similar a `securityheaders.com`.
4. Ejecuta **Nikto** para encontrar vulnerabilidades en la aplicación.
5. Ejecuta **Nmap** para determinar qué puertos tiene abiertos el servidor.

### 2.2 Decisiones de la conversación de diseño (solicitante, 2026-12-14)

- **Propiedad y autorización.** Por ahora todos los dominios y aplicaciones pertenecen a la organización dueña de ITMas. Aun
  así, al registrar un objetivo se DEBE dar un **consentimiento** expreso de que se cuenta con autorización para escanearlo.
- **Escaneos programados, no al vuelo.** Cada objetivo se escanea a una hora y con una frecuencia, por ejemplo "todos los
  viernes a las 8 pm" o "los jueves a las 8 pm cada 15 días".
- **Intensidad completa.** En los servidores escaneados se pondrá en lista blanca el origen de los escaneos, así que Nmap y
  Nikto pueden ejecutarse con la intensidad necesaria.
- **Para qué sirve.** Escanear la superficie de ataque de toda la red de la organización.
- **Alcance de los objetivos.** Solo equipos visibles desde Internet. Por ahora los objetivos son **dominios y aplicaciones
  (URL)**, no IPs ni rangos, porque el foco son los problemas HTTP/SSL/TLS.
- **El informe señala lo que está mal o se puede mejorar**: hallazgos con severidad y recomendación, nota por sección y
  comparación con la ejecución anterior (aprobado sobre el boceto del §8.4).
- **Alertas.** Por ahora sin correo: las alertas irán a un **centro de alertas unificado de ITMas** que reciba avisos de todos
  los módulos, no solo de los escaneos. Ese centro es una spec aparte (SPEC-0012), que se diseña después de esta y se
  **implementa antes**. Esta spec define qué alertas produce (§8.7).
- **Enfoque de construcción: escáner como agente interno sin acceso a la base de datos** (§10.1, enfoque B).
- **Balanceadores con WAF.** Las aplicaciones suelen estar detrás de un balanceador de carga de AWS con WAF, que es
  infraestructura propia: se autoriza la IP del escáner en el WAF para que lo deje pasar, porque el objetivo es evaluar que esa
  infraestructura cumpla los requisitos de seguridad. Basta con escanear **una** de las IP del balanceador: las demás darían el
  mismo resultado.
- **Riesgo de escanear desde la IP de producción: aceptado**, porque la organización es dueña de la infraestructura evaluada.
- **Cola propia, un escaneo activo a la vez.** Sin sistemas de colas especializados: si varios escaneos coinciden en fecha y
  hora, esperan su turno en la cola.
- **Imagen pública del escáner en GHCR**, con los avisos de licencia de sus herramientas (de acuerdo con la recomendación).

### 2.3 Situación actual en ITMas

- La API (contenedor *chiseled*, sin herramientas, `cap_drop: [ALL]`) está en las redes `edge` (con salida a Internet) y
  `data` (interna). No puede ejecutar Nmap, Nikto ni testssl.sh.
- Ya existe un cliente no humano de la API: el agente de inventario, que se autentica con una credencial propia (ADR-0009),
  envía hechos y deja que la API los valide y los evalúe. Este módulo repite ese patrón dentro del servidor.
- Ya hay tareas periódicas en la API (`BackgroundService`: purga del inventario, mantenimiento de la auditoría SQL).
- La agenda (SPEC-0006) tiene un modelo de recurrencia y una zona horaria de la organización (`Agenda__TimeZone`).
- Producción es un único servidor EC2 (SPEC-0009) con IP pública fija: todos los escaneos saldrán desde esa IP.

## 3. Alcance

- **Incluye:**
  - Registro de objetivos (URL de una aplicación) con consentimiento de autorización auditado.
  - Programación recurrente por objetivo (semanal cada N semanas o mensual, a una hora local).
  - Un servicio nuevo, `scanner`, que ejecuta las cinco comprobaciones y devuelve los resultados a la API.
  - Evaluación de los resultados en ITMas: hallazgos con severidad y recomendación, nota por sección, y comparación con la
    ejecución anterior.
  - Pantallas de objetivos, programación, historial e informe de cada ejecución.
  - La definición de las alertas que el módulo publicará en el centro de alertas (SPEC-0012).
  - La enmienda de la constitución y el ADR que el servicio nuevo necesita (§10.6).
  - El manual de uso de los procesos nuevos.
- **Excluye:**
  - Objetivos por IP, rangos de IPs o servicios no HTTP (decisión del solicitante; posible evolución).
  - Escaneos a demanda ("ejecutar ahora"): solo se ejecuta lo programado (solicitante).
  - Avisos por correo u otros canales (solicitante: van al centro de alertas, SPEC-0012).
  - Escaneo UDP, scripts NSE de Nmap más allá de la detección de versiones, pruebas autenticadas y explotación.
  - Usar los servicios en línea de SSL Labs o securityheaders.com (exigen registro o pago y envían los dominios a terceros).
  - Marcar hallazgos como falso positivo o riesgo aceptado (propuesta: la comparación con la ejecución anterior y los
    puertos esperados contienen el ruido en la v1; ver P-3).
  - Varios escáneres en paralelo o en otras ubicaciones.

## 4. Actores

| Actor | Descripción |
|---|---|
| Persona administradora de escaneos | Registra objetivos, da el consentimiento, define la programación y consulta los informes (`security-scans.targets.manage`). |
| Persona lectora | Consulta objetivos, historial e informes (`security-scans.read`). |
| Escáner (`scanner`) | Servicio interno no humano. Pide trabajos a la API, ejecuta las herramientas y devuelve hechos. Sin permisos de usuario ni acceso a la base de datos. |
| Planificador (API) | Tarea periódica de la API que crea las ejecuciones cuando toca y marca las vencidas. |
| Servidor escaneado | Aplicación de la organización, con el origen de los escaneos en lista blanca. |

## 5. Requerimientos

### 5.1 Funcionales

**Objetivos y consentimiento**

- **RF-1** Una persona con `security-scans.targets.manage` registra un objetivo con:
  - **URL** absoluta `https` o `http`, con nombre de dominio (no IP literal), puerto opcional y ruta opcional;
  - **nombre** descriptivo (1 a 100 caracteres);
  - **puertos esperados** (lista de puertos TCP; por defecto `80, 443`; propuesta, §6 RN-9);
  - **programación** (RF-5);
  - **consentimiento** (RF-2).
- **RF-2** El consentimiento es una casilla obligatoria con un texto versionado (propuesta de texto en §8.2). Sin ella el
  objetivo no se crea (422). ITMas guarda, de forma **inmutable**: la persona, la fecha y hora, la IP de origen, la versión
  del texto y la URL consentida. Se registra en `audit_events`.
- **RF-3** Cambiar el **dominio o el puerto** de la URL de un objetivo exige un consentimiento nuevo (propuesta). Cambiar el
  nombre, la ruta, los puertos esperados o la programación no lo exige. Todos los cambios se auditan.
- **RF-4** Un objetivo puede **pausarse** y **reanudarse**, y **retirarse**. Retirar conserva su historial (sin borrado físico
  hasta la retención, RNF-5). Un objetivo pausado o retirado no genera ejecuciones; si tiene una ejecución en curso, termina.
- **RF-4a** (propuesta) Si se configura `SecurityScans__AllowedDomains` (lista de dominios separados por `;`), solo se admiten
  URL cuyo host sea uno de esos dominios o un subdominio suyo. Vacío: se admite cualquier dominio. Es una salvaguarda contra
  errores de escritura que no sustituye al consentimiento.

**Programación**

- **RF-5** Tipos de programación (solicitante: "todos los viernes a las 8 pm", "jueves cada 15 días"):
  - **Semanal** (la semana empieza el lunes, como en la agenda): cada N semanas (1 a 12), en uno o más días de la semana, a una hora `HH:mm`. La semana de referencia la fija
    una **fecha de inicio**: con N = 2, se ejecuta en las semanas pares contadas desde ella.
  - **Mensual** (propuesta): un día del mes (1 a 28) o el n-ésimo día de la semana (1.º a 4.º), a una hora `HH:mm`.
  - Las programaciones **no tienen fin**: duran mientras el objetivo esté activo.
- **RF-6** Las horas son locales de la zona de la organización (la misma de la agenda, `Agenda__TimeZone`). "20:00" sigue
  siendo "20:00" aunque cambie el desfase UTC; una hora inexistente pasa a la siguiente válida (mismo criterio que SPEC-0006).
- **RF-7** La pantalla muestra la **próxima ejecución** de cada objetivo.

**Ejecución**

- **RF-8** Un planificador de la API crea una **ejecución** en estado `En cola` cuando llega su hora. La cola es propia, en
  PostgreSQL, sin sistemas de colas especializados (solicitante). Si al llegar la hora el mismo objetivo ya tiene una ejecución
  `En cola` o `En curso`, no se crea otra y se registra como `Omitida` con el motivo; así la cola tiene como mucho una
  ejecución por objetivo.
- **RF-8a** (propuesta) Si la API estuvo detenida a la hora programada, al arrancar encola una ejecución por cada objetivo
  que perdió su hora (solo la más reciente; las anteriores perdidas se registran como `Omitida`).
- **RF-9** Solo hay **un escaneo activo a la vez** (solicitante). El escáner pide trabajo a la API; recibe la ejecución
  `En cola` con la hora programada más antigua (a igualdad, la creada antes) y la API la marca `En curso` con un
  **arrendamiento** (propuesta: 15 minutos, renovable con latidos). Las demás esperan su turno sin límite de tiempo: la hora
  programada es "a partir de", no una ventana. La pantalla muestra la posición en la cola de cada ejecución pendiente.
- **RF-10** Antes de escanear, el escáner resuelve el dominio **una sola vez** y valida que la IP es **pública** (§14.3). Si
  resuelve a una dirección privada, de loopback, *link-local*, CGNAT, multicast, reservada, o a la de metadatos de la nube,
  la ejecución termina `Fallida` con el motivo "El dominio no resuelve a una IP pública" y no se envía ningún paquete al
  destino. Todas las herramientas se fijan a esa IP (Nmap a la IP; testssl.sh con `--ip`; Nikto con la IP y `-vhost` con el
  dominio; las peticiones HTTP propias con la IP y el `Host`/SNI del dominio). Si el dominio resuelve a varias IP (por ejemplo, las de un
  balanceador), se escanea **solo la primera IPv4 pública**, que se guarda en la ejecución (solicitante: las demás darían el
  mismo resultado).
- **RF-11** Comprobaciones, cada una con un tiempo máximo (propuesta, ajustable por configuración):

  | Sección | Herramienta | Qué recoge | Tiempo máximo |
  |---|---|---|---|
  | Certificado | .NET (propio) | Cadena, emisor, sujeto y SAN, validez, días restantes, coincidencia del nombre, confianza en el almacén del sistema, algoritmo de firma, tipo y tamaño de clave, autofirmado. | 1 min |
  | TLS | testssl.sh | Protocolos, cifrados, preferencia del servidor, *forward secrecy*, vulnerabilidades conocidas (Heartbleed, ROBOT, POODLE, etc.), HSTS, OCSP *stapling*, y la **nota** según la guía de calificación de SSL Labs. | 30 min |
  | Cabeceras | .NET (propio) | Respuesta de la URL (siguiendo hasta 5 redirecciones dentro del mismo dominio registrable): cabeceras de seguridad, de revelación de información y atributos de las cookies; y si `http://` en el puerto 80 redirige a `https://`. | 1 min |
  | Nikto | Nikto | Hallazgos de Nikto contra la URL, con intensidad completa (todas las pruebas, sin evasión). | 2 h |
  | Puertos | Nmap | Todos los puertos TCP (1–65535) con escaneo de conexión (`-sT`) y detección de versiones (`-sV`). Sin UDP ni scripts NSE adicionales. | 90 min |

  Las secciones se ejecutan en el orden de la tabla. Cada sección se envía a la API **al terminar** (RF-12), para que el fallo
  de una no pierda las demás.
- **RF-12** Por sección, el escáner envía **hechos normalizados** (contrato `security-scan v1`, §12.2) y la salida original de
  la herramienta (comprimida, con un máximo de 5 MB; propuesta). La API valida el contrato, **evalúa** los hechos con las
  reglas del dominio (§8.5) y guarda los hallazgos y la nota.
- **RF-13** Estado final de la ejecución:
  - `Completada`: las cinco secciones terminaron.
  - `Parcial`: alguna sección falló o agotó su tiempo, y al menos una terminó. Se indica cuál y por qué.
  - `Fallida`: no terminó ninguna sección, falló la validación de la IP (RF-10) o venció el arrendamiento sin latidos (RF-9).
  - `Omitida`: no llegó a encolarse porque el objetivo ya tenía una pendiente o en curso (RF-8), o se perdió con la API
    detenida (RF-8a).

**Informe**

- **RF-14** Cada hallazgo tiene: sección, **severidad** (`Crítica`, `Alta`, `Media`, `Baja`, `Informativa`), título, detalle
  (qué se encontró y por qué importa), **recomendación** concreta y evidencia (por ejemplo, el valor de la cabecera o el
  puerto y el servicio).
- **RF-15** Cada sección tiene una **nota** (§8.5): Certificado (`Válido`, `Por vencer`, `No válido`), TLS (A+ a F, o T si
  falla la confianza, tomada de testssl.sh), Cabeceras (A+ a F, propia), Nikto y Puertos (resumen por severidad, sin letra).
- **RF-16** Cada hallazgo se compara con la **ejecución anterior que tenga esa sección completada**, mediante una huella
  estable (sección + regla + clave, por ejemplo puerto o nombre de cabecera): `Nuevo`, `Persiste` o `Resuelto` (los
  resueltos se listan aparte).
- **RF-17** El listado de objetivos muestra, para cada uno: nombre, URL, estado (activo, pausado), próxima ejecución, la
  última ejecución con su estado, los días que le quedan al certificado (**en rojo si son 30 o menos**, solicitante), las
  notas de TLS y cabeceras, y el número de hallazgos por severidad. Se ordena por defecto por el peor estado.
- **RF-18** El informe de una ejecución muestra el resumen, las cinco secciones con sus hallazgos y la comparación, y permite
  **descargar la salida original** de cada herramienta.
- **RF-19** El módulo muestra la **IP pública desde la que salen los escaneos** (`SecurityScans__EgressIp`, valor público
  configurado), para que quien configure la lista blanca en los destinos sepa qué autorizar (propuesta del diseño aprobada).

**Alertas** (se conectan cuando exista SPEC-0012)

- **RF-20** El módulo publica las alertas del §8.7 en el centro de alertas a través del puerto que defina SPEC-0012. Esta
  spec **depende de SPEC-0012**: se implementa después de ella (solicitante, §2.2), así que las alertas entran en esta entrega.
  El módulo recuerda qué umbrales de vencimiento del certificado ya avisó por objetivo y certificado, para no repetirlos.

### 5.2 No funcionales

- **RNF-1** (Aislamiento) El escáner no tiene credenciales de la base de datos ni está en la red `data` ni en `edge`. Solo
  alcanza la API por una red interna propia y sale a Internet por otra.
- **RNF-2** (Carga) Una ejecución a la vez (solicitante). Una ejecución puede tardar hasta unas 4 horas, así que varios
  objetivos a la misma hora se escanean uno detrás de otro durante la noche. Señal para revisar la capacidad (evolución, sin
  cambio de contrato): ejecuciones que esperan en la cola más de 24 horas, o `Omitidas` por tener aún pendiente la anterior.
- **RNF-3** (Robustez) Las herramientas se ejecutan con ruta absoluta, sin *shell*, con argumentos fijos más el destino
  validado, y con tiempo máximo; al vencer se termina el proceso y sus hijos.
- **RNF-4** (Accesibilidad) Las severidades se distinguen por texto e icono, no solo por color (WCAG 2.2 AA, constitución §6.4),
  con los tonos de estado existentes (`status-tone`).
- **RNF-5** (Retención, propuesta) Ejecuciones y hallazgos: 365 días. Salida original de las herramientas: 90 días. Los
  consentimientos no se borran mientras exista el objetivo o sus ejecuciones.
- **RNF-6** (Observabilidad) El escáner registra inicio, fin, duración y estado de cada sección, sin cabeceras ni cuerpos de las
  respuestas. La API expone en el módulo la hora del último contacto del escáner ("escáner sin contacto desde …").

## 6. Reglas de negocio

- **RN-1** No existe un objetivo sin consentimiento vigente (RF-2, RF-3).
- **RN-2** La URL tiene esquema `https` o `http`, host con nombre de dominio válido (no IP literal, no `localhost`, no nombres
  sin punto), puerto 1–65535, sin credenciales (`user:pass@`) ni fragmento. Máximo 2 048 caracteres.
- **RN-3** Dos objetivos activos no pueden tener la misma URL normalizada.
- **RN-4** Si `SecurityScans__AllowedDomains` está configurado, el host pertenece a uno de esos dominios (RF-4a).
- **RN-5** La programación cumple RF-5: N entre 1 y 12, al menos un día de la semana en las semanales, día 1–28 o n-ésimo 1–4 en
  las mensuales, hora válida.
- **RN-6** Una ejecución solo pasa por `En cola → En curso → (Completada | Parcial | Fallida)`, o se crea directamente como `Omitida` (RF-8, RF-8a).
- **RN-7** Solo el escáner que tiene el arrendamiento puede enviar resultados de esa ejecución, y solo mientras está `En curso`.
- **RN-8** La severidad la calcula ITMas con sus reglas (§8.5); el escáner no la decide.
- **RN-9** Un puerto abierto que no está en los puertos esperados del objetivo es un hallazgo (`Media`; `Alta` si es de un
  servicio de administración o de datos de la lista del §8.5).
- **RN-10** El certificado vencido, no válido o que no coincide con el dominio es `Crítica`; con 30 días o menos para vencer,
  `Alta` (solicitante: "en rojo o en alerta si le queda menos de un mes").

Las violaciones de RN-1 a RN-5 devuelven 422 con Problem Details.

## 7. Permisos

| Permiso | Concede | Endpoints / pantallas |
|---|---|---|
| `security-scans.read` | Ver objetivos, programaciones, consentimientos, ejecuciones, informes y salidas originales, y la IP de origen. | `GET` de §12.1; `/security-scans/**` |
| `security-scans.targets.manage` | Crear, editar, pausar, reanudar y retirar objetivos y dar el consentimiento. Requiere también `security-scans.read` para ver las pantallas. | `POST`/`PUT`/`DELETE` de objetivos; formularios de alta y edición |

El escáner **no** tiene permisos: se autoriza con la política `ScannerService` (§10.6), solo en los endpoints `/api/v1/scanner/*`.

## 8. Comportamiento esperado

### 8.1 Alta de un objetivo

1. Escaneos de seguridad → **Nuevo objetivo**.
2. URL, nombre, puertos esperados (por defecto 80 y 443) y programación (semanal o mensual; días, cada N semanas, hora;
   fecha de inicio). El formulario muestra la próxima ejecución calculada.
3. Aviso informativo: "Los escaneos salen desde la IP **x.x.x.x**. Ponla en lista blanca en el firewall o WAF del destino antes
   de la primera ejecución." (RF-19).
4. Casilla de consentimiento (§8.2). **Guardar** queda deshabilitado hasta marcarla (la API también lo exige).

### 8.2 Texto del consentimiento (propuesta, versión 1)

> Confirmo que la organización es propietaria de este dominio y de la aplicación indicada, o que cuenta con autorización
> expresa y vigente de su propietario, para someterlos a escaneos de seguridad automatizados y recurrentes. Entiendo que estos
> escaneos generan tráfico intenso, pueden disparar alertas o bloqueos en sus sistemas de protección y no deben dirigirse a
> sistemas de terceros sin autorización.

### 8.3 Ejecución programada

```text
Planificador (API, cada minuto)          Escáner                                   API
  ¿toca algún objetivo? ── crea ejecución "En cola"
                                         POST /scanner/jobs/lease ───────────────▶ la más antigua → "En curso" + arrendamiento
                                         resuelve el dominio, valida IP pública
                                         Certificado ── POST …/sections/certificate ▶ valida, evalúa reglas, guarda hallazgos
                                         TLS (testssl.sh) ── POST …/sections/tls ──▶ …
                                         Cabeceras ── POST …/sections/headers ─────▶ …
                                         Nikto ── POST …/sections/nikto ───────────▶ …
                                         Nmap ── POST …/sections/ports ────────────▶ …
                                         (latido cada minuto)
                                         POST …/complete ──────────────────────────▶ estado final, comparación, alertas (§8.7)
```

### 8.4 Informe de una ejecución (boceto aprobado)

```text
app.example.com · viernes 12-dic 20:00 · Completada · 2 críticos · 3 altos · 5 medios
┌ Certificado   ● Válido · vence en 23 días             [ALTA: renovar antes de 30 días]
├ TLS           Nota B  · TLS 1.0 activo, cifrados CBC  [ALTA] [MEDIA]
├ Cabeceras     Nota D  · faltan CSP, HSTS              [ALTA] [MEDIA] …
├ Nikto         7 hallazgos                             [CRÍTICA] …
└ Puertos       80, 443, 8443 abiertos                  [MEDIA: 8443 no esperado]
   Respecto al escaneo anterior: 2 nuevos · 1 resuelto
```

Cada sección se despliega en una tabla de hallazgos: severidad, título, `Nuevo`/`Persiste`, detalle, recomendación y evidencia.

### 8.5 Reglas de evaluación (propuesta; se implementan y prueban en `Domain`)

**Certificado.** `No válido` (Crítica): vencido, aún no válido, no coincide con el dominio, cadena no confiable o autofirmado.
`Por vencer` (Alta): 30 días o menos. Algoritmo de firma SHA-1 o MD5: Alta. Clave RSA menor de 2048 bits o EC menor de 256:
Alta. Si no, `Válido`.

**TLS.** La nota es la que calcula testssl.sh (guía de calificación de SSL Labs). Cada resultado de testssl.sh con severidad
`LOW`, `MEDIUM`, `HIGH` o `CRITICAL` es un hallazgo con la severidad equivalente (`Baja`, `Media`, `Alta`, `Crítica`); `INFO`
y `OK` no generan hallazgos. Las recomendaciones salen de un catálogo propio por identificador de comprobación de testssl.sh,
con una recomendación genérica para los identificadores no catalogados.

**Cabeceras** (modelo de puntuación pública de securityheaders.com):

| Cabecera | Hallazgo si falta o es débil |
|---|---|
| `Strict-Transport-Security` (en HTTPS, `max-age` ≥ 15 552 000) | Alta |
| `Content-Security-Policy` | Alta (Media si solo es `Content-Security-Policy-Report-Only`) |
| `X-Frame-Options` o `frame-ancestors` en la CSP | Media |
| `X-Content-Type-Options: nosniff` | Media |
| `Referrer-Policy` | Baja |
| `Permissions-Policy` | Baja |

Nota: A+ con las seis y sin advertencias; A con las seis; B con cinco; C con cuatro; D con tres; E con dos; F con una o
ninguna. Además, sin afectar a la nota: `Server` o `X-Powered-By`/`X-AspNet-Version` con versión (Baja, revelación de
información); cookies sin `Secure` en HTTPS, sin `HttpOnly` o sin `SameSite` (Media); `http://` que no redirige a `https://`
(Alta).

**Nikto.** Cada elemento del informe es un hallazgo. Severidad por catálogo propio según el identificador y el tipo de prueba
de Nikto (por ejemplo, archivos de copia o de configuración expuestos: Alta; métodos HTTP peligrosos habilitados: Media;
banners: Informativa). Los no catalogados: Media.

**Puertos.** Puerto abierto en los esperados: Informativa. No esperado: Media. No esperado y de administración o de datos
(21, 22, 23, 135, 139, 445, 1433, 1521, 2375, 2376, 3306, 3389, 5432, 5900, 5985, 5986, 6379, 9200, 11211, 27017): Alta.

### 8.6 Mensajes de la interfaz (propuesta)

- Sin escaneos aún: "Este objetivo todavía no se ha escaneado. Próxima ejecución: …".
- Escáner sin contacto más de 10 minutos: aviso en el listado, "El escáner no responde desde …".
- Escáner no configurado (sin credencial): "Los escaneos de seguridad no están configurados en este entorno." y los objetivos
  pueden registrarse, pero no se crean ejecuciones.

### 8.7 Alertas que produce el módulo (para SPEC-0012)

| Evento | Severidad | Cuándo |
|---|---|---|
| Certificado no válido o vencido | Crítica | Al detectarse. Si persiste, **vuelve a avisar** como mucho una vez cada 7 días (SPEC-0012 RF-2a). |
| Certificado por vencer | Alta | Cuando quedan 30 días o menos (una alerta por umbral cruzado: 30, 15 y 7 días; propuesta). Avisa una vez por umbral. |
| Hallazgo nuevo Crítico o Alto | La del hallazgo | Al aparecer como `Nuevo`. Si es **Crítico** y persiste, vuelve a avisar como mucho una vez cada 7 días; si es Alto, avisa una vez. |
| Ejecución `Fallida` u `Omitida` | Media | Para saber que un objetivo no se está escaneando. Avisa una vez. |
| Escáner sin contacto | Alta | Más de 1 hora sin contacto con objetivos activos. Avisa una vez. |

Decisión del solicitante (2026-12-16): solo lo crítico vuelve a avisar, como mucho una vez por semana; lo demás avisa una sola
vez mientras la condición dure. Cada alerta lleva el objetivo, el texto del hallazgo y un enlace al informe. La clave de
deduplicación identifica la condición (objetivo y certificado, objetivo y umbral, objetivo y hallazgo, objetivo, escáner) y el
módulo **resuelve** la alerta cuando la condición desaparece: certificado válido, hallazgo `Resuelto`, ejecución `Completada`
o `Parcial`, escáner de nuevo en contacto. Cómo se leen lo decide SPEC-0012.

## 9. Criterios de aceptación

- [ ] **CA-1** (RF-1, RF-2) Dado un usuario con `security-scans.targets.manage`, cuando registra un objetivo sin marcar el
  consentimiento, la API responde 422; al marcarlo, se crea y `audit_events` registra persona, fecha, IP, versión del texto y URL.
- [ ] **CA-2** (RF-3) Cambiar el dominio de un objetivo sin consentimiento nuevo responde 422; cambiar solo el nombre no lo exige.
- [ ] **CA-3** (RN-2, RN-4) Se rechazan con 422: IP literal, `localhost`, esquema `ftp`, credenciales en la URL y, con
  `AllowedDomains` configurado, un dominio fuera de la lista.
- [ ] **CA-4** (RF-5, RF-6) "Jueves 20:00 cada 2 semanas desde 2026-12-17" en `America/Bogota` produce 2026-12-17, 2026-12-31 y
  2027-01-14 a las 20:00 locales; con una zona con horario de verano, la hora local se mantiene al cambiar el desfase.
- [ ] **CA-5** (RF-8) Si al llegar la hora el objetivo tiene una ejecución pendiente o en curso, se registra una `Omitida`.
- [ ] **CA-5a** (RF-9, RNF-2) Tres objetivos programados el mismo viernes a las 20:00 quedan en cola y se ejecutan uno
  detrás de otro por orden de hora y de creación, sin que ninguno quede `Omitido`; la pantalla muestra su posición en la cola.
- [ ] **CA-6** (RF-9, RN-7) Solo una ejecución en curso a la vez; un escáner sin arrendamiento recibe 409 al enviar
  resultados; un arrendamiento vencido sin latidos deja la ejecución `Fallida`.
- [ ] **CA-7** (RF-10) Un dominio que resuelve a `10.0.0.5`, `127.0.0.1`, `169.254.169.254` o `100.64.0.1` deja la ejecución
  `Fallida` sin que ninguna herramienta se ejecute (prueba del escáner con un resolutor falso).
- [ ] **CA-8** (RF-11, RF-12) Contra un destino de prueba local con TLS 1.0 habilitado, sin CSP y con un puerto no esperado
  abierto, el informe muestra los hallazgos correspondientes con su severidad (prueba de integración con contenedores).
- [ ] **CA-9** (RF-13) Si Nikto agota su tiempo, la ejecución queda `Parcial` con las otras cuatro secciones guardadas.
- [ ] **CA-10** (RF-15, §8.5) Las reglas de certificado, cabeceras, Nikto y puertos producen la severidad y la nota esperadas
  para cada caso de la tabla (pruebas unitarias del dominio).
- [ ] **CA-11** (RF-16) Un hallazgo presente en la anterior y en la actual es `Persiste`; uno solo en la actual, `Nuevo`; uno
  solo en la anterior se lista como `Resuelto`.
- [ ] **CA-12** (RF-17) Un certificado con 30 días o menos se muestra en rojo con texto (no solo color) en el listado.
- [ ] **CA-13** (§12.2) La API rechaza con 400 un envío del escáner con propiedades desconocidas, campos fuera de rango o
  mayor que el tamaño máximo; con 401 sin credencial o con una incorrecta.
- [ ] **CA-14** (§7) Cada endpoint de usuario responde 401 sin sesión y 403 sin el permiso; una credencial del escáner no
  sirve en endpoints de usuario ni una sesión de usuario en los del escáner.
- [ ] **CA-15** (RNF-1) `docker compose config` muestra el escáner sin la red `data` ni `edge`, sin puertos publicados,
  `read_only`, `cap_drop: [ALL]` y `no-new-privileges`, y sin variables de la base de datos.
- [ ] **CA-16** (RNF-3) Las herramientas se invocan sin *shell* y con argumentos fijos (prueba del constructor de argumentos
  con un dominio que contiene caracteres de *shell*, rechazado antes por RN-2).
- [ ] **CA-17** (RNF-5) La purga elimina ejecuciones de más de 365 días y salidas originales de más de 90.
- [ ] **CA-19** (RF-20, §8.7) Un certificado con 29 días publica una alerta `Alta` una sola vez para el umbral de 30 días; un
  hallazgo `Crítico` nuevo publica una alerta y, si persiste en la siguiente ejecución, no la repite; una ejecución `Fallida`
  publica una alerta `Media` (pruebas con un doble del puerto de SPEC-0012).
- [ ] **CA-18** (§10.4) El manual de uso describe los procesos de §17 sin la IP de origen ni detalles de infraestructura.

## 10. Análisis arquitectónico

### 10.1 Enfoques considerados

| Enfoque | A favor | En contra | Decisión |
|---|---|---|---|
| **A.** Servicio `scanner` con acceso directo a PostgreSQL (lee trabajos y escribe resultados) | Lo más simple; sin contrato entre servicios. | El proceso que ataca a propósito servidores de Internet e interpreta sus respuestas tendría credenciales de la base de datos: si se compromete una herramienta o un *parser*, alcanza todos los datos de ITMas. | Descartado |
| **B.** Servicio `scanner` como **agente interno sin base de datos**: pide trabajo a la API y le devuelve hechos que la API valida y evalúa | Aísla el componente más expuesto; la API trata los resultados como entrada externa (§3.6); repite el patrón del agente de inventario (ADR-0009). | Un contrato más entre servicios y una credencial más. | **Elegido (solicitante)** |
| Ejecutar las herramientas en la API | Ninguno relevante. | Mete herramientas de ataque en el proceso que atiende a las personas; la imagen *chiseled* no las admite. | Descartado |
| Herramientas en el host, fuera de Docker (§8.7) | Acceso total a la red. | Más difícil de aislar y de igualar entre local y producción. | Descartado |
| Servicios en línea (API de SSL Labs, securityheaders.com) | Sin mantenimiento de reglas TLS. | Registro o pago, dominios enviados a terceros, no cubren Nikto ni Nmap. | Descartado |

### 10.2 Componentes

- **`scanner/`** (nuevo, propuesta): solución .NET independiente, como `agent/` (no referencia `backend/` ni `frontend/`).
  *Worker* que pide trabajos, ejecuta las herramientas, normaliza sus salidas y las envía. Los *parsers* de Nmap (XML),
  testssl.sh (JSON) y Nikto (JSON o XML) se prueban con *fixtures*. Su contrato con la API se verifica con *fixtures* y
  pruebas de contrato en ambos lados.
- **Imagen del escáner**: multi-stage, con runtime .NET, Nmap, Nikto (Perl) y testssl.sh (con su OpenSSL propio para probar
  protocolos y cifrados antiguos). Base Alpine, que tiene paquetes mantenidos de Nmap, Nikto y testssl.sh (cumple §8.2). Usuario no root. Versiones fijadas.
- **API**: módulo `SecurityScans` (dominio, casos de uso, endpoints, planificador `BackgroundService`, purga).
- **Frontend**: `features/security-scans/`.

### 10.3 Red (propuesta)

- Red nueva `scan` (bridge, con salida a Internet): solo `scanner`.
- Red nueva `scanner-api` (`internal: true`): `scanner` y `api`. El escáner llama a `http://api:8080/api/v1/scanner/*`.
- El escáner **no** está en `edge` ni en `data`, y no publica puertos.
- Defensa en profundidad (DEBERÍA, a decidir en el ADR): regla del cortafuegos del host (cadena `DOCKER-USER`, versionada en
  `deploy/**`, §8.7) que impida a la subred de `scan` alcanzar rangos privados y `169.254.169.254`. La validación de RF-10 es
  el control principal.

### 10.4 Procesamiento sin cola (propuesta, coherente con el MVP)

PostgreSQL guarda las ejecuciones; el arrendamiento se toma con una actualización condicional (`UPDATE … WHERE estado =
'queued' … RETURNING`, o `FOR UPDATE SKIP LOCKED`) en `Infrastructure`. Sin *broker*. Señal para cambiarlo: RNF-2.

### 10.5 Modelo (propuesta)

`ScanTarget` (URL, nombre, puertos esperados, estado), `ScanConsent` (inmutable), `ScanSchedule` (tipo, intervalo, días, ancla,
hora, fecha de inicio), `ScanRun` (estado, IP escaneada, arrendamiento, tiempos), `ScanSection` (sección, estado, nota, error,
salida original), `ScanFinding` (sección, regla, huella, severidad, título, detalle, recomendación, evidencia, comparación).
El cálculo de próximas ejecuciones es puro y recibe la zona (como el generador de la agenda; se reutiliza lo que se pueda).

### 10.6 Decisiones que requieren ADR y enmienda

- **ADR-0024** (propuesta de número): servicio `scanner`, sus herramientas de terceros (licencias: Nmap con la *Nmap Public
  Source License*, Nikto y testssl.sh con GPL-2.0; la imagen se publica como pública en GHCR, como las demás (ADR-0020), con los paquetes oficiales de Alpine sin modificar y
  los avisos de licencia y la referencia al código fuente de cada herramienta dentro de la imagen; solicitante), su imagen, sus redes, su credencial
  y la política `ScannerService`, la validación de IP pública y la regla del cortafuegos del host.
- **Enmienda MINOR de la constitución** (7.1.0, propuesta): §3.2 y §3.3 admiten un **servicio interno** como cliente no humano,
  con una credencial propia y la política `ScannerService` limitada a sus endpoints, igual que los dispositivos. Sin ella, la
  §3.3 no permite autorizar los endpoints del escáner.

### 10.7 Cumplimiento de la constitución

- §2 Clean Architecture: reglas en `Domain`, casos de uso y puertos en `Application`, EF Core y arrendamiento en
  `Infrastructure`, controllers delgados.
- §3.6 Entrada externa: el contrato del escáner es estricto (propiedades desconocidas → 400, tamaños máximos).
- §8.2, §8.4, §8.5: imagen multi-stage no root, sin puertos publicados, `read_only` (con `tmpfs` para los temporales de las
  herramientas), `cap_drop: [ALL]` (el escaneo `-sT` no necesita `NET_RAW`), `no-new-privileges`. Health check del escáner:
  último ciclo de sondeo correcto.
- §9.4: las pruebas no salen a Internet; los destinos de prueba son contenedores locales.
- §12.5: dependencias nuevas justificadas en el ADR.

## 11. Cambios de frontend

- Ruta perezosa `/security-scans` (`features/security-scans/`), con `permissionGuard` sobre `security-scans.read`; entrada de
  navegación "Escaneos de seguridad".
- Pantallas:
  - **Objetivos** (`/security-scans`): tabla Material con RF-17; acciones Nuevo (con `manage`), Pausar/Reanudar, Retirar
    (diálogo de confirmación). Aviso de escáner sin contacto (§8.6).
  - **Alta y edición** (`/security-scans/new`, `/security-scans/:id/edit`): formulario reactivo con la programación y la
    próxima ejecución calculada; casilla de consentimiento; aviso con la IP de origen.
  - **Objetivo** (`/security-scans/:id`): datos, consentimiento vigente (quién y cuándo), programación e historial de
    ejecuciones paginado.
  - **Informe** (`/security-scans/:id/runs/:runId`): resumen (§8.4), paneles de expansión por sección con la tabla de
    hallazgos, resueltos aparte, y descarga de la salida original.
- Severidades y estados con los tonos de `shared/models/status-tone.ts` y su etiqueta de texto. Estados de carga, vacío y error.
  Solo CSS de layout fuera de la capa de tema (§6.3).

## 12. Cambios de backend

### 12.1 Endpoints

| Método | Ruta | Autorización | Request | Response | Errores |
|---|---|---|---|---|---|
| GET | `/api/v1/security-scan-targets` | `security-scans.read` | filtros: estado | lista con resumen (RF-17) | 401, 403 |
| POST | `/api/v1/security-scan-targets` | `security-scans.targets.manage` | URL, nombre, puertos, programación, consentimiento | 201 + objetivo | 400, 401, 403, 409 (RN-3), 422 |
| GET | `/api/v1/security-scan-targets/{id}` | `security-scans.read` | — | objetivo, consentimiento, próxima ejecución | 401, 403, 404 |
| PUT | `/api/v1/security-scan-targets/{id}` | `security-scans.targets.manage` | igual que POST; consentimiento si cambia dominio o puerto | 200 | 400, 401, 403, 404, 409, 422 |
| POST | `/api/v1/security-scan-targets/{id}/pause` · `/resume` | `security-scans.targets.manage` | — | 204 | 401, 403, 404, 422 |
| DELETE | `/api/v1/security-scan-targets/{id}` | `security-scans.targets.manage` | — | 204 (retira) | 401, 403, 404 |
| GET | `/api/v1/security-scan-targets/{id}/runs` | `security-scans.read` | paginación | ejecuciones | 401, 403, 404 |
| GET | `/api/v1/security-scan-runs/{runId}` | `security-scans.read` | — | informe completo | 401, 403, 404 |
| GET | `/api/v1/security-scan-runs/{runId}/sections/{section}/raw` | `security-scans.read` | — | archivo (`attachment`) | 401, 403, 404, 410 (purgado) |
| GET | `/api/v1/security-scan-settings` | `security-scans.read` | — | IP de origen, versión del consentimiento, último contacto del escáner, si está configurado | 401, 403 |
| POST | `/api/v1/scanner/jobs/lease` | `ScannerService` | — | 200 trabajo (id, URL, puertos, tiempos máximos) o 204 | 400, 401, 429 |
| POST | `/api/v1/scanner/jobs/{runId}/heartbeat` | `ScannerService` | sección en curso | 204 | 401, 404, 409 |
| POST | `/api/v1/scanner/jobs/{runId}/sections/{section}` | `ScannerService` | hechos `security-scan v1` + salida original | 204 | 400, 401, 404, 409, 413 |
| POST | `/api/v1/scanner/jobs/{runId}/complete` | `ScannerService` | IP escaneada, errores por sección | 204 | 400, 401, 404, 409 |

### 12.2 Contrato `security-scan v1` (estricto)

Un esquema por sección (certificado, TLS, cabeceras, Nikto, puertos) con solo hechos: por ejemplo, para puertos, `[{ port,
protocol, state, service, product, version }]`; para cabeceras, el estado HTTP, la cadena de redirecciones, las cabeceras de
respuesta relevantes con su valor truncado (máx. 2 048 caracteres) y los atributos de las cookies sin su valor. Límites de
número de elementos y longitudes por campo; propiedades desconocidas → 400. Se versiona con `schemaVersion`. La definición
exacta forma parte del plan de implementación, con *fixtures* compartidas.

### 12.3 Credencial del escáner (propuesta)

`SCANNER_API_KEY` (32 bytes aleatorios en base64url, generada por `scripts/init-env.sh`) en `.env`, que llega a la API y al
escáner como variable de entorno. La API compara su SHA-256 en tiempo constante. Esquema `Scanner` (`Authorization: Scanner
<clave>`) y política `ScannerService`, que no son por defecto ni satisfacen políticas de usuario. Rotación: cambiar la variable
y reiniciar ambos servicios. Sin configurar: los endpoints del escáner responden 404 y el planificador no crea ejecuciones.
Límite de frecuencia por credencial en los endpoints del escáner.

### 12.4 Auditoría

`audit_events`: `security-scan.target.created` (con el consentimiento), `.updated`, `.consent.renewed`, `.paused`,
`.resumed`, `.retired`. Intentos con credencial del escáner incorrecta: log, sin la clave.

### 12.5 Configuración

| Variable (`.env`) | Clave | Por defecto | Secreto |
|---|---|---|---|
| `SCANNER_API_KEY` | `SecurityScans__ScannerApiKey` (API), `Scanner__ApiKey` (escáner) | vacío (desactivado) | Sí |
| `SECURITY_SCANS_EGRESS_IP` | `SecurityScans__EgressIp` | vacío (no se muestra) | No |
| `SECURITY_SCANS_ALLOWED_DOMAINS` | `SecurityScans__AllowedDomains` | vacío (cualquiera) | No |
| `SECURITY_SCANS_RUN_RETENTION_DAYS` | `SecurityScans__RunRetentionDays` | 365 | No |
| `SECURITY_SCANS_RAW_RETENTION_DAYS` | `SecurityScans__RawOutputRetentionDays` | 90 | No |

Los tiempos máximos por sección (RF-11) tienen valores por defecto en código y pueden ajustarse por configuración del escáner.

## 13. Cambios de base de datos

Tablas nuevas (propuesta) en el esquema de la aplicación: `security_scan_targets`, `security_scan_consents`,
`security_scan_schedules`, `security_scan_runs`, `security_scan_sections` (con la salida original comprimida en `bytea`),
`security_scan_findings`. Índices: ejecuciones por estado y hora programada (arrendamiento), por objetivo y fecha (historial);
hallazgos por ejecución y por huella. Migración nueva, reversible (tablas nuevas). La API necesita `SELECT`, `INSERT`,
`UPDATE` y `DELETE` (purga) sobre ellas, sin DDL (§5.6).

## 14. Consideraciones de seguridad

### 14.1 Amenazas (STRIDE)

| Amenaza | Control |
|---|---|
| **S** Un proceso se hace pasar por el escáner y envía resultados falsos | Credencial propia comparada en tiempo constante; red `scanner-api` interna; arrendamiento por ejecución (RN-7). |
| **T** Un servidor escaneado devuelve contenido malicioso (cabeceras gigantes, XML hostil, texto con marcado) para atacar al escáner o a ITMas | *Parsers* con límites de tamaño y XML sin DTD ni entidades externas; contrato estricto en la API; Angular escapa el texto; el escáner no tiene base de datos (RNF-1). |
| **R** Alguien niega haber autorizado un escaneo | Consentimiento inmutable con persona, fecha, IP y versión del texto (RF-2), en `audit_events`. |
| **I** Las salidas originales y los hallazgos revelan debilidades de los sistemas de la organización | Solo con `security-scans.read`; nunca en el manual; retención limitada (RNF-5). |
| **D** Un objetivo o una herramienta bloquean el escáner indefinidamente | Tiempos máximos por sección y total, arrendamiento con latidos, una ejecución a la vez. |
| **E** Uso del escáner como pivote contra la red interna, el propio servidor o los metadatos de la nube (SSRF por DNS) | Solo dominios (RN-2); IP resuelta una vez, validada como pública y fijada en todas las herramientas (RF-10); regla del host opcional (§10.3); IMDSv2 con *hop limit* 1 (SPEC-0009). |
| **E** Inyección de argumentos en las herramientas | Sin *shell*, argumentos fijos, destino ya validado por RN-2 (RNF-3, CA-16). |
| **Abuso** Escanear sistemas de terceros por error o a propósito | Consentimiento obligatorio, lista opcional de dominios permitidos (RF-4a), permiso específico y auditoría. |

### 14.2 Riesgos aceptados o a decidir

- **R-1** Los escaneos salen desde la IP del servidor de producción. Si un destino no tiene la lista blanca, su WAF o un
  servicio de reputación puede bloquear o listar esa IP, y afectar a otros usos del servidor (el inicio de sesión con Entra
  ID, el correo SMTP de la agenda). Mitigación: RF-19, el manual exige la lista blanca. **Aceptado** por el solicitante
  (jmartinez, 2026-12-14), porque la organización es dueña de la infraestructura evaluada; se registra en el ADR.
- **R-2** Las condiciones de uso de AWS permiten evaluar recursos propios. Los destinos son balanceadores con WAF de la propia
  organización (§2.2); escanear destinos de otros proveedores podría generar quejas de abuso dirigidas a la cuenta.
  Mitigación: solo dominios de la organización con consentimiento y lista opcional de dominios permitidos. **Aceptado** con
  R-1.
- **R-3** El escáner es el componente más expuesto (herramientas de terceros procesando respuestas hostiles). Mitigación:
  RNF-1, imagen mínima, versiones fijadas, Trivy en CI y cadencia de parches en el ADR.

### 14.3 Rangos que no se escanean (RF-10)

`0.0.0.0/8`, `10.0.0.0/8`, `100.64.0.0/10`, `127.0.0.0/8`, `169.254.0.0/16`, `172.16.0.0/12`, `192.0.0.0/24`, `192.0.2.0/24`,
`192.168.0.0/16`, `198.18.0.0/15`, `198.51.100.0/24`, `203.0.113.0/24`, `224.0.0.0/4`, `240.0.0.0/4`, y los equivalentes IPv6
(`::1`, `fc00::/7`, `fe80::/10`, IPv4 mapeadas).

## 15. Pruebas

| Criterio | Tipo | Prueba |
|---|---|---|
| CA-1 a CA-3, CA-5, CA-5a, CA-6, CA-13, CA-14, CA-17 | integration (HTTP + PostgreSQL) | `SecurityScanTargetsEndpointsTests`, `ScannerEndpointsTests`, purga |
| CA-4, CA-10, CA-11 | unit (dominio) | próximas ejecuciones, reglas de evaluación, comparación |
| CA-7, CA-9, CA-16 | unit (escáner) | validación de IP con resolutor falso, tiempos máximos, constructor de argumentos, *parsers* con *fixtures* |
| CA-8 | integration (escáner + contenedores de destino locales) | destino nginx con TLS débil y puerto extra |
| CA-12 | frontend | listado de objetivos |
| CA-15 | verificación documentada | `docker compose config -q` y revisión |
| CA-18 | verificación documentada | revisión del manual |

## 16. Plan de implementación (resumen; el detalle sale del plan de implementación)

| # | Tarea | Agente | Archivos |
|---|---|---|---|
| 1 | ADR-0024 y enmienda 7.1.0 de la constitución (§3.2, §3.3) | architecture (security) | `specs/architecture/**`, `constitution.md` |
| 2 | Dominio: objetivos, consentimiento, programación y su cálculo, ejecución, reglas de evaluación, comparación | backend | `Itmas3.Domain/SecurityScans/**` |
| 3 | Persistencia y migración | database (backend, security) | `Itmas3.Infrastructure/Persistence/**` |
| 4 | Casos de uso, endpoints, esquema `Scanner`, planificador, purga, permisos | backend (security) | `Itmas3.Application/**`, `Itmas3.Api/**` |
| 5 | Escáner: *worker*, herramientas, *parsers*, contrato, imagen | backend (security); se añade `scanner/**` a la matriz de `agents/README.md` | `scanner/**` |
| 6 | Compose, `.env.example`, `init-env.sh`, CI (imagen y Trivy), regla del host si se aprueba | architecture (security) | `docker-compose*.yml`, `scripts/**`, `.github/workflows/**`, `deploy/**` |
| 7 | Frontend | frontend | `frontend/src/app/features/security-scans/**` |
| 8 | Manual de uso, README, ARCHITECTURE, SECURITY, DEVELOPMENT | architecture | documentación |

## 17. Manual de uso

| Proceso (`id`) | Acción | Permiso | Pantallas (`routes`) |
|---|---|---|---|
| `escaneos-registrar-objetivo` | nuevo | `security-scans.targets.manage` | `/security-scans/new` |
| `escaneos-programacion` | nuevo | `security-scans.targets.manage` | `/security-scans/:id/edit` |
| `escaneos-consultar-informe` | nuevo | `security-scans.read` | `/security-scans`, `/security-scans/:id`, `/security-scans/:id/runs/:runId` |

Incluye la preparación de los destinos (lista blanca del origen, sin publicar la IP en el manual) y cómo leer severidades y
notas.

## 18. Trazabilidad (al implementar)

- Commits/PRs: …
- Archivos principales: …
- Pruebas: …
- Manual de uso actualizado: …

## 19. Preguntas abiertas

- **P-1** ~~¿Quién acepta R-1 y R-2?~~ El solicitante, el 2026-12-14 (§14.2).
- **P-2** ~~¿Qué agente es dueño de `scanner/**`?~~ Propuesta: `backend`, con revisión de `security` (§16).
- **P-3** ¿Hace falta en la v1 marcar un hallazgo como falso positivo o riesgo aceptado para que no se repita en cada
  ejecución? (Propuesta: no en la v1.)
- **P-4** ~~¿Una IP o todas?~~ Solo la primera IPv4 pública (solicitante, RF-10).
