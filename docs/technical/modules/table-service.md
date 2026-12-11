# Servicio de mesa, cuentas y propinas · notas técnicas

Fase 4 de la propuesta de vistas por perfil ([`dashboard-views-proposal.md`](dashboard-views-proposal.md)). La maqueta aprobada el 11 de diciembre de 2026 son los tableros Servicio, Cuentas y Propinas de [`docs/design/dashboard-views/`](../../design/dashboard-views/README.md). Las tablas están en [`staydatabase.md`](../../../staydatabase.md), sección 5.

## Código

### [`Common/Persistence/Entities/RestaurantServiceEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/RestaurantServiceEntities.cs)

#### `TableOrderLine`

Tiene el estado `Pending` («Por mandar») antes de `InKitchen`, que la propuesta no tenía: en la maqueta el mesero anota varios platillos y los manda juntos. `SentAtUtc` guarda cuándo salieron a cocina, para «Tiempos del servicio».

#### `TableCheck`

Lleva `Code` (`CHK-0412`), que la propuesta no tenía: la maqueta lo enseña en el recibo y en Propinas, y es lo que se escribe en `ChargeReference` al cargar al folio.

### [`Common/Persistence/Configurations/RestaurantServiceConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/RestaurantServiceConfigurations.cs)

#### `TableCheckConfiguration`

`CK_TableChecks_RoomTip` y `CK_TableChecks_CashTip` dejan la propina de terminal solo a las cuentas que se pagan con terminal. Al folio va solo el consumo; si un hospedado deja propina, es en efectivo.

### [`Common/Persistence/Configurations/CoreConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/CoreConfigurations.cs)

#### `PaymentConfiguration`

`CK_Payments_Owner` exige exactamente uno de `BookingId` y `TableCheckId`. Con los dos, `PaymentService.SyncPaidAmountAsync()` sumaría al pago de la estancia lo que se cobró en el restaurante. Un hospedado que paga la mesa con tarjeta deja un cobro de la cuenta, no de su reserva.

### Lecturas de `core.Payments` que cambiaron

- **`PaymentService`:** el libro de Pagos une los cobros con su reserva, así que los cobros de mesa no aparecen ahí. El reembolso solo recalcula `PaidAmount` si el cobro tiene reserva.
- **`DashboardService.CollectionsAsync()` y `ReportingService.PaymentRowsAsync()`:** dejan fuera `PaymentType.Tip`. La propina no es ingreso del negocio.
- **`CashShiftStore`:** no cambia. Toma todo lo sellado con el turno, así que los cobros de mesa y sus propinas entran al corte, que es lo decidido.

## Servicios

Todos están en [`Features/Restaurant/TableService/Services/`](../../../src/AuraStay.Web/Features/Restaurant/TableService/Services/). Los stores reciben la propiedad y el usuario; `TableServiceDesk` pone la sesión y los permisos del módulo Restaurante:

- ver la mesa pide **Ver**;
- comandar y cobrar piden **Editar**;
- repartir propinas pide **Crítico**, que es del encargado.

### `TableOrderStore`

#### `ReadAsync()`

Es `internal` y la comparten la comanda y las cuentas, para que las dos pantallas calculen igual los choques, los totales y las sillas. Los choques no se guardan: corregir las etiquetas de un platillo en la carta corrige los avisos.

#### `AddLineAsync()`

- Copia el nombre y el precio del platillo: si la carta cambia, la comanda ya pedida no.
- Si la silla ya está en una cuenta abierta, el platillo nuevo cae en ella. Así lo que pide alguien de «Lo pendiente» no se queda fuera.
- No bloquea un platillo que choca con una alergia: avisa. El mesero confirma con el comensal.

#### `ServeKitchenAsync()` y `ServeAsync()`

«Servir todo» deja en cocina lo que choca con una alergia. Eso se sirve uno por uno, con `confirmClash`.

### `TableCheckStore`

#### `SplitAsync()`

Rehace las cuentas abiertas en una transacción y no toca las cobradas. El folio `CHK-0000` se calcula y se reintenta si otra mesa lo toma a la vez, igual que el folio de turno de caja.

#### `PayAsync()`

**Requisitos:** que todo lo de la cuenta esté servido y que haya caja abierta, salvo un cargo al folio sin propina.

**Al folio:** suma el consumo a `ServicesAmount` y `TotalAmount` de la reserva, que tiene que estar en casa, y escribe el código de la cuenta en `ChargeReference`. No deja cobro: lo paga la estancia en su salida.

**Con terminal o en efectivo:** deja un cobro `Full` de la cuenta, sin reserva.

**La propina:** va siempre como un cobro aparte, `Tip`. Todo lo que cobra la mesa se sella con el turno abierto, como en recepción.

### `TipPayoutStore`

#### `PayoutAsync()`

- **Lo que se puede repartir:** lo que queda del día, la suma de las propinas de las cuentas cerradas ese día (hora local) menos lo ya repartido.
- **El efectivo:** sale por `CashShiftStore.RegisterOutflowAsync()` con el mismo comando. Si la caja no tiene el efectivo, el reparto no se registra.
- **El mismo comando dos veces:** devuelve el reparto que ya existe.
- **El nombre de cada persona:** se copia de `Users` al repartir.

### `TableCheckRules` y `DietClash`

Son reglas puras. Así reaccionan las alergias ante los platillos:

- **Mariscos y frutos secos:** chocan si el platillo los lleva.
- **Celiaco, lactosa, vegetariano y vegano:** chocan si el platillo no dice que es apto.
- **Un platillo que ya no está en la carta:** no avisa nada, porque no se sabe qué lleva.

## Pantallas

Todas están en [`Features/Restaurant/TableService/`](../../../src/AuraStay.Web/Features/Restaurant/TableService/). Los estilos viven en [`wwwroot/table-service.css`](../../../src/AuraStay.Web/wwwroot/table-service.css) y no en CSS aislado: `FlagPicker` es un componente hijo, y el CSS aislado de la página no lo alcanza. Todas las clases llevan el prefijo `ts-`. Los desvíos respecto a la maqueta están en [`docs/design/dashboard-views/README.md`](../../design/dashboard-views/README.md).

### `Service.razor` · `/restaurant/service`

- **`?restaurante=`** elige el restaurante. **`?mesa=`** abre una mesa y su turno.
- **El turno inicial:** el último que empezó o está por empezar en 30 minutos.
- **Botones según el permiso:** sin permiso de edición se ve la comanda, pero no hay botones.

### `Checks.razor` · `/restaurant/checks/{mesa}`

- **La forma de pagar:** al abrir, se deduce de las etiquetas de las cuentas que ya existen.
- **La propina:** se elige en porcentaje (10, 15, 20 %) y se redondea a centavos.
- **Al folio:** solo aparece cuando la mesa es de un hospedado.

### `Tips.razor` · `/restaurant/tips`

- **La propuesta de reparto:** sale de `TableCheckRules.Suggest()`. Al abrir, se marca a quien cobró cuentas ese día.
- **El comando:** se genera una vez por reparto. Si se pulsa dos veces, no se reparte dos veces.

### Detalle de mesa del panel

- **`Dashboard.razor`:** lee la comanda con `TableServiceDesk` y se la pasa a `DashboardTableDetail` como `Order`. El componente no inyecta servicios, así que sus pruebas lo pintan sin base de datos.
- **Si la comanda no se lee:** queda en el log, y la tarjeta enseña «Todavía no pide».

## Pruebas

### [`tests/Restaurant/TableServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableServiceSqlTests.cs)

Prueba los stores contra la base. Cada prueba crea su restaurante y su carta; si cobra, abre su caja con 500 de fondo y la borra al terminar.

- **Sin caja abierta:** si otra prueba de la colección dejó una caja abierta, esta prueba no puede comprobarlo y termina sin afirmar nada.
- **El reparto:** usa la fecha local de hoy, porque las cuentas se cierran con el reloj real.

### [`tests/Restaurant/TableCheckRulesTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableCheckRulesTests.cs)

Prueba las cuatro formas de pagar, la propina según el pago, los folios, el reparto y los choques de alergia.

### [`tests/Restaurant/TableOrderSchemaSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableOrderSchemaSqlTests.cs)

Lo que la base sostiene sola: varias cuentas por mesa, un cobro sin reserva con su propina aparte, el dueño único de un cobro, las propinas imposibles, la silla 0, más de veinte platillos y el reparto que no se repite con el mismo comando. Cada prueba crea su restaurante, su mesa y, si hace falta, un turno de caja cerrado, y lo borra al terminar.
