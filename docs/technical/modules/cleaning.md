# Limpieza · notas técnicas

Del 29 de diciembre de 2026. La tabla está en [`staydatabase.md`](../../../staydatabase.md) y la maqueta, en [`docs/design/unit-cleaning/`](../../design/unit-cleaning/README.md).

## Código

### [`Features/Hospitality/Cleaning/Services/CleaningRecords.cs`](../../../src/AuraStay.Web/Features/Hospitality/Cleaning/Services/CleaningRecords.cs)

Trabaja sobre el contexto de quien llama, porque lo usan Reservas del panel, el Check-out y la propia pestaña.

#### `CleaningRecords.LatestAsync()`

Una unidad sin ninguna fila cuenta como lista si está libre: al instalar esto no se sabe nada de las salidas anteriores, y darlas todas por sucias llenaría la pestaña de falsos pendientes.

#### `CleaningRecords.RequestAsync()`

Si ya había una limpieza abierta la reutiliza y borra su inicio: el índice único no admite dos abiertas, y lo que estuviera a medias ya no vale tras otra estancia.

### [`Features/Hospitality/Cleaning/Services/CleaningRules.cs`](../../../src/AuraStay.Web/Features/Hospitality/Cleaning/Services/CleaningRules.cs)

`State()`: con alguien dentro no se dice nada, salvo que haya una limpieza abierta. «Sale y llega hoy» tampoco dice nada hasta registrar la salida.

### [`Features/Hospitality/Cleaning/Services/CleaningService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Cleaning/Services/CleaningService.cs)

- `GetAsync()` arma los `DoorStay` con nombre y folio vacíos: así usa `DoorRules.Resolve` sin leer al huésped.
- `UndoAsync()` compara el `RowVersion` del cambio con el de la fila. Si alguien siguió, no pisa su trabajo. Deshacer «Volver a limpiar» borra la fila recién creada.

### [`Features/Dashboard/DashboardCleaning.razor`](../../../src/AuraStay.Web/Features/Dashboard/DashboardCleaning.razor)

- Vuelve a leer por su cuenta tras cada acción, sin esperar al refresco del panel, que se salta si ya hay otro en marcha.
- `ReadAtUtc` evita que un refresco empezado antes de la acción pinte encima el estado viejo.
- «Ya está lista» y «Volver a limpiar» solo salen en la tarjeta cuando el detalle lateral no cabe.

### `BookingService.RequestCleaningAsync()`

Va después de guardar la salida y en su propio contexto. En el mismo guardado, un choque con alguien de Limpieza se confundiría con otra sesión que cambió la reserva, y la salida se descartaría. Si falla tres veces, la salida queda registrada y el error va al registro; la unidad hay que marcarla a mano.

### Permiso `cleaning`

Es propio y no el de Unidades, porque editar Unidades abre los precios. La migración `UnitCleaningPermission` lo reparte con el nivel que cada perfil y excepción tenía en Unidades, y a Housekeeping además le da edición.

### Aviso `ops.unit_ready`

Lo emite `BookingEventPublisher.ReadyUnitsAsync()`; está en [`automation.md`](automation.md).

## Pruebas

### [`tests/Cleaning/`](../../../tests/AuraStay.Tests/Cleaning)

- `CleaningServiceSqlTests` usa un día a 330 días de hoy y la primera unidad activa; al terminar borra sus limpiezas, reservas y el módulo apagado.
- `CleaningViewTests` pinta la pestaña sin base.
- `A_ready_unit_is_announced_once_after_the_undo_window`, en `AutomationTests`, cubre el minuto de espera.
