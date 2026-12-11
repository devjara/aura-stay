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

## Pruebas

### [`tests/Restaurant/TableOrderSchemaSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableOrderSchemaSqlTests.cs)

Lo que la base sostiene sola: varias cuentas por mesa, un cobro sin reserva con su propina aparte, el dueño único de un cobro, las propinas imposibles, la silla 0, más de veinte platillos y el reparto que no se repite con el mismo comando. Cada prueba crea su restaurante, su mesa y, si hace falta, un turno de caja cerrado, y lo borra al terminar.
