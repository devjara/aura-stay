# Cupones promocionales · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/coupons.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `CouponKpiRow.razor` y CSS aislado · 15 de diciembre de 2026

Las cuatro tarjetas usan la misma base pastel sólida, borde y superficie de icono
que Reglas de tarifa y Motor de precios mediante los tokens compartidos de `.page`.
Títulos y descripciones de 14 px, cifras destacadas y descripción separada por
una línea. La rejilla pasa de cuatro a dos columnas y a una en móvil.

Solo la tinta de los iconos recibe color. El indicador de riesgo conserva el
estado real de `Kpis.AtRisk`: acento cálido si hay campañas en riesgo y neutro
si no las hay. Se mantienen los cuatro cálculos, captions y estados originales,
sin modificar campañas ni lógica de canje.

### [`Features/Hospitality/Coupons/CouponFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/CouponFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. No guarda estado propio: lee el filtro del
padre y emite uno nuevo, igual que las de Reservaciones, Bloqueos y Reglas.

En `<div class="col-xl-5 col-lg-5 col-md-6">`:

Buscador por código

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Estado

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Tipo de descuento

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

### [`Features/Hospitality/Coupons/CouponKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/CouponKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Bloqueos, Reglas y Motor.

Hablan del catálogo entero, no de lo que el filtro deja ver: un indicador
que cambiara al teclear en el buscador sería un recuento de la tabla.

En `new("Por agotarse o vencer",`:

En ámbar solo cuando hay algo: una tarjeta de alerta siempre
encendida deja de leerse como alerta.

### [`Features/Hospitality/Coupons/CouponModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/CouponModal.razor)

En `@if (_overlay.IsMounted)`:

Alta, edición y duplicado de un cupón.

Mismo patrón de overlay que el resto de la app: clases de Bootstrap movidas
desde C# y OverlayAnimator secuenciando las fases.

Lo que distingue a este formulario: casi todo lo que se configura aquí es
dinero que se regala, y los errores son de dedo, no de concepto. De ahí el
aviso al pasar del 50 %, que el código se bloquee al editar, y el resumen
en una frase al pie —que es la única forma de ver si la combinación de seis
campos dice lo que uno creía.

En `<input type="text" id="cp-code" class="form-control font-monospace"`:

El código no se edita, y se dice por qué en vez
de dejar un campo gris sin explicación: ya está
impreso en anuncios y pegado en conversaciones.

En `<div class="col-12">`:

Un 70 % casi siempre es un 7 % con un dedo de más.
No se bloquea —hay campañas así— pero se pregunta.

En `<div class="col-12">`:

Un solo control de rango con el Flatpickr del
tema, como en Reglas de tarifa. Dos campos
sueltos dejaban escribir un «hasta» anterior
al «desde», que había que corregir a mano
después; el rango no deja construir ese
estado.

En `<span class="text-muted fs-11">Último día incluido.</span>`:

Ya no hace falta el aviso de «la final no
puede ser anterior»: el control de rango
entrega siempre las dos fechas ordenadas,
así que ese estado no se puede construir.

En `<div class="p-3 rounded bg-light">`:

Seis campos sueltos no se revisan; una frase sí. Es
lo último que se lee antes de guardar y donde se ve
que «mínimo 1 noche» y «hasta ayer» no era lo que
se quería decir.

En `<div class="col-12">`:

Código

En `<div class="col-6">`:

Descuento

En `<div class="col-6">`:

Reglas de uso

En `<div class="col-12">`:

Activo

En `<div class="col-12">`:

Resumen en vivo

En `private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";`:

Un código de invitación se dicta por teléfono y se teclea a mano, así que las parejas que se confunden al leerlas no entran en el alfabeto.

En `[Parameter]`:

Es un `Func<,>` y no un `EventCallback` porque tiene que devolver algo: el código duplicado solo se descubre en la base, y el aviso va dentro del modal, no detrás del backdrop. La contrapartida conocida es que Blazor no re-renderiza al volver, así que la página llama a `StateHasChanged` a mano.

En `var source = Editing ?? Duplicating;`:

La fuente de los valores: el cupón editado, el duplicado, o nada.

En `Code = IsEditing ? coupon.Code : "",`:

Una copia nace sin código: el del original ya está ocupado
por el índice único, y sugerir «VERANO26-COPIA» invitaría a
dejarlo puesto.

En `ValidTo = Today.AddMonths(1)`:

Un mes de vigencia por defecto. Es lo que dura una campaña
normal, y obliga a alargarla a propósito en vez de dejar un
cupón abierto para siempre por no tocar el campo.

En `private void BuildRangeOptions() =>`:

Se llama después de construir el borrador y no en cada render: Flatpickr lee las opciones al inicializarse, así que rehacerlas mientras el modal está abierto no cambiaría nada en pantalla.

En `if (type == D.DiscountType.Percentage && _draft.Value > 100m)`:

Pasar de $500 a «500 %» sería absurdo, y de 15 % a «$15» también.
Se recorta el porcentaje y se deja el importe como está.

En `_draft.Value = Math.Clamp(Math.Round(value, 2), 1m, top);`:

El suelo es 1 y no 0, para que coincida con el `min="1"` del
campo y con el [Range(1, 1_000_000)] del borrador. Con 0 de
suelo, teclear un cero dejaba un cupón de 0 % que el recorte
aceptaba y la validación rechazaba después: el campo se quedaba
en rojo en vez de corregirse, que es lo que hace el resto.

En `private void OnRangeChanged(List<DateTimeOffset> dates)`:

Sustituye a los dos manejadores sueltos de antes, y con ellos se fue el apaño de «empujar el final si el inicio lo adelanta»: Flatpickr en modo rango entrega siempre las dos ordenadas, así que la vigencia invertida ya no se puede construir.  Solo emite con las dos puestas: avisa también al elegir la primera, y guardar ahí dejaría una vigencia de un día a medio teclear.

En `_ = InvokeAsync(StateHasChanged);`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano para redibujar el resumen de abajo.

En `private int _numberGeneration;`:

Los `min` del HTML no impiden teclear: solo marcan el campo como inválido. Los recortes de arriba son los que mandan, y esto es lo que los hace visibles cuando el valor recortado coincide con el que ya había —teclear `-1` con el mínimo ya puesto, o `0` en el valor del descuento—. Sin repintar, la caja se queda con lo escrito y enseña un número que el borrador no tiene.  Una sola generación para los tres campos: repintar los tres al salir de uno no cuesta nada y ahorra tres contadores que irían siempre juntos.

En `if (!_draft.Unlimited && _draft.MaxUses is null)`:

Al desmarcarlo hace falta un número con el que empezar: dejarlo
vacío daría un campo obligatorio en blanco recién habilitado.

En `private void GenerateCode()`:

`Random.Shared` y no un generador criptográfico: esto no es un secreto, es una etiqueta corta que alguien dicta por teléfono. Si algún día hiciera falta que fuera imposible de adivinar, el cambio es la fuente de azar, no el formato.

En `private sealed class CouponForm`:

`Unlimited` no existe en el dominio: allí es `MaxUses` en `null`. Vive aquí porque una casilla y un número que se apagan entre sí necesitan dos campos mientras se edita, y colapsarlos al guardar es justo lo que hace `SubmitAsync`.

### [`Features/Hospitality/Coupons/CouponTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/CouponTable.razor)

En `<div class="card custom-card">`:

Tabla de cupones. Presentacional: todo lo que cambia datos sube por
EventCallback y lo resuelve la página.

El único estado propio son dos cosas de interfaz que no son del dominio:
qué fila está confirmando el borrado y cuál acaba de copiarse.

En `<tr @key="coupon.Id" class="cursor-pointer @(coupon.IsActive ? "" : "opacity-50")"`:

Un cupón apagado se atenúa entero: si no se puede
canjear, no compite por la atención con los que sí.

En `<span class="badge @(coupon.IsPercentage`:

Dos colores porque son dos cosas que se leen
distinto: un 15% escala con la estancia y
$500 no. Confundirlos de un vistazo es el
error que esta columna evita.

En `<span class="d-block fs-12">`:

Sin barra, porque no hay un todo del que
sea una parte: pintar una al 0% diría que
quedan muchos usos y lo cierto es que no
hay cuenta que llevar.

En `<div class="btn-list d-inline-flex align-items-center">`:

En dos pasos y en la propia fila, igual que
en Reglas de tarifa: el botón de borrar está
a un píxel del de duplicar y no hay deshacer.

En `<RowActions MenuLabel="@($"Acciones de {coupon.Code}")" Actions="@([`:

Eliminar se deshabilita diciendo por
qué, no se esconde: un botón que
desaparece en unas filas y no en
otras parece un fallo de pintado.

En `<td @onclick:stopPropagation="true">`:

Código

En `<td>`:

Descuento

En `<td>`:

Mínimo de noches

En `<td>`:

Vigencia

En `<td style="min-width: 9rem;">`:

Usos

En `<td class="text-center" @onclick:stopPropagation="true">`:

Activo

En `<td class="text-end" @onclick:stopPropagation="true">`:

Acciones

En `private Task AskDelete(Guid id)`:

La confirmación vive en esta tabla, pero el clic llega desde
RowActions: sin StateHasChanged solo se repinta el botón y la fila
nunca enseña el «¿Eliminar?».

En `protected override void OnParametersSet()`:

Sin esto, un filtro que reordene las filas dejaría el «¿Eliminar?» colgado de la fila que ahora ocupa ese sitio, que es otro cupón.

En `private async Task CopyAsync(PromoCode coupon)`:

El portapapeles solo existe en contexto seguro y el usuario puede negarlo. Si falla se deja el icono como estaba en vez de poner la palomita: un acuse en falso es peor que ninguno, porque se pega otra cosa sin mirar.

### [`Features/Hospitality/Coupons/Coupons.razor`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/Coupons.razor)

En `@page "/hospitality/promo-codes"`:

La ruta la reservaba el menú desde el principio con el nombre de la tabla,
core.PromoCodes; el slice lleva el de la vista, como RateRules o
ManualBlocks. Se respeta la ruta escrita en vez de cambiarla por gusto.

En `<PageTitle>Cupones · AuraStay</PageTitle>`:

Vista de Cupones (Features/Hospitality/Coupons).

Administra lo que el alta de reservas y el motor de precios solo consumen.
Lo que la pantalla tiene que dejar claro de un vistazo no es cuántos
cupones hay, sino cuáles se pueden canjear hoy: un cupón encendido puede
estar agotado, caducado o aún sin empezar, y las tres cosas se ven igual
en una lista que solo pinte el interruptor.

Va contra SQL Server desde el primer día, al revés que Reglas de tarifa o
Disponibilidad: la tabla core.PromoCodes existe con todas sus columnas
desde la migración inicial, así que un mock sería un almacén paralelo de
algo que ya está guardado.

Igual que en las otras vistas, esta página es el único punto que habla con
el servicio y los hijos son presentacionales.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `_kpis = await Store.CalculateKpisAsync();`:

Los KPIs se piden al servicio y no se calculan sobre _coupons:
hablan del catálogo entero, no de lo que el filtro deja ver.

En `private void OpenNew()`:

── Modal ──

En `private void CloseModal() => _showModal = false;`:

El título y el botón se leen de los parámetros y el modal sigue pintándose durante la animación de salida: anularlos aquí cambiaría el encabezado a mitad del cierre, a la vista. Es el mismo fallo que ya tuvieron el panel de detalle y Bloqueos manuales; se sueltan al abrir el siguiente, que es cuando ya no estorban.

En `private async Task<string?> SubmitAsync(CouponDraft draft)`:

── Comandos ──

En `private async Task<string?> SubmitAsync(CouponDraft draft)`:

Llama a `StateHasChanged` a mano por lo mismo que las otras pantallas: `OnSubmit` es un `Func<,>` —hace falta para devolver el error dentro del modal— y Blazor no re-renderiza al volver de uno.

En `private async Task ToggleActiveAsync((PromoCode Coupon, bool IsActive) args)`:

Si el cupón se sale del filtro activo al cambiar, se avisa: la fila desaparece de la tabla y sin explicación parecería que se ha borrado.

En `private static string Describe(PromoCode coupon) =>`:

Se repite el descuento y la vigencia en vez de un «guardado» a secas porque es el acuse de que lo que se tecleó es lo que quedó: el campo que se cambió por error se ve aquí, no al volver a abrir la fila.

### [`Features/Hospitality/Coupons/Models/CouponFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/Models/CouponFilter.cs)

#### `CouponScope`


Seis estados y no un par de casillas, porque las preguntas que trae quien abre esta pantalla son distintas entre sí: «qué estoy ofreciendo ahora mismo» no es «qué tengo encendido», y un cupón encendido puede estar agotado, caducado o aún sin empezar.

#### `CouponFilter`


Un `record` inmutable, como los filtros de las otras vistas: la barra no guarda estado propio, emite uno nuevo y la página decide. Así no hay dos copias del filtro que puedan desincronizarse.

#### `CouponFilter.Matches()`


Vive en el filtro y no en el servicio para que la página pueda preguntarlo sin ir a la base: al apagar un cupón desde su fila hace falta saber si con eso se sale de la lista, y avisar, porque una fila que desaparece sin explicación parece un borrado.

#### `CouponKpis`


Hablan del catálogo entero y no de lo que el filtro deja ver, igual que en Reglas de tarifa: un KPI que cambiara al teclear en el buscador no sería un indicador, sería un recuento de la tabla.

**Lleva `Equals` escrito a mano** por lo que ya pasó con `RateRuleKpis`: un `record` con un miembro de referencia compara ese miembro por referencia, y dos cálculos del mismo estado salían distintos. Aquí todos los miembros son de valor, así que el generado basta —pero conviene recordar por qué hay que mirarlo si algún día se añade una lista.

**Parámetro `ActiveCount`:** Canjeables hoy.

**Parámetro `Redemptions`:** Canjes acumulados de los cupones activos.

**Parámetro `AtRisk`:** Por agotarse o por vencer en menos de una semana.

**Parámetro `SavingsThisMonth`:** Descuento concedido en el mes, en dinero.

### [`Features/Hospitality/Coupons/Models/PromoCode.cs`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/Models/PromoCode.cs)

#### `PromoCode`


No se reutiliza `Bookings.Models.Coupon` y es deliberado: aquel es lo que la cotización necesita saber de un cupón **ya filtrado** —código, porcentaje y mínimo de noches— y por eso ni siquiera tiene fechas. Esta pantalla administra el cupón entero, incluido lo que lo deja fuera de aquel catálogo: la vigencia, el límite de usos y el interruptor.

Darle los dos papeles a un solo tipo obligaría a que la cotización cargara con campos que no debe mirar, y el día que uno los mirara estaría cobrando con un cupón caducado.

#### `PromoCode.IsPercentage`

#### `PromoCode.IsExhausted`


Con `>=` y no `==`: la restricción de la base impide pasarse, pero un contador que se arreglara a mano por SQL podría quedar por encima, y entonces un cupón agotado se enseñaría como disponible.

#### `PromoCode.IsRedeemable()`


Las cuatro condiciones a la vez. Es el mismo criterio con el que `BookingService.GetCouponsAsync` arma el catálogo del alta, y por eso un cupón que aquí no se ve canjeable tampoco aparece allí.

#### `PromoCode.CanDelete`


Un cupón redimido está citado por reservas que ya se cobraron: borrarlo dejaría un descuento sin nada a lo que apuntar, que es justo el fallo que el alta tuvo con `PromoCodeId` en `null`. Para retirarlo de circulación está el interruptor.

### [`Features/Hospitality/Coupons/Services/CouponService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/Services/CouponService.cs)

#### `CouponService`


**El aislamiento no está aquí.** `core.PromoCodes` lleva filtro global por propiedad y por borrado lógico en `AppDbContext`, así que ninguna lectura de este archivo nombra `PropertyId` ni `IsDeleted`. Al escribir sí hace falta la propiedad, y sale de `ITenantContext`.

**Nace ya contra la base y no contra un mock**, al revés que Reglas de tarifa o Disponibilidad. No es incoherencia: aquellas pantallas manejan datos que el modelo relacional todavía no tenía, mientras que aquí la tabla existe con todas sus columnas desde la migración inicial. Montar un mock sería inventar un almacén paralelo de algo que ya está guardado, y luego migrarlo.

#### `CouponService.QueryAsync()`


El filtrado se hace en memoria a propósito. Los predicados de estado —canjeable, agotado, por vencer— son los derivados de `PromoCode`, y traducirlos a SQL significaría escribirlos dos veces: la versión del modelo y la versión de la consulta. El día que discreparan, la tabla y el aviso de «ya no entra en el filtro» dirían cosas distintas sobre la misma fila. Un catálogo de cupones son decenas de filas, no millones; cuando deje de serlo, la vuelta es poner paginación, no duplicar las reglas.

#### `CouponService.CalculateKpisAsync()`


Se calculan sobre el catálogo entero, no sobre lo filtrado. El ahorro del mes es la única cifra que no sale de esta tabla: vive en las reservas, que es donde el descuento se concedió de verdad.

En `Redemptions: all.Where(c => c.IsActive).Sum(c => c.CurrentUses),`:

Solo de los activos: los canjes de una campaña ya retirada son
historia, y sumarlos haría que el número nunca bajara.

#### `CouponService.SavingsThisMonthAsync()`


Se cuentan las reservas **confirmadas o ya alojadas** y se exige `PromoCodeId`: `DiscountAmount` también recoge el descuento por estancia larga, que no lo otorgó ningún cupón. Sumar todo haría que este KPI se atribuyera un ahorro que las campañas no dieron.  La fecha que manda es la de creación de la reserva y no la de entrada: el ahorro se concede al reservar, y medirlo por la estancia pondría en diciembre un cupón que se canjeó en septiembre.

#### `CouponService.CreateAsync()`


El código único por propiedad lo garantiza un índice, no esta comprobación: entre el `SELECT` y el `INSERT` cabe otro usuario. Se mira antes de todas formas para poder dar un mensaje que se entienda en vez de una violación de índice, y se vuelve a mirar al capturar el fallo de la base.

En `CurrentUses = 0,`:

Un cupón nace sin canjear. No se toma del borrador aunque el
registro lo lleve: el contador lo mantiene el alta de reservas
al redimir, y dejar que la pantalla lo escribiera permitiría
inventar un histórico.

#### `CouponService.UpdateAsync()`


**El código no se cambia.** Está impreso en anuncios y pegado en conversaciones; renombrarlo rompería los que ya circulan sin dejar rastro de que existieron. Para cambiarlo está duplicar y apagar el viejo, que deja los dos.  **El límite de usos no puede bajar de lo ya canjeado**, y no por gusto: la restricción `CK_PromoCodes_Uses` lo rechazaría con un error de base que nadie entendería.

#### `CouponService.DeleteAsync()`


Borrado **lógico**: el filtro global de `AppDbContext` ya esconde las filas con `IsDeleted`, así que desaparece de todas las consultas sin que ninguna tenga que acordarse.  Se niega si tiene canjes, y la pantalla ya deshabilita el botón en ese caso. La comprobación se repite aquí porque un botón deshabilitado no es una garantía: el servicio es el que responde de la regla.

#### `CouponService.Validate()`


Repite lo que el formulario ya valida, y debe hacerlo: el formulario evita el viaje, pero las dos restricciones de la tabla —`CK_PromoCodes_Span` y `CK_PromoCodes_Uses`— las hace cumplir la base, y llegar hasta ella para que las rechace daría un error ilegible en vez de una frase.

#### `CouponDraft`


No lleva `CurrentUses`: el contador no es editable desde la pantalla, y dejarlo en el borrador invitaría a que algún día lo fuera.

### [`Features/Hospitality/Coupons/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Coupons/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.
