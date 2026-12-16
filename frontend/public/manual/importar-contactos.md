# Importar contactos desde Excel

Un archivo de Excel sirve para cargar muchos contactos a la vez. ITMas muestra primero qué pasará con cada fila y no guarda nada hasta que
lo confirmas.

**Quién puede hacerlo:** `contacts.read` y `contacts.manage` (*Gestionar los contactos de emergencia*).

## Preparar el archivo

1. En **Contactos → Contactos de emergencia**, pulsa **Importar Excel**.
2. Pulsa **Descargar plantilla** y escribe un contacto por fila. Solo son obligatorias las columnas **Cliente** y **Contacto**.
3. Escribe los teléfonos con el indicativo del país, por ejemplo `+57 300 000 0001`.
4. No escribas contraseñas ni datos sensibles en las notas.

También puedes usar tu propio archivo si la primera fila con datos tiene los encabezados, en cualquier orden. Se lee la primera hoja visible,
con un máximo de 2 000 filas y 1 MB. El archivo no se guarda en ITMas. Las columnas con otros encabezados se ignoran, y también las filas que
solo tienen datos en ellas.

Una fecha escrita en una celda con formato de fecha se lee como un número, porque así la guarda Excel. Si necesitas una en las notas, escríbela
como texto.

| Dato | Encabezados que se reconocen |
|---|---|
| Cliente (obligatorio) | Cliente, Entidad |
| Nombre (obligatorio) | Contacto, Contacto (Nombre), Nombre |
| Cargo | Cargo |
| Área | Área, Área a la que pertenece |
| Correo | Correo electrónico, Correo |
| Teléfono principal | Número telefónico principal, Teléfono principal, Teléfono |
| Teléfono secundario | Número telefónico secundario, Teléfono secundario |
| WhatsApp | Usuario WhatsApp, WhatsApp |
| Notas | Notas |

## Revisar e importar

1. Pulsa **Elegir archivo de Excel**.
2. Revisa la **vista previa**: cuántos contactos son nuevos, cuáles ya existen, cuáles están repetidos y cuáles tienen errores. Con **Ver**
   eliges qué filas mostrar, y **Motivo** explica qué pasa con cada una.
3. Mira con atención los clientes junto a la marca **Revisa**: son los que se crearán. Un cliente mal escrito se crea como uno nuevo.
4. Si hay algo que corregir, cámbialo en Excel, guarda el archivo y pulsa **Elegir otro archivo**.
5. Pulsa **Importar … contactos**. Las filas con errores no se importan; las demás, sí.

Una importación **no se puede deshacer de una vez**: habría que eliminar los contactos uno a uno.

## Por qué no se actualizan los contactos que ya existen

Los datos que valen son los de ITMas. Importar solo agrega: si un contacto ya existe (mismo cliente y mismo nombre), se omite aunque en el
archivo tenga otros datos. Así, un archivo antiguo no borra una corrección hecha en ITMas.

Las filas con la marca **distinto** tienen un dato que no coincide. Elige **Omitidos con datos distintos** para verlas y, si el archivo tiene
razón, [modifica el contacto](gestionar-contactos) a mano.

## Si un cliente quedó mal escrito

1. [Únelo al cliente correcto](gestionar-clientes).
2. **Corrige también el archivo de Excel.** Si no, la próxima importación creará el cliente de nuevo.

## Resultado

La pantalla dice cuántos contactos se importaron y qué clientes se crearon. Pulsa **Ver los contactos** para consultarlos o
**Importar otro archivo** para seguir.

## Problemas frecuentes

| Situación | Qué hacer |
|---|---|
| "No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña." | En Excel, usa **Guardar como** con el tipo **Libro de Excel (.xlsx)**. Un `.xls` o un `.csv` no sirven. |
| "El archivo supera 1 MB. Divídelo en varios." | Quita imágenes y hojas que no hagan falta, o reparte las filas en varios archivos. |
| "Falta la columna «…»." | Añade ese encabezado en la primera fila con datos. |
| Una fila dice "Otro contacto de este cliente tiene el mismo correo." | Se importa igual, porque varias personas pueden compartir un buzón. Revisa si es la misma persona con el nombre escrito de otra forma. |
| El botón **Importar 0 contactos** está desactivado | No hay contactos nuevos en el archivo. |
| No veo **Importar Excel** | Necesitas el permiso `contacts.manage`. Ver [Qué puedo hacer: permisos y cómo solicitarlos](permisos-y-acceso). |
