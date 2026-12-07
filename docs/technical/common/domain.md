# Common/Domain · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Common/Domain/Enums.cs`](../../../src/AuraStay.Web/Common/Domain/Enums.cs)

#### `BookingStatus`


Enums canónicos del dominio, compartidos por todos los módulos.

Viven aquí y no dentro de un slice porque los cruzan: la misma lista de
estados la usan Reservaciones, Reportes, Notificaciones y las APIs públicas.

Se persisten como CADENA, nunca como entero. El mapa está en
Common/Persistence/EnumMaps.cs y es la única fuente de verdad; la sección 9
de staydatabase.md documenta esas mismas cadenas. Por eso los valores
numéricos de estos enums no significan nada: renumerarlos no reinterpreta
datos guardados. Lo que no se puede cambiar sin migración de datos son las
cadenas.

#### `BlockKind`


`Internal` es el que da sentido a `ExportToIcal = false`: cortesías, staff e inventario son bloqueos solo contables, y publicarlos en las OTAs regalaría disponibilidad que sí existe.

#### `BlockKind.ExternalIcal`


No lo pone una persona, lo escribe la sincronización iCal. Vive en la misma tabla que los bloqueos manuales a propósito: así la disponibilidad, el calendario y el reporte de ocupación ya lo respetan sin tocar ni una consulta. Lo que sí lo distingue es que nace con `ExportToIcal = false`: reexportarlo a la OTA de la que vino le devolvería su propia reserva como si fuera nuestra.

#### `EventGuestKind`


**Solo adulto o menor, y no se usa para ninguna decisión automática.** Es lo que un coordinador anota de un invitado para organizar el evento: cuántos menús infantiles, cuántas tronas, cuántos asientos de adulto. Nada en el sistema cobra, restringe ni calcula a partir de esto.

**Aquí había siete clases y se retiraron.** Distinguían sexo y edad —mujer, hombre, abuela, abuelo, niña, niño y sin especificar—. El hotel no tiene por qué clasificar por su sexo a los invitados de un cliente: mucha gente es susceptible a cómo se la etiqueta, y la lista de una boda es justo donde más incomoda. Ninguna de esas seis distinciones decidía nada que la operación necesite.

**`Adult` es el valor por defecto**, y no por descarte: la inmensa mayoría de cualquier lista lo es, así que es el que ahorra clics al capturar noventa nombres. El que se marca a mano es el menor, que es el que cambia algo.

Se usa en un solo sitio: la lista de invitados de Solicitudes privadas.

#### `LuggagePieceKind`


Vive aquí y no en el slice porque se persiste: es la columna `ops.LuggagePieces.Kind`. La misma precaución que `TableStatus`.

#### `LostItemCategory`


`Documents` incluye cartera, pasaporte y tarjetas: lo que se trata como valor aunque nadie marque «alto valor».

#### `RuleDaysMask`


**Lunes es el bit 0.** Nunca convertir desde `DayOfWeek` con un desplazamiento directo: en .NET `Sunday = 0`, así que `1 << (int)dow` rota la máscara un día entero y cobra la tarifa del día equivocado sin fallar nada. Para eso está `RuleDaysMask.Of`.

#### `StockCategory`


ops: insumos y almacén 

Los mismos miembros, en el mismo orden, que los enums de la pantalla
(Features/Hospitality/Supplies/Models). Nombres distintos a propósito: un
tipo de dominio no se llama como uno de vista. Una prueba compara los
nombres de cada par, que es lo que permite convertir entre ellos.

#### `StockPayment`


Clasifica el gasto, nada más: no es un cobro de `core.Payments` ni un asiento de caja.

#### `ServiceOrderState`


Pedidos de Atención al huésped 

Los enums de la pantalla (`CareState`, `CareChannel`, `CareBilling`,
`CareCategory`) se quedan donde están: son el modelo de vista que ya usan el
panel y el portal. Estos son los que se escriben en `ops.ServiceOrders`, y
viven aquí porque una entidad no puede depender de una carpeta de Features.


`Cancelled` y `Reversed` son terminales; `Delivered` solo sale hacia `Reversed`. Deshacer una entrega es devolver dinero: lo hace otra operación, con autorización crítica, que retira el cargo del folio y reembolsa el cobro en la misma transacción.

#### `ServiceOrderBilling`


`Room` suma al folio de la reserva al entregar; `OnDelivery` escribe además el cobro en `core.Payments`, así que el saldo no se mueve; `Free` no toca dinero.

#### `CashShiftStatus`


Turnos y cortes de caja 

El modelo de la pantalla (`CashCutKind`) vive en Features; estos son los que
se escriben en `ops.CashShifts` y `ops.CashCuts`.


Solo un turno abierto por propiedad, y lo sostiene un índice filtrado: dos cajas abiertas a la vez harían que un cobro no supiera a cuál pertenece.

#### `CashCutType`


`Partial` (corte X) cuenta y deja el turno abierto; `Final` (corte Z) cuenta y lo cierra.

#### `LogoVariant`


Todas viven en `core.PropertyLogos`, una por forma. El nombre se quedó de cuando solo había logos.
