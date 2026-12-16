# Insumos, compras y conteos · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/supplies.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `Supplies` y modales: presentación · apartado 121

Insumos y almacén adopta cuatro KPI con la superficie pastel compartida, iconos con tinta contenida, cifras de 1.85 rem y títulos/pies de 14 px. Los pies arrancan alineados y la rejilla pasa de cuatro a dos y una columna. Se conserva cada cálculo y caption. El resumen de compras también usa la base pastel; las barras de gasto comparten un tono de marca y las categorías del catálogo se presentan de manera uniforme. Los estados reales de stock y variación siguen comunicándose con su color.

Nuevo/Editar insumo se organiza en Ficha, Almacén/existencias y Costo/proveedor. Registrar movimiento pasa de 500 a un máximo de 1040 px y separa Insumo/cantidad/resultado de Referencia/costos/notas; selector de tipo con selección pastel. Conteo y hoja de impresión llegan hasta 1280 px, filtros y resúmenes con lectura de 14 px y resumen de una columna en móvil. Pie visible, cuerpo desplazable y tabla de conteo sin un segundo scroll vertical interno. En móvil la tabla conserva desplazamiento horizontal; la acción larga de confirmar puede crecer para leerse completa. Hoja con tabla desplazable solo en pantalla y diseño de impresión conservado. Los modales quedan dentro de supply-page para limitar los estilos mediante Supplies.razor.css y ::deep, sin alterar HardwareDialog ni otras vistas. Alta/edición y movimiento reciben Busy, deshabilitan su fieldset y cancelación mientras se guardan. Los cinco bloques @code de la página y sus cuatro modales se verificaron sin cambios.


### [`Features/Hospitality/Supplies/Services/SupplyCountService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyCountService.cs)

#### `SupplyCountService`


**Lo que la pantalla cambia para conectarse**, frente al mock:

- `ApplyCountAsync(draft)` ya no recibe el responsable ni la sesión: el responsable sale de `draft.CounterId`, buscado en `GetStaffAsync`, y la sesión la pone el servidor.
- El personal es el de la propiedad, con ids `Guid`; ya no hay «sample-ana».
- El historial empieza vacío: los dos ejemplos del mock no se siembran.

Mismo permiso que el resto del almacén: `Unidades · editar` para aplicar.

### [`Features/Hospitality/Supplies/Services/SupplyCountStore.cs`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyCountStore.cs)

#### `SupplyCountStore`


**Sustituye a `SupplyMockService.ApplyCountAsync`** con el mismo borrador (`SupplyCountDraft`) y el mismo historial (`SupplyCountHistoryRow`).

**Un lote, un `SaveChanges`.** Cabecera, partidas, movimientos de ajuste y existencias se confirman o se revierten juntos. Llamar en bucle al registro unitario de movimientos dejaría medio conteo aplicado al primer fallo.

**El formulario no es autoridad.** Del borrador se toma qué insumos se contaron, cuánto, por qué, la versión que tenía la pantalla y quién se declara responsable. El saldo, el costo, el nombre y la ubicación se releen de la fila.

#### `SupplyCountStore.GetStaffAsync()`

En `return [.. users.Select(u => new SupplyCountStaff(u.Id.ToString(), u.FullName))];`:

A texto aquí y no en SQL, que lo devolvería en mayúsculas.

#### `SupplyCountStore.ApplyAsync()`


**Parámetro `recordedBy`:** El usuario de la sesión. Nunca uno elegido en pantalla.

El PIN de mostrador no se guarda ni se verifica: no hay todavía un directorio con PIN contra el que comprobarlo. El responsable queda como declarado y quien registra, como comprobado.

En `foreach (var entry in captured)`:

Se valida todo antes de tocar una existencia.

#### `SupplyCountStore.Line()`


Mismas reglas que la vista previa: activo, entre 0 y un millón, hasta tres decimales y solo en kg y litros, y motivo cuando no cuadra.

#### `SupplyCountStore.Counts()`

### [`tests/Support/Fixtures/SupplyMockService.Counts.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/SupplyMockService.Counts.cs)

Datos de prueba. Desde el 9 de diciembre de 2026 vive en el proyecto de pruebas y la aplicación no lo usa: la «semilla» que se menciona abajo es la de la base temporal de las pruebas.

#### `SupplyMockService.ApplyCountAsync()`

En `foreach (var entry in draft.Captured)`:

Se valida todo antes de tocar una existencia; un error no deja un conteo parcial.

#### `SupplyMockService.SeedCountHistory()`

En `var ana = new SupplyCountStaff("sample-ana", "Ana López");`:

Ejemplos independientes de los saldos actuales: no vuelven a aplicar ajustes.

### [`tests/Support/Fixtures/SupplyMockService.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/SupplyMockService.cs)

Datos de prueba. Desde el 9 de diciembre de 2026 vive en el proyecto de pruebas y la aplicación no lo usa: la «semilla» que se menciona abajo es la de la base temporal de las pruebas.

#### `SupplyMockService.Seed()`

En `foreach (var (index, quantity, previous, payment, days) in new[] { (0, 5m, 260m, SupplyPayment.Transfer, 10...`:

Compras históricas previas al saldo de apertura: no vuelven a sumar existencias.

### [`Features/Hospitality/Supplies/Services/SupplyRules.cs`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyRules.cs)

#### `SupplyRules`


Viven aquí para que las pruebas del mock cubran también el servicio real: si una regla cambia en un sitio, cambia en los dos.

#### `SupplyRules.ValidateItem()`

#### `SupplyRules.Actor()`


El servicio real lo toma de la sesión; nunca de un campo del cliente.

#### `SupplyRules.After()`


Un conteo trae el total físico, no un incremento: el saldo pasa a ser exactamente lo contado.

#### `SupplyRules.Kpis()`


No dependen de los filtros de las pestañas. Un insumo sin costo conocido aporta cero al valor del almacén. «Este mes» excluye fechas futuras.

#### `SupplyRules.ToStock()`


dominio ↔ vista 

Los pares tienen los mismos miembros en el mismo orden; una prueba lo
comprueba por nombre. Por eso basta con la conversión numérica.

### [`Features/Hospitality/Supplies/Services/SupplyService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyService.cs)

#### `SupplyService`


**Misma superficie que `SupplyMockService`, sin el nombre de quien registra.** El mock lo recibía como texto; aquí sale de la sesión, con su id, y el cliente no puede firmar por otro.

**Una compra es una entrada con pago.** No hay tabla de compras: la pestaña «Compras y costos» proyecta las entradas que llevan costo y forma de pago. Así el gasto tiene una sola fuente y no puede sumar distinto en dos sitios.

**Todo cambio de saldo es una sola transacción**: movimiento, existencia, costo de referencia y compra van en el mismo `SaveChanges`. El contador `E.SupplyItem.Version` es token de concurrencia: si dos personas registran a la vez sobre el mismo insumo, la segunda falla y relee. Lo mismo pasa al repetir un comando ya aplicado, así que un doble clic no duplica stock ni gasto.

**Las reglas no están aquí** sino en `SupplyRules`, y se evalúan contra la fila recién leída, nunca contra el saldo que trae el formulario.

**Escribir pide `units:edit`.** La política de la página solo deja entrar a verla.

#### `SupplyService.GetSnapshotAsync()`

#### `SupplyService.GetNextSkuAsync()`


Solo una sugerencia. Si dos personas dan de alta a la vez, el índice único hace fallar a la segunda y se le pide repetir.

#### `SupplyService.SaveAsync()`

En `if (row.Stock != before)`:

El saldo no cambia sin dejar huella: el alta con existencia abre con
una entrada (que no es compra) y corregirlo al editar es un ajuste.

#### `SupplyService.RegisterMovementAsync()`

En `if (draft.Kind == SupplyMovementKind.Entry)`:

Una entrada es siempre compra: guarda el costo que tenía el insumo
antes, leído de la fila y no del formulario, y pasa a ser el nuevo
costo de referencia. Una cortesía también, a cero.

#### `SupplyService.RequireEditAsync()`

### [`Features/Hospitality/Supplies/Supplies.razor`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/Supplies.razor)

En `private string Actor => CurrentUser.FullName ?? "ti";`:

Solo para el aviso: quien firma el movimiento lo decide el servicio
a partir de la sesión, no este texto.

### [`Features/Hospitality/Supplies/SupplyCountModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/SupplyCountModal.razor)

En `if (Draft.Blind && Draft.AdjustmentCount > 0) { Draft.WasBlind = true; Draft.Blind = false; _blindReview = ...`:

La conciliación final revela los faltantes para pedir su motivo sin sesgar la captura.

### [`Features/Hospitality/Supplies/SupplyPurchases.razor`](../../../src/AuraStay.Web/Features/Hospitality/Supplies/SupplyPurchases.razor)

En `private int _page = 1;`:

Diez por página, como el historial de movimientos. El resumen y las
barras siguen sumando todo lo filtrado, no solo la página visible.

## Pruebas

### Presentación de tarjetas y modales · 15 de diciembre de 2026

Compilación final: 0 errores y 0 advertencias. 69/69 pruebas de SupplyTests, SupplyRulesTests, SupplyPurchaseTests y SupplyCountTests; filtro FullyQualifiedName~AuraStay.Tests.Hospitality.Supply&FullyQualifiedName!~SqlTests. No se ejecutaron pruebas SQL ni la suite completa. Chromium: doce combinaciones de KPI y 96 de modales a 320/390/768/1024/1280/1568 px, claro/oscuro; sin desbordamientos del cuerpo ni errores de página, con acciones dentro de pantalla. Se verifican edición del primer insumo, unidad de medida bloqueada por historial, fracciones, total de compra $20.00, cortesía a cero y readonly, bloqueo de salida negativa, ajuste a cero con motivo, modo ciego sin saldos y sin Igualar al sistema, pestaña de historial y hoja con doce filas. Emulación de impresión conserva la tabla visible sin overflow horizontal de pantalla. KPI sin cambios: $13,816.00, $832.00, 5 y 3. Capturas de escritorio y móvil inspeccionadas. No se guardaron insumos, compras, movimientos ni conteos. Evidencia: %TEMP%/aurastay-staff-cash-qa/supplies-results.json, supplies-*.png y supply-*.png; script %TEMP%/aurastay-supplies-qa.cjs. Vista http://localhost:5183/hospitality/supplies; sin commit, PR ni despliegue.


### [`tests/Hospitality/SupplyCountStoreSqlTests.cs`](../../../tests/AuraStay.Tests/Hospitality/SupplyCountStoreSqlTests.cs)

#### `SupplyCountStoreSqlTests`


Lo que se prueba es lo que pedía el traspaso: que el conteo cuadrado deje rastro sin crear movimientos, que el lote se aplique entero o nada, y que un reintento o una carrera no dupliquen ajustes. Cada prueba crea sus propios insumos para no tocar los de la semilla ni los de otra prueba.

#### `SupplyCountStoreSqlTests.A_square_count_is_audited_without_movements()`


Era lo que se perdía: sin cabecera, un conteo sin diferencias no dejaba ninguna fila y nadie podía demostrar que la bodega se revisó.

#### `SupplyCountStoreSqlTests.One_invalid_line_leaves_the_whole_count_unapplied()`


La segunda partida no trae motivo. La primera era válida, y aun así no se ajusta: el lote se valida entero antes de tocar una existencia.

#### `SupplyCountStoreSqlTests.A_count_against_an_outdated_item_is_rejected()`


La pantalla contó contra un saldo que ya no existe; ajustar contra el nuevo sería inventar la diferencia.

#### `SupplyCountStoreSqlTests.Store()`
