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
5. **Estado de las áreas.** `DashboardAreas`: una tarjeta por módulo, con la misma estructura que Dinero, Venta y Eventos.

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

**Estado de las áreas.** `DashboardAreas` usa las piezas de Dinero de hoy (`dash-biz-band`, `dash-biz-tiles`, `dash-list`). Aprobado el 26 de diciembre de 2026, sin degradados:

- **Color:** cada área tiene el suyo (`Tone`). La salud (`Status`: Crítico, Atención, Pendiente, Saludable o Sin actividad) va solo en la etiqueta y decide el orden.
- **Recuadro:** la cifra y una barra por partes (`Mix`) con su leyenda. Sin nada que repartir, la barra es verde si el área está al día, o gris si no hay actividad, y lo dice.
- **Tres datos** y una lista de 3 renglones (`Details`). «Y N más en…» dice cuántos quedan.
- **Resumen:** la cabecera cuenta las áreas por estado.
- **Sin pendientes:** se conserva la ilustración del área (`DashboardEmpty` con su `EmptyArt`).

Qué enseña cada una:

- **Insumos:** categoría, ubicación, último registro, existencia y mínimo. Ese nombre es el último en mover el insumo según `ops.SupplyMovements`; el insumo no tiene un responsable asignado.
- **Equipaje:** huésped, folio, rack, piezas y tiempo en bodega.
- **Objetos perdidos:** dónde se encontraron y quién los encontró. `OldestAt` se consulta aparte, porque la lista trae solo los 10 primeros.
- **Restaurante:** las mesas de hoy. No tiene tarjeta lateral.
- **Avisos, Atención al huésped** y **Caja**, esta última solo si no se ve Dinero de hoy.

**Metas.** El buscador y el paginador están siempre visibles. El buscador busca por meta, responsable o área.


**Por estatus y luego lo más reciente.** Hoy en el hotel, Metas y Por persona muestran 10 renglones; cada área, 3. Las tablas tienen buscador y paginador siempre visibles. El orden de cada lista es este:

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

**Sin scroll dentro de la tarjeta.** Desde el 25 de diciembre de 2026 la tarjeta crece con sus asuntos. Antes, desde 1400 px, tenía alto fijo y scroll propio para igualar a la cartera, con `overscroll-behavior: contain`: con varios asuntos atrapaba la rueda del ratón y la página no bajaba. El alto lo limita la regla de una fila por nivel; solo crece más si la persona despliega «+N asuntos más».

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

**Estado de las áreas** tiene tantas columnas como áreas (`--areas`, hasta tres), para que un perfil con dos no deje un hueco.

**Los asuntos llenan el ancho.** Cada nivel tiene tantas casillas como asuntos (`--slots`, hasta `RowSize`), no siempre tres. Sin la cartera al lado, los niveles van en la misma fila (`dash-attention-row`) y ocupan según cuántos asuntos tienen; con ella, uno debajo de otro.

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

### Modo oscuro (desde el 23 de diciembre de 2026)

Los colores de texto de `Dashboard.razor.css` son variables (`--dash-heading`, `--dash-muted`, `--dash-teal`, `--tone-ink`…) y el bloque `[data-theme-mode="dark"]` del final les da su valor oscuro. Un color de texto nuevo se escribe como variable con los dos valores, nunca como literal. Los textos cumplen un contraste de 4,5:1 (3:1 los grandes) sobre su fondo.

### Vistas por perfil (desde el 10 de diciembre de 2026)

La propuesta completa, con las cinco fases, está en [`dashboard-views-proposal.md`](dashboard-views-proposal.md). La fase 1 es la vista Reservas con el detalle de la unidad, hecha con lo que ya guarda la base y sin migraciones.

### [`Features/Dashboard/Services/DashboardViews.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/DashboardViews.cs)

#### `DashboardViews.Available()`

Reportes da la vista Dirección, Reservas da la vista Reservas, Restaurante da la vista Restaurante y Limpieza da la vista Limpieza ([`cleaning.md`](cleaning.md)). Quien no tiene ninguno de los cuatro permisos se queda con Dirección, que es el panel general de los módulos que sí ve: así nadie se queda sin pantalla de inicio. La elección viaja en `?vista=` y no se guarda en la base.

#### `DashboardViews.Pick()`

Si la dirección pide una vista sin permiso, se abre la primera disponible en lugar de dar error. Un enlace compartido entre perfiles sigue funcionando.

#### `DashboardService.ViewsAsync()`

Comprueba las mismas políticas que el resto del panel (`ViewReports`, `ViewBookings`), con el mismo `CanAsync`.

### [`Features/Dashboard/Services/DoorRules.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/DoorRules.cs)

#### `DoorRules.Styles()`

La categoría no guarda precio ni nivel. Por eso el tipo de puerta se deduce del precio base promedio de las unidades de cada categoría: la más barata es Estándar, la más cara Suite (solo si hay tres categorías o más) y las de en medio Premium. Si hay empate de precio decide el orden de la categoría. Así se resolvió primero la pregunta abierta 1 de la propuesta.

**Desde el 15 de diciembre de 2026 se puede elegir a mano.** El usuario respondió «las dos» a esa pregunta (apartado 85.5 de la bitácora). `core.Categories.DoorStyle` guarda la puerta elegida, y `CategoryPrice.Chosen` la trae a la regla.

- **La elegida manda.** Las demás siguen ordenándose por precio contando a todas, así que elegir una no cambia la que toca a las otras.
- **Se guarda** con `UnitService.SetDoorStyleAsync`, que pide editar Unidades. `null` devuelve la categoría a la regla del precio.
- **Todavía no hay pantalla:** no existe editor de categorías. El selector es de Codex (`frontendhandoff.md`).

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

Desde el 25 de diciembre de 2026 el encabezado (`.dash-head`) es una tarjeta de tres zonas: icono y título, vistas al centro, y actualizar con «Nueva reserva» a la derecha. Es el mismo en las tres vistas y en los dos detalles, para que nada se mueva al cambiar. Por debajo de 1200 px las vistas bajan a su propia fila; por debajo de 768 px todo se apila.

Atiende también `/inicio/unidad/{UnitId}`. Así el detalle reutiliza el CSS con alcance del panel (`.dash ::deep`) y su recarga cada minuto. El detalle solo se abre con la vista Reservas; sin ella sale un aviso, no un error. `OnParametersSetAsync` vuelve a leer solo cuando cambian la unidad o la vista.

#### Nueva reserva según el permiso · 26 de diciembre de 2026

`Dashboard.razor` pregunta a `IEditGuard` si la sesión puede editar Reservas y lo reparte a sus tarjetas con el valor en cascada `CanBook`. Sin él, la cabecera, los movimientos y el detalle de un cuarto o unidad libre no ofrecen «Nueva reserva». Las pruebas lo ponen con `AddCascadingValue("CanBook", …)`.

Las fechas largas salen de `DashboardText.LongDay` («Sábado 26 de diciembre»); `text-transform: capitalize` ponía mayúscula a cada palabra.

#### `DashboardDoors.razor`

Desde el diseño de cabañas aprobado el 27 de diciembre de 2026, cada alojamiento es un botón nativo en una cuadrícula de tres columnas en escritorio y dos cuando la ficha se intercala. Los nombres, categoría, huésped y estado siguen siendo texto HTML; las cinco ilustraciones WebP con alfa de `wwwroot/assets/images/cabins/` representan cabañas completas. `CabinArt` reparte los dibujos en ciclo sobre los identificadores ordenados de todas las unidades: no cambian al filtrar, paginar, cambiar de día ni añadir una unidad más nueva. Quitar una sí puede mover los de las siguientes. Los estados no cambian la arquitectura. Referencia, assets y límites en [el diseño de cabañas](../../design/cabins/README.md).

El paginador 8/16/24 se presenta cuando el catálogo tiene más de ocho alojamientos; con hasta ocho se muestra solamente el total visible. El selector de categoría y el subtítulo de categoría en la tarjeta aparecen si existen varias categorías. La ficha lateral empieza a la altura de las tarjetas, debajo de las herramientas de búsqueda y filtros. Los assets antiguos de puertas que se describen más abajo se conservan para el detalle completo de unidad y otros consumidores.

La búsqueda usa nombre del cuarto, categoría, huésped y folio, sin distinguir mayúsculas ni acentos. Categoría y estado se combinan; los contadores de estado respetan la búsqueda y categoría. Cambiar búsqueda, categoría, estado, día o tamaño reinicia la página. `PageSlice<DoorUnit>` y `TablePager` muestran 8 cuartos por defecto, con opciones de 16 y 24, rango, anterior/siguiente y números. Se conserva la selección mientras siga en la página visible; en caso contrario se elige su primer cuarto con estancia o el primero disponible. Al actualizar datos, la página se ajusta al nuevo total. Una búsqueda vacía no conserva la ficha de un resultado anterior.

`DashboardDoors.razor.css` usa consultas del ancho real del bloque, para responder también al menú lateral. En escritorio la ficha permanece al lado; con menos de 890 px de contenido se abre al tocar y se muestra después de la pareja de tarjetas que contiene al cuarto seleccionado, sin dejar un hueco en la cuadrícula. Volver a tocar la selección la pliega; no se despliega automáticamente al entrar en móvil. Los identificadores de ambas presentaciones son diferentes y la presentación oculta sale del árbol accesible. El día y sus contadores se calculan sobre todas las unidades, no solo las filtradas o paginadas.

Los assets se generaron con Image Gen integrado, tomando la primera propuesta aprobada como referencia. Instrucción común: puerta frontal completa, marco de piedra arena con arco suave, lector de tarjeta, tirador de latón, ilustración editorial de volumen suave, sin nombre ni texto, fondo transparente y margen pequeño; destino aproximado 112 × 158 px en la tarjeta. Variantes: libre marfil con maceta verde, llegada arena entreabierta, ocupada azul con flores lavanda, salida durazno con maleta, bloqueada lavanda con candado, mantenimiento marfil con señal de mantenimiento. Se conservan los originales de generación; las copias de consumo se encuadraron y comprimieron a seis WebP de 480 px de alto, 162,228 bytes en total. El informe `design-qa.md` documenta la comparación visual y sus límites.

#### `DashboardRoomDetail.razor`

`ImageSource` es opcional y permite mostrar la misma cabaña que en la tarjeta seleccionada. La fecha libre aparece en texto; «Ver cabaña» solo enlaza al detalle de hoy. Se conservan los botones del sistema, los permisos y todos los datos operativos.

Ficha presentacional compartida entre escritorio y móvil. Recibe la unidad, el día, si es hoy y si la propiedad usa pulseras, sin consultar servicios. Conserva el enlace a la reserva exacta y ofrece crear una reserva para el cuarto libre con nombre y fechas precargados. El enlace al interior solo aparece en el día de hoy: ese detalle corresponde a hoy. Mantenimiento y bloqueo nunca muestran «Nueva reserva».

#### `DashboardReceptionContent.razor`

Las unidades abren la vista, seguidas por los movimientos del día y la ocupación semanal. Indicadores y accesos quedan después como apoyo a la operación; ventas y cartera conservan sus datos y acciones.

#### `DashboardArt.cs` y `DashboardShapes.razor`

`DashboardArt` arma las figuras (puerta, plano de la unidad) como datos y `DashboardShapes` las pinta. Los números se formatean con la cultura invariante, porque con la cultura española el SVG recibiría comas decimales. Razor reserva `<text>` cuando abre marcado desde código, así que los textos del SVG van envueltos en un `<g>`.

#### `DashboardKpiRings.razor`

El anillo usa la circunferencia de r = 48 (301,59) y nunca baja del 2 %, para que un cero se vea como anillo y no como vacío. Etiquetas y tonos son los de `TeamGoalRules`, los mismos de KPI y Reportes.

#### `DashboardUnitDetail.razor`

Desde el 14 de diciembre de 2026 sigue la propuesta visual 1: puerta WebP decorativa y datos de estancia a la izquierda; huéspedes, acceso y pulseras a la derecha; pedidos a la habitación debajo. `DashboardUnitDetail.razor.css` usa variables del tema y consultas del contenedor; por debajo de 740 px las columnas se apilan. Reutiliza las puertas de Reservas según `DoorState`, sin dibujar un plano físico. La lista muestra todas las personas con desplazamiento acotado, roles, nombres pendientes y borde punteado antes de la llegada.

«Otras unidades» usa un desplegable nativo `details`, con nombres completos, estado y `aria-current`; se oculta si solo hay una. Reserva, fecha, saldo, portal y pedidos conservan los datos y enlaces existentes. `WristbandPanel` mantiene permisos, callbacks e ids `unit-wristband`, `autocomplete="off"` y el envío con Enter; solo cambia su distribución mediante `::deep`, sin afectar otros consumidores. Los pedidos conservan canal, hora en el huso de la propiedad, líneas, importes y estado. Unidad libre, mantenimiento o bloqueo conservan las condiciones previas para ofrecer nueva reserva.

Desde el 27 de diciembre de 2026 enseña la misma cabaña que el directorio en lugar de la puerta. `ReceptionBoardService.GetUnitAsync` la calcula con todas las unidades de la propiedad (`CabinImage`), porque `Others` solo trae las que tienen estancia. El estado se lee en su etiqueta.

Desde el 25 de diciembre de 2026, «Pedidos a la habitación» lleva siempre el mismo encabezado y cierra con el botón «Atención al huésped» centrado. Sin pedidos, la ilustración y el texto van centrados, sobre blanco, y el texto (`OrdersHint`) cambia según el huésped tenga o no acceso al portal.

Validación: 53/53 pruebas existentes de `ReceptionViewTests` y `DashboardRenderingTests`; Chrome sobre datos reales, teclado, desplegable, formulario sin envío, enlaces, actualizar, oscuro y anchos 320–1568 px. Sin desbordamiento de componente o documento ni errores de consola en la ejecución final. No se realizaron asignaciones/devoluciones de prueba, pedidos de demostración ni cambios de servicios/modelos. Evidencia en `%TEMP%/aurastay-unit-proposals/`, informe en `design-qa.md`.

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

AuraStay no guarda mesas físicas ni un plano del salón. La regla existente acomoda reservas en filas, primero las largas y luego las chicas, dentro de 800 de ancho. Desde el rediseño del 11 de diciembre, `DashboardFloor` presenta un directorio con ficha y deja de dibujar ese SVG; la regla y sus pruebas se conservan.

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
- Desde el 11 de diciembre aplica la propuesta visual 3 elegida por el usuario: directorio a la izquierda y ficha de reserva a la derecha. Busca por comensal, unidad y nota de dieta, sin distinguir mayúsculas ni acentos. Los filtros son Todas, Por confirmar, Confirmadas, Sentadas y No llegaron.
- Reutiliza `PageSlice` y `TablePager`, con 8/16/24 reservas por página. Buscar, filtrar o cambiar restaurante/turno reinicia la página. La ficha siempre pertenece a una reserva de la página visible; al refrescar datos se corrige la página y no queda una selección desaparecida.
- Los contadores superiores y la capacidad corresponden al turno completo, independientemente de búsqueda y página. Las canceladas se excluyen; los no-shows se pueden consultar pero no suman cubiertos vivos.
- `DashboardDiningDetail.razor` es presentacional: recibe la reserva, restaurante, capacidad, cubiertos e imagen. Muestra la nota original de dieta, sin inferir alérgenos ni afirmar que cocina la recibió, y enlaza al detalle y al servicio con los identificadores reales.
- Las tres imágenes WebP de `assets/images/restaurant/` representan grupos de hasta dos, tres/cuatro y cinco o más personas. Son ilustraciones decorativas; la cantidad escrita procede de la reserva y no hay asignación de mesa física.
- Por debajo de 760 px del contenedor, tocar una reserva abre su ficha debajo de esa fila. La ficha lateral queda fuera de la presentación accesible. Colores del tema, foco visible y controles nativos se conservan.
- `DashboardRestaurantContent` coloca el salón primero y mantiene cubiertos, atención, indicadores y semana dentro de «Resumen del día e indicadores», abierto al entrar (atributo `open` del `<details>`); el usuario lo puede plegar.
- Los botones de cabecera y ficha de Restaurante heredan tipografía, altura, padding y bordes de `.btn`; el CSS aislado solo distribuye las acciones. No introducir tamaños propios del rediseño, tampoco en móvil. La guía para variantes de sus imágenes está en [`docs/design/illustration-guide.md`](../../design/illustration-guide.md).

La revisión del rediseño incluye 66 pruebas de Restaurante, Reservas y render del dashboard, más Chromium en tamaños de 320 a 1568 px, oscuro y teclado. Las seis reservas de la comparación y las 19 del paginador viven únicamente en un host temporal de prueba; no se agregaron registros a SQL. Evidencia y límites en `design-qa.md` de la raíz.

#### `DashboardCovers.razor`, `DashboardFloorAttention.razor` y `DashboardFloorWeek.razor`

- Las barras de turno juntan los restaurantes que comparten la hora, con la suma de sus cupos.
- Atención solo cuenta como «por confirmar» las mesas de turnos que aún no llegan.
- La semana mide contra el día más lleno, porque el cupo de un día futuro depende de turnos que todavía no tienen reservas.

#### `DashboardTableDetail.razor`

- Versión vigente tras la aprobación de la maqueta de ficha y ticket: cabecera teal en reserva, titular a todo el ancho y cuatro datos en parejas con iconos. Se elimina el resumen duplicado bajo la ilustración. Dieta usa un bloque con escudo, documento y nota original; cuando no existe muestra «Sin notas registradas» y pide confirmar con la mesa. La comanda vacía usa ticket teal con borde perforado; con platillos conserva el pedido por silla, importes, estados y enlaces. Botones con medidas nativas. La revisión posterior volvió a aprobar las 61 pruebas indicadas abajo y Chromium en claro/oscuro y 320–1568 px; comparación y evidencia `ticket-*` en `design-qa.md`.
- Ajuste solicitado tras elegir la propuesta: «Datos de la reserva» usa superficie teal suave del tema, titular a todo el ancho y hora/personas/estado/origen en dos columnas con iconos y separadores. Comprobado en claro, oscuro y hasta 320 px sin desbordamiento.
- Los cinco iconos de los datos usan bases teal para reforzar su visibilidad. La comanda vacía muestra un panel lila con cubiertos y reloj, «Todavía no pide» e indicación de registrar el primer platillo en Servicio; conserva el acceso principal a Servicio de la pantalla.
- Desde el 11 de diciembre, el usuario eligió la propuesta visual 2 para el detalle: ilustración y datos de reserva a la izquierda; comensales, nota de dieta y comanda a la derecha. Se sustituye el plano SVG por los WebP existentes de mesa redonda, cuadrada y larga. La cantidad real sigue escrita; la ilustración no asigna una mesa física.
- Es un componente de consulta, sin servicios inyectados ni operaciones de escritura. «Abrir Servicio» conserva el identificador de la reserva y las operaciones viven en la pantalla de Servicio. Los botones heredan medidas nativas de `.btn`.
- Las otras mesas del turno se consultan en un desplegable nativo con nombres completos, número de personas y estado. No aparece cuando solo hay una mesa. Los comensales conservan el papel de titular, acompañante, menor o sin nombre; no se inventan nombres ni posiciones físicas.
- La dieta conserva el texto original de la reserva y la indicación de compartirlo con cocina, sin afirmar que ya se avisó. Sin nota se conserva «Sin notas».
- La comanda agrupa líneas vivas por silla y muestra cantidades, precio, notas y etiqueta de estado. Las canceladas no aparecen ni generan alertas de alergia. Se conserva consumo, pagado y el enlace a la cuenta cuando hay pedido. `CurrentOrder` descarta una comanda que no corresponda al identificador de esta reserva.
- CSS aislado con variables del tema, foco visible y dos columnas por encima de 760 px del contenedor. En móvil se apilan y «Abrir Servicio» aparece en la navegación superior; su duplicado de escritorio queda oculto. La lista de comensales y la comanda tienen altura acotada para grupos grandes.
- La variable del código de reserva no se llama `code`: en Razor, `@code` es la directiva.

Validación del rediseño: **61/61** entre `RestaurantViewTests`, `DashboardRenderingTests` y `ServiceWorkspaceTests`. Los cinco casos añadidos verifican la familia de ilustración para 2/4/12 personas, la exclusión de una comanda de otra reserva y las líneas canceladas. Se actualizaron las expectativas de texto plano de estado a los nuevos chips, conservando la comprobación de platillo, consumo y alerta. Chromium revisa datos reales sin escribir y escenarios temporales de comanda, dieta y 40 personas. Evidencia y comparación con la opción elegida en `design-qa.md` de la raíz.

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

Sin base: las reglas de las puertas, la elección de vista y el render de los cuartos, el detalle y los anillos con `HtmlRenderer`. La cuadrícula reutiliza `SearchField`, cuyo `TextField` necesita un `IJSRuntime` sin navegador en este render estático. Las pruebas de interacción siguen el patrón de las otras tarjetas del panel: subclase y llamadas de eventos dentro del dispatcher del renderer. Cubren 19 cuartos, cambio de página, reinicio al buscar, tamaño de 16, búsqueda por huésped sin acento y por folio, combinación de filtros, resultado vacío, días futuros y retirada de fichas obsoletas al refrescar. Los datos de prueba nunca se incorporan a la aplicación.

### [`tests/Dashboard/ReceptionBoardServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Dashboard/ReceptionBoardServiceSqlTests.cs)

Trabajan sobre un día a 310 días de hoy, lejos del de `DashboardServiceSqlTests`. Borran pedidos con sus líneas, portales, acompañantes, reservas y bloqueos. `Each_door_tells_what_happens_on_the_day` calcula la ocupación esperada a partir de las puertas que devuelve, porque la semilla puede traer unidades en mantenimiento.

### [`tests/Dashboard/RestaurantViewTests.cs`](../../../tests/AuraStay.Tests/Dashboard/RestaurantViewTests.cs)

Sin base: los indicadores, la forma y el acomodo de las mesas, la elección de vista con Restaurante y el render del salón, de los cubiertos y la atención y del detalle de la mesa. `Tables_wrap_into_rows_inside_the_floor` comprueba que ninguna mesa, con sus sillas, se salga de los 800 de ancho.

### [`tests/Dashboard/RestaurantBoardServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Dashboard/RestaurantBoardServiceSqlTests.cs)

Cada prueba crea su restaurante en un día a 320 días de hoy y al terminar borra sus reservas de mesa, el restaurante, los acompañantes y las reservas de hotel. La semana se compara con «al menos», porque otro restaurante de la semilla podría tener mesas ese día.

### `DashboardEmpty.razor` · 23 de diciembre de 2026

Es un envoltorio de `EmptyState` que añade lo propio del panel: los indicadores
en cero (`Facts`) y ocupar todo el alto del área (`Tall`). La situación sale del
tono del área; `Kind` la fija cuando el tono no basta («Aún no hay unidades»).
