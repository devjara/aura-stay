# Pulseras de estancia · notas técnicas

Fase 3 de la propuesta de vistas por perfil ([`dashboard-views-proposal.md`](dashboard-views-proposal.md)), del 10 de diciembre de 2026. La tabla está en [`staydatabase.md`](../../../staydatabase.md), en `ops.WristbandAssignments`.

## Código

### [`Features/Hospitality/Wristbands/Services/WristbandService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Wristbands/Services/WristbandService.cs)

#### `WristbandService`

Usa `IDbContextFactory` porque el panel de la pulsera vive dentro de otras pantallas (el detalle de la reserva, el modal de llegada y el detalle de la unidad del panel), que ya tienen su propio contexto en uso.

Poner y devolver piden `ModuleAccess.Policy(Bookings, Edit)`, igual que Medios del CMS. Ver las pulseras solo pide entrar a la pantalla.

#### `WristbandService.AssignAsync()`

El orden de las validaciones importa, porque cada una deja un mensaje distinto:

1. La reserva tiene que estar confirmada o en casa.
2. La lectura tiene que corresponder a un tag del inventario.
3. El tag tiene que ser una pulsera.
4. La pulsera tiene que estar en buen estado.
5. No puede estar puesta en otra estancia ni en esta.
6. No puede estar en un folio de Equipaje sin entregar.
7. Si se eligió un acompañante, tiene que ser de esta estancia y no llevar ya otra pulsera.

Las pulseras se buscan en memoria entre los tags de la propiedad, porque la lectura puede venir con o sin dos puntos y SQL Server no puede compararla así sin una columna calculada. Son decenas de tags, no miles.

El choque entre dos sesiones lo detiene el índice único filtrado; el servicio atrapa el `DbUpdateException` y lo explica.

#### `WristbandService.ReturnAllAsync()`

Cierra todas las asignaciones abiertas de la estancia. Las que el recepcionista desmarca como no devueltas se cierran igual y su tag pasa a `lost`. Una pulsera perdida no puede quedar «puesta» para siempre, porque bloquearía el inventario y el indicador de llegada.

#### `WristbandService.UsesAsync()` y `NeedsStepAsync()`

Una propiedad «usa pulseras» si tiene al menos un tag de tipo pulsera. No hay ajuste aparte: si no hay inventario, ninguna pantalla habla de pulseras y la llegada no cambia.

### [`Features/Hospitality/Wristbands/Services/WristbandRules.cs`](../../../src/AuraStay.Web/Features/Hospitality/Wristbands/Services/WristbandRules.cs)

#### `WristbandRules.Key()`

Deja solo letras y números en mayúsculas. El lector USB teclea el UID con el formato que traiga de fábrica, y el código impreso se escribe a mano; los dos se comparan con la misma llave.

### [`Features/Hospitality/Wristbands/Models/WristbandModels.cs`](../../../src/AuraStay.Web/Features/Hospitality/Wristbands/Models/WristbandModels.cs)

#### `StayWristbands.Expected`

Una pulsera por persona, menores incluidos. El usuario lo confirmó el 11 de diciembre de 2026 (pregunta 4 de la propuesta).

### [`Features/Hospitality/Wristbands/WristbandPanel.razor`](../../../src/AuraStay.Web/Features/Hospitality/Wristbands/WristbandPanel.razor)

- La lectura es un campo de texto normal: el lector USB se comporta como un teclado y termina con Enter, que envía el formulario. No depende de Web NFC, que solo existe en Chrome para Android.
- El cursor solo se pone solo en el campo con `AutoFocus`, que usa el modal de llegada. En el detalle de la reserva robaría el foco cada vez que se abre una.
- `IdPrefix` evita ids repetidos cuando el panel aparece dos veces en la misma página.

### [`Features/Hospitality/Wristbands/WristbandStepModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Wristbands/WristbandStepModal.razor)

El paso de pulseras entre el botón de llegada o salida y la transición.

- **Llegada:** sale solo si la propiedad usa pulseras. Se puede registrar la llegada aunque falten.
- **Salida:** sale solo si hay pulseras puestas. Primero cierra las pulseras y después hace la transición. Si cerrarlas falla (por ejemplo, por falta de permiso), la salida no se registra.

### Dónde se engancha

- `Bookings.razor` y `Availability.razor` pasan por `NeedsStepAsync` antes de `TransitionAsync`. La transición quedó en un método propio para que el modal la llame sin volver a abrir el paso.
- `BookingDetailPanel` enseña la sección Pulseras con `ShowWristbands`, que la página calcula una vez al abrir. Así las pruebas del panel no necesitan el servicio.
- **Dispositivos:** `HardwareService.GetTagsAsync()` marca como «En uso» la pulsera puesta en una estancia, y su botón lleva a la reserva. `HolderAsync()` devuelve «el folio X» o «la reserva X» para que liberar o cambiar el estado lo explique. El diálogo «Liberar tag reutilizable» de `DeviceRegistry.razor` cambia su texto y su botón según `AssignedToStay`.
- **Panel de inicio:** `ReceptionBoardService` cuenta las pulseras de cada puerta, las libres y las puestas, y calcula «Pulseras puestas al llegar» (`wristbands_on_arrival` en `StaffGoalCatalog`, meta 100 %). Ese indicador solo sale si la propiedad usa pulseras y alguien registró su llegada ese día; sin llegadas no hay nada que medir.

- **Guardaequipaje:** desde el 11 de diciembre de 2026, `LuggageService.CreateAsync()` reconoce una pulsera puesta (por UID o código, con `WristbandRules.Matches`). Un huésped en casa enseña su pulsera al dejar maletas: el folio se vincula a esa reserva. Si el folio trae el código de otra reserva, no se guarda. Ver `StayWearingAsync()` en [`luggage-storage.md`](luggage-storage.md).

## Pruebas

### [`tests/Wristbands/WristbandRulesTests.cs`](../../../tests/AuraStay.Tests/Wristbands/WristbandRulesTests.cs)

Sin base: la llave de lectura, los estados que admiten pulseras y el render de las puertas y la tarjeta de accesos con y sin inventario.

### [`tests/Wristbands/WristbandServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Wristbands/WristbandServiceSqlTests.cs)

- Cada prueba crea sus tags (código y UID aleatorios), sus reservas en un día a 330 días de hoy y, si hace falta, un rack y un folio de equipaje. Al terminar borra todo, empezando por las asignaciones.
- El `IAuthorizationService` de prueba deja pasar la política de edición de Reservas, salvo en la prueba de permisos.
- `The_dashboard_counts_wristbands_per_door_and_on_arrival` lee el panel con el servicio real para comprobar que la puerta, los accesos y el indicador cuentan lo mismo que la tabla.
