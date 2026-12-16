# Encontrar un contacto y llamarlo

En **Contactos → Contactos de emergencia** están las personas de cada cliente a las que se puede llamar o escribir: su cargo, su área, su
correo, sus teléfonos y su WhatsApp.

**Quién puede hacerlo:** `contacts.read` (*Consultar los contactos de emergencia*).

## Encontrar el contacto

1. Escribe en **Buscar por nombre, cargo, correo, teléfono…**. No importan las mayúsculas ni las tildes, y un teléfono se encuentra aunque
   lo escribas sin espacios ni guiones.
2. Si quieres, filtra por **Cliente** y por **Área**. Los filtros se combinan. **Sin área** muestra los contactos que no la tienen.
3. Si quieres, ordena la lista con los encabezados **Cliente**, **Contacto** o **Área**. En el celular, con **Ordenar por**.
4. Pulsa el nombre de la persona para ver todos sus datos, también el teléfono secundario, el WhatsApp y las notas.

**Limpiar filtros** vuelve a mostrar todos los contactos. Si una persona no tiene teléfono principal, la lista muestra el secundario.

## Copiar y llamar

| Botón | Qué hace |
|---|---|
| **Copiar el teléfono** | Copia el número tal como está escrito. |
| **Llamar** | Abre la aplicación de llamadas del equipo con el número. En un móvil, la del teléfono. |
| **Copiar el correo** | Copia el nombre y la dirección, por ejemplo `Ana Ruiz <ana.ruiz@cliente-a.example>`. Pégalo en **Para** de Outlook. |

## Resultado

Tienes el dato copiado o la llamada lista para iniciar. ITMas no registra las llamadas ni los correos.

## Problemas frecuentes

| Situación | Qué hacer |
|---|---|
| Pulso **Llamar** y no se abre nada | El equipo no tiene una aplicación para llamar, o no está elegida como predeterminada. Pide que te configuren una (por ejemplo, Teams) para los enlaces de tipo `tel`, o copia el teléfono y márcalo. |
| La llamada no sale, aunque la aplicación se abre | Puede faltar el indicativo del país. Pide a quien gestiona los contactos que lo añada, por ejemplo `+57 300 000 0001`. |
| La aplicación no marca la extensión | Las extensiones no se marcan solas: están escritas junto al número. |
| "No se pudo copiar" | El navegador no lo permitió: selecciona el dato y cópialo a mano. |
| "Ningún contacto coincide con los filtros." | Pulsa **Limpiar filtros** o busca con menos palabras. |
| No veo **Contactos** en el menú | Necesitas el permiso `contacts.read`. Ver [Qué puedo hacer: permisos y cómo solicitarlos](permisos-y-acceso). |
