# Components y layout · notas técnicas

## `UserSessionMenu.razor` · 15 de diciembre de 2026

`MainHeader` sustituye el menú de cuenta de la plantilla por este componente. Lee nombre y correo de la sesión existente, presenta iniciales y ofrece «Mi actividad» y «Cerrar sesión». Este último abre la ruta existente `/logout`, con su confirmación y envío protegido; no se crea un endpoint nuevo. El menú conserva el desplegable Bootstrap y se adapta al ancho del móvil. No añade servicios ni modifica las claims.

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Components/App.razor`](../../../src/AuraStay.Web/Components/App.razor)

En `<html lang="es" @attributes="GetHtmlAttributes()" style="@GetStyles()">`:

El menú arranca abierto: no se fija data-toggled aquí. NavMenu lo cierra solo
en pantallas < 992px durante el primer render.

En `@if (brand.FaviconUrl is { } favicon)`:

El logo cuadrado del negocio, si lo subió; si no, el de AuraStay.

En `<title>AuraStay · Panel operativo</title>`:

TITLE

En `@if (brand.FaviconUrl is { } favicon)`:

FAVICON

En `<link rel="stylesheet" href="@Assets["assets/css/styles.css"]" />`:

Style Css

En `<link rel="stylesheet" href="@Assets["assets/css/icons.css"]" />`:

Icons Css

En `<link rel="stylesheet" href="@Assets["assets/libs/node-waves/waves.min.css"]" />`:

node waves CSS

En `<link rel="stylesheet" href="@Assets["assets/libs/@tarekraafat/autocomplete.js/css/autoComplete.css"]" />`:

Auto Complete CSS

En `<link href="_content/FlatpickrBlazor/flatpickr.min.css" rel="stylesheet" />`:

Flatpickr Css

En `<link href="_content/BlazorColorPicker/colorpicker.css" rel="stylesheet" />`:

ColorPicker CSS

En `<link rel="stylesheet" href="@Assets["assets/libs/simplebar/simplebar.min.css"]" />`:

Simplebar Css

En `<link href="_content/BlazorCalendar/BlazorCalendar.css" rel="stylesheet" />`:

Calendario oficial incluido en Vyzor

En `<link rel="stylesheet" href="@Assets["assets/css/aurastay.css"]" />`:

Ajustes propios de AuraStay: va el último para ganar por orden

En `<script src="@Assets["assets/libs/bootstrap/js/bootstrap.bundle.min.js"]"></script>`:

Bootstrap JS

En `<script src="@Assets["assets/libs/@tarekraafat/autocomplete.js/autoComplete.min.js"]"></script>`:

AUTO COMPLETE JS

En `<script src="@Assets["assets/libs/node-waves/waves.min.js"]"></script>`:

Node Waves JS

En `<script src="_content/FlatpickrBlazor/flatpickr.min.js"></script>`:

Flatpickr Blazor JS

En `<script src="_content/FlatpickrBlazor/l10n/es.js"></script>`:

Locale español del calendario: habilita Locale = "es"

En `<script src="@Assets["assets/libs/simplebar/simplebar.min.js"]"></script>`:

Simplebar JS

En `<script src="@Assets["assets/js/custom.js"]"></script>`:

CUSTOM JS

En `<script src="js/number-guard.js"></script>`:

Impide teclear el signo en los campos numericos con min >= 0.
Va aqui, cargado una sola vez, porque escucha en `document`: no se
engancha a cada campo y por eso sobrevive a los re-renders de Blazor.
El recorte de verdad sigue estando en C#.

En `<script src="js/export-print.js"></script>`:

Imprimir el recibo y bajar el corte en CSV. Solo toca el DOM y la
carpeta de descargas: no guarda nada, el servidor ya tiene la fila.

En `private Microsoft.AspNetCore.Components.IComponentRenderMode? PageRenderMode =>`:

El login y el cierre de sesión tienen que correr en renderizado estático porque escriben la cookie de autenticación, y una cookie se escribe en la respuesta HTTP: dentro de un circuito interactivo esa respuesta ya se envió y no hay dónde poner la cabecera.  El resto de la aplicación no cambia: sigue siendo InteractiveServer.

En `private AuraStay.Web.Features.Configuration.Appearance.Models.BrandSnapshot brand =`:

Se pinta aquí, en el HTML que manda el servidor, y no después por JavaScript: así no se ve un parpadeo del verde de AuraStay antes del color del negocio. Sin sesión (login, portal del huésped) no hay propiedad y queda el de AuraStay.

En `if (propertyId is null && user?.Identity?.IsAuthenticated != true)`:

Sin sesión (login, portal, carta), la única propiedad activa de
la instalación, si es una sola. Con varias, AuraStay.

En `private static string MapVerticalStyle(string? layoutStyle) => layoutStyle switch`:

AppState.LayoutStyles guarda la clave que usa el Switcher ("default-menu",
"icon-overlay", ...), pero el CSS del tema espera los valores de
data-vertical-style ("overlay", "closed", ...). Mismo mapeo que
StateService.layoutStylesFn, para que el primer render SSR coincida con
lo que el JS aplica después y no haya salto visual.

En `if (!string.IsNullOrEmpty(brand.PrimaryRgb))`:

El primario es el del negocio, o el de AuraStay de la hoja de
estilos. Ya no el que cada navegador eligiera en el panel de
Vyzor: el color es de la marca, no de cada equipo.

En `style += brand.CssVariables + " ";`:

Radio y tipografía del Centro de Marca. Solo se declaran: los
estilos que los usen (var(--brand-radius), var(--brand-font-*))
son los que deciden dónde se aplican.

### [`Components/Layout/CustomLayout.razor`](../../../src/AuraStay.Web/Components/Layout/CustomLayout.razor)

En `@Body`:

SWITCHER

En `@Body`:

END SWITCHER

### [`Components/Layout/Footer.razor`](../../../src/AuraStay.Web/Components/Layout/Footer.razor)

En `<footer class="footer mt-auto py-3 text-center">`:

Footer Start

En `@code {`:

Footer End

### [`Components/Layout/HeaderAlerts.razor`](../../../src/AuraStay.Web/Components/Layout/HeaderAlerts.razor)

En `@if (_allowed)`:

La campana del panel: los avisos reales de notify.Notifications.

En `<a class="btn btn-sm btn-light" href="@(_events is null ? "/notifications" : "/services/guest-care")">Ver t...`:

Quien no ve el centro de notificaciones no se manda allí: su «ver todos» es el panel del chat.

### [`Components/Layout/HeaderAlerts.razor.cs`](../../../src/AuraStay.Web/Components/Layout/HeaderAlerts.razor.cs)

#### `HeaderAlerts`


Las filas salen de `notify.Notifications`, las mismas que enseña el centro de notificaciones: no hay una segunda lista que acabe discrepando. Las tres tarjetas de ejemplo que traía la plantilla se fueron.

**Lo que el huésped pide suena al momento.** El aviso del chat llega por `IChatBroadcaster`, el mismo repartidor que ya usan el panel y el portal, así que no hace falta un Hub aparte. Quien escribe la fila es `GuestCareAlertService`, y lo hace antes de repartir el aviso: cuando esto relee, la fila ya está.

El refresco de 60 s es el respaldo, por si se pierde un aviso o lo emite otro módulo sin pasar por el chat.

**Quién la oye.** Con `módulo notificaciones: ver` se ve la campana entera. Con solo `módulo bookings: ver` —el caso de recepción— se ve acotada a los dos avisos del chat del huésped: oye lo que le toca atender sin que se le enseñen los pagos ni los errores de iCal. Quien no tenga ninguno de los dos no ve la campana ni la oye.

#### Panel «Acaban de llegar» · 22 de diciembre de 2026

Lo que llega mientras la pestaña está abierta se enseña en un panel debajo de la campana, además de sonar. Es la opción B de la maqueta [Toasts y avisos en vivo](https://claude.ai/artifact/XtTE8wWfAEYEE9nBuWFmZ2); los «guardado» y «falló» van aparte, abajo al centro (`docs/technical/common/ui.md`, `Common/Ui/Toasts`).

- **Qué cuenta como llegada:** `ArrivalTracker` (`Components/Layout/ArrivalTracker.cs`) recibe cada lectura de la campana. De la primera solo entra lo que está sin leer y llegó hace menos de 2 minutos (`JustArrived`); lo demás ya estaba. Después, cada aviso que no conocía y está sin leer entra arriba, lo más nuevo primero. Así sale lo mismo venga del chat (`IChatBroadcaster`) o del refresco de 60 s, que ahora también suena cuando trae algo nuevo.
- **Cuándo sale del panel:** al abrirlo con su botón, al cerrarlo con la ✕, al abrir la campana o con «Ver en la campana» (que cierra el panel y abre el menú con `openBell` de `alert-chime.js`). También sale si se lee desde otro sitio o si deja de estar entre los avisos que trae la campana. Nunca se va solo.
- **El botón dice lo que hará:** «Revisar» para la sobreventa (en rojo y con `role="alert"`), «Ver pedido» para un servicio, «Responder» para un mensaje (en el color primario), «Abrir» para lo demás. Abre lo mismo que la fila de la campana y la deja leída.
- **A la vista caben 3**; el resto se cuenta: «Y N más en la campana».
- **Accesible:** la región existe siempre con `aria-live="polite"`, para que el lector de pantalla anuncie lo que entra. Sin `title` nativo.
- **Posición:** `position: fixed` bajo la barra (4.75 rem), a la derecha, de 22.5 rem; en pantallas angostas ocupa el ancho con medio rem de margen. `z-index` 1040, por debajo de los modales. Estilos en `HeaderAlerts.razor.css`, con las variables del tema.
- **La campana en el teléfono** (23 de diciembre de 2026): el tema (`styles.css`) oculta `.notifications-dropdown` por debajo de 576 px, y con ella se iban la campana y el panel; solo quedaba el sonido. `HeaderAlerts.razor.css` la vuelve a enseñar y ajusta el menú al ancho de la pantalla, porque sus 21 rem fijos se salían.
- **Por qué la primera lectura mira la hora** (23 de diciembre de 2026): cada recarga o reconexión abre un circuito nuevo, con su propia primera lectura. Cuando esa lectura daba todo por visto, un aviso recién llegado subía el contador de la campana y el panel salía vacío. El precio es que un aviso cerrado con la ✕ vuelve a salir si se recarga la página antes de los 2 minutos y sigue sin leer. Por la primera lectura no suena.

Pruebas en `tests/Notifications/ArrivalTrackerTests.cs`.

#### `HeaderAlerts.IsService()`


Los dos avisos del huésped se distinguen de un vistazo: lo que pide un
servicio en ámbar, lo que escribe en azul. Los demás módulos se quedan
con el icono y el color de su tarjeta.

Antes esto comparaba también con `guest.message_received` y
`guest.service_order_created`. Esos nombres no los emite nadie: los
únicos eventos del chat son los dos del catálogo. Las ramas se fueron.

#### `HeaderAlerts.OnAfterRenderAsync()`

En `if (!firstRender || !_allowed) return;`:

En render estático no se llama, así que la suscripción y el módulo de
sonido solo existen donde pueden servir: dentro de un circuito.

En `Log.LogWarning(ex, "No se pudo preparar el aviso sonoro de la campana.");`:

Sin sonido la campana sigue contando, que es lo que no se puede perder.

#### `HeaderAlerts.ChimeAsync()`


El navegador puede negarse mientras nadie haya tocado la pestaña. No se insiste: el contador de la campana ya cambió, y eso se ve.

En `await _module.InvokeVoidAsync("chime", TimeSpan.FromSeconds(3));`:

Plazo corto: en un circuito desconectado la llamada no vuelve
hasta el minuto, y un aviso sonoro tardío ya no avisa de nada.

#### `HeaderAlerts.LoadAsync()`

En `Log.LogWarning(ex, "No se pudieron leer los avisos de la campana.");`:

La barra superior sale en todas las pantallas: si los avisos
fallan, no se puede llevar por delante la página entera.

### [`Components/Layout/MainHeader.razor`](../../../src/AuraStay.Web/Components/Layout/MainHeader.razor)

En `<header class="app-header sticky @headerClass" id="header">`:

app-header

En `<div class="main-header-container container-fluid">`:

Start::main-header-container

En `<div class="header-content-left">`:

Start::header-content-left

En `<div class="header-element">`:

Start::header-element

En `<div class="header-element mx-lg-0 mx-2">`:

End::header-element

En `<div class="header-element mx-lg-0 mx-2">`:

Start::header-element

En `<div class="header-element  header-search header-search-content d-md-block d-none">`:

End::header-element

En `<input type="text" class="header-search-bar form-control bg-white" id="header-search" placeholder="Search" ...`:

Start::header-link

En `</div>`:

End::header-link

En `<ul class="header-content-right">`:

End::header-content-left

En `<ul class="header-content-right">`:

Start::header-content-right

En `<li class="header-element d-md-none d-block">`:

Start::header-element

En `<svg xmlns="http://www.w3.org/2000/svg" class="header-link-icon" viewBox="0 0 256 256"><rect width="256" he...`:

Start::header-link-icon

En `</a>`:

End::header-link-icon

En `<li class="header-element country-selector dropdown d-sm-block d-none">`:

End::header-element

En `<li class="header-element country-selector dropdown d-sm-block d-none">`:

Start::header-element

En `<a href="javascript:void(0);" class="header-link dropdown-toggle" data-bs-auto-close="outside" data-bs-togg...`:

Start::header-link|dropdown-toggle

En `<ul class="main-header-dropdown dropdown-menu dropdown-menu-end" data-popper-placement="none">`:

End::header-link|dropdown-toggle

En `<li class="header-element header-theme-mode"  @onclick='() => colorthemeFn()'>`:

End::header-element

En `<li class="header-element header-theme-mode"  @onclick='() => colorthemeFn()'>`:

Start::header-element

En `<a href="javascript:void(0);" class="header-link layout-setting">`:

Start::header-link|layout-setting

En `<svg xmlns="http://www.w3.org/2000/svg" class="header-link-icon" viewBox="0 0 256 256"><rect width="256" he...`:

Start::header-link-icon

En `</span>`:

End::header-link-icon

En `<svg xmlns="http://www.w3.org/2000/svg" class="header-link-icon" viewBox="0 0 256 256"><rect width="256" he...`:

Start::header-link-icon

En `</span>`:

End::header-link-icon

En `</li>`:

End::header-link|layout-setting

En `la plantilla se fueron: la campana lee notify.Notifications. -->`:

End::header-element

En `<HeaderAlerts />`:

Start::header-element|avisos reales. Las tres tarjetas de ejemplo de
la plantilla se fueron: la campana lee notify.Notifications.

En `<li class="header-element header-fullscreen">`:

Start::header-element

En `<a onclick="openFullscreen();" href="javascript:void(0);" class="header-link">`:

Start::header-link

En `</li>`:

End::header-link

En `<li class="header-element dropdown">`:

End::header-element

En `<li class="header-element dropdown">`:

Start::header-element

En `<a href="javascript:void(0);" class="header-link dropdown-toggle" id="mainHeaderProfile" data-bs-toggle="dr...`:

Start::header-link|dropdown-toggle

En `<div class="main-header-dropdown dropdown-menu pt-0 overflow-hidden header-profile-dropdown dropdown-menu-e...`:

End::header-link|dropdown-toggle

En `</ul>`:

End::header-element

En `</div>`:

End::header-content-right

En `</header>`:

End::main-header-container

En `<div class="modal fade" id="header-responsive-search" tabindex="-1" aria-labelledby="header-responsive-sear...`:

/app-header

En `private async void ToggleMenu() {`:

ToggleMenu

En `private string headerClass = "";`:

sticky-pin //

En `}`:

sticky-pin //

### [`Components/Layout/MainLayout.razor`](../../../src/AuraStay.Web/Components/Layout/MainLayout.razor)

En `<div class="main-content app-content" @onclick="() => icontextCloseFn()">`:

Start::app-content

En `<div class="scrollToTop" @onclick="ScrollToTop">`:

Scroll To Top

En `}`:

Scroll To Top

En `private async void icontextCloseFn()`:

Icon ClickOpen Start

En `}`:

Icon Clickopen End

#### El límite de errores de la página · 15 de diciembre de 2026

`@Body` va dentro de `SectionErrorBoundary`. Un error sin atrapar en una página (al cargar, en un clic o en un temporizador del componente) antes tumbaba el circuito entero: la pestaña se quedaba en «reconectando» y había que recargar. Ahora se queda en la página, el menú y la cabecera siguen funcionando, y aparece el aviso con «Reintentar».

`OnParametersSet` llama a `Recover()`: el layout recibe parámetros nuevos en cada navegación, así que la sección siguiente no hereda el aviso de la anterior.

Lo que falla dentro del propio layout (el menú, la cabecera) queda fuera del límite. Por eso esos componentes atrapan sus errores con `SafeAsync`.

### [`Components/Layout/SectionErrorBoundary.razor`](../../../src/AuraStay.Web/Components/Layout/SectionErrorBoundary.razor) · 15 de diciembre de 2026

Hereda de `ErrorBoundaryBase` y no de `ErrorBoundary`, para enseñar [`LoadError`](../common/ui.md) y registrar el error con el código que sale en pantalla. Desde el 26 de diciembre de 2026 nombra la pantalla («No pudimos mostrar «Reservas»») con el título del menú y ofrece ir al inicio.

- **Segundo fallo.** Al reintentar, la página se crea de nuevo y el aviso anterior desaparece, así que es el límite quien recuerda el reintento: si falla otra vez antes de un minuto, el texto cambia. `Reset()`, al navegar, lo olvida.

- **«Reintentar»** llama a `Recover()`. La página se vuelve a crear desde cero y su `OnInitializedAsync` corre otra vez.
- **Solo con el entorno `Development`** (la máquina local) el aviso enseña el tipo y el mensaje de la excepción. En los servidores de dev, UAT y producción no se muestra, para no enseñar detalles internos: queda en el log.
- **El portal del huésped** usa `GuestErrorBoundary`, con el mismo dibujo y un texto para el huésped.

### [`Components/Layout/RibbonMenu.razor`](../../../src/AuraStay.Web/Components/Layout/RibbonMenu.razor) y [`BottomMenu.razor`](../../../src/AuraStay.Web/Components/Layout/BottomMenu.razor)

El menú de todos los perfiles; ver
[`MenuPlan`](../common/modules.md#menú). Desde el 25 de diciembre de 2026
`MainLayout` ya no monta `NavMenu`, el menú lateral del template, que sigue en el
repositorio sin uso.

- **Desde 992 px, la cinta;** por debajo, la barra inferior con «Más».
- **Una fila bajo la cabecera,** desde el 25 de diciembre de 2026: fondo blanco, línea inferior e iconos en gris, como el menú horizontal del template. El color queda para la pantalla abierta. Sustituye a la pieza única con pestañas unidas del 23 de diciembre. Maqueta: https://claude.ai/artifact/SKhx2SqGLYChLnFQENAPsX
- **Las opciones van a la izquierda** para que cada una conserve su sitio al cambiar de pestaña. Solo llenan el ancho (`Fill`, de `MenuPlan.FillsWidth`) con siete pantallas o menos y sin pestañas: ahí dejarían una tira en blanco.
- **La clase es `menu-ribbon`** y no `ribbon`: el template ya usa `.ribbon` para sus lazos de tarjeta.
- **Las pestañas viven en `MainHeader`** (`Plan`, `Tab`, `OnTab`). Al navegar se pasa a la pestaña de la pantalla abierta, salvo que ya esté en la que se ve.
- **`page--ribbon`**, en `aurastay.css`, quita el hueco del menú lateral y sube los avisos y el botón «arriba» por encima de la barra.
- **Arranca contraída y se queda como la persona la deja.** Abierta (`.ribbon__panel`) empuja la página, no la tapa, y sigue así al navegar y al recargar hasta que se contrae; el navegador guarda `aurastay-ribbon-folded`. Se probó flotando sobre la página y cerrándose al elegir, y no gustó: tapaba el contenido. La fila usa el nombre corto (`ShortTitle`); el panel, el completo.
- **De 992 a 1199 px,** con más de 7 opciones, solo la activa lleva nombre; las demás lo enseñan al pasar el puntero.
- **La cabecera con cinco pestañas** acorta el buscador por debajo de 1440 px. Por debajo de 1100 px lo acorta más y oculta el botón de pantalla completa: si no, el menú de la cuenta no cabe.

### [`Components/Layout/NavMenu.razor`](../../../src/AuraStay.Web/Components/Layout/NavMenu.razor)

En `<li`:

"empty" y "external" también llevan .slide: sin ella el li pierde el
padding del tema y el ítem queda desalineado respecto a los "sub".
Misma regla que SubNavMenu.GetMenuItemClasses.

En `await JSRuntime.InvokeAsync<string>("interop.addAttributeToHtml", "data-toggled", "double-menu-close");`:

}else{

En `}`:

if (verticalStyle == "doublemenu") {
await JSRuntime.InvokeAsync<string>("interop.addAttributeToHtml", "data-toggled", "double-menu-close");
}

En `<div class="main-sidebar-header">`:

Start::main-sidebar-header

En `<div class="main-sidebar" id="sidebar-scroll">`:

End::main-sidebar-header

En `<div class="main-sidebar" id="sidebar-scroll">`:

Start::main-sidebar

En `<nav class="main-menu-container nav nav-pills flex-column sub-open">`:

Start::nav

En `padding del tema y el ítem queda desalineado respecto a los "sub".`:

Start::slide__category

En `}`:

End::slide__category

En `<li class="slide" @onclick='() => colorthemeFn()'>`:

Start::slide

En `<svg xmlns="http://www.w3.org/2000/svg" class="side-menu__icon" viewBox="0 0 256 256"><rect width="256" hei...`:

Start::header-link-icon

En `</span>`:

End::header-link-icon

En `<svg xmlns="http://www.w3.org/2000/svg" class="side-menu__icon" viewBox="0 0 256 256"><rect width="256" hei...`:

Start::header-link-icon

En `</span>`:

End::header-link-icon

En `<li class="slide">`:

End::slide

En `<li class="slide">`:

Start::slide

En `<li class="slide">`:

End::slide

En `<li class="slide">`:

Start::slide

En `<li class="slide">`:

End::slide

En `<li class="slide">`:

Start::slide

En `</ul>`:

End::slide

En `</BlazorOverlayScrollbarsContent>`:

End::nav

En `</aside>`:

End::main-sidebar

En `}`:

if (verticalStyle == "doublemenu") {
await JSRuntime.InvokeAsync<string>("interop.addAttributeToHtml", "data-toggled", "double-menu-close");
}

En `await stateService.setCurrentItem(currentItem);`:

To Activate on initial load

En `await AttachScrollListener();`:

Attach scroll event listener

En `await stateService.setCurrentItem(currentItem);`:

To Activate on initial load

En `if (currentItem != null){`:

Execute logic for window size less than 992

En `CheckLayout();`:

Execute logic for window size greater than or equal to 992

En `private async void HandleLocationChange(object? sender, LocationChangedEventArgs args)`:

Method to handle location changes

En `var currentPath = args.Location;`:

Your logic here

En `private async Task AttachScrollListener()`:

sticky-pin //

En `public class MenuNavElement`:

sticky-pin //

En `}`:

Optionally, add logging or comment explaining the reason for catching.

En `}`:

Optionally, add logging or comment explaining the reason for catching.

En `private MainMenuItems? FindMenuItemByPath(IEnumerable<MainMenuItems>? items, string path)`:

Method to recursively search for a menu item with matching path

En `if (item.Children != null)`:

Recursively search through nested items

En `private async Task Random(List<MainMenuItems>? menuData)`:

Start of Toggle menu event

En `await SetAncestorsActive(items, parent);`:

parent.Active = true;

En `private async Task SetSubmenu((MainMenuItems targetObject, MainMenuItems[]? menuData) data)`:

End of Toggle menu event

En `private async Task SetSubmenu((MainMenuItems targetObject, MainMenuItems[]? menuData) data)`:

Start of Set menu Active event

En `if (item.Children != null && item.Children.Any())`:

else
{
   RemoveActiveOtherMenus(item,targetObject);
}

En `if (parent?.Children != null && topParent != null && targetObject != null)`:

Loop through parent's children to reset Active and Selected

En `public void closeMenuFn()`:

End of Set menu Active event

En `public void closeMenuFn()`:

Start of Menu Close functionality

En `private async void HoverToggleInnerMenuFn(bool isMouseOver)`:

End of Menu Close functionality

En `private async void HoverToggleInnerMenuFn(bool isMouseOver)`:

Hover Toggle Start

En `private async void icontextOpenFn()`:

Hover Toggle End
Icon ClickOpen Start

En `private async Task responsivecloseFn()`:

Icon Clickopen End

En `private async Task responsivecloseFn()`:

Responsive Close Start

En `public void Dispose(){`:

Responsive Close End

#### `NavMenu` · una sola suscripción al cambio de ruta · 16 de diciembre de 2026

Había dos suscripciones a `Navigation.LocationChanged`. `HandleLocationChange` buscaba el elemento del menú con `args.Location`, que es la URL absoluta (`https://…/hospitality/bookings`), mientras que las rutas del menú son relativas (`/hospitality/bookings`). Nunca encontraba nada: solo gastaba trabajo en cada navegación. Se quitó. Queda `HandleLocationChanged`, que usa `AbsolutePath`.

Lo demás se hizo el mismo día, con el navegador delante:

- **`checkHoriMenu` ya no espera 500 ms fijos.** Espera a `interop.nextFrame`, que se resuelve tras dos cuadros de pintado (`requestAnimationFrame` dos veces). Es el momento que la espera fija intentaba adivinar: el navegador ya aplicó la disposición nueva y el ancho del menú es el real.
- **`ToggleSubMenu` lee el estado en una sola llamada.** Antes hacía seis viajes al navegador por clic (cinco `getAttributeToHtml` y un `innerWidth`). Ahora `interop.menuState` devuelve los atributos y el ancho juntos, en la clase privada `MenuState`. El atributo `rtl` se leía y no se usaba, así que se dejó de leer.
- **Probado:** abrir y cerrar submenús, plegar y desplegar el menú, cambiar el tema y navegar. La consola del navegador sale sin errores.
- **`Switcher` no está montado en ninguna página**, así que el panel no tiene forma de abrirlo. El «Theme Settings» del pie del menú doble solo alterna el modo claro y oscuro.

### [`Components/Layout/Switcher.razor`](../../../src/AuraStay.Web/Components/Layout/Switcher.razor)

En `hex = hex.TrimStart('#');`:

Remove the leading '#' if it exists

En `if (hex.Length != 6)`:

Ensure the hex string is 6 characters long

En `int r = int.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);`:

Parse the hex string into RGB values

En `ActionService?.TriggerAction(actionValue);`:

Invoke the event with the action value

En `await stateService.directionFn(val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzornavstyles", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorverticalstyles", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzormenuStyles", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorpageStyle", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorwidthStyles", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzormenuposition", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorheaderposition", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorMenu", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorHeader", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorprimaryRGB", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorbgColor", val);`:

Localstorage

En `await JSRuntime.InvokeAsync<string>("interop.setLocalStorageItem", "vyzorbgimg", val);`:

Localstorage

En `await InvokeAsync(StateHasChanged);`:

Trigger a re-render when the state changes

### [`Components/Pages/Authentication/Error401.razor`](../../../src/AuraStay.Web/Components/Pages/Authentication/Error401.razor)

En `<div class="row align-items-center justify-content-center h-100 g-0">`:

Start::error-page

### [`Components/Pages/Home.razor`](../../../src/AuraStay.Web/Components/Pages/Home.razor)

En `<div class="row">`:

Lienzo en blanco.
Las 9 vistas operativas del panel se montarán sobre este layout Vyzor
(MainLayout -> MainHeader + NavMenu + Switcher + Footer).

### [`Components/RedirectToLogin.razor`](../../../src/AuraStay.Web/Components/RedirectToLogin.razor)

En `@code {`:

Manda al login conservando a dónde se quería ir.

`forceLoad` es necesario: /login corre en renderizado estático para poder
escribir la cookie, así que hace falta una petición HTTP de verdad y no una
navegación dentro del circuito.

### [`Components/Routes.razor`](../../../src/AuraStay.Web/Components/Routes.razor)

En `<AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(Layout.MainLayout)">`:

AuthorizeRouteView y no RouteView: el panel entero exige sesión por
la política de respaldo de Program.cs, así que cada ruta se
comprueba aquí. Las excepciones llevan [AllowAnonymous] (el login).

En `@if (context.User.Identity?.IsAuthenticated != true)`:

Sin sesión se vuelve al login llevando a dónde se quería ir,
para no perder el destino. Login.razor solo acepta rutas
locales en ese parámetro.

Con sesión pero sin permiso, el mensaje se queda aquí: no
tiene sentido mandar a iniciar sesión a quien ya la tiene.
