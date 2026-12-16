# Administrar y unir clientes

En **Contactos → Clientes** están los clientes de los contactos de emergencia y cuántos contactos tiene cada uno. Desde ahí se crean, se
renombran, se unen los que están repetidos y se eliminan los que no tienen contactos.

**Quién puede hacerlo:** `contacts.read` y `contacts.manage` (*Gestionar los contactos de emergencia*).

## Crear o renombrar un cliente

- Para crearlo, pulsa **Nuevo cliente**, escribe el **Nombre** y pulsa **Crear cliente**.
- Para renombrarlo, pulsa los tres puntos de su fila, elige **Renombrar o unir**, cambia el nombre y pulsa **Guardar**.

Dos nombres son el mismo cliente si solo cambian las mayúsculas, las tildes, los espacios, los puntos o las comas: "ACME S.A.S." y "Acme SAS"
son el mismo; "Acme" es otro.

## Unir dos clientes repetidos

Si "Acme" y "ACME S.A.S." son la misma empresa:

1. En la fila del que sobra ("Acme"), pulsa los tres puntos y elige **Renombrar o unir**.
2. Escribe el nombre del que debe quedar ("ACME S.A.S.") y pulsa **Guardar**.
3. ITMas avisa de que ya existe y dice cuántos contactos pasarán de uno a otro. Revisa los dos nombres.
4. Pulsa **Unir clientes**.

Los contactos pasan al cliente que queda y el otro se elimina. **No se puede deshacer.**

Si los dos clientes tienen un contacto con el mismo nombre, no se unen y se muestra cuáles son. Elimina o cambia el nombre de uno de cada
pareja y vuelve a intentarlo: ITMas no elige qué datos conservar.

**Corrige también tu archivo de Excel.** Si el nombre mal escrito sigue en él, la próxima importación creará ese cliente de nuevo.

## Eliminar un cliente

Pulsa los tres puntos de su fila, elige **Eliminar** y confirma. Solo se puede si no tiene contactos.

## Resultado

El cambio se ve de inmediato en la lista y en el filtro de los contactos.

## Problemas frecuentes

| Situación | Qué hacer |
|---|---|
| "Ya existe el cliente «…»." al crearlo | Usa el que ya existe. |
| "El cliente tiene 5 contactos. Elimínalos o pásalos a otro cliente antes." | Modifica o elimina sus contactos, o únelo a otro cliente. |
| "Los dos clientes tienen estos contactos: …" | Elimina o cambia el nombre de uno de cada pareja en [los contactos](gestionar-contactos) y repite la unión. |
| "Otra persona modificó este cliente. Recarga los datos e inténtalo de nuevo." | Alguien lo cambió antes que tú: actualiza la pantalla y repite el cambio. |
| No veo **Clientes** en el menú | Necesitas el permiso `contacts.manage`. Ver [Qué puedo hacer: permisos y cómo solicitarlos](permisos-y-acceso). |
