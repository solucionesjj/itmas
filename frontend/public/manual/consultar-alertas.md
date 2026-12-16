# Consultar las alertas

Las alertas son avisos que los módulos de ITMas publican cuando algo requiere atención. Las ves en la **campana** de la barra superior y
en la página **Alertas**.

**Quién puede hacerlo:** cualquier persona con sesión iniciada puede abrir la página **Alertas**, pero **solo ve las alertas de los módulos
para los que tiene permiso**. Cada módulo que publica alertas tiene su permiso, con la forma `alerts.<módulo>.read`
(_Ver las alertas de…_). Si no tienes ninguno, la página dice «No tienes permiso para ver alertas de ningún módulo.» y la campana no
aparece. Pide el permiso a quien administra las políticas. Ver [Qué puedo hacer: permisos y cómo solicitarlos](permisos-y-acceso).

## La campana

1. Mira la campana de la barra superior. El número es la cantidad de alertas **sin leer** (si son 100 o más, muestra «99+»). Sin número,
   no tienes ninguna pendiente. El número se actualiza solo, cada minuto, mientras la pestaña está a la vista.
2. Pulsa la campana para ver las últimas alertas sin leer: su severidad, el módulo que la publicó y hace cuánto se avisó.
3. Pulsa una alerta para abrir lo que señala; al hacerlo queda marcada como leída.

| Botón                        | Qué hace                                      |
| ---------------------------- | --------------------------------------------- |
| **Marcar todas como leídas** | Marca como leídas todas tus alertas sin leer. |
| **Ver todas**                | Abre la página **Alertas**.                   |

Si no hay pendientes, la campana dice «No tienes alertas sin leer.»

## La página Alertas

En **Alertas** ves la lista completa, de la más reciente a la más antigua, con su título, su mensaje, la severidad (**Crítica**, **Alta**,
**Media**, **Baja** o **Informativa**) y el módulo que la publicó.

1. Si quieres, filtra por **Fuente** (el módulo) y por **Severidad**. Los filtros se combinan; **Todas** quita el filtro.
2. Elige el estado: **Sin leer** (el que se muestra al entrar), **Todas** o **Resueltas**.
3. Si hay muchas, pasa de página con la paginación de abajo; puedes elegir 25, 50 o 100 por página.
4. Pulsa **Ver** en una alerta para ir a la pantalla relacionada. No todas la tienen.

## Leer y no leer

Cada alerta está leída o sin leer **para ti**: lo que marques no cambia lo que ven las demás personas.

| Botón                        | Qué hace                                                                                                                                                                                          |
| ---------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Marcar como leída**        | La quita de las pendientes y del número de la campana.                                                                                                                                            |
| **Marcar como no leída**     | La devuelve a las pendientes, por ejemplo para acordarte de revisarla después.                                                                                                                    |
| **Marcar todas como leídas** | En la página, marca las alertas que coinciden con los filtros actuales (**Fuente**, **Severidad** y estado), en todas las páginas de resultados. En la campana, marca todas tus alertas sin leer. |

## Qué significan «Avisada N veces» y «Resuelta»

- **Avisada N veces**: el módulo sigue detectando el mismo problema y lo vuelve a avisar cada cierto tiempo. En ese caso la alerta vuelve a
  estar **sin leer** para todas las personas, sube a lo más reciente y la lista indica cuántas veces se avisó y cuándo fue el primer aviso.
  Es la misma alerta: no se duplica. No todos los módulos vuelven a avisar.
- **Resuelta el…**: el módulo comprobó que el problema ya no existe y la cerró. Una alerta resuelta no vuelve a abrirse: si el problema
  reaparece, el módulo publica una alerta nueva. Las resueltas se ven con el estado **Resueltas** (o **Todas**) y ya no cuentan en la campana.

## Cuánto tiempo se guardan

Las alertas resueltas se borran solas a los 180 días de resolverse, junto con el estado de lectura de cada persona. Las que siguen sin
resolver no se borran.

## Resultado

Sabes qué requiere tu atención y qué ya revisaste. El estado de lectura es personal: otras personas no lo ven y no queda en la auditoría.

## Problemas frecuentes

| Situación                                              | Qué hacer                                                                                                 |
| ------------------------------------------------------ | --------------------------------------------------------------------------------------------------------- |
| No veo la campana                                      | No tienes permiso para ver las alertas de ningún módulo. Pide al menos un permiso `alerts.<módulo>.read`. |
| «No tienes permiso para ver alertas de ningún módulo.» | Es lo mismo: pide el permiso al equipo que administra las políticas.                                      |
| Una alerta que veía ya no está                         | Se resolvió, o te retiraron el permiso de ese módulo. Elige **Resueltas** o **Todas** para buscarla.      |
| «No tienes alertas sin leer.»                          | No hay nada pendiente. Elige **Todas** para ver también las que ya leíste.                                |
| «No hay alertas con estos filtros.»                    | Cambia la **Fuente**, la **Severidad** o el estado.                                                       |
| «No se pudieron cargar las alertas.»                   | Pulsa **Reintentar**. Si sigue fallando, avisa a quien administra ITMas.                                  |
| Una alerta leída volvió a salir como sin leer          | El módulo la volvió a avisar: mira «Avisada N veces».                                                     |
