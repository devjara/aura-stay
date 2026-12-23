# Services transversales · notas técnicas

## Rutas del menú de Operación · 15 de diciembre de 2026

`MenuDataService` enlaza Pagos, sincronización iCal y KPI y Reportes a
`/operation/payments`, `/operation/ical-sync` y `/operation/reporting`.
Los accesos del dashboard y los destinos de nuevos avisos usan esas mismas rutas.
Las páginas conservan sus alias anteriores y sus políticas de autorización;
las carpetas de código no determinan el prefijo público de las rutas.

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Services/ActionService.cs`](../../../src/AuraStay.Web/Services/ActionService.cs)

En `using System;`:

ActionService.cs

### [`Services/Menu.cs`](../../../src/AuraStay.Web/Services/Menu.cs)

#### `MainMenuItems.MainMenuItems()`


Constructor to initialize an instance of MainMenuItems

### [`Services/MenuData.Service.cs`](../../../src/AuraStay.Web/Services/MenuData.Service.cs)

#### `MenuDataService.MenuData`

En `new MainMenuItems(`:

Features/Hospitality/Bookings · BookingLifecycleService

En `new MainMenuItems(`:

Features/Hospitality/Availability · AvailabilityService (sp_getapplock)

En `new MainMenuItems(`:

Features/Hospitality/ManualBlocks

En `new MainMenuItems(`:

Features/Hospitality/RateRules

En `new MainMenuItems(`:

Features/Hospitality/Pricing · PricingEngine

En `new MainMenuItems(`:

Features/Hospitality/Coupons · Coupons

En `new MainMenuItems(`:

Features/Hospitality/Addons

En `new MainMenuItems(`:

Features/Hospitality/Properties

En singular: es UNA fila de core.Properties, la de la sesion,
y no hay lista ni alta. "Propiedades" prometia un listado que
la pantalla no tiene. La ruta se respeta como estaba, igual
que con /hospitality/promo-codes.

En `new MainMenuItems(`:

Features/Hospitality/Units

La ruta se queda en ingles, como las otras nueve del modulo.
El SPEC de la vista pedia /hospitality/inventario/unidades,
pero mezclar idiomas en una ruta rompe el patron justo donde
mas se ve, que es la barra de direcciones.

En `new MainMenuItems(menuTitle: "Operación"),`:

── Siguen siendo slices de Features/Hospitality, pero no cuelgan de ningún
   agrupador, así que llevan su propio subtítulo para no quedar sueltos.

En `new MainMenuItems(`:

Features/Hospitality/Payments · PaymentService + Webhooks
La ruta se queda en inglés como las otras diez del módulo, aunque
el grupo del menú se lea «Operación».

En `new MainMenuItems(`:

Features/Hospitality/IcalSync · IcalSyncService + BackgroundService

En `new MainMenuItems(`:

Features/Hospitality/Reporting · ReportingService + PDF Llegadas

En `new MainMenuItems(`:

Features/Cms

En `new MainMenuItems(`:

Features/Events

En `new MainMenuItems(`:

Features/Restaurant

En `new MainMenuItems(`:

Features/Luggage

En `new MainMenuItems(`:

Features/Notifications · NotificationService + SignalR Hub

### [`Services/ScriptLoaderService.cs`](../../../src/AuraStay.Web/Services/ScriptLoaderService.cs)

#### `ScriptLoaderService._loadedScripts`

En `private readonly HashSet<string> _loadedScripts = new();`:

Prevent duplicate loads

### [`Services/SessionServiceService.cs`](../../../src/AuraStay.Web/Services/SessionServiceService.cs)

Guarda el aspecto del panel (tema, menú, dirección) en la sesión de ASP.NET. Reescrito el 22 de diciembre de 2026.

- **Solo escribe con la respuesta sin empezar.** En Blazor Server, `StateService` nace a veces cuando la página ya se está enviando (renderizado en streaming) o dentro del circuito, donde el `HttpContext` del acceso es el de la petición original, ya respondida. Escribir ahí lanzaba «The session cannot be established after the response has started», y `StateService` lo registraba como «Error initializing AppState» (lo anotó Codex en `design-qa.md`). Ahora `SetAppStateToSession`, `SetInitalAppStateToSession` y `DeleteAppStateFromSession` miran `Response.HasStarted` y, si ya empezó, no hacen nada: el tema sigue viviendo en el `localStorage` del navegador y en el `AppState` del circuito.
- **La sesión se toma de `ISessionFeature`** y no de `HttpContext.Session`, que lanza si la petición no pasó por el middleware de sesión.
- **Lectura tolerante:** sin petición, sin sesión o con un JSON dañado, devuelve el aspecto por defecto (o `null` en el estado inicial) en vez de lanzar.
- La clave `InitalAppState` conserva la errata de la plantilla para no perder lo que ya hay guardado en sesiones abiertas.

Pruebas en `tests/Infrastructure/SessionServiceTests.cs`: ida y vuelta antes de responder, nada escrito con la respuesta empezada, y los casos sin sesión o con valor dañado.

### [`Services/StateService.cs`](../../../src/AuraStay.Web/Services/StateService.cs)

#### `AppState`


Make sure to clear the Session if stored. As the values are overrided by the session value automatially.
If any Changes  to values thne the priority will move to the default values rather than the session.

#### `AppState.ColorTheme`

En `public string ColorTheme { get; set; } = "light";`:

light, dark

#### `AppState.Direction`

En `public string Direction { get; set; } = "ltr";`:

ltr, rtl

#### `AppState.NavigationStyles`

En `public string NavigationStyles { get; set; } = "vertical";`:

vertical, horizontal

#### `AppState.MenuStyles`

En `public string MenuStyles { get; set; } = "";`:

menu-click, menu-hover, icon-click, icon-hover

#### `AppState.LayoutStyles`

En `public string LayoutStyles { get; set; } = "default-menu";`:

default-menu, doublemenu, detached, icon-overlay, icontext-menu, closed-menu

#### `AppState.PageStyles`

En `public string PageStyles { get; set; } = "flat";`:

regular, classic, modern, flat

#### `AppState.WidthStyles`

En `public string WidthStyles { get; set; } = "fullwidth";`:

default, fullwidth, boxed

#### `AppState.MenuPosition`

En `public string MenuPosition { get; set; } = "fixed";`:

fixed, scrollable

#### `AppState.HeaderPosition`

En `public string HeaderPosition { get; set; } = "fixed";`:

fixed, scrollable

#### `AppState.MenuColor`

En `public string MenuColor { get; set; } = "transparent";`:

light, dark, color, gradient, transparent

#### `AppState.HeaderColor`

En `public string HeaderColor { get; set; } = "transparent";`:

light, dark, color, gradient, transparent

#### `AppState.ThemePrimary`

En `public string ThemePrimary { get; set; } = "";`:

'106, 91, 204', '100, 149, 237', '0, 123, 167', '10, 180, 255', '46, 81, 145'

#### `AppState.ThemeBackground`

En `public string ThemeBackground { get; set; } = "";`:

make sure to add rgb valies like example :- '49, 63, 141' and also same for ThemeBackground1

#### `AppState.BackgroundImage`

En `public string BackgroundImage { get; set; } = "";`:

bgimg1, bgimg2, bgimg3, bgimg4, bgimg5

#### `AppState.Equals()`


Override Equals method to compare properties

En `return ColorTheme == other.ColorTheme &&`:

Compare each property

#### `AppState.GetHashCode()`


Override GetHashCode if you override Equals

En `return base.GetHashCode();`:

Implement based on your comparison logic

#### `AppState.InitializeFromSession()`

En `else if (sessionState != null)`:

Check and assign session values if present

#### `StateService._logger`

En `private readonly ILogger<AppState> _logger;`:

Define ILogger

#### `StateService.GetAppState()`


private AppState _currentState = new AppState(); // Initialize with default state

#### `StateService.OnStateChanged`


Event to notify subscribers about state changes

#### `StateService.StateService()`

En `_logger = logger;`:

Initialize ILogger in constructor

#### `StateService.InitializeAppStateAsync()`

En `var sessionState = await _sessionService.GetAppStateFromSession();`:

Retrieve session values asynchronously

En `await _currentState.InitializeFromSession(sessionState, _sessionService);`:

Initialize AppState from session or default values

En `OnChange?.Invoke();`:

Notify state change if needed

En `}`:

_logger.LogInformation("AppState initialized: {AppState}", JsonSerializer.Serialize(_currentState));

En `}`:

Handle exception as needed

#### `StateService.InitializeLandingAppState()`

En `var sessionState = await _sessionService.GetAppStateFromSession();`:

Retrieve session values

En `await _currentState.InitializeFromSession(sessionState, _sessionService);`:

Initialize AppState from session or default values

En `NotifyStateChanged();`:

Notify state change

#### `StateService.NotifyStateChanged()`

En `OnStateChanged?.Invoke();`:

Invoke the event to notify subscribers

#### `StateService.directionFn()`

En `_currentState.Direction = val;`:

Update the color theme in the app state

#### `StateService.colorthemeFn()`

En `_currentState.ColorTheme = val;`:

Update the color theme in the app state

En `_currentState.ThemeBackground = "";`:

Update the color theme in the app state

En `_currentState.ThemeBackground1 = "";`:

Update the color theme in the app state

En `await _jsRuntime.InvokeVoidAsync("interop.addAttributeToHtml", "data-theme-mode", val);`:

await _jsRuntime.InvokeVoidAsync("interop.setclearCssVariables");

#### `StateService.navigationStylesFn()`

En `_currentState.NavigationStyles = val; // Update the color theme in the app state`:

else
{
    // _currentState.LayoutStyles = "";
    await menuStylesFn(_currentState.MenuStyles);
}

En `_currentState.NavigationStyles = val;`:

Update the color theme in the app state

En `}`:

string result = await _jsRuntime.InvokeAsync<string>("interop.getAttributeToHtml", "data-nav-style");
if (result != null)
{
    await _jsRuntime.InvokeVoidAsync("interop.addAttributeToHtml", "data-nav-style", "menu-click");
}

En `}`:

if (await _jsRuntime.InvokeAsync<int>("interop.inner", "innerWidth") > 992)
{
    await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "data-toggled");
}

#### `StateService.layoutStylesFn()`

En `_currentState.LayoutStyles = val;`:

Update the color theme in the app state

En `_currentState.MenuStyles = "";`:

Update the color theme in the app state

#### `StateService.menuStylesFn()`

En `_currentState.LayoutStyles = "";`:

Update the color theme in the app state

En `_currentState.MenuStyles = val;`:

Update the color theme in the app state

#### `StateService.pageStyleFn()`

En `_currentState.PageStyles = val;`:

Update the color theme in the app state

#### `StateService.widthStylessFn()`

En `_currentState.WidthStyles = val;`:

Update the color theme in the app state

#### `StateService.menuPositionFn()`

En `_currentState.MenuPosition = val;`:

Update the color theme in the app state

#### `StateService.headerPositionFn()`

En `_currentState.HeaderPosition = val;`:

Update the color theme in the app state

#### `StateService.menuColorFn()`

En `_currentState.MenuColor = val;`:

Update the color theme in the app state

#### `StateService.headerColorFn()`

En `_currentState.HeaderColor = val;`:

Update the color theme in the app state

#### `StateService.themePrimaryFn()`

En `_currentState.ThemePrimary = val;`:

Update the color theme in the app state

#### `StateService.themeBackgroundFn()`

En `_currentState.ThemeBackground = val;`:

Update the color theme in the app state

En `_currentState.ThemeBackground1 = val2;`:

Update the color theme in the app state

#### `StateService.backgroundImageFn()`

En `_currentState.BackgroundImage = val;`:

Update the color theme in the app state

#### `StateService.reset()`

En `_currentState.ColorTheme = "light";`:

light, dark

En `_currentState.Direction = "ltr";`:

ltr, rtl

En `_currentState.NavigationStyles = "vertical";`:

vertical, horizontal

En `_currentState.MenuStyles = "";`:

menu-click, menu-hover, icon-click, icon-hover

En `_currentState.LayoutStyles = "default-menu";`:

default-menu, doublemenu, detached, icon-overlay, icontext-menu, closed-menu

En `_currentState.PageStyles = "flat";`:

regular, classic, modern, flat

En `_currentState.WidthStyles = "default";`:

default, fullwidth, boxed

En `_currentState.MenuPosition = "fixed";`:

fixed, scrollable

En `_currentState.HeaderPosition = "fixed";`:

fixed, scrollable

En `_currentState.MenuColor = "transparent";`:

light, dark, color, gradient, transparent

En `_currentState.HeaderColor = "transparent";`:

light, dark, color, gradient, transparent

En `_currentState.ThemePrimary = "";`:

'58, 88, 146', '92, 144, 163', '161, 90, 223', '78, 172, 76', '223, 90, 90'

En `_currentState.BackgroundImage = "";`:

bgimg1, bgimg2, bgimg3, bgimg4, bgimg5

En `await _jsRuntime.InvokeVoidAsync("interop.clearAllLocalStorage");`:

clearing localstorage

En `await colorthemeFn("light", false);`:

reseting to light

En `await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "style");`:

To reset the light-rgb

En `await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "data-nav-style");`:

clearing attibutes
removing header, menu, pageStyle & boxed

En `await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "data-bg-img");`:

removing theme styles

En `await directionFn("ltr");`:

reseting to ltr

En `await layoutStylesFn("double-menu");`:

resetting layoutStyle

En `await widthStylessFn("full-width");`:

reseting to default

En `await navigationStylesFn("vertical", false);`:

reseting to vertical

En `await menuColorFn("transparent");`:

resetting the menu Color

En `await headerColorFn("transparent");`:

resetting the menu Color

#### `StateService.Landingreset()`

En `await _jsRuntime.InvokeVoidAsync("interop.clearAllLocalStorage");`:

clearing localstorage

En `await colorthemeFn("light", false);`:

reseting to light

En `await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "style");`:

To reset the light-rgb

En `await directionFn("ltr");`:

removing theme styles

En `await directionFn("ltr");`:

reseting to ltr

#### `StateService.retrieveFromLocalStorage()`

En `}`:

_currentState.MenuColor = "dark";
_currentState.HeaderColor = "dark";

En `}`:

El primario ya no se restaura desde el navegador: es el color del
negocio y lo pinta App.razor desde el servidor (BrandingCache).
Restaurarlo aquí lo pisaría, y con un valor vacío lo borraría, porque
setCssVariable con "" quita la variable del <html>.

#### `StateService.retrieveFromLandingLocalStorage()`

En `await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "data-header-styles");`:

clearing attibutes

En `var innerWidth = await _jsRuntime.InvokeAsync<int>("interop.inner", "innerWidth");`:

await _jsRuntime.InvokeVoidAsync("interop.removeAttributeFromHtml", "data-header-position");

#### `StateService.PersistState()`

En `await Task.Delay(0); // Placeholder for actual persistence logic`:

Logic to persist state (e.g., save to local storage or database)
This can vary depending on your application requirements

En `await Task.Delay(0);`:

Placeholder for actual persistence logic
