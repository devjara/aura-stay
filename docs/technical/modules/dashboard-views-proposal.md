# Propuesta · Panel por perfil: vistas Reservas y Restaurante, con el detalle de mesa y de habitación

**Estado:** aprobada el 10 de diciembre de 2026.
- Fases 1 y 2 en `develop` (PR #8 y #9).
- Fase 3 en el PR #10.
- Fase 4 sigue el 11 de diciembre.

**Maqueta base:** [Panel de inicio · vistas Restaurante y Reservas](https://claude.ai/artifact/5kDHT6XxPgkiSvTWCoR4By) (datos de ejemplo).
- **Es la base del diseño de todas las fases.**
- Hay una copia en [`docs/design/dashboard-views/`](../../design/dashboard-views/README.md), con qué tiene cada tablero y los desvíos de cada fase.
**Se aprueba:** el diseño de las dos vistas ya está aprobado. Aquí se aprueba **cómo** se construye: qué se reutiliza, las tres piezas nuevas de datos y el orden de entrega.

---

## 1. En una línea

El panel de inicio arma tres vistas con las mismas piezas: **Dirección** (la actual), **Reservas** y **Restaurante**. La vista sale de los permisos. Para el detalle de mesa y de habitación, casi todo ya está en la base. Faltan tres cosas: **la comanda por silla**, **las pulseras asignadas a una reserva** y **el área Restaurante en las metas**.

## 2. Cómo se elige la vista

| Permisos del usuario | Vista con la que abre | Selector arriba |
|---|---|---|
| Reportes | Dirección | Sí, con las vistas de los demás módulos que puede ver |
| Reservas, sin Reportes | Reservas | Solo si también tiene Restaurante |
| Restaurante, sin Reportes ni Reservas | Restaurante | No |
| Ninguno de los tres | El estado vacío de hoy | No |

La elección se guarda en la URL (`/?vista=reservas`), así recargar no la pierde y se puede compartir. No va en la base: es una preferencia de pantalla.

## 3. Lo que ya existe y se reutiliza

| Pieza de la maqueta | De dónde sale | ¿Hace falta algo? |
|---|---|---|
| Puertas: categoría y estado del día | `core.Units`, `core.UnitCategories`, `core.Bookings`, `core.ManualBlocks` | Decidir qué forma de puerta le toca a cada categoría (§7) |
| Quién está en la habitación | `core.Guests` (titular) y `core.BookingGuests` (acompañantes, menores) | Nada. El aviso «Falta 1 nombre» ya está definido en el modelo |
| Pedidos a la habitación | `ops.ServiceOrders` y `ops.ServiceOrderLines`, con su estado y su cargo al folio | Nada |
| QR del portal del huésped | El acceso del portal (`/guest/{cabaña}`), con revocación | Nada |
| Lectores NFC y escáneres QR | `ops.Peripherals` (`LastProbeOk`) | Nada |
| Inventario de pulseras | `ops.LuggageTags` con `Kind = wristband` y el `Uid` del chip | La asignación (§4.2) |
| Salón, turnos y capacidad | `restaurant.RestaurantReservations`, `Restaurants.MaxCapacityPerSlot`, `RestaurantSchedules` | Nada |
| Carta con etiquetas de dieta | `restaurant.Dishes` y `restaurant.DishDietTags` | Nada |
| KPI de Reservas | Catálogo de metas de Recepción y Gerencia, y `TeamGoalRules` para cumplida, en riesgo o fuera de meta | Ver §4.3: hoy el avance se captura a mano |
| Hoy en el hotel, cartera, venta, canales | Los bloques actuales del panel | Nada |

**Componentes nuevos de pantalla** (en `Features/Dashboard/`, con el mismo `DashboardSection`):

- `DashboardDoors`: el plano de puertas en SVG, con el selector de día y el panel de detalle.
- `DashboardFloor`: el salón en SVG, con los turnos y la comanda.
- `DashboardKpiRings`: los anillos contra la meta y el equipo del área. Sirve para las dos vistas.

Se reutilizan tal cual `DashboardAttention`, `DashboardWeek`, `DashboardReceivables`, `DashboardMovements`, `DashboardSpark` y `DashboardEmpty`.

## 4. Las tres piezas nuevas

### 4.1 Comanda por silla (restaurante)

**Qué resuelve:** al tocar una mesa sentada se ve qué pidió cada comensal, si está en cocina o servido, el aviso si un platillo choca con una alergia y el total con su destino de cobro.

#### `restaurant.TableOrderLines`

| Columna | Tipo | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** → `core.Properties` | Filtro global |
| `RestaurantReservationId` | `Guid` | **FK** → `restaurant.RestaurantReservations` (`Restrict`) | La mesa. Un walk-in también crea su reserva, ya sentada |
| `Seat` | `int` | NOT NULL, CHECK `>= 1` | Silla. Que no pase de `PartySize` lo valida el servicio |
| `DishId` | `Guid?` | **FK** → `restaurant.Dishes` (`SetNull`) | Referencia viva, para las etiquetas de dieta |
| `Name` | `string(120)` | NOT NULL | **Copia** del nombre al pedir |
| `UnitPrice` | `decimal(10,2)` | NOT NULL, CHECK `>= 0` | **Copia** del precio al pedir, igual que `ServiceOrderLines` |
| `Quantity` | `int` | NOT NULL, CHECK entre 1 y 20 | |
| `State` | `TableLineState` → `string(20)` | NOT NULL | `in_kitchen` / `served` / `cancelled` |
| `Notes` | `string(200)` | NULL | «Sin cebolla», «término medio» |
| `TableCheckId` | `Guid?` | **FK** → `restaurant.TableChecks` (`Restrict`) | La cuenta que la paga. Nulo mientras la mesa no se parte |
| `CreatedAtUtc` / `ServedAtUtc` / `CancelledAtUtc` | `datetime2(3)` | | |
| `CreatedByUserId` | `Guid?` | **FK** → `auth.Users` | El mesero |

**Índice** (`RestaurantReservationId`, `Seat`).

**Por qué se copian el precio y el nombre:** por lo mismo que en los pedidos a la habitación. Cambiar la carta no puede reescribir una cuenta cerrada.

#### `restaurant.TableChecks` (las cuentas de la mesa)

Una mesa puede tener varias cuentas (pregunta 2 de la §7). Cada línea de `TableOrderLines` lleva un `TableCheckId` nulo hasta que se asigna a una cuenta; al partir por silla o por grupo, las líneas de esas sillas pasan a su cuenta. *Esta tabla es el punto de partida de la fase 4; se revisa antes de escribir la migración.*

| Columna | Tipo | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** | |
| `RestaurantReservationId` | `Guid` | **FK** | Varias cuentas por mesa |
| `Label` | `string(40)` | NOT NULL | «Mesa completa», «Silla 2», «Grupo A» |
| `Total` | `decimal(12,2)` | CHECK `>= 0` | Suma de las líneas servidas de esta cuenta, congelada al cerrar |
| `TipCard` | `decimal(12,2)` | CHECK `>= 0` | Propina cobrada con la terminal |
| `TipCash` | `decimal(12,2)` | CHECK `>= 0` | Propina en efectivo, para que el corte de caja cuadre |
| `Billing` | `string(20)` | NOT NULL | `room` (al folio) / `pos` (terminal) / `cash` (efectivo) |
| `ChargeReference` | `string(40)` | NULL | El folio del cargo. Su presencia prueba que se escribió en la reserva, igual que en `ServiceOrders` |
| `PaymentId` | `Guid?` | **FK** → `core.Payments` | El cobro del consumo, si se pagó en la mesa |
| `TipPaymentId` | `Guid?` | **FK** → `core.Payments` | El movimiento de la propina, aparte del consumo |
| `ClosedAtUtc` | `datetime2(3)` | | |
| `ClosedByUserId` | `Guid?` | **FK** → `auth.Users` | |
| `RowVersion` | `rowversion` | | Dos cierres a la vez no cargan el folio dos veces |

`room` solo se permite si la reserva de mesa tiene `BookingId`, es decir, si el comensal está hospedado.

#### `restaurant.ReservationDietFlags` (alergias estructuradas)

Hoy las alergias están en texto libre (`DietaryNotes`). Cruzar texto libre con la carta falla, porque «frutos secos», «nuez» y «nueces» son la misma alergia. Propuesta: banderas cerradas, sin quitar el texto libre.

| Columna | Tipo | Restricción | Descripción |
|---|---|---|---|
| `RestaurantReservationId` | `Guid` | **PK** compuesta, **FK** | |
| `Seat` | `int` | **PK** compuesta, `0` = toda la mesa | Para marcar «la silla 3 es celiaca» |
| `Flag` | `string(20)` | **PK** compuesta | `nuts` / `shellfish` / `gluten` / `lactose` / `vegetarian` / `vegan` |

**Regla de choque** (en código, `DietClash.Find`), contra `DishDietTags`:

| Bandera | Choca con el platillo si… |
|---|---|
| `nuts` | tiene `contains_nuts` |
| `shellfish` | tiene `shellfish` |
| `gluten` | no tiene `gluten_free` |
| `lactose` | no tiene `lactose_free` |
| `vegetarian` | no tiene `vegetarian` ni `vegan` |
| `vegan` | no tiene `vegan` |

El choque **no se guarda**: se calcula al pintar, igual que el estado de los tags de equipaje. Así, corregir una etiqueta de la carta corrige los avisos al momento. «Servir lo de cocina» se salta el platillo que choca, que solo se sirve uno por uno y confirmando.

#### Dónde se captura

Pantalla nueva **Restaurante → Servicio**, pensada para la tableta del mesero:

1. El salón del turno (el mismo `DashboardFloor`) → tocar la mesa → **Sentar** (o **Sentar sin reserva** para un walk-in).
2. Por silla, **Agregar platillo** desde la carta, solo con lo que tiene `IsAvailableToday`. Si choca con una bandera de esa silla o de la mesa, avisa antes de mandarlo.
3. **Mandar a cocina** → `in_kitchen`. **Servido** → `served`.
4. **Cerrar cuenta**: al folio si está hospedado, o cobro en la mesa con Pagos.

El panel de inicio **solo lee** la comanda. Desde ahí se puede servir lo que está en cocina, y lo demás se hace en Servicio.

#### Lo cobrado en el restaurante va a la caja de recepción

*Decidido por el usuario el 11 de diciembre de 2026.* El restaurante no tiene caja propia: lo que se cobra en la mesa entra en el turno de caja abierto en recepción y en su corte X/Z. Hoy `core.Payments.BookingId` es obligatorio, y un comensal externo no tiene reserva, así que la fase 4 cambia `core.Payments`:

- `BookingId` pasa a `Guid?`. Un cobro sin reserva lleva `TableCheckId`; un CHECK exige que tenga uno de los dos.
- `TableCheckId` (`Guid?`, **FK** → `restaurant.TableChecks`).
- `PaymentType` gana `Tip`. La propina es un movimiento aparte del consumo, para que el corte la vea y para que `Booking.PaidAmount` no la cuente como pago de la estancia.

Hay que revisar cada lectura de `core.Payments` que da por hecho una reserva (folio, estado de cuenta, reportes de ingresos): un cobro de mesa no es ingreso de hospedaje.

#### Propina en el corte

*Decidido el mismo día:* va aparte y se descuenta.

- **Terminal:** un `Payment` `Tip` con `PosTerminal`. El corte lo suma a lo esperado en terminal y lo enseña como propina.
- **Efectivo:** un `Payment` `Tip` con `Cash`. Entra al efectivo esperado; cuando el encargado reparte, sale como un `CashOutflow` «Reparto de propinas» y el corte lo descuenta.
- Un cargo al folio lleva solo el consumo; si el hospedado deja propina, es en efectivo.

#### El apartado de Propinas

*Decidido el 11 de diciembre de 2026:* las reparte **el encargado**. Maqueta: tablero «Propinas» de [`docs/design/dashboard-views/`](../../design/dashboard-views/README.md).

**`restaurant.TipPayouts`**

| Columna | Tipo | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** | |
| `CommandId` | `Guid` | **UNIQUE** con `PropertyId` | Un doble clic no reparte dos veces |
| `ServiceDate` | `date` | NOT NULL | El día cuyas propinas se reparten |
| `Method` | `string(20)` | NOT NULL | `equal` / `by_checks` / `manual` |
| `Total` | `decimal(12,2)` | CHECK `> 0` | |
| `CashOutflowId` | `Guid` | **FK** → `ops.CashOutflows` | La salida de caja que lo paga |
| `RegisteredByUserId` | `Guid` | **FK** → `auth.Users` | El encargado |
| `CreatedAtUtc` | `datetime2(3)` | | |

**`restaurant.TipPayoutShares`**

| Columna | Tipo | Restricción | Descripción |
|---|---|---|---|
| `TipPayoutId` | `Guid` | **PK** compuesta, **FK** | |
| `UserId` | `Guid` | **PK** compuesta, **FK** → `auth.Users` | Quien recibe |
| `Name` | `string(120)` | NOT NULL | **Copia** del nombre, por si el usuario se renombra |
| `Amount` | `decimal(12,2)` | CHECK `>= 0` | |

La suma de las partes tiene que dar `Total`, y `Total` no puede pasar de lo que queda por repartir ese día. Lo valida el servicio.

### 4.2 Pulseras asignadas a una reserva

**Qué resuelve:** el «2/4» bajo cada puerta, la ficha «Pulseras libres», el KPI «Pulseras puestas al llegar» y el botón «Leer pulsera NFC».

#### `ops.WristbandAssignments`

| Columna | Tipo | Restricción | Descripción |
|---|---|---|---|
| `Id` | `Guid` | **PK** | |
| `PropertyId` | `Guid` | **FK** | |
| `LuggageTagId` | `Guid` | **FK** → `ops.LuggageTags` (`Restrict`) | Solo tags con `Kind = wristband`, validado en el servicio |
| `BookingId` | `Guid` | **FK** → `core.Bookings` (`Restrict`) | La estancia |
| `BookingGuestId` | `Guid?` | **FK** → `core.BookingGuests` (`SetNull`) | A quién se le puso. `NULL` = al titular o sin nombre |
| `AssignedAtUtc` | `datetime2(3)` | `SYSUTCDATETIME()` | |
| `AssignedByUserId` | `Guid?` | **FK** → `auth.Users` | |
| `ReturnedAtUtc` | `datetime2(3)` | NULL | `NULL` mientras la lleva puesta |
| `ReturnedByUserId` | `Guid?` | **FK** → `auth.Users` | |

**UNIQUE filtrado** (`LuggageTagId`) `WHERE ReturnedAtUtc IS NULL`: una pulsera no puede estar puesta en dos estancias a la vez.

**Libre o puesta se deriva**, no se guarda, por la misma razón que dejó a `LuggageTags` sin columna de estado: una pulsera está puesta si tiene una asignación sin `ReturnedAtUtc`. Las libres son `Kind = wristband AND Condition = ok` sin asignación abierta. Si se pierde, `Condition = lost`, como cualquier tag.

**Dónde se captura:**

- En el **registro de llegada** de Reservas, un paso «Pulseras» que se salta si la propiedad no usa pulseras.
- En el detalle de la puerta del panel, con «Leer pulsera NFC».
- **Lectura:** el lector USB teclea el UID en un campo enfocado, como ya se hace al dar de alta un tag en Dispositivos (`TagEditor`). El servicio busca el tag por (`PropertyId`, `Uid`). No depende de Web NFC, que solo existe en Chrome para Android.
- En la **salida**, «Devolver pulseras» cierra las asignaciones abiertas, con un aviso si falta alguna.

### 4.3 Área Restaurante en las metas, y KPI calculados

**Lo que hay hoy:** el catálogo de métricas (`TeamGoalRules.Metrics`) tiene las áreas Gerencia, Recepción y Operaciones. El avance de cada meta (`StaffGoal.Actual`) **lo captura gerencia a mano**.

**Propuesta:**

1. Agregar `TeamArea.Restaurant` (se guarda como `restaurant` en `EnumMaps.TeamArea`; es una columna de texto, así que no requiere migración) y cinco métricas al catálogo:

   | Clave | Métrica | Unidad | Regla | Meta de partida |
   |---|---|---|---|---|
   | `restaurant_occupancy` | Ocupación del restaurante | % | mínimo | 60 |
   | `tables_confirmed` | Mesas confirmadas antes del turno | % | mínimo | 90 |
   | `no_shows` | No-shows | % | tope | 5 |
   | `in_house_covers` | Cubiertos de huéspedes hospedados | % | mínimo | 50 |
   | `diet_flagged` | Alergias avisadas a cocina | % | mínimo | 100 |

2. **Los anillos del panel calculan el valor en vivo** desde los datos (reservas de mesa, comanda, estancias y pulseras) y toman la meta de la meta asignada o, si no hay, la del catálogo. No escriben `Actual`.
3. **Paso opcional, aparte:** que una meta del catálogo pueda tomar su avance calculado en lugar del capturado, para que KPI y Reportes y el panel digan lo mismo. Si no se hace, la pantalla de metas muestra los dos valores y aclara cuál es cuál.

Métricas nuevas de Reservas que dependen de §4.2: `wristbands_on_arrival` (Pulseras puestas al llegar, %, mínimo 100).

## 5. Migraciones

| Migración | Tablas | Fase |
|---|---|---|
| `WristbandAssignments` | `ops.WristbandAssignments` | 3 |
| `RestaurantTableOrders` | `restaurant.TableOrderLines`, `restaurant.TableChecks`, `restaurant.ReservationDietFlags`, `restaurant.TipPayouts`, `restaurant.TipPayoutShares`; en `core.Payments`, `BookingId` opcional, `TableCheckId` y el tipo `Tip` | 4 |

La de la fase 3 solo da de alta una tabla. La de la fase 4 también cambia `core.Payments`, pero sin tocar filas: `BookingId` pasa a opcional y las columnas nuevas nacen vacías. `staydatabase.md` se actualiza en la misma PR que cada migración.

## 6. Orden de entrega

| Fase | Qué entra | Migración | PR a `develop` |
|---|---|---|---|
| 1 | **Vista Reservas** con lo que ya existe: selector de vistas, puertas con categoría y estado, detalle con quién está y pedidos a la habitación, QR del portal, lectores y KPI de Recepción calculados | No | Sí |
| 2 | **Vista Restaurante** con lo que ya existe: salón por turno, detalle de la mesa sin comanda, alergias en texto, KPI calculados sin área en metas | No | Sí |
| 3 | **Pulseras:** tabla, paso en el registro de llegada, botón en la puerta y devolución en la salida | Sí | Sí |
| 4 | **Comanda y cuenta:** tablas, pantalla Servicio, alergias estructuradas y la comanda en el detalle de la mesa | Sí | Sí |
| 5 | **Área Restaurante en metas** y, si se aprueba, el avance calculado | No | Sí |

Cada fase llega por PR a `develop` con sus pruebas: render con `HtmlRenderer` para las vistas, y SQL para servicios y migraciones. Nada pasa a `uat` sin que el usuario lo pida.

## 7. Preguntas abiertas

1. **Forma de puerta por categoría.** *Respondida por el usuario el 11 de diciembre de 2026: las dos.* La maqueta usa Estándar (sencilla, marco gris), Premium (marco dorado con paneles) y Suite (doble con arco). Unidades tendrá un campo `DoorStyle` en `UnitCategories` para elegirla a mano; si queda vacío, se deduce del precio, como hoy.
2. **Cuenta dividida.** *Respondida por el usuario el 11 de diciembre de 2026.* Una mesa admite cuatro formas de pagar:
   - **uno paga todo**;
   - **cada quien paga lo suyo**;
   - **por grupos**: la mesa se parte en varias cuentas, cada una con sus sillas;
   - **pago parcial**: de cinco, uno paga lo suyo y se va, y las otras cuatro sillas siguen pendientes.

   Por eso la cuenta no puede ser única por mesa: la `UNIQUE` sobre `RestaurantReservationId` de `restaurant.TableChecks` (§4.1) se retira. Una mesa tiene varias cuentas, cada línea de la comanda pertenece a una sola, y la mesa queda cerrada cuando no queda ninguna línea en una cuenta abierta. «Uno paga todo» es el caso de una sola cuenta con todas las sillas.
3. **Propina.** *Respondida en parte el 11 de diciembre de 2026.* Se registra en cada cuenta y se distingue cómo llegó: **con la terminal**, junto al pago con tarjeta, o **en efectivo**. Las dos se guardan por separado para que el corte de caja cuadre. *Reparto, respondido el mismo día:* lo hace **el encargado**, y la propina tiene **su propio apartado**: lo acumulado por turno, separado en terminal y efectivo, y el reparto que registra el encargado.
4. **Pulseras por persona.** *Respondida por el usuario el 11 de diciembre de 2026:* una por persona, **menores incluidos**, que es lo que ya hace la fase 3.
