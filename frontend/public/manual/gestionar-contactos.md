# Crear, modificar y eliminar contactos

Los contactos de emergencia se pueden crear uno a uno o [importar desde Excel](importar-contactos). Solo son obligatorios el **cliente** y el
**nombre**; lo demás se puede completar después.

**Quién puede hacerlo:** `contacts.read` y `contacts.manage` (*Gestionar los contactos de emergencia*).

## Crear un contacto

1. En **Contactos → Contactos de emergencia**, pulsa **Nuevo contacto**.
2. Elige el **Cliente** de la lista. Si no existe, escribe su nombre y elige **Crear el cliente «…»**.
3. Escribe el **Nombre**. En un mismo cliente no se repite: si dos personas se llaman igual, distínguelas en el nombre, por ejemplo
   "Ana Ruiz (Contabilidad)".
4. Completa los datos que tengas. En **Área** se sugieren las que ya existen, para no escribir la misma de varias formas.
5. Escribe los teléfonos **con el indicativo del país**, por ejemplo `+57 300 000 0001`: ITMas no lo adivina. Una extensión va al final, por
   ejemplo `+57 601 000 0001 ext. 12`.
6. Pulsa **Crear contacto**.

**No escribas contraseñas ni datos sensibles en las notas.** Las ve todo el que puede consultar los contactos.

## Modificar un contacto

1. Pulsa los tres puntos de su fila y elige **Editar**.
2. Cambia lo que necesites, también el cliente, y pulsa **Guardar**.

## Eliminar un contacto

Pulsa los tres puntos de su fila, elige **Eliminar** y confirma. No se puede deshacer.

Al eliminarlo desaparece de los contactos, pero **la auditoría conserva sus datos**: guarda quién lo creó, modificó o eliminó y qué datos
tenía. Los ve quien tiene el permiso `audit.read` (ver [Consultar la auditoría](consultar-auditoria)).

## Resultado

El contacto aparece en la lista para todas las personas que pueden consultarla.

## Problemas frecuentes

| Situación | Qué hacer |
|---|---|
| "Este cliente ya tiene un contacto con ese nombre." | Modifica el contacto que ya existe o distingue a la persona en el nombre. |
| El teléfono no es válido | Usa solo dígitos, espacios, guiones, puntos, paréntesis y un `+` al inicio, con 3 a 15 dígitos. |
| "Otra persona modificó este contacto. Recarga los datos e inténtalo de nuevo." | Alguien lo cambió antes que tú: cierra el formulario, ábrelo otra vez y repite el cambio. |
| "Elige un cliente de la lista." | No basta con escribir el nombre: elígelo en la lista o elige **Crear el cliente «…»**. |
| No veo **Nuevo contacto** | Necesitas el permiso `contacts.manage`. Ver [Qué puedo hacer: permisos y cómo solicitarlos](permisos-y-acceso). |
