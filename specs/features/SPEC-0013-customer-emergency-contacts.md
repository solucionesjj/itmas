---
id: SPEC-0013
title: Contactos de emergencia de los clientes
type: feature
status: Implemented
owner: jmartinez
created: 2026-12-15
approved-by: jmartinez (2026-12-15)
agents: [architecture, backend, database, frontend, security, testing]
related: [ADR-0008, ADR-0013, SPEC-0001, SPEC-0004, SPEC-0006, SPEC-0012]
---

# SPEC-0013 — Contactos de emergencia de los clientes

> **Convención de este documento.** Lo marcado como **(solicitante)** lo decidió la persona solicitante en la conversación
> de diseño del 2026-12-15. Lo marcado como **(propuesta)** es una decisión de diseño que puede corregirse al revisar la spec;
> las más relevantes están reunidas en el §19. El ID 0012 está reservado para el centro de alertas (SPEC-0011 §2.2).

## 1. Objetivo

Que el equipo operativo encuentre en segundos a quién llamar o escribir en cada cliente cuando algo falla. ITMas guarda, por
cliente, los contactos que pueden atender, con su área y sus datos de contacto, y registra quién cambia esa información.

La razón de fondo ("saber en segundos a quién llamar cuando algo falla") la dedujo quien redacta y se le presentó a la persona
solicitante, que no la corrigió.

## 2. Contexto

### 2.1 Definición original (solicitante)

Un módulo con los contactos de emergencia de todos los clientes, que se cargan a mano o con un archivo de Excel. Por cada cliente o
entidad, los contactos que pueden atender en diferentes casos, por lo menos con: cliente, contacto (nombre), cargo, área a la que
pertenece, correo electrónico, número telefónico principal, número telefónico secundario, usuario de WhatsApp y notas. La
información se puede filtrar para que el equipo operativo la encuentre fácilmente. Lo usan todos los usuarios. Se audita quién hace
cambios.

### 2.2 Decisiones de la conversación de diseño (solicitante, 2026-12-15)

- **Basta con el área** para saber a qué contacto acudir en cada caso. No hay un campo de "casos que atiende".
- **El acceso se concede con una política** que se crea y se asigna a cada persona, como en el resto de ITMas.
- **Manda ITMas.** Importar un Excel solo agrega contactos nuevos. Los que ya existen no se modifican.
- **Lista de clientes propia** (enfoque A, §10.1): cada cliente existe una vez y sus contactos se enlazan a él.
- **Botones en la pantalla** para copiar el contacto en el formato de Outlook (`Nombre <correo@dominio.com>`), copiar el teléfono y
  llamar desde el navegador con el esquema más estándar (`tel:` o `sip:`).

Al revisar el primer borrador, el mismo día:

- **Solo son obligatorios el cliente y el nombre**, porque de unas personas se tiene el correo y de otras, el teléfono. Lo demás es opcional.
- **Un contacto se identifica por cliente y nombre.**
- **Renombrar un cliente sirve para eliminar un duplicado** (RF-14b).
- De acuerdo con la vista previa de la importación, con que una importación no se deshaga de una vez, con que eliminar sea definitivo
  aunque la auditoría conserve los datos, y con el volumen previsto (§19).

### 2.3 Situación actual en ITMas

- No existe el concepto de cliente ni ningún directorio de contactos externos.
- Ningún módulo lee archivos de Excel.
- La auditoría (`app.audit_events`, SPEC-0001) guarda quién, cuándo, la acción y los valores anterior y posterior. Es de solo
  inserción y se consulta con `audit.read`.
- Un usuario nuevo no tiene políticas y no ve ningún módulo (constitución §3.4).
- La API limita el cuerpo de las solicitudes a 1 MB, igual que nginx.

## 3. Alcance

- **Incluye:**
  - Clientes: crear, renombrar, unir dos repetidos y eliminar los que no tienen contactos.
  - Contactos: crear, modificar, eliminar, buscar, filtrar y ver el detalle.
  - Copiar el correo en formato de Outlook, copiar los teléfonos y llamar con `tel:`.
  - Importar contactos desde un archivo `.xlsx` con vista previa, y descargar la plantilla.
  - Auditoría de todos los cambios.
  - Manual de uso de los procesos nuevos.
- **Excluye:**
  - Datos generales del cliente (identificación, dirección, contrato) y una página propia por cliente (enfoque C, descartado).
  - Enlazar equipos, instancias SQL u otros módulos con un cliente. El modelo no lo impide.
  - Casos que atiende cada contacto, orden de llamada, horarios y turnos (solicitante: basta con el área).
  - Actualizar o eliminar contactos desde el Excel (solicitante: manda ITMas). Archivos `.xls`, `.csv` u otros formatos.
  - Exportar los contactos, combinar los datos de dos contactos repetidos y cambiar el nombre de un área en varios contactos a la vez.
  - Separar dos clientes que ya se unieron, y recordar los nombres anteriores de un cliente para reconocerlos al importar.
  - Abrir conversaciones de WhatsApp, llamadas `sip:`, marcar desde el servidor o registrar las llamadas.
  - Deshacer una importación completa: la vista previa muestra todos los datos antes de guardar; después se corrige contacto a contacto.
  - Historial de cambios dentro de la ficha del contacto: se consulta en **Administración → Auditoría**.
  - Sincronización con un CRM, una mesa de ayuda o el directorio de la organización.

**Qué sería un fracaso aunque funcione:** que un contacto exista y el filtro no lo muestre, que una importación dañe un dato
corregido a mano, o que un contacto se descarte al importar sin que nadie lo note.

## 4. Actores

| Actor | Descripción |
|---|---|
| Persona operativa | Busca un contacto, copia sus datos y lo llama (`contacts.read`). |
| Persona gestora | Crea, modifica, elimina e importa contactos, y administra los clientes (`contacts.manage` y `contacts.read`). |
| Persona administradora | Crea la política y la asigna (SPEC-0001). Consulta la auditoría con `audit.read`. |

La persona solicitante espera que **todos** los usuarios usen el módulo. Para eso se crea una política, por ejemplo "Contactos de
emergencia", con los dos permisos y se asigna a cada persona. La crea una persona administradora; ITMas no la crea sola.

## 5. Requerimientos

### 5.1 Funcionales

**Consulta**

- **RF-1** La lista muestra los contactos de todos los clientes, con paginación, ordenada por cliente y nombre. Se puede ordenar por
  cliente, nombre o área.
- **RF-2** Se filtra por **texto**, **cliente** y **área**. Los filtros se combinan (todos deben cumplirse).
- **RF-3** La búsqueda de texto ignora mayúsculas, minúsculas y tildes, y divide lo escrito en palabras: cada palabra debe aparecer en
  algún dato del contacto (cliente, nombre, cargo, área, correo, teléfonos, WhatsApp o notas). Los teléfonos se encuentran aunque se
  escriban con otros espacios o guiones (RN-7).
- **RF-4** El filtro de área ofrece las áreas que existen y, si hay contactos que no la tienen, **Sin área**. Si hay un cliente elegido,
  solo las de ese cliente. Al ordenar por área, los contactos sin ella van al final.
- **RF-5** El detalle muestra todos los campos del contacto.

**Copiar y llamar**

- **RF-6** **Copiar correo** copia `Nombre <correo@dominio.com>`. Si el nombre lleva caracteres con significado en una dirección
  (`,` `;` `:` `<` `>` `@` `"` `(` `)` `[` `]` `\` o `.`), va entre comillas dobles y se escapan `"` y `\`.
- **RF-7** **Copiar teléfono** copia el número tal como está guardado.
- **RF-8** **Llamar** abre un enlace `tel:` con el número para marcar (RN-6). Se elige `tel:` porque es el estándar para números
  telefónicos (RFC 3966) y lo abre la aplicación de llamadas de cada equipo; `sip:` exige una dirección `usuario@servidor`, que no es
  un dato del contacto.
- **RF-9** En la lista, cada fila tiene los botones de copiar y llamar del teléfono principal y el de copiar el correo, sin abrir el
  detalle. Si no hay teléfono principal y sí secundario, la lista muestra el secundario. El detalle tiene los botones de los dos
  teléfonos y del correo. Sin el dato, su botón no aparece.
- **RF-10** Copiar muestra un aviso breve ("Correo copiado", "Teléfono copiado") o, si el navegador no lo permite, un error.

**Gestión**

- **RF-11** Se crean y modifican contactos con los nueve campos. El cliente se elige de la lista y, si no existe, se puede crear desde
  el mismo formulario.
- **RF-12** Al escribir el área se sugieren las existentes (RN-5).
- **RF-13** Eliminar un contacto pide confirmación y lo borra definitivamente. Los datos que tenía quedan en la auditoría.
- **RF-14** Se listan los clientes con su número de contactos, se crean, se renombran y se eliminan. Un cliente con contactos no se
  puede eliminar.
- **RF-14b** **Unir clientes repetidos.** Si al renombrar un cliente el nombre nuevo es el de otro que ya existe (RN-3), ITMas ofrece
  unirlos: los contactos del cliente que se renombra pasan al que ya existe y el primero se elimina. Antes de confirmar se ve cuántos
  contactos pasarán y qué cliente queda. Las reglas están en RN-15.

**Importación**

- **RF-15** Se descarga una plantilla `.xlsx` con los encabezados y sin datos de ejemplo, con las columnas de teléfono y WhatsApp en
  formato de texto para que Excel no altere los números.
- **RF-16** Se elige un archivo `.xlsx` y ITMas muestra una **vista previa sin guardar nada**: cuántos contactos son nuevos, cuántos ya
  existen, cuántas filas se repiten en el archivo y cuántas tienen errores; los **clientes nuevos** que se crearán; y **todos los datos leídos de cada fila**, para notar
  columnas intercambiadas antes de guardar.
- **RF-17** Al confirmar, se guardan solo los contactos nuevos y los clientes nuevos que necesiten. Las filas con errores, repetidas o
  existentes se omiten. Como los existentes no se tocan, se puede corregir el archivo y volver a subirlo.
- **RF-18** Al confirmar se evalúa el archivo otra vez con los datos del momento. El resultado final muestra lo que se guardó de verdad.

**Auditoría**

- **RF-19** Cada cambio en un contacto o un cliente queda en la auditoría, con la persona, la fecha y los valores anterior y posterior
  (§12.3). Una importación deja un evento por cada contacto y cliente creado y uno de resumen.

### 5.2 No funcionales

- **RNF-1** **Volumen previsto (solicitante, P-5):** hasta 500 clientes y 10 000 contactos. Con ese volumen, la búsqueda responde en menos de
  500 ms en el servidor y una importación de 2 000 filas, en menos de 15 s.
- **RNF-2** **Uso desde el celular (propuesta):** con 360 px de ancho, el cliente, el nombre, el área y los botones de cada contacto se
  ven y se usan sin desplazamiento horizontal. Llamar tiene más sentido ahí que en ninguna otra parte.
- **RNF-3** Accesibilidad WCAG 2.2 AA en ambos temas. Cada botón de icono nombra la acción y la persona ("Llamar a Ana Ruiz"). El
  resultado de copiar se anuncia a lectores de pantalla.
- **RNF-4** No se registran datos de los contactos en los logs de la API, tampoco en los errores de importación.

## 6. Reglas de negocio

| # | Regla |
|---|---|
| RN-1 | **Contacto.** Son obligatorios el cliente y el nombre. Lo demás es opcional. Un contacto sin teléfonos, correo ni WhatsApp se puede guardar; al importar se señala para completarlo. |
| RN-2 | **Longitudes máximas.** Cliente 150; nombre 120; cargo 120; área 80; correo 254; cada teléfono 40; WhatsApp 60; notas 1 000. Los textos se recortan, los espacios repetidos se reducen a uno y no admiten caracteres de control (las notas sí admiten saltos de línea y conservan sus espacios interiores). Un opcional vacío se guarda como ausente. |
| RN-3 | **Cliente único.** Dos clientes son el mismo si sus nombres solo difieren en mayúsculas, tildes, espacios, puntos o comas: "ACME S.A.S." y "Acme SAS" son el mismo; "Acme" es otro. El nombre debe tener al menos una letra o un dígito. Se conserva la escritura del primero. |
| RN-4 | **Contacto único.** En un cliente no hay dos contactos con el mismo nombre, sin distinguir mayúsculas, tildes ni espacios. Si dos personas se llaman igual, se distinguen en el nombre ("Ana Ruiz (Contabilidad)"). La regla es la misma a mano y al importar. Compartir el correo **no** los hace el mismo contacto: es habitual un buzón común. |
| RN-5 | **Área.** Es texto opcional. Dos áreas son la misma si solo difieren en mayúsculas, tildes o espacios, y el filtro las agrupa. Al **crear o importar** un contacto se usa la escritura que ya existe. Al **modificarlo** vale lo que se escribe, para poder corregir "Operacion" por "Operación". Si hay varias escrituras, se sugiere y se muestra en el filtro la más usada y, en un empate, la del contacto más antiguo. |
| RN-6 | **Teléfono.** Admite dígitos, espacios, `+` al inicio (antes del primer dígito, también entre paréntesis: `(+57) 300…`), `-`, `(`, `)`, `.` y, al final, una extensión (`ext`, `ext.` o `x` y de 1 a 6 dígitos). Sin contar la extensión, tiene de 3 a 15 dígitos. El **número para marcar** es el `+` inicial, si lo hay, y los dígitos, sin la extensión. ITMas no adivina el indicativo del país. |
| RN-7 | **Búsqueda de teléfonos.** Se compara por dígitos: `300-000-0001`, `3000000001` y `300 000 0001` encuentran el mismo número. |
| RN-8 | **Correo.** Opcional. Una sola dirección, en minúsculas, con la regla estricta de la agenda (SPEC-0008 RF-2b). |
| RN-9 | **WhatsApp.** Texto libre: puede ser un número o un nombre de usuario. |
| RN-10 | **Importar no modifica ni elimina** contactos ni clientes existentes. Un contacto que existe según RN-4 se omite aunque sus otros datos sean distintos. |
| RN-11 | **Fila repetida.** Si dos filas del archivo son el mismo contacto (RN-3 y RN-4), vale la primera válida y las demás se informan como repetidas. |
| RN-12 | **Posible repetido.** Si un contacto nuevo del archivo tiene el correo de otro contacto del mismo cliente, con otro nombre, se importa y se señala para revisarlo. |
| RN-13 | Un cliente con contactos no se elimina (`409`). |
| RN-14 | **Datos distintos.** Si un contacto omitido por existente o repetido tiene en el archivo algún dato distinto del que se conserva, la fila dice cuáles, para que una persona decida si lo corrige a mano. Un dato vacío en el archivo no cuenta como distinto. |
| RN-15 | **Unir clientes.** Queda el cliente que ya existía, con su nombre tal como está escrito. Sus contactos no cambian, y los que se reciben conservan todos sus datos salvo el cliente. Si los dos clientes tienen un contacto con el mismo nombre (RN-4), **no se unen** y se dice cuáles son, para que una persona elimine o renombre uno de cada pareja: ITMas no elige qué datos conservar. Se unen todos los contactos o ninguno. No se puede deshacer. |

Las violaciones de RN-1, RN-2, RN-6 y RN-8 devuelven `422`; en el contrato HTTP, las longitudes también se validan y devuelven `400`.
Un nombre repetido (RN-3, RN-4) y una unión con contactos de igual nombre (RN-15) devuelven `409`. En una importación no son errores de la solicitud, sino de la fila.

## 7. Permisos

Categoría "Contactos", declarados en un `IPermissionDefinitionProvider` del módulo. Los dos se pueden otorgar. Ningún acceso implícito por
estar autenticado (constitución §3.4).

| Permiso | Concede | Endpoints / pantallas |
|---|---|---|
| `contacts.read` | Buscar y ver contactos, copiar y llamar; ver la lista de clientes y áreas para filtrar | Contactos; `GET /contacts…`, `GET /contact-areas`, `GET /customers…` |
| `contacts.manage` | Crear, modificar, eliminar e importar contactos; administrar y unir clientes | Nuevo, Editar, Eliminar, Importar, Clientes; `POST/PUT/DELETE /contacts…`, `POST/PUT/DELETE /customers…`, `/contact-imports…` |

Toda acción de `contacts.manage` exige además `contacts.read`. Se separan para poder dar a alguien solo la consulta sin cambiar el sistema.

## 8. Comportamiento esperado

### 8.1 Encontrar a quién llamar

```text
Contactos de emergencia                          [Importar Excel] [+ Nuevo contacto]
Buscar: [ nombre, cargo, correo, teléfono…  ]  Cliente: [ Todos ▾ ]  Área: [ Todas ▾ ]

Cliente    Contacto    Cargo        Área             Teléfono                       Correo
Cliente A  Ana Ruiz    Jefe de TI   Infraestructura  300 000 0001 [copiar] [llamar] ana@a.example [copiar]   ⋮
Cliente A  Eva Díaz    Coordinador  Seguridad        —                              eva@a.example [copiar]   ⋮
Cliente A  Luis Mora   —            —                300 000 0002 [copiar] [llamar] —                        ⋮
```

Pulsar una fila abre el detalle. El menú `⋮` (editar y eliminar), **Importar Excel** y **Nuevo contacto** solo aparecen con
`contacts.manage`. Cambiar el filtro de cliente quita el área elegida si ese cliente no la tiene.

### 8.2 Importar

```text
Persona gestora ─▶ "Importar Excel" ─▶ descarga la plantilla (opcional) ─▶ elige el archivo
API             ─▶ POST /contact-imports?dryRun=true ─▶ vista previa, sin guardar
Persona gestora ─▶ revisa ─▶ "Importar 42 contactos"
API             ─▶ POST /contact-imports ─▶ guarda en una transacción y audita ─▶ resultado final
```

```text
Importar contactos — contactos.xlsx
  42 nuevos   7 ya existen, 2 con datos distintos (no se modifican)   1 repetido   3 con errores
  Se crearán 2 clientes: Cliente C, Cliente D
  1 contacto nuevo no tiene teléfono, correo ni WhatsApp
  Columnas que no se reconocen y se ignoran: "Ciudad"

  Ver: [ Con errores ▾ ]
  Fila 12  Cliente A · Eva Díaz     El correo no es válido.
  Fila 31  Cliente B · (sin nombre) Falta el nombre del contacto.
                                             [Cancelar]  [Importar 42 contactos]
```

Los clientes nuevos se destacan para notar un nombre mal escrito ("Cliente A" y "Clinte A") antes de guardar. Si se escapa, se corrige
uniendo los dos clientes (§8.2b), pero el archivo también hay que corregirlo: al subirlo otra vez se crearía de nuevo. Sin contactos
nuevos, el botón de importar está desactivado. El detalle se puede filtrar por nuevos, existentes, existentes o repetidos con datos distintos (RN-14), posibles repetidos (RN-12), sin datos de
contacto (RN-1) y con errores.

**Lectura del archivo:**

- Se lee la primera hoja visible. Los encabezados están en la primera fila con datos, en cualquier orden, y se comparan sin distinguir
  mayúsculas, tildes ni espacios. Se aceptan los nombres de la solicitud y unas variantes cortas:

  | Campo | Encabezados aceptados |
  |---|---|
  | Cliente (obligatoria) | `Cliente`, `Entidad` |
  | Contacto (obligatoria) | `Contacto`, `Contacto (Nombre)`, `Nombre` |
  | Cargo | `Cargo` |
  | Área | `Área`, `Área a la que pertenece` |
  | Correo | `Correo electrónico`, `Correo` |
  | Teléfono principal | `Número telefónico principal`, `Teléfono principal`, `Teléfono` |
  | Teléfono secundario | `Número telefónico secundario`, `Teléfono secundario` |
  | WhatsApp | `Usuario WhatsApp`, `WhatsApp` |
  | Notas | `Notas` |

- La plantilla usa el primer encabezado de cada fila. Las columnas desconocidas se ignoran y se avisan. Si falta una obligatoria o un
  campo aparece dos veces, se rechaza el archivo (`422`) con un mensaje que lo nombra.
- Las filas vacías se omiten sin contarlas. El número de fila que se muestra es el de Excel.
- Un teléfono guardado como número se lee con todos sus dígitos (`3000000001`, no `3E+09`). De una fórmula se usa el último valor que
  guardó Excel; nunca se calcula. Una celda con error de Excel es un error de la fila.
- Máximo 2 000 filas con datos y 1 MB. Al superar las filas, `422`; al superar el tamaño, `413`, que la pantalla comprueba antes de subirlo.

### 8.2b Unir clientes repetidos

```text
Persona gestora ─▶ Clientes ─▶ "Acme" ─▶ Renombrar ─▶ escribe "ACME S.A.S."
API             ─▶ 409: ya existe ese cliente
Pantalla        ─▶ consulta la unión con dryRun=true, sin guardar, y muestra la confirmación
Persona gestora ─▶ "Unir clientes"
API             ─▶ mueve los contactos, elimina "Acme" y audita, en una transacción
```

```text
Ya existe el cliente «ACME S.A.S.»
  Los 5 contactos de «Acme» pasarán a «ACME S.A.S.» y «Acme» se eliminará. No se puede deshacer.
                                                           [Cancelar]  [Unir clientes]
```

Si hay contactos con el mismo nombre en los dos, en lugar del botón de unir se muestran esos nombres y qué hacer. Al crear un cliente con un
nombre que ya existe no se ofrece unir: no hay nada que mover.

### 8.3 Mensajes y estados

| Situación | Mensaje |
|---|---|
| Sin contactos | "Aún no hay contactos. Crea el primero o impórtalos desde Excel." (sin permiso: "Aún no hay contactos.") |
| Los filtros no devuelven nada | "Ningún contacto coincide con los filtros." y **Limpiar filtros** |
| Contacto repetido | "Este cliente ya tiene un contacto con ese nombre." |
| Cliente repetido | "Ya existe el cliente «ACME S.A.S.»." |
| Unir dos clientes con contactos de igual nombre | "Los dos clientes tienen estos contactos: Ana Ruiz, Luis Mora. Elimina o cambia el nombre de uno de cada pareja y vuelve a intentarlo." |
| Eliminar un cliente con contactos | "El cliente tiene 5 contactos. Elimínalos o pásalos a otro cliente antes." |
| Otra persona lo modificó antes | "Otra persona modificó este contacto. Recarga los datos e inténtalo de nuevo." |
| Archivo que no es un `.xlsx` válido o está protegido con contraseña | "No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña." |

## 9. Criterios de aceptación

- [x] **CA-1** Dado un contacto "Ana Ruiz", área "Operación", cuando se busca `ruiz operacion`, entonces aparece; con `ruiz compras`, no.
- [x] **CA-2** Dado el teléfono `300 000 0001`, cuando se busca `300-000-0001` o `3000000001`, entonces aparece.
- [x] **CA-3** Dados contactos de dos clientes, cuando se filtra por cliente y área, entonces solo salen los que cumplen ambos, y el filtro
  de área solo ofrece las del cliente elegido.
- [x] **CA-4** Copiar el correo de `Ana Ruiz` deja `Ana Ruiz <ana@a.example>` en el portapapeles; el de `Ruiz, Ana`, `"Ruiz, Ana" <ana@a.example>`.
- [x] **CA-5** Llamar a `+57 (300) 000-0001 ext. 12` abre `tel:+573000000001`; copiarlo deja el texto original.
- [x] **CA-6** Un contacto sin correo, o sin teléfonos, no muestra los botones correspondientes; con solo teléfono secundario, la lista lo muestra.
- [x] **CA-7** Crear un contacto sin cliente o sin nombre devuelve `422` (o `400` si falta el campo) y no guarda nada. Con solo esos dos datos es
  válido, a mano y al importar, y la vista previa señala la fila que no trae teléfonos, correo ni WhatsApp.
- [x] **CA-8** Crear el cliente "Acme SAS" cuando existe "ACME S.A.S." devuelve `409`; crear "Acme" es válido.
- [x] **CA-9** Crear "ana ruíz" en un cliente que ya tiene "Ana Ruiz" devuelve `409`; en otro cliente es válido.
- [x] **CA-10** Crear un contacto con el área "infraestructura" cuando otro tiene "Infraestructura" la guarda como "Infraestructura". Modificar un
  contacto de "Operacion" a "Operación" conserva lo escrito, y el filtro sigue mostrando una sola área con todos sus contactos.
- [x] **CA-11** Modificar con una versión antigua devuelve `412`, y sin `If-Match`, `428`.
- [x] **CA-12** Eliminar un cliente con contactos devuelve `409`; sin contactos, `204`.
- [x] **CA-13** La vista previa no guarda nada: ni contactos, ni clientes, ni eventos de auditoría.
- [x] **CA-14** Dado que el teléfono de Ana se corrigió en ITMas, cuando se importa un archivo con el número anterior, entonces Ana conserva el
  corregido y la fila aparece como existente, con el teléfono principal señalado como distinto.
- [x] **CA-15** Un archivo con filas nuevas, existentes, repetidas y con errores importa solo las nuevas, crea los clientes que faltan y
  clasifica cada fila con su número de Excel, sus datos y su motivo.
- [x] **CA-16** Dos contactos del archivo con el mismo correo y distinto nombre se importan ambos, y el posible repetido se señala.
- [x] **CA-17** Se leen bien los teléfonos guardados como número, los encabezados en otro orden y con variantes, y la plantilla descargada y
  rellenada. La plantilla sin rellenar informa de cero contactos.
- [x] **CA-18** Se rechazan sin guardar nada ni agotar la memoria: un archivo que no es `.xlsx`, uno protegido, uno de más de 1 MB, uno de
  más de 2 000 filas y uno pequeño que se expande mucho al descomprimirse.
- [x] **CA-19** Crear, modificar y eliminar contactos y clientes, e importar, dejan eventos de auditoría con la persona y los valores de §12.3.
- [x] **CA-20** Sin sesión, cada endpoint devuelve `401`; sin el permiso, `403`. Con solo `contacts.read` se consulta, y todo cambio devuelve `403`.
- [x] **CA-21** Con 10 000 contactos, buscar y filtrar cumple RNF-1; importar 2 000 filas, también.
- [x] **CA-22** Con 360 px de ancho, la lista cumple RNF-2. Las pantallas cumplen WCAG 2.2 AA en ambos temas.
- [x] **CA-23** El manual explica los procesos del §17 y pasa las pruebas de coherencia.
- [x] **CA-24** Un contacto sin área aparece en la lista y al filtrar por **Sin área**, y no al filtrar por otra.
- [x] **CA-25** Dados "Acme" con 5 contactos y "ACME S.A.S." con 3, cuando se renombra "Acme" a "ACME SAS" y se confirma la unión, entonces queda
  "ACME S.A.S." con 8 contactos que conservan sus datos, "Acme" ya no existe y la auditoría lo registra (§12.3). Sin confirmar, nada cambia.
- [x] **CA-26** Si los dos clientes tienen a "Ana Ruiz", la unión devuelve `409`, nombra el contacto y no mueve ninguno.
- [x] **CA-27** Renombrar "Acme" a "ACME" (el mismo cliente con otra escritura) lo renombra sin ofrecer unir.

## 10. Análisis arquitectónico

### 10.1 Enfoques considerados

| Enfoque | A favor | En contra |
|---|---|---|
| **A. Lista de clientes y contactos enlazados (elegido por el solicitante)** | El filtro por cliente es fiable; renombrar se hace una vez; otros módulos podrán enlazar equipos o instancias a un cliente | Una pantalla más, la de clientes |
| B. Solo contactos, con el cliente como texto | Lo más rápido de construir | "Acme", "ACME S.A.S." y "Acme SAS" serían tres clientes y el filtro ocultaría contactos durante una emergencia |
| C. Módulo completo de clientes con los contactos en su ficha | La mejor base si ITMas girara alrededor de los clientes | Más grande, pide datos que nadie ha solicitado y obliga a entrar al cliente para ver un contacto |

Se eligió A porque evita los nombres repetidos sin construir más de lo solicitado.

### 10.2 Impacto por capa

- **Domain** (`Contacts/`): `Customer` y `Contact`, con sus reglas (RN-1 a RN-9) y objetos de valor para el teléfono y las claves de
  comparación. La regla del correo de la agenda pasa a `Domain/Common` para compartirla; `AgendaEmail` la sigue usando sin cambiar su
  comportamiento.
- **Application** (`Contacts/`): casos de uso, permisos, acciones de auditoría y los puertos de repositorios, consultas, unidad de trabajo
  y lectura del archivo (`IContactWorkbook`: filas leídas y plantilla). La clasificación de filas vive aquí y no conoce Excel.
- **Infrastructure:** repositorios, consultas, configuración de EF Core y el adaptador que lee y escribe `.xlsx`.
- **Api:** controllers delgados y DTO.
- **Frontend:** `features/contacts/`.

### 10.3 Decisiones técnicas (propuestas)

- **Comparación sin tildes propia, no la de PostgreSQL ni la de .NET.** La API funciona con `InvariantGlobalization`, y el rol que migra no
  tiene privilegios para instalar `unaccent`. El dominio calcula las claves con una tabla fija de letras latinas (cubre `á é í ó ú ü ñ ç` y el
  resto de Latin-1 y Latin Extended-A, y los acentos combinados) y se guardan en columnas. La misma función normaliza lo que se busca.
- **`DocumentFormat.OpenXml` 3.5.x** para leer y escribir `.xlsx`: licencia MIT, mantenida por Microsoft, compatible con .NET 10, con una sola
  dependencia y con un límite de caracteres por parte (`MaxCharactersInPart`) contra archivos que se expanden. Se descartan ClosedXML (arrastra
  cinco dependencias, entre ellas fuentes, que aquí no sirven), ExcelDataReader (solo lee, y la plantilla se escribe) y leer en el navegador
  (la validación debe estar en el servidor, §3.6). Es una dependencia de un solo módulo: basta con justificarla aquí (§12.5) y no requiere ADR.
- **Sin archivos guardados.** El navegador envía el mismo archivo en la vista previa y en la confirmación, igual que `dryRun` en las series de
  la agenda (SPEC-0006). No hay importaciones pendientes que guardar ni limpiar.
- **Cuerpo binario, no `multipart`.** El archivo viaja como cuerpo de la solicitud con su tipo MIME. Cabe en el límite de 1 MB de la API y de
  nginx, que **no cambian**, y conserva la protección CSRF de la cabecera `X-CSRF`.
- **Unir es una operación aparte, no un efecto de renombrar.** `PUT /customers/{id}` sigue respondiendo `409` si el nombre existe, y la unión
  tiene su propio endpoint con `dryRun`. Así un cambio de nombre nunca mueve contactos ni elimina un cliente sin una confirmación explícita.
- **Sin ADR ni enmienda.** Se respetan las capas, los permisos y la auditoría existentes.

### 10.4 Queda a criterio de quien implementa

Nombres de clases, forma de la disposición para el celular, uso de `BulkInsert` si hace falta para RNF-1, y los componentes Material de cada
pantalla, con los patrones de `features/inventory` y `features/agenda`.

## 11. Cambios de frontend

| Ruta | Pantalla | Permiso |
|---|---|---|
| `/contacts` | Lista con filtros; detalle, formulario y confirmación en diálogos | `contacts.read` |
| `/contacts/customers` | Clientes: buscar, crear, renombrar, unir y eliminar | `contacts.manage` |
| `/contacts/import` | Importación: archivo, vista previa y resultado | `contacts.manage` |

- **Menú:** grupo "Contactos" con "Contactos de emergencia" (`/contacts`, `contacts.read`) y "Clientes" (`/contacts/customers`, `contacts.manage`).
- El filtro y el campo de cliente son un autocompletado que busca en el servidor.
- Los filtros no se ponen en la dirección del navegador, porque pueden llevar datos personales.
- Copiar usa el `Clipboard` del CDK, que ya se usa. Llamar es un enlace real (`<a href="tel:…">`), no una navegación por código.
- Carga, error con reintento y vacío, como en las demás listas. Los textos de los contactos se muestran siempre como texto, nunca como HTML.
- La pantalla de auditoría muestra en español las acciones y los tipos de recurso nuevos.

## 12. Cambios de backend

### 12.1 Endpoints

Rutas bajo `/api/v1`. Los de escritura exigen `contacts.read` y `contacts.manage`.

| Método | Ruta | Permiso | Request | Response | Errores |
|---|---|---|---|---|---|
| GET | `/contacts` | `contacts.read` | `search`, `customerId`, `area` o `withoutArea=true` (no ambos), `sort` (`customer`, `name`, `area`, con `-` descendente), `page`, `pageSize` (máx. 100) | `200` página de contactos | 400, 401, 403 |
| GET | `/contacts/{id}` | `contacts.read` | — | `200` contacto + `ETag` | 401, 403, 404 |
| POST | `/contacts` | `contacts.manage` | contacto | `201` contacto + `ETag` | 400, 401, 403, 409, 422 |
| PUT | `/contacts/{id}` | `contacts.manage` | contacto + `If-Match` | `200` contacto + `ETag` | 400, 401, 403, 404, 409, 412, 422, 428 |
| DELETE | `/contacts/{id}` | `contacts.manage` | — | `204` | 401, 403, 404 |
| GET | `/contact-areas` | `contacts.read` | `customerId` | `200` `{ items: [{ name, count }], withoutArea }` | 400, 401, 403 |
| GET | `/customers` | `contacts.read` | `search`, `name` (el mismo cliente según RN-3), `page`, `pageSize` | `200` página de `{ id, name, contactCount, revision }` | 400, 401, 403 |
| GET | `/customers/{id}` | `contacts.read` | — | `200` cliente + `ETag` | 401, 403, 404 |
| POST | `/customers` | `contacts.manage` | `{ name }` | `201` cliente + `ETag` | 400, 401, 403, 409, 422 |
| PUT | `/customers/{id}` | `contacts.manage` | `{ name }` + `If-Match` | `200` cliente + `ETag` | 400, 401, 403, 404, 409, 412, 422, 428 |
| POST | `/customers/{id}/merge` | `contacts.manage` | `dryRun`; `{ targetCustomerId }` + `If-Match` del cliente que se elimina | `200` resultado de la unión | 400, 401, 403, 404, 409, 412, 422, 428 |
| DELETE | `/customers/{id}` | `contacts.manage` | — | `204` | 401, 403, 404, 409 |
| POST | `/contact-imports` | `contacts.manage` | `dryRun`; cuerpo `.xlsx` (`application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`) | `200` resultado (§12.2) | 400, 401, 403, 409, 413, 415, 422 |
| GET | `/contact-imports/template` | `contacts.manage` | — | `200` archivo `.xlsx` (`attachment`) | 401, 403 |

Contacto (petición): `{ customerId, name, position?, area?, email?, primaryPhone?, secondaryPhone?, whatsApp?, notes? }`. La respuesta añade `id`,
`customerName` y `revision`, y cada teléfono es `{ number, dial }`, donde `dial` es el número para marcar (RN-6). El detalle y la lista usan el
mismo contrato. Un `customerId` que no existe devuelve `422`.

Resultado de la unión: `{ dryRun, target: { id, name, contactCount, revision }, movedContacts, conflictingContacts: ["…"] }`. Con `dryRun=true` no se
guarda nada y los contactos de igual nombre vienen en `conflictingContacts` con `200`; sin `dryRun`, son un `409` cuyo mensaje los nombra. Un
`targetCustomerId` que no existe o que es el mismo cliente devuelve `422`. `contactCount` es el que tiene el cliente de destino en ese momento, o el
final si ya se unieron. Si a la vez alguien añade un contacto al cliente que se elimina, la transacción falla con `409` y basta con repetir.

### 12.2 Resultado de la importación

```text
{ dryRun, importId?, counts: { new, existing, repeated, invalid },
  newCustomers: ["…"], ignoredColumns: ["…"],
  rows: [{ row, status: "new" | "existing" | "repeated" | "invalid",
          customer, name, position, area, email, primaryPhone, secondaryPhone, whatsApp, notes,
          possibleDuplicate, withoutContactData, differentFields: ["primaryPhone", …], messages: ["…"] }] }
```

`importId` solo existe al confirmar. `rows` incluye todas las filas con datos; los campos llevan el texto leído del archivo, también en las filas con
errores; `messages` explica los errores; `possibleDuplicate` es RN-12, `withoutContactData`, RN-1, y `differentFields`, RN-14. Al confirmar, todo se guarda en una transacción: o se guardan todos los nuevos o ninguno. Si otra persona crea a la vez un contacto igual, se
devuelve `409` y basta con repetir.

### 12.3 Auditoría

| Acción | Recurso (`resourceType`) | Contenido |
|---|---|---|
| `contacts.contact.created` / `.updated` / `.deleted` | `contact` | Todos los campos antes y después, con el nombre del cliente. En una importación, además el `importId`. |
| `contacts.customer.created` / `.updated` / `.deleted` | `customer` | Nombre antes y después. En una importación, además el `importId`. |
| `contacts.customer.merged` | `customer` (el que se elimina) | Su nombre, el identificador y el nombre del cliente de destino, y cuántos contactos pasaron. Cada contacto que pasa deja además su `contacts.contact.updated` con el cliente anterior y el nuevo, y su versión aumenta. Sustituye al `.deleted` del cliente. |
| `contacts.import.completed` | `contact-import` | Los conteos. Nunca el contenido ni el nombre del archivo. |

Los eventos se guardan en la misma transacción que el cambio. Guardar sin cambiar ningún campo no genera evento ni cambia la versión. Las consultas,
las copias y las llamadas no se auditan (propuesta).

### 12.4 Configuración

No hay variables nuevas. Los límites de la importación son constantes.

## 13. Cambios de base de datos

Esquema `app`, migración `AddEmergencyContacts`:

| Tabla | Columnas | Restricciones e índices |
|---|---|---|
| `customers` | `id uuid`, `name varchar(150)`, `name_key varchar(150)`, `revision int`, `created_at`, `updated_at timestamptz` | Único `name_key` |
| `contacts` | `id uuid`, `customer_id uuid`, `name varchar(120)`, `name_key`, `position varchar(120) null`, `area varchar(80) null`, `area_key null`, `email varchar(254) null`, `primary_phone`, `secondary_phone varchar(40) null`, `whats_app varchar(60) null`, `notes varchar(1000) null`, `search_text text`, `revision int`, `created_at`, `updated_at timestamptz` | FK a `customers` con `RESTRICT`; único `(customer_id, name_key)`; índice `area_key` |

- `search_text` contiene los datos del contacto sin tildes y en minúsculas, y los teléfonos también solo en dígitos. No incluye el nombre del
  cliente, que se compara con su propia columna para que renombrarlo no obligue a reescribir sus contactos.
- Concurrencia: `revision` para el `ETag` y `xmin` en cada escritura, como en la agenda.
- Con el volumen de RNF-1 basta recorrer la tabla; no se añade `pg_trgm`, que exige privilegios que el rol que migra no tiene.
- Sin datos previos ni cambios de roles: los privilegios por defecto ya cubren las tablas nuevas. El `Down` elimina las dos tablas.

## 14. Consideraciones de seguridad

### 14.1 Datos personales

El módulo guarda nombres, correos y teléfonos de **personas ajenas a la organización**. Los ve quien tiene
`contacts.read` y, en los eventos de cambio, quien tiene `audit.read`.

- **`audit.read` deja ver los datos de los contactos en los eventos**, aunque la persona no tenga `contacts.read`: la auditoría es común a todos
  los módulos y no filtra por recurso. Se mantiene así (P-6), porque es un permiso de administración. SECURITY.md y el manual lo dicen.
- **Eliminar un contacto no borra sus datos de la auditoría**, que es de solo inserción y guarda los valores anteriores. Es la consecuencia de
  auditar los cambios. Hoy la auditoría no tiene retención definida (SECURITY.md, pendiente previo). Si alguien pidiera la supresión de sus datos,
  haría falta una operación aparte. Aceptado por la persona solicitante (§19, P-6).
- El formulario y el manual advierten que en las notas no van contraseñas ni datos sensibles.
- El repositorio es público: las pruebas, la plantilla y el manual usan solo datos ficticios (dominios `.example`). Nunca se sube un Excel real.

### 14.2 Amenazas (STRIDE)

| Amenaza | Mitigación |
|---|---|
| **I** Alguien sin permiso consulta o extrae el directorio | `contacts.read` en cada endpoint de consulta, página máxima de 100, límite de solicitudes global por usuario y sin exportación |
| **D** Archivo hostil: bomba de compresión, millones de celdas, XML anidado | 1 MB de entrada; límite de caracteres descomprimidos por parte y de partes; lectura secuencial que se detiene al pasar de 2 000 filas; `CancellationToken` |
| **T** Macros, fórmulas o vínculos externos en el archivo | Solo `.xlsx`; nunca se ejecutan, se calculan ni se siguen. El archivo no se guarda |
| **T** XML con DTD o entidades externas | El lector de Open XML las prohíbe; se comprueba con una prueba |
| **T** Texto con marcado en un campo | Angular lo muestra como texto. El manual de estilo prohíbe `innerHTML` aquí, con una prueba |
| **T** Un teléfono que inyecta otro esquema en el enlace | El enlace se construye con `tel:` y `dial`, que solo tiene `+` y dígitos |
| **T** Un nombre que añade destinatarios al pegar en Outlook | Entrecomillado y escape de RF-6; sin caracteres de control |
| **T** Unir por error dos clientes distintos, sin vuelta atrás | Confirmación con los dos nombres y el número de contactos; `If-Match`; un evento por contacto con el cliente anterior, que permite reconstruirlo a mano |
| **R** Alguien niega un cambio | Auditoría en la misma transacción, de solo inserción |
| **S/T** CSRF en la importación | Cabecera `X-CSRF` y comprobación de `Origin` existentes |
| **I** Datos en los logs | La API no registra la consulta ni los cuerpos (RNF-4) |

**Riesgo residual:** nginx registra las direcciones con lo que se busca, que puede ser el nombre de un contacto, igual que en los demás módulos. Los
logs solo los lee quien administra el servidor.

### 14.3 Revisión de `security`

Obligatoria antes de cerrar la spec: dependencia nueva, lectura de archivos y datos personales.

Hecha el 2026-12-15, sin hallazgos críticos. Encontró tres formas de agotar el servidor con un Excel de menos de 1 MB (un texto enorme repetido en
muchas celdas, elementos anidados y partes divididas en trozos). Están corregidas, con una prueba para cada una; los límites están en
[SECURITY.md](../../SECURITY.md).

## 15. Pruebas

| Criterio | Tipo | Prueba |
|---|---|---|
| CA-1, CA-2, CA-8 a CA-10 | unit + integration | Claves de comparación, teléfonos y áreas en el dominio; búsqueda y unicidad con PostgreSQL real |
| CA-3, CA-7, CA-11, CA-12, CA-24 | integration | Filtros combinados, validación, concurrencia y eliminación |
| CA-25 a CA-27 | unit + integration + frontend | Unión completa con PostgreSQL real, vista previa, contactos de igual nombre, contacto añadido a la vez; diálogo de confirmación |
| CA-4 a CA-6 | unit + frontend | `dial` en el dominio; formato de Outlook, enlaces y botones ausentes en el navegador |
| CA-13 a CA-16 | unit + integration | Clasificación de filas con un doble del lector; vista previa y confirmación completas |
| CA-17, CA-18 | unit | Adaptador con archivos generados en la prueba: números, encabezados, plantilla de ida y vuelta, corrupto, protegido, demasiadas filas y bomba de compresión |
| CA-19 | integration | Eventos y contenido, también en la importación |
| CA-20 | integration | `401` y `403` de cada endpoint |
| CA-21 | integration (colección de rendimiento) | 10 000 contactos e importación de 2 000 filas |
| CA-22 | frontend + verificación documentada | Nombres accesibles; revisión a 360 px y en ambos temas |
| CA-23 | frontend | `manual-consistency.spec.ts` |

## 16. Plan de implementación

El plan detallado, con interfaces y pruebas por tarea, está en
[`docs/superpowers/plans/2026-12-15-customer-emergency-contacts.md`](../../docs/superpowers/plans/2026-12-15-customer-emergency-contacts.md).

| # | Tarea | Agente | Archivos |
|---|---|---|---|
| 1 | Dominio: claves, teléfono, correo compartido, `Customer` y `Contact` | backend | `backend/src/Itmas3.Domain/Contacts/**`, `Domain/Common/**` |
| 2 | Permisos, auditoría, puertos y casos de uso de clientes y contactos | backend | `backend/src/Itmas3.Application/Contacts/**` |
| 3 | Persistencia, consultas y migración | database | `Infrastructure/Persistence/**`, `Infrastructure/Contacts/**` |
| 4 | API de clientes, contactos y áreas | backend | `backend/src/Itmas3.Api/{Contracts,Controllers}/Contacts/**` |
| 5 | Lectura de `.xlsx`, plantilla, clasificación y API de importación | backend | `Application/Contacts/Import/**`, `Infrastructure/Contacts/**`, `Directory.Packages.props` |
| 6 | Lista, detalle, copiar y llamar | frontend | `frontend/src/app/features/contacts/**`, menú y rutas |
| 7 | Formulario, clientes e importación; etiquetas de auditoría | frontend | `features/contacts/**`, `features/authorization/audit/**` |
| 8 | Manual de uso y documentación (ARCHITECTURE, SECURITY, modelo de amenazas) | architecture | `frontend/public/manual/**`, documentos |
| 9 | Suites completas, rendimiento y revisión de seguridad | testing, security | — |

Cada tarea incluye sus pruebas. El módulo sirve desde la tarea 6; la importación no bloquea la consulta.

## 17. Manual de uso

Categoría nueva: "Contactos de emergencia" (`contactos`).

| Proceso (`id`) | Acción | Permiso | Pantallas (`routes`) |
|---|---|---|---|
| `consultar-contactos` | nuevo: buscar, filtrar, copiar y llamar; qué hacer si no se abre ninguna aplicación de llamadas | `contacts.read` | `/contacts` |
| `gestionar-contactos` | nuevo: crear, modificar y eliminar; usar el indicativo del país | `contacts.read`, `contacts.manage` | `/contacts` |
| `gestionar-clientes` | nuevo: crear, renombrar, unir dos repetidos y eliminar | `contacts.read`, `contacts.manage` | `/contacts/customers` |
| `importar-contactos` | nuevo: plantilla, vista previa y por qué no se actualizan los existentes | `contacts.read`, `contacts.manage` | `/contacts/import` |
| `gestionar-politicas` | cambia: ejemplo de la política "Contactos de emergencia" | — | — |
| `consultar-auditoria` | cambia: contactos, clientes e importaciones en "Qué se registra" | `audit.read` | `/admin/audit` |

## 18. Trazabilidad (al implementar)

- **Commits/PRs:** `SPEC-0013: emergency contacts of the customers` (2026-12-16, en `main`). Aparte, `minor: move packages with new security
  advisories to their patches` actualiza dos dependencias con avisos de seguridad.
- **Archivos principales:** `Contacts/**` en `Domain`, `Application`, `Infrastructure` y `Api`; migración `AddEmergencyContacts`;
  `frontend/src/app/features/contacts/**`.
- **Revisiones:** `architecture`, `database` con `backend`, `security` y `testing`, con los hallazgos importantes resueltos.
- **Manual de uso actualizado:** los seis procesos del §17.

| Criterio | Pruebas principales |
|---|---|
| CA-1, CA-2 | `ContactTests`, `ContactSearchTests.CA01_CA02_*` |
| CA-3, CA-24 | `ContactSearchTests.CA03_*`, `CA24_*`; `contacts-page.spec.ts` |
| CA-4, CA-5, CA-6 | `PhoneNumberTests`, `ContactsTests.CA05_*`; `contact-format.spec.ts`, `phone-actions.spec.ts`, `contacts-page.spec.ts` |
| CA-7, CA-9, CA-10, CA-11 | `ContactHandlerTests`, `ContactsTests`, `ContactSearchTests.CA10_*`; `contact-form-dialog.spec.ts` |
| CA-8, CA-12, CA-27 | `TextKeysTests`, `CustomerHandlerTests`, `CustomersTests`; `customers-page.spec.ts`, `customer-name-dialog.spec.ts` |
| CA-13 a CA-16 | `ContactImportClassifierTests`, `ImportContactsHandlerTests`, `ContactImportTests`; `import-page.spec.ts` |
| CA-17, CA-18 | `ContactColumnsTests`, `OpenXmlContactWorkbookTests`, `ContactImportTests.CA17_*`, `CA18_*` |
| CA-19 | `ContactsTests`, `CustomersTests`, `ContactImportTests.CA19_*`; `audit-labels.spec.ts` |
| CA-20 | `ContactsAuthorizationTests`; `contacts.routes.spec.ts`, `contacts-page.spec.ts` |
| CA-21 | `ContactsPerformanceTests` |
| CA-22 | `contacts-page.spec.ts`, `phone-actions.spec.ts` (en parte) |
| CA-23 | `manual-consistency.spec.ts` |
| CA-25, CA-26 | `MergeCustomersHandlerTests`, `CustomersTests`; `merge-customers-dialog.spec.ts` |

Suites del 2026-12-15: backend 1700/1700 y frontend 753/753; compilación, formato y `npm audit --audit-level=high` sin fallos.

**Verificación final.** La persona solicitante confirmó el 2026-12-16 lo que las suites no cubren, y la spec pasó a `Implemented`. La
hizo ella, fuera de las suites; aquí consta su confirmación, sin mediciones ni capturas:

- **CA-22:** contraste, recorrido con el teclado y lector de pantalla. Antes se habían revisado las pantallas a 360 px y a tamaño de
  escritorio, en claro y en oscuro, con datos inventados: sin desplazamiento horizontal de la página y con los nombres de los botones correctos.
- **Con una cuenta real,** en la aplicación: crear la política, gestionar, unir, importar y ver la auditoría.
- **Con programas reales:** pegar el correo en Outlook (CA-4), abrir la aplicación de llamadas (CA-5), importar la plantilla rellenada en Excel
  (CA-17), y rechazar un libro protegido de verdad y uno de más de 1 MB a través de nginx (CA-18).

## 19. Propuestas y su estado

Respuestas de la persona solicitante del 2026-12-15. P-8 a P-10 quedaron aceptadas al aprobar la spec.

| # | Decisión | Estado |
|---|---|---|
| P-1 | Solo son obligatorios el cliente y el nombre. Una fila de Excel sin alguno de los dos no se importa. | **Corregida** por la persona solicitante (se proponía exigir también el área y algún medio de contacto) |
| P-2 | No hay dos contactos con el mismo nombre en un cliente; así se reconoce también que uno "ya existe" al importar. | Aceptada |
| P-3 | La importación guarda las filas válidas aunque otras tengan errores. | Aceptada |
| P-4 | Eliminar un contacto es definitivo en el directorio. | Aceptada |
| P-5 | Volumen de hasta 500 clientes y 10 000 contactos, y archivos de hasta 2 000 filas. | Aceptada |
| P-6 | La auditoría conserva los datos del contacto aunque se elimine, y los ve quien tenga `audit.read`. | Aceptada |
| P-7 | Una importación no se puede deshacer de una vez: la vista previa muestra todos los datos antes de guardar. | Aceptada |
| P-8 | Renombrar un cliente con el nombre de otro ofrece unirlos, con confirmación y sin vuelta atrás. Si los dos tienen un contacto con el mismo nombre, no se unen hasta que alguien lo resuelva (RN-15). Alternativa: conservar siempre el contacto del cliente de destino, y perder los datos del otro. | Aceptada (la unión la pidió la persona solicitante) |
| P-9 | El filtro de área incluye **Sin área**, porque el área ya no es obligatoria. Alternativa: esos contactos solo se encuentran por cliente o texto. | Aceptada |
| P-10 | Un contacto sin teléfonos, correo ni WhatsApp se guarda; la vista previa de la importación lo señala. Alternativa: rechazarlo, porque no sirve para comunicarse con nadie. | Aceptada |
