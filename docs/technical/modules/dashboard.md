# Panel de inicio · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/dashboard.md).

## Código

### [`Features/Dashboard/Services/DashboardService.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/DashboardService.cs)

#### `DashboardService`

Una sola llamada, `GetAsync`, para toda la pantalla. Lo que ya tenía dueño se pide a su servicio y no se vuelve a calcular: ingresos a `ReportingService` (los mismos números que Reportes), avisos a `NotificationCenterService.GetBellAsync`, equipaje a `LuggageService.KpisAsync`, insumos a `SupplyService.GetSnapshotAsync` (la regla de mínimo es `SupplyItemCard.Low`) y caja a `CashShiftService.GetSnapshotAsync`. Recepción, semana, atención al huésped y objetos perdidos son consultas propias y ligeras.

Esos servicios se piden a `IServiceProvider` y solo cuando el usuario tiene permiso del bloque: así no se construye, por ejemplo, la caja para quien no la puede ver.

Las consultas propias filtran por `PropertyId` de forma explícita, además del filtro global, y usan un contexto propio de `IDbContextFactory`.

#### `DashboardService.GetAsync()`

Los bloques se leen uno tras otro, no con `Task.WhenAll`: varios de los servicios reutilizados comparten el `AppDbContext` del circuito, y EF Core no admite dos consultas a la vez sobre el mismo contexto.

El permiso de cada bloque se comprueba con `IAuthorizationService` y las políticas `module:<módulo>:view`. Esas políticas ya miran si la propiedad contrató el módulo (`ModuleAccessHandler`), así que un módulo no contratado tampoco sale.

#### `DashboardService.SafeAsync()`

Solo envuelve los bloques que dependen de otro servicio. Si uno falla (una caja sin datos, un servicio no registrado), se registra con `LogError` y su tarjeta no sale.

#### `DashboardService.Today`

El reloj local del servidor, igual que Reportes (`DateTime.Now`) y Caja. La propiedad todavía no tiene zona horaria propia.


#### `DashboardService.StartUtc()`

Cobros, venta del día y cancelaciones comparan columnas en UTC (`PaidAtUtc`, `CreatedAtUtc`, `ChangedAtUtc`) con un día del reloj local. El límite del día se convierte con `TimeProvider.LocalTimeZone`, así el corte es la medianoche local y no la de UTC.

#### `DashboardService.CollectionsAsync()`

Cobros aplicados menos devoluciones, agrupados por `Provider`: el mismo criterio que `PaymentKpis.From` en Pagos. El saldo por cobrar repite la regla de `PaymentService.OutstandingAsync` (pendientes, confirmadas y con check-in) con filtro explícito de propiedad, porque `PaymentService` no usa la fábrica de contextos.

La misma lectura de saldos alimenta la cartera (`Aging`): trae `CheckIn` y saldo de cada reserva que debe y los reparte con `Span()`. Así los tramos siempre suman `Outstanding`. Los cinco tramos llegan siempre, aunque estén en cero, para que la tarjeta no cambie de forma.

#### `DashboardService.Span()`

Decide el tramo por días entre la llegada y hoy: negativo es `Overdue`, 0 es `Today`, de 1 a 7 es `NextWeek`, de 8 a 30 es `NextMonth` y más de 30 es `Later`. Vencido se mide por la **llegada**, no por la salida. Una reserva con saldo cuya llegada ya pasó es dinero que debió entrar: el huésped está en casa o no se marcó la llegada. «Llegan hoy» no es lo mismo que «Por cobrar hoy» de «Requiere atención», que también suma las salidas del día.

#### `DashboardService.SalesAsync()`

Las cancelaciones salen de `BookingStatusHistory` (`ToStatus = Cancelled` hoy) y no de `Bookings.UpdatedAtUtc`, que cambia con cualquier edición. La tabla de bitácora no tiene `PropertyId`: se filtra por la reserva.

#### `DashboardService.RestaurantAsync()`

`RestaurantReservations` no tiene `PropertyId`: se une con `Restaurants` para filtrar la propiedad.

#### `DashboardService.TeamAsync()`

Se apoya en `StaffGoalService` para que el promedio ponderado y los estados sean los de Metas del personal. Ese servicio exige el permiso de ver Reportes por su cuenta; si falla, `SafeAsync` deja el bloque en `null`.

### [`Features/Dashboard/Models/DashboardModels.cs`](../../../src/AuraStay.Web/Features/Dashboard/Models/DashboardModels.cs)

Los bloques nuevos (`Collections`, `Sales`, `Restaurant`, `Events`, `Team`) son parámetros opcionales al final de `DashboardSnapshot`, para no romper a quien construye el contrato con los once bloques originales.

### Pantalla

`Dashboard.razor` hace una única llamada a `GetAsync` por carga o actualización, con un `PeriodicTimer` de 60 segundos que se cancela en `DisposeAsync`.

La página cuenta una historia de arriba abajo:

1. **Cómo vamos.** `DashboardHero` es una banda de color con los ingresos del mes contra el mismo tramo del mes anterior, la ocupación del mes, el ADR y el RevPAR. Sin Reportes, enseña la ocupación de esta noche.
2. **Qué requiere atención.** `DashboardAttention` muestra solo los asuntos con algo pendiente, en tarjetas con fondo según la gravedad: rojo, ámbar, azul o morado. Van ordenados de lo que cuesta dinero a lo que espera respuesta. Si no hay nada, sale una sola línea verde. `Build` es estático y público para probar el orden sin renderizar.
3. **Hoy.** «Hoy en el hotel» (`DashboardMovements`) tiene cuatro cifras con fondo de color y la tabla de llegadas y salidas. Al lado van la semana (`DashboardWeek`) y, si hay mesas, el restaurante.
4. **Negocio.** Dinero, venta, eventos y metas, en una fila de cuatro.
5. **Estado de las áreas.** `DashboardAreas` es una franja compacta con un punto de color por módulo, en lugar de tarjetas grandes con ceros.

Decisiones:

- **El gris es neutro, no el `secondary` del tema.** El color secundario de la marca es terracota, y usarlo como gris pintaba de rojo textos que no eran problemas. El tono `neutral` usa un gris propio.
- **El rojo solo marca problemas.** El ámbar marca pendientes, el verde lo hecho y el gris lo informativo.
- **Un vacío ocupa una línea, no una caja.** Un restaurante sin mesas pasa a la franja de áreas.
- **No se repite información.** Cada cifra sale en un solo lugar.
- **La semana se dibuja con barras propias.** Cada barra lleva el porcentaje encima, hoy va resaltado y hay leyenda. No se usa la gráfica genérica con botones que repetían los mismos datos.
- **Movimientos no salta:**
  - columnas fijas;
  - el alto reservado es el de la pestaña con más filas, con un tope de 5;
  - buscador y paginador solo aparecen cuando hay más filas de las que caben.


**Metas del equipo** tiene un renglón propio, como «Hoy en el hotel».

- **`DashboardGoals`:**
  - cuatro cifras: avance promedio, cumplidas, en riesgo y fuera de meta;
  - pestañas por estado, que filtran en memoria;
  - una tabla meta por meta, de la más atrasada a la más avanzada: responsable, lo que lleva contra el objetivo o el tope, el avance, el estado y los días que faltan.
- **`DashboardTeamCard`, «Por persona»:** el promedio de cada integrante y el de cada área. El de área pesa a cada persona por cuántas metas tiene.
- **Datos:** salen de `StaffGoalService` en `TeamAsync` como `DashboardTeam.Details`. El avance ya trae aplicada la regla de mínimo o tope de cada meta.


**Mini gráficas.** `DashboardSpark` dibuja barras en CSS, sin librería: el periodo en curso va resaltado y un día en cero deja una raya mínima, para que se vea que existe. Las series salen del servicio:

- `Collections.Trend`: lo cobrado neto en cada uno de los últimos 7 días, por día local.
- `Sales.Trend`: lo vendido en cada uno de los últimos 7 días, por la fecha de creación de la reserva y sin las canceladas.
- `Events.Trend`: las solicitudes recibidas por semana, las últimas 6, con semanas de lunes a domingo.

**Estado de las áreas.** `DashboardAreas` pone cada área en su contenedor, con su salud (Crítico, Atención, Pendiente, Saludable o Sin actividad) y hasta 4 renglones de detalle:

- **Insumos:** el producto, su categoría y ubicación, la existencia contra el mínimo y el último registro. Ese nombre es el último en mover el insumo según `ops.SupplyMovements`; el insumo no tiene un responsable asignado.
- **Equipaje:** huésped, folio, rack, piezas y tiempo en bodega.
- **Objetos perdidos:** primero los de alto valor, con dónde se encontraron y quién los encontró.
- **Restaurante:** las mesas de hoy.
- **Avisos y atención al huésped.**

El restaurante ya no tiene tarjeta lateral: vive solo en su contenedor.

Cada contenedor tiene una cabecera con fondo de su color, el icono sobre ese color, el estado de salud, la cifra grande y pastillas con el desglose. Los renglones llevan un icono del color de su estado, los datos con sus iconos (categoría, ubicación, quién lo registró) y el valor en una pastilla; en insumos, además, una barra de existencia contra el mínimo. Los contenedores se ordenan por gravedad (primero lo crítico, al final lo que no tiene actividad), todos tienen la misma altura y el pie dice cuántos renglones más hay en el módulo.

**Metas.** El buscador y el paginador están siempre visibles. El buscador busca por meta, responsable o área.


**Diez por lista, por estatus y luego lo más reciente.** Hoy en el hotel, Metas, Por persona y cada contenedor de área muestran 10 renglones. Las tablas tienen buscador y paginador siempre visibles. El orden de cada lista es este:

- **Movimientos:** primero los pendientes; entre ellos, las reservas sin confirmar, luego las que tienen saldo, y después por hora.
- **Metas y personas:** de la que va más atrasada a la que va mejor.
- **Insumos:** primero los agotados y luego los que tienen menos existencia frente a su mínimo.
- **Equipaje:** primero los folios vencidos (más de 24 h) y luego los más recientes.
- **Objetos perdidos:** primero los de alto valor y luego los más recientes.
- **Mesas:** primero las que faltan por confirmar y luego por hora.
- **Avisos:** primero los críticos sin leer, luego los no leídos y luego los más recientes.

Las constantes del servicio (`LatestAlerts`, `SupplyAlerts`, `UpcomingTables`, `AreaDetails`) valen 10.

**Por persona / Por área.** Cada persona va en una franja del color de su estado, con su avatar en ese color, su área, cuántas metas lleva cumplidas, una barra con marcas en 75 % y 90 % y la pastilla de estado. Cada área es una ficha con un anillo de avance (`conic-gradient`) y el conteo de personas y metas cumplidas.


**Dinero, Venta y Eventos.** Las tres tarjetas comparten estructura:

- **Banda de color** con la cifra principal y la mini gráfica a todo lo ancho (`DashboardSpark` con `Wide`). Lleva la etiqueta de cada barra, y el periodo en curso dice «Hoy» o «Esta».
- **Tres fichas de indicadores:**
  - Dinero: ayer, por cobrar y caja.
  - Venta: reservas nuevas, cancelaciones y sin confirmar.
  - Eventos: nuevas, en revisión y agenda.
- **Lista** de medios de pago, canales o agenda, con barras de participación.

**Estados vacíos.** `DashboardEmpty` da a cada vacío un icono con halo, un título, la explicación y, si aplica, los indicadores del área en cero: confirman que se revisó y no hay nada. En las tarjetas va en un recuadro punteado; en los contenedores de áreas (`Tall`) ocupa todo el alto, sin recuadro y con un resplandor del color del área.


**Paleta pastel.** El panel no usa los colores fuertes del tema. Cada `data-tone` define dos variables:

- `--tone`: un tono pastel para fondos, barras e iconos.
- `--tone-ink`: una versión más oscura del mismo color, solo para textos, para que se sigan leyendo.

Los iconos y los avatares van sobre un fondo pastel con el icono de color, en vez de un fondo sólido con blanco. En el panel, `progress-bar bg-*` y `text-*` de Bootstrap se reasignan a esta misma paleta. La banda principal usa un verde azulado más claro.

**Una tarjeta por sección, sin hoja de fondo.** Con el estilo «flat» del tema, `applyPageStyleClass` (`javaScriptInterop.js`) añade `main-body-container` a `#MainLayoutContainer`. Esa clase envuelve toda la página en un contenedor blanco con borde (`styles.css`, `.app-content .main-body-container`). Encima, las tarjetas `#fff` sobre ese blanco se leían como una sola hoja. Para separarlas hay tres niveles:

- **Lienzo:** en el panel, el contenedor pierde el fondo blanco (`.app-content .main-body-container:has(.dash)`, transparente) y conserva el borde y el relleno. En modo claro, la zona de contenido se pinta `#eef2f6` (`.app-content:has(.dash)`). Las dos reglas están en `wwwroot/app.css`, porque el CSS aislado de `Dashboard.razor.css` no alcanza a los contenedores del layout. `app.css` se carga antes que `styles.css`, pero `:has(.dash)` hace el selector más específico y por eso gana. Solo afectan a la página que contiene el panel. En modo oscuro se respeta el fondo del tema.
- **Tarjeta:** cada sección es su propia tarjeta blanca, con borde al 9 % y una sombra visible (`--dash-shadow`). «Requiere atención» va en una tarjeta (`dash-card-block`). En «Estado de las áreas», cada área ya es una tarjeta con cabecera de color, así que el título del bloque queda sobre el lienzo y no se añade otra tarjeta alrededor.
- **Ficha interna:** las fichas dentro de una tarjeta (Por área y los indicadores de los estados vacíos) usan `--dash-inset`, un gris suave sin borde, en vez de otra caja blanca.

**Atención y cartera en una fila.** Si el usuario puede ver Pagos, «Requiere atención» comparte fila con «Cartera por cobrar» (`dash-grid-main dash-grid-attention`, 2/3 y 1/3). Así no queda la mitad derecha vacía cuando hay pocos asuntos. Las fichas de atención van siempre en 3 columnas fijas y en 1 en móvil. Por debajo de 1400 px, las dos tarjetas se apilan a lo ancho en vez de apretar las fichas. Sin permiso de Pagos, «Requiere atención» ocupa todo el ancho.

**Un nivel, una fila.** Para que la tarjeta no crezca sin control y no se descuadre frente a la cartera, cada nivel ocupa como mucho una fila (`DashboardAttention.RowSize`, 3 casillas). Si un nivel tiene más asuntos, se ven los 2 primeros y la tercera casilla es un botón «+N asuntos más» que nombra los que oculta y los despliega en su sitio (`aria-expanded`, `aria-controls`). Al desplegar aparece «Ver menos». Cada nivel se despliega por separado y el estado vive en el componente.

**Scroll dentro de la tarjeta.** Desde 1400 px, con las dos tarjetas lado a lado, la altura de la fila la marca la cartera. El bloque de niveles (`.dash-attention-groups`) lleva `contain: size`, que hace que su contenido no cuente para la altura de la fila, y ocupa el alto que queda con `flex: 1`. Si al desplegar no cabe, se desplaza dentro de la tarjeta (`overflow-y: auto`, `overscroll-behavior: contain`) en lugar de alargarla. El `min-height` de 24rem asegura que el estado plegado (3 filas) se vea entero aunque la cartera esté vacía y sea más baja. Por debajo de 1400 px las tarjetas van apiladas y no hay scroll, porque no hay nada con qué cuadrar.

**El panel en cero.** Un cliente recién dado de alta ve todos los bloques en cero, nunca filas de ejemplo. Lo que se cuidó para que ese primer día no parezca una pantalla rota:

| Dónde | Con todo en cero |
|---|---|
| «Requiere atención» junto a la cartera | Sin asuntos deja de ser una franja (que dejaba un hueco al lado de la cartera) y pasa a ser una tarjeta del mismo alto (`Paired`). Sin unidades pide «Empieza por tus unidades» con su botón; con unidades dice «Todo en orden». |
| Aviso «Aún no hay unidades» | No se repite arriba cuando la tarjeta de atención ya lo pide (`UnitsInAttention`). Sí sale si hay asuntos o si la tarjeta va sola. |
| «Hoy en el hotel» | La etiqueta dice «Sin movimientos» y no «Todo hecho»: un día sin llegadas no está hecho. El hueco lo llena un estado vacío con «Nueva reserva», o «Configurar unidades» si no hay. |
| «Próximos 7 días» | Sin una noche vendida (`Sold`) no nombra «noche más llena» ni «la más floja»: «—», «aún sin noches vendidas» y «todas por vender». |
| Cartera | «Ninguna reserva vigente tiene saldo pendiente», que vale también cuando todavía no hay reservas. |
| Gráficas de barras (`DashboardSpark`) | Todo en cero (`Flat`): una fila de rayas parece una gráfica que no cargó, así que lleva un rótulo centrado sobre una línea punteada (`FlatLabel`), distinto en cada tarjeta. Con un solo valor distinto de cero, el rótulo se va. |

Cada ficha es un tipo de asunto, no un asunto suelto: ocho insumos por reponer son una ficha con un 8. Por eso el máximo es de 3 fichas en Urgente, 5 en Para hoy y 5 en Por revisar. Plegado, el bloque mide como mucho 3 filas.

`DashboardReceivables` enseña:

- el saldo total en una banda;
- una barra apilada por tramo, con `aria-label` que lo describe;
- un aviso si hay saldo vencido;
- la lista de tramos con su barra de participación y el número de reservas.

Un tramo en cero se atenúa y no desaparece. Sin saldo, muestra un estado vacío.

**«Requiere atención» por gravedad.** `DashboardAttention.Group()` reparte lo que deja `Build()` en tres niveles (`Levels`), que coinciden con el `Rank` de cada asunto:

| Nivel | Tono | Qué agrupa |
|---|---|---|
| Urgente | `danger` | Lo que cuesta dinero o frena la operación: aviso crítico, cobros fallidos, insumos agotados. |
| Para hoy | `warning` | Lo que conviene resolver antes del cierre. |
| Por revisar | `info` | Lo que espera respuesta, sin prisa. |

Un nivel sin asuntos no se pinta ni como grupo ni en el resumen. La cabecera cuenta cada nivel con su `dash-tag`. Cada ficha conserva el color de su asunto (eventos sigue en morado aunque esté en «Por revisar») y añade:

- una franja de acento a la izquierda;
- una flecha que se adelanta al pasar el ratón;
- el foco visible con teclado.

La rejilla tiene columnas fijas, para que las fichas tengan el mismo ancho en todos los grupos: un grupo con un solo asunto no estira su ficha a lo ancho. El detalle se corta en una línea para que todas las fichas midan lo mismo; el texto completo queda en el `title`. El aviso crítico enseña cuántos avisos críticos hay sin leer, en lugar de la palabra «Urgente», que ya es el nombre de su grupo.


**Banda de ingresos.** El fondo es claro: verde menta con toques lavanda y cielo, y el texto es oscuro. La cifra del mes lleva debajo una gráfica del ingreso de cada día (o de cada semana, según el tamaño del tramo), tomada de `ReportData.Buckets`. A la derecha van seis fichas:

- Ocupación, con las noches vendidas sobre las disponibles y una barra.
- ADR.
- RevPAR.
- Venta directa, con la comisión ahorrada.
- Extras vendidos, con su parte del ingreso.
- Mejor unidad.

Debajo de las fichas, una línea dice el canal que más vende. Todo sale del mismo `ReportingService.BuildAsync` que ya usaba el panel; `DashboardRevenue` solo ganó campos opcionales.

**Globo de las mini gráficas.** Al pasar el ratón por una barra, esa barra se resalta, las demás se atenúan y aparece un globo con la fecha y el valor. En las dos barras de cada orilla el globo se abre hacia adentro, para no salirse de la tarjeta. Es solo CSS (`.dash-spark-tip`) y sustituye al título nativo del navegador.

**Títulos.** Los de sección («Requiere atención», «Estado de las áreas») llevan una barra de acento menta-lavanda, van más grandes y tienen una línea debajo. Los de tarjeta van en negrita con una línea divisoria bajo la cabecera, y los subtítulos de cada bloque se prolongan con una línea.


**Próximos 7 días.** La tarjeta usa la misma banda que Dinero y Venta:

- **Banda:** la ocupación de la semana, con pastillas de noches libres y llegadas.
- **Barras por nivel:** cada noche toma el color de su nivel. Lleno (80 % o más) en menta, A medias en azul y Por vender (menos de 50 %) en durazno, para que salten las noches que hay que vender. El viernes y el sábado llevan un fondo suave, y hoy, un anillo.
- **Globo:** al pasar el ratón, la barra se resalta, las demás se atenúan y aparece un globo (`.dash-week-tip`) con la fecha, el nivel, las unidades ocupadas sobre las disponibles, las libres por vender y las llegadas. En las orillas el globo se abre hacia adentro.
- **Fichas:** noche más llena, noches libres con la noche más floja, y llegadas previstas.

Sustituye al título nativo del navegador.

`DashboardRestaurantCard` se retiró el 9 de diciembre de 2026, junto con los anteriores.

`DashboardKpiRow`, `DashboardToday` y `DashboardControlCard` se retiraron el 9 de diciembre de 2026.

### Vistas por perfil (desde el 10 de diciembre de 2026)

La propuesta completa, con las cinco fases, está en [`dashboard-views-proposal.md`](dashboard-views-proposal.md). La fase 1 es la vista Reservas con el detalle de la unidad, hecha con lo que ya guarda la base y sin migraciones.

### [`Features/Dashboard/Services/DashboardViews.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/DashboardViews.cs)

#### `DashboardViews.Available()`

Reportes da la vista Dirección, Reservas da la vista Reservas y Restaurante da la vista Restaurante. Quien no tiene ninguno de los tres permisos se queda con Dirección, que es el panel general de los módulos que sí ve: así nadie se queda sin pantalla de inicio. La elección viaja en `?vista=` y no se guarda en la base.

#### `DashboardViews.Pick()`

Si la dirección pide una vista sin permiso, se abre la primera disponible en lugar de dar error. Un enlace compartido entre perfiles sigue funcionando.

#### `DashboardService.ViewsAsync()`

Comprueba las mismas políticas que el resto del panel (`ViewReports`, `ViewBookings`), con el mismo `CanAsync`.

### [`Features/Dashboard/Services/DoorRules.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/DoorRules.cs)

#### `DoorRules.Styles()`

`UnitCategory` no guarda precio ni nivel. Por eso el tipo de puerta se deduce del precio base promedio de las unidades de cada categoría: la más barata es Estándar, la más cara Suite (solo si hay tres categorías o más) y las de en medio Premium. Si hay empate de precio decide el orden de la categoría. Así se resuelve por ahora la pregunta abierta 1 de la propuesta; si un día se quiere elegir a mano, hará falta una columna.

#### `DoorRules.Resolve()`

El orden importa:

1. Mantenimiento de la unidad.
2. Bloqueo manual.
3. Las estancias con salida registrada no cuentan: la unidad ya se puede vender.
4. Sale y llega el mismo día: «Sale y llega», y la ficha enseña a quien llega.
5. Llegada: «Ocupada» si ya registró su llegada, si no «Llega».
6. Salida.
7. Estancia que abarca el día.
8. Libre.

`today` se pasa aparte para que, en los días siguientes del selector, una llegada registrada no se pinte como ocupada antes de tiempo.

### [`Features/Dashboard/Services/ReceptionBoardService.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/ReceptionBoardService.cs)

#### `ReceptionBoardService.GetAsync()`

Lee en una sola consulta por tabla las unidades activas, sus bloqueos, las reservas que ocupan los siete días y los portales emitidos, y arma las puertas día por día en memoria. Las unidades inactivas no salen; las que están en mantenimiento sí, con su estado.

#### `ReceptionBoardService.AccessAsync()`

Las pulseras se cuentan del inventario de etiquetas (`Kind = Wristband`, en buen estado). Hasta la fase 3 no hay asignación por huésped, así que la tarjeta dice cuántas hay listas y no a quién se entregaron. Los lectores son los periféricos activos de tipo NFC o QR, y su estado es el de la última prueba (`LastProbeOk`).

#### `ReceptionBoardService.KpisAsync()`

Las metas salen de `StaffGoalCatalog`, no de las metas asignadas al personal. La venta directa cuenta las reservas web y manuales creadas en el mes, sin canceladas. Los extras son los pedidos entregados en el mes. Los límites del mes se pasan a UTC con el huso de `TimeProvider`. La respuesta en chat y los turnos equilibrados no se calculan todavía: no hay de dónde sacarlos sin capturarlos a mano.

#### `ReceptionBoardService.GetUnitAsync()`

Las personas son el titular, los acompañantes de `BookingGuests` y, si faltan para llegar a adultos más menores, filas «Sin nombre». Los pedidos son los de la reserva sin los cancelados, del más nuevo al más viejo; un pedido «cargado» es el que tiene referencia de cargo.

### Pantalla de las vistas

#### `Dashboard.razor`

Atiende también `/inicio/unidad/{UnitId}`. Así el detalle reutiliza el CSS con alcance del panel (`.dash ::deep`) y su recarga cada minuto. El detalle solo se abre con la vista Reservas; sin ella sale un aviso, no un error. `OnParametersSetAsync` vuelve a leer solo cuando cambian la unidad o la vista.

#### `DashboardDoors.razor`

Es un SVG con una fila por tipo de puerta y seis puertas por fila. Cada puerta es un `<g role="button">` con teclado (Enter y Espacio). La ficha lateral sustituye al título nativo, que el proyecto no usa. El enlace al interior solo aparece en el día de hoy: el detalle es de hoy.

#### `DashboardArt.cs` y `DashboardShapes.razor`

`DashboardArt` arma las figuras (puerta, plano de la unidad) como datos y `DashboardShapes` las pinta. Los números se formatean con la cultura invariante, porque con la cultura española el SVG recibiría comas decimales. Razor reserva `<text>` cuando abre marcado desde código, así que los textos del SVG van envueltos en un `<g>`.

#### `DashboardKpiRings.razor`

El anillo usa la circunferencia de r = 48 (301,59) y nunca baja del 2 %, para que un cero se vea como anillo y no como vacío. Etiquetas y tonos son los de `TeamGoalRules`, los mismos de KPI y Reportes.

#### `DashboardUnitDetail.razor`

Los avatares ocupan las posiciones de `DashboardArt.Slots` (seis como mucho). Cuando la estancia aún no llega, el borde es punteado. La bandeja con el número de pedidos se pinta ámbar si alguno sigue abierto.

### Maqueta base de las vistas por perfil

Las vistas Reservas y Restaurante y los dos detalles (mesa y unidad) se construyen contra la maqueta de [`docs/design/dashboard-views/`](../../design/dashboard-views/README.md). Ahí está qué toma cada fase y lo que se apartó de ella.

### Pulseras en la vista Reservas (fase 3, desde el 10 de diciembre de 2026)

- `DoorStay.Wristbands` cuenta las pulseras puestas en cada estancia.
- `DashboardDoorMap.UsesWristbands` decide si la puerta dice «puestas/personas» o «N pers.».
- `DashboardAccess.WristbandsReady` ahora cuenta las **libres**: en buen estado, sin asignación abierta y sin folio de equipaje. `WristbandsWorn` cuenta las puestas.
- En `ReceptionBoardService.GetAsync()` los accesos se calculan antes que las puertas, porque el mapa necesita saber si la propiedad usa pulseras.
- El indicador `wristbands_on_arrival` es la parte de las llegadas de hoy, ya en casa, que tienen una pulsera por persona.
- El detalle de la unidad enseña el panel de lectura solo si hay inventario.

Lo demás está en [`wristbands.md`](wristbands.md).

### Vista Restaurante (fase 2, desde el 10 de diciembre de 2026)

Se hizo con lo que ya guarda la base y sin migraciones: el salón por turno, el detalle de la mesa sin comanda, las alergias en texto y los indicadores calculados, sin área en metas.

### [`Features/Dashboard/Services/FloorRules.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/FloorRules.cs)

#### `FloorRules.Metrics`

Las cuatro metas de partida de la propuesta (ocupación 60 %, mesas confirmadas 90 %, no-shows con tope de 5 % y cubiertos de hospedados 50 %). Viven aquí y no en `StaffGoalCatalog` porque el área Restaurante entra a metas en la fase 5; entonces se pasan al catálogo. «Alergias avisadas a cocina» no se calcula: hace falta la comanda de la fase 4.

#### `FloorRules.Kpis()`

- La ocupación divide los cubiertos vivos (ni cancelados ni no-shows) entre el cupo por turno multiplicado por los turnos con reservas ese día.
- Las confirmadas cuentan confirmadas y sentadas sobre las mesas vivas.
- Los no-shows se cuentan sobre todas las mesas sin las canceladas.
- Sin mesas, todo queda en cero, sin dividir entre cero.

#### `FloorRules.Layout()`

AuraStay no guarda mesas físicas ni un plano del salón, así que cada reserva de mesa se dibuja como una mesa. Se acomodan en filas, primero las largas (de cinco en adelante) y luego las chicas, y saltan de fila cuando ya no caben en los 800 de ancho. El alto del SVG sale del número de filas. Si un día se guarda el plano real, `Layout` es lo único que cambia.

#### `FloorRules.Shape()`

Dos van en mesa redonda, de tres a cuatro en cuadrada y de cinco en adelante en mesa larga, que se alarga 22 por cada silla de un lado a partir de 96.

### [`Features/Dashboard/Services/RestaurantBoardService.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/RestaurantBoardService.cs)

#### `RestaurantBoardService.GetAsync()`

- Los turnos de un restaurante son las horas con reservas ese día, no las de `RestaurantSchedules`: un turno sin mesas no aporta nada al salón y sí inflaría el cupo del día.
- Las canceladas no se leen.
- Las mesas de huéspedes traen el nombre de la cabaña por la reserva de hotel.
- La semana suma los cubiertos vivos de los siete días, de todos los restaurantes.

#### `RestaurantBoardService.GetTableAsync()`

- Las personas son quien reservó la mesa y, si es un huésped, los acompañantes de su estancia. No se repite el nombre de quien reservó.
- Se recortan al tamaño de la mesa y, si faltan, se completan con «Comensal N».
- Las demás mesas del turno no incluyen las canceladas.

#### `DashboardViews.Available()` con tres permisos

Restaurante sin Reportes ni Reservas abre directo en Restaurante. Con Reservas y Restaurante salen las dos en el selector, y con Reportes salen las tres.

### Pantalla de la vista Restaurante

#### `Dashboard.razor` y `/inicio/mesa/{TableId}`

El detalle de la mesa vive en la misma página que el de la unidad y solo se abre con la vista Restaurante. En la vista Restaurante no sale el botón «Nueva reserva» del encabezado, que es de hotel.

#### `DashboardFloor.razor`

- Abre en el primer turno que no pasó hace más de una hora; si ya pasaron todos, en el último.
- Si hay varios restaurantes, sale un selector y se abre el primero con reservas.
- El modelo se llama `RestaurantFloor` y no `DashboardFloor`: dentro del componente, ese nombre apunta al propio componente.

#### `DashboardCovers.razor`, `DashboardFloorAttention.razor` y `DashboardFloorWeek.razor`

- Las barras de turno juntan los restaurantes que comparten la hora, con la suma de sus cupos.
- Atención solo cuenta como «por confirmar» las mesas de turnos que aún no llegan.
- La semana mide contra el día más lleno, porque el cupo de un día futuro depende de turnos que todavía no tienen reservas.

#### `DashboardTableDetail.razor`

- Los comensales van en círculo alrededor de una mesa de hasta cuatro, o a lo largo de los dos lados de una mesa larga; el lienzo se ensancha con la mesa.
- Los platos van vacíos y la tarjeta Comanda lo explica.
- La variable del código de reserva no se llama `code`: en Razor, `@code` es la directiva.

#### `DashboardArt.Person()`

Los colores del avatar por papel (titular, acompañante, menor, sin nombre), compartidos por los detalles de la unidad y de la mesa.

## Pruebas

### [`tests/Dashboard/DashboardServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Dashboard/DashboardServiceSqlTests.cs)

Trabajan sobre un día a 300 días de hoy, fuera del rango de los datos de prueba (−60/+75 días), y borran al terminar sus reservas, pagos, bloqueos, restaurantes, actividades y solicitudes. Los pagos se borran en dos pasos, primero las devoluciones, porque la referencia a su cobro es `Restrict`. Los pagos y altas se fechan al mediodía local del día de la prueba, que cae dentro del día en cualquier huso. El `IAuthorizationService` de prueba deja pasar solo las políticas que cada prueba nombra.

`A_failing_block_does_not_take_the_dashboard_down` da permiso de Equipaje sin registrar `LuggageService`: el bloque falla y el resto sale.

`Events_bring_todays_agenda_open_inquiries_and_confirmed_private_events` compara las solicitudes nuevas con un recuento de la base, porque los datos de prueba ya traen algunas sin fecha relacionada con el día.

### [`tests/Dashboard/DashboardRenderingTests.cs`](../../../tests/AuraStay.Tests/Dashboard/DashboardRenderingTests.cs)

Renderizan `DashboardContent` con `HtmlRenderer` y contratos construidos en la prueba, sin base. Registran un `NavigationManager` de prueba porque `DashboardMovements` lo inyecta para las acciones de fila. Las interacciones (elegir una noche, buscar) llaman al método privado por reflexión desde una subclase, como ya se hacía con la semana.

`Attention_groups_items_by_severity_and_skips_empty_levels` comprueba el reparto por nivel con `Group()` y, en el render, que un nivel vacío no aparece.

`A_balance_falls_in_the_span_of_its_arrival` fija los cortes de los tramos (0, 7, 8, 30 y 31 días). `Receivables_card_shows_the_overdue_balance_or_an_empty_state` cubre el aviso de vencido y el estado vacío.

`Receivables_split_the_outstanding_balance_by_arrival` (SQL) compara antes y después de crear sus reservas, porque la base de prueba ya trae saldos de la semilla.

`A_crowded_level_keeps_one_row_and_folds_the_rest` arma un nivel con 5 asuntos y comprueba que, plegado, se pintan 2 fichas y la casilla «+3».

`A_brand_new_property_starts_by_asking_for_its_units` y `With_units_and_no_bookings_nothing_pretends_to_be_the_busiest_night` arman con `NewProperty()` lo que el servicio devuelve a una propiedad nueva con todos los permisos, sin unidades y con 5. `A_single_movement_removes_the_flat_chart_label` comprueba que el rótulo de gráfica vacía depende de cada serie.

### [`tests/Dashboard/ReceptionViewTests.cs`](../../../tests/AuraStay.Tests/Dashboard/ReceptionViewTests.cs)

Sin base: las reglas de las puertas, la elección de vista y el render de las puertas, el detalle y los anillos con `HtmlRenderer`. Los componentes no inyectan servicios, así que basta con registrar el registro de eventos (logging).

### [`tests/Dashboard/ReceptionBoardServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Dashboard/ReceptionBoardServiceSqlTests.cs)

Trabajan sobre un día a 310 días de hoy, lejos del de `DashboardServiceSqlTests`. Borran pedidos con sus líneas, portales, acompañantes, reservas y bloqueos. `Each_door_tells_what_happens_on_the_day` calcula la ocupación esperada a partir de las puertas que devuelve, porque la semilla puede traer unidades en mantenimiento.

### [`tests/Dashboard/RestaurantViewTests.cs`](../../../tests/AuraStay.Tests/Dashboard/RestaurantViewTests.cs)

Sin base: los indicadores, la forma y el acomodo de las mesas, la elección de vista con Restaurante y el render del salón, de los cubiertos y la atención y del detalle de la mesa. `Tables_wrap_into_rows_inside_the_floor` comprueba que ninguna mesa, con sus sillas, se salga de los 800 de ancho.

### [`tests/Dashboard/RestaurantBoardServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Dashboard/RestaurantBoardServiceSqlTests.cs)

Cada prueba crea su restaurante en un día a 320 días de hoy y al terminar borra sus reservas de mesa, el restaurante, los acompañantes y las reservas de hotel. La semana se compara con «al menos», porque otro restaurante de la semilla podría tener mesas ese día.
