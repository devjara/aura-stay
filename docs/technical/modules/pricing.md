# Simulador de precios · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/pricing.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `PricingKpiRow.razor` y CSS aislado · 15 de diciembre de 2026

Los cuatro indicadores adoptan la estructura visual de Reglas de tarifa:
fondos pastel sólidos, bordes suaves, icono discreto, título, valor y descripción
separada por una línea. Todas usan el mismo fondo de marca, sin variaciones por
indicador ni degradados. Solo la tinta del icono recibe un acento contenido mediante
las clases compartidas `tariff-kpi` y `tariff-icon`. Comparten `--tariff-card-surface`, `--tariff-card-border`
y `--tariff-card-icon` con Reglas de tarifa. Los colores de estado quedan
reservados para avisos que tengan significado. Títulos y descripciones mantienen 14 px; las cifras
destacan y «Mayor prioridad» usa un tamaño intermedio para conservar legibilidad.
La rejilla pasa de cuatro a dos columnas y a una en móvil. No cambian parámetros,
reglas aplicadas ni cálculos de la cotización.

Los botones de aumentar y reducir huéspedes usan `btn-icon`: mantienen la altura
compartida de acciones en una caja cuadrada, de modo que los dos botones y el
contador caben en su grupo de entrada existente.

### `PricingEngine.razor`: modal de parámetros · 15 de diciembre de 2026

El diálogo pasa del tamaño pequeño a un máximo de 760 px. Presenta cabecera con
icono, aviso de alcance temporal, impuesto y anticipo en dos bloques, y moneda
con su propia explicación. Texto de lectura de 14 px, campos con sufijo de
porcentaje y ayuda del saldo restante basada en `BalancePercent`. En móvil los
bloques se apilan; cuerpo desplazable y pie visible dentro del viewport.

El modal mantiene los mismos valores, límites, pasos, claves de repintado y
manejadores. Los cambios recalculan al instante y solo afectan a la simulación;
la moneda no realiza conversión. Restablecer recupera los parámetros de la casa
y Listo cierra el diálogo. El nombre y la descripción accesibles se vinculan a
la cabecera, y las ayudas a los campos; el foco de teclado conserva un contorno
visible que vence el restablecimiento del tema.

### `PricingEngine.razor`: selector de unidad

La opción vacía de `pe-unit` usa `disabled hidden` para que la indicación inicial
no pueda elegirse. El selector se deshabilita sin unidades y `OnUnitChanged`
ignora valores ajenos al catálogo, conservando la selección válida anterior.

### [`Features/Hospitality/Pricing/Models/PricingSimulation.cs`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/Models/PricingSimulation.cs)

#### `EngineSettings`


La pantalla arranca con los de la propiedad (`core.Properties`, que se editan en Propiedad) y deja cambiarlos solo para simular. `Current` queda como respaldo cuando no se pueden leer.

**Parámetro `TaxPercent`:** Impuesto sobre la base gravable, en porcentaje.

**Parámetro `DepositPercent`:** Anticipo que se pide al reservar, en porcentaje del total.

**Parámetro `Currency`:** Moneda base en la que se cotiza.

#### `AddonCharge`


Es la diferencia entre cobrar un desayuno una vez o cobrarlo por persona y noche, que en una estancia larga es un factor de veinte. Un extra sin tipo de cobro declarado es una cotización que se equivoca en silencio.

#### `PromoCoupon`


**Parámetro `ValidFrom`:** Primer día en que sirve.

**Parámetro `ExpiresOn`:** Último día en que sirve, incluido.

**Parámetro `IsExhausted`:** Cierto si ya se usó todas las veces que permite.

#### `CouponVerdict`


`Applied` significa exactamente lo mismo que para el alta: el cupón está entre los que `BookingService.GetCouponsAsync` ofrece hoy y la estancia alcanza su mínimo. Si aquí se aplicara uno que el alta rechaza, la cotización que se manda al huésped no se podría cobrar.

#### `NightLine`


Es la fila que da sentido a la pantalla. Enseñar solo el total obliga a confiar en el motor; enseñar la noche con su regla permite auditarlo, que es justo lo que hace falta cuando dos temporadas se traslapan.

**Parámetro `Rule`:** La regla que ganó, o `null` si se cobró la tarifa base.

**Parámetro `RunnerUp`:** La regla que perdió el traslape, si hubo alguna. No cambia el precio: está para poder explicar por qué esa noche cuesta lo que cuesta.

#### `NightLine.IsWeekend`


Mismo corte que `RuleDays.FridayToSunday`, y no el viernes-sabado de andar por casa. Si la insignia dijera una cosa y la regla de al lado otra, la tabla se leeria como si el motor se hubiera equivocado.

#### `QuoteBreakdown.Discount`


Lo pone `Services.PricingSimulator.Simulate` con la cuenta de `BookingQuoteEngine`, la misma del alta. Antes se calculaba aquí solo con el cupón, y la misma estancia daba otro total en Tarifas que en Reservaciones en cuanto pasaba de siete noches.

### [`Features/Hospitality/Pricing/NightlyRateTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/NightlyRateTable.razor)

En `<div class="card custom-card mb-3">`:

Desglose noche por noche: la pieza que justifica que esta pantalla exista.

Un total se puede creer o no; una tabla que dice qué regla fijó cada noche
se puede auditar. Por eso la columna que importa no es la tarifa final sino
la del medio, y por eso una noche que ganó un traslape lo dice.

En `<span class="text-muted fs-11">Ninguna regla fija precio aquí</span>`:

«No fija precio» y no «no toca estas fechas»: una regla puede
cubrir el rango y aun así quedarse fuera por su mínimo de
noches, y entonces la segunda frase seria falsa.

En `<span class="d-block text-muted fs-11 mt-1">`:

El traslape es exactamente lo que gerencia viene a
comprobar, así que se nombra al perdedor en vez de
dejar un icono que haya que descubrir.

### [`Features/Hospitality/Pricing/PricingEngine.razor`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/PricingEngine.razor)

En `<PageTitle>Motor de precios · AuraStay</PageTitle>`:

Vista de Motor de precios (Features/Hospitality/Pricing).

Contesta una pregunta que las otras vistas dejan abierta: con estas reglas,
estas fechas y estos extras, qué se cobra exactamente y por qué. De ahí que
la mitad derecha no sea un total sino una auditoría -la tabla noche a noche
nombra la regla que ganó cada día y, si hubo traslape, a quién le ganó.

Igual que en el resto del slice, esta página es el único punto que habla
con los servicios y los hijos son presentacionales.

Cotiza igual que el alta de Reservaciones: reglas, extras, cupones,
impuesto, anticipo y descuento por estancia larga salen de la base, y el
dinero lo cuenta BookingQuoteEngine, el mismo motor. Impuesto y anticipo
se pueden cambiar en «Parámetros del motor», solo para simular.

En `<div class="col-12">`:

Un solo control de rango con el Flatpickr del tema,
como en Reservaciones y Reglas. Aquí las dos fechas
son entrada y salida, así que la salida es exclusiva:
quien se va el 12 no durmió el 12.

En `<div class="d-flex align-items-center gap-2 border rounded p-2 mb-2"`:

Sin la clase form-check en el contenedor: lleva un
padding izquierdo que la casilla compensa con margen
negativo, y dentro de una caja con borde eso la deja
pintada encima del borde, medio fuera.

En `@if (_quote.UnmetMinimums.Count > 0)`:

Los avisos informan y no bloquean: el precio de unas fechas
ocupadas sigue siendo una respuesta útil cuando se está
negociando por teléfono.

En `<p class="text-muted fs-11 mb-0 mt-3">`:

Se dice en voz alta: un parámetro que parece guardarse y
no se guarda es peor que uno que avisa de que no.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `await Rates.EnsureLoadedAsync();`:

Esta pantalla lee `Rates.Rules` y `Rates.Units` directamente, sin
pasar por QueryAsync, así que la instantánea hay que pedirla. Sin
esto las dos listas llegan vacías y el simulador concluye que no hay
ninguna regla: cotizaría todo a tarifa base sin avisar de nada.

En `try`:

Lo mismo con lo que cotiza el alta. Uno detrás de otro: comparten
el contexto del circuito y dos lecturas a la vez chocan.

En `_unitName = Rates.Units.FirstOrDefault()?.Name;`:

Se arranca con una unidad puesta: una pantalla que abre vacía no
enseña para qué sirve, y aquí lo que hay que ver es el desglose.

En `private void OnRangeChanged(List<DateTimeOffset> dates)`:

Sustituye a los dos manejadores sueltos, y con ellos se fue el apaño de «empujar la salida si la entrada la adelanta»: Flatpickr entrega las dos ordenadas. Lo que sí se queda es el mínimo de una noche: elegir el mismo día dos veces es un rango válido para el calendario pero una estancia de cero noches, que no se puede cotizar.

En `_ = InvokeAsync(async () =>`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano para recalcular y redibujar.

En `private int _numberGeneration;`:

`ReadPercent` recorta, pero el recorte no se ve si da el valor que ya había: con el impuesto en 0, teclear `-1` deja el modelo igual —Blazor no ve cambio en el atributo— y la caja se queda con el `-1` escrito. Y un `null` de `ReadPercent`, que es lo que devuelve al vaciar el campo, lo dejaba en blanco con el ajuste intacto detrás.

En `try`:

La disponibilidad real, de SQL. Quien ve Tarifas pero no Reservas
cotiza igual; solo se queda sin el aviso de ocupación.

En `private async Task CopyForWhatsAppAsync()`:

El portapapeles solo existe en contexto seguro y el usuario puede negarlo, así que el fallo se cuenta en vez de dejar un botón que no hizo nada.

En `private void GoToNewBooking() =>`:

Van unidad y fechas, que es lo que el modal sabe precargar. Los extras y el cupón se vuelven a elegir allí: el alta los resuelve contra la base y arrastrar hasta el modal unos que salen de este catálogo de diseño sería prometer que ya están conectados.

### [`Features/Hospitality/Pricing/PricingKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/PricingKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Bloqueos y Reglas.

Aquí no son métricas sino los parámetros con los que el motor está
calculando. Van arriba por lo mismo que un contrato lleva las condiciones
antes de las cifras: cualquier número de abajo se lee distinto si el
impuesto o el anticipo no son los que uno supone.

### [`Features/Hospitality/Pricing/QuoteTicket.razor`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/QuoteTicket.razor)

En `<div class="card custom-card mb-3">`:

Ticket de cotización: lo que se le diría al huésped, en su orden.

Los extras se desglosan por ítem en vez de sumarse en una línea porque la
pregunta que llega por teléfono nunca es «cuánto son los extras», es «por
qué el desayuno cuesta eso» -y la respuesta es el tipo de cobro.

En `<li class="booking-discount-line mb-2 text-success">`:

Estancia larga, cupón o los dos: los mismos que descuenta el alta.

### [`Features/Hospitality/Pricing/Services/PricingCatalog.cs`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/Services/PricingCatalog.cs)

#### `PricingCatalog`


Sustituye al catálogo estático de diseño que vivía en este fichero: cinco extras y cuatro cupones escritos a mano. Con él, un extra dado de alta en Servicios premium o un cupón nuevo no existían para el simulador, y la cotización de Tarifas y la del alta podían dar importes distintos.

Lee lo mismo que el alta (`core.Addons` y `core.PromoCodes`) pero **trae también los cupones que el alta no ofrece** —caducados, que aún no empiezan o sin usos—, para poder decir por qué no aplican en vez de un genérico «no reconocido». Que aplique o no lo decide `PricingSimulator.JudgeCoupon` con el mismo criterio del alta.

El filtro de propiedad lo pone la consulta global del contexto.

#### `PricingCatalog.GetCouponsAsync()`


Los de importe fijo quedan fuera porque el alta tampoco los acepta: un cupón que aquí descuenta y allí no es una cotización que no se puede cobrar.

### [`Features/Hospitality/Pricing/Services/PricingSimulator.cs`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/Services/PricingSimulator.cs)

#### `PricingSimulator`


Estático y puro: recibe las reglas ya resueltas y devuelve el desglose. No habla con ningún servicio, así que la página puede pedirle una simulación en cada tecla sin pensárselo, y una prueba puede llamarlo sin montar nada.

**Cotiza igual que el alta.** Las noches las resuelve `Contenders`, que también usa `BookingQuoteEngine`, y el dinero —descuentos, impuesto y total— lo cuenta ese mismo motor. Extras y cupones salen de la base, no de un catálogo de diseño. Lo que añade el simulador es la explicación, no otra cuenta.

#### `PricingSimulator.Contenders()`


Mismo orden que `RateRuleMockService.Resolve`: mayor prioridad y, a igual prioridad, la más reciente. Se duplica el criterio aquí para poder quedarse también con la **segunda**, que es la que permite explicar «ganó P10 sobre P5» en vez de solo enseñar el resultado.

Y se añade una condición que `Resolve` no está en posición de comprobar: el mínimo de noches. Aquel resuelve una noche suelta y no sabe cuánto dura la estancia, así que le pondría una tarifa de temporada alta de tres noches mínimo a quien se queda una. El simulador sí tiene la estancia entera, de modo que una regla que pide más noches de las que hay queda fuera y gana la siguiente.

**Parámetro `nights`:** Noches de la estancia completa, no de esta noche.

#### `PricingSimulator.Simulate()`


**Parámetro `rules`:** Todas las reglas del catálogo; aquí se filtran.

**Parámetro `unitName`:** Unidad a simular.

**Parámetro `baseRate`:** Tarifa base de esa unidad, para las noches sin regla.

**Parámetro `checkIn`:** Día de entrada.

**Parámetro `checkOut`:** Día de salida, **exclusivo**: quien se va el 12 no durmió el 12.

**Parámetro `guests`:** Adultos más niños; multiplica los extras por huésped.

**Parámetro `addons`:** Extras contratados.

**Parámetro `couponCode`:** Cupón tal y como se escribió.

**Parámetro `coupons`:** Los cupones de la propiedad, de `core.PromoCodes`.

**Parámetro `today`:** Fecha contra la que se juzga la vigencia del cupón.

**Parámetro `settings`:** Impuesto y anticipo vigentes.

**Parámetro `longStay`:** El descuento por estancia larga de la propiedad.

**El dinero lo cuenta `BookingQuoteEngine.Quote(IReadOnlyList{RateRule}, string?, decimal, DateOnly?, DateOnly?, IReadOnlyList{BookingAddon}, decimal, decimal, LongStayPolicy)`**, el mismo motor que el alta. El simulador solo añade lo que la auditoría necesita: la regla que perdió cada noche, los mínimos no alcanzados y por qué no aplicó un cupón.

En `var engineAddons = addonLines`:

Cada extra ya multiplicado va al motor como cantidad: es como el
alta los recibe (precio por cantidad).

#### `PricingSimulator.JudgeCoupon()`


Devuelve el cupón aunque no se aplique: el aviso necesita poder decir «VERANO15 pide 3 noches» y no un genérico «no válido», que obliga a adivinar qué cambiar.

En `var coupon = coupons.FirstOrDefault(c =>`:

Sin distinguir mayúsculas ni espacios de más, como el modal de alta.

#### `PricingSimulator.UnmetMinimums()`


Son exactamente las que `Contenders` acaba de descartar, y por eso hay que nombrarlas: explican por qué una temporada alta que gerencia esperaba ver no aparece en ninguna fila de la tabla. Sin el aviso, esa ausencia parece un fallo del motor y no una condición de la propia regla.

### [`Features/Hospitality/Pricing/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Pricing/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.RateRules.Models`:

Las reglas son de su propio slice: el motor las resuelve, no las guarda.

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Unit y Money viven en Reservaciones, que es su dueño.

## Pruebas

### [`tests/Pricing/PricingSimulatorTests.cs`](../../../tests/AuraStay.Tests/Pricing/PricingSimulatorTests.cs)

#### `PricingSimulatorTests`


Antes no lo daban: el simulador no aplicaba el descuento por estancia larga de la propiedad y sacaba extras y cupones de un catálogo escrito a mano. Una cotización mandada al huésped desde Tarifas podía no ser la que luego cobraba el alta.

#### `PricingSimulatorTests.The_simulator_charges_what_the_booking_charges()`

En `var booked = BookingQuoteEngine.Quote(Rules, UnitName, BaseRate, Monday, Monday.AddDays(nights),`:

Como los recibe el alta: precio por cantidad.
