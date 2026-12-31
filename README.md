# AuraStay

**Sistema de Reservas Directas para Hospitalidad (V1 — "El Cerebro")** descrito en
[`SPEC.md`](SPEC.md).

Blazor Web App (`InteractiveServer`) sobre el tema Vyzor, arquitectura Vertical Slice.
Los módulos operativos usan SQL Server a través de `AppDbContext`; el alcance y los límites
de cada uno están en el [índice funcional por módulo](docs/modules/README.md).

> **Dónde está cada cosa.** Esta referencia describe las **piezas compartidas** y entra en
> detalle solo en los dos primeros slices, que son el molde de los demás. El **qué y el por qué
> de cada vista** está en [`aurastayprogress.md`](aurastayprogress.md), la bitácora por sesiones,
> y el **modelo relacional** en [`staydatabase.md`](staydatabase.md). La funcionalidad vigente,
> los casos de uso y la aceptación por módulo se reúnen en [`docs/modules`](docs/modules/README.md).
> El arranque, aislamiento y preparación de CI/CD están en [la guía de ambientes](docs/environments.md).

---

## Estado actual

| Elemento | Estado |
|---|---|
| Tema Vyzor (layout, header, sidebar, switcher, footer, assets) | ✅ Funcionando |
| Solución de 3 proyectos (`Web`, `Modules.Contracts`, `Tests`) | ✅ Compila con 0 errores y 0 warnings |
| `AppDbContext` sobre 7 esquemas (`auth`, `core`, `cms`, `events`, `restaurant`, `notify`, `ops`) | ✅ Última migración: `AddBrandStudio`, aplicada en dev y UAT |
| Autenticación con cookies, roles y aislamiento multi-propiedad | ✅ Funcionando |
| Saneado de entradas (`Common/Input` + `Common/Ui/Forms`) | ✅ Funcionando |
| Módulos del panel, portal y carta pública | ✅ Alcance por módulo en `docs/modules` |
| Suite de pruebas | ✅ 1543 aprobadas, 0 fallos y 0 omitidas (6 de diciembre de 2026) |
| Minimal APIs de las 4 pieles | ⬜ Pendiente |
| Módulo CMS (Secciones, Multimedia) | ⬜ Sin pantalla operativa |
| Notificaciones y campana | ✅ SQL, webhooks firmados e integración de chat/pedidos e iCal |
| Correo (Resend) | 🟡 Bandeja, worker, avisos de entrega y dominio propio por propiedad; salen la invitación al personal y la recuperación de contraseña. Faltan la pantalla del remitente y los correos de reservas y notificaciones |

### Vistas principales y origen de sus datos

| Ruta | Vista | Datos |
|---|---|---|
| `/hospitality/properties` | Propiedades y configuración | SQL |
| `/hospitality/units` | Unidades y galerías | SQL |
| `/hospitality/bookings` | Reservaciones | SQL |
| `/hospitality/availability` | Tape chart de disponibilidad | SQL |
| `/hospitality/opportunities` | Oportunidades | SQL |
| `/hospitality/opportunities/zone` | Tu zona | SQL |
| `/hospitality/rate-rules` | Reglas de tarifa | SQL |
| `/hospitality/pricing` | Motor de precios | SQL |
| `/hospitality/addons` | Servicios premium | SQL |
| `/hospitality/promo-codes` | Cupones | SQL |
| `/hospitality/manual-blocks` | Bloqueos manuales | SQL |
| `/operation/payments` | Pagos y reembolsos | SQL |
| `/operation/ical-sync` | Sincronización iCal (descarga real de las OTAs; exporta en `/api/ical/{unidad}/{token}.ics`) | SQL + red |
| `/operation/reporting` | Reportes | SQL |
| `/events/leads` | Solicitudes de eventos privados | SQL |
| `/events/agenda` | Agenda de actividades | SQL |
| `/restaurant/menus` | Restaurantes y cartas | SQL |
| `/restaurant/table-bookings` | Reservas de mesa | SQL |
| `/menu/{id}` | Carta pública del restaurante (la abre el QR; sin sesión) | SQL |
| `/services/catalog` | Catálogo de servicios (spa, asistencia, mantenimiento) | SQL |
| `/luggage/storage` | Guardaequipaje NFC/QR | SQL |
| `/luggage/lost-property` | Objetos perdidos | SQL |
| `/hospitality/supplies` | Insumos, compras y conteos | SQL |
| `/services/guest-care` | Atención al huésped y pedidos | SQL |
| `/guest/{UnitSlug}` | Portal del huésped, también con prefijo de propiedad | SQL |
| `/notifications` | Notificaciones y configuración de canales | SQL + red para webhooks |
| `/devices` | Periféricos, placas y tags | SQL + equipo del mostrador |
| `/admin/roles` | Usuarios, perfiles y permisos | SQL |
| `/configuration/appearance` | Marca del negocio y QR | SQL |

**Ninguna de estas pantallas sigue en maqueta.** Las últimas fueron Disponibilidad y Bloqueos
manuales (apartado 61 de la bitácora), y Restaurantes y Reservas de mesa (apartado 64), que
pasaron juntas: la agenda de mesas lee los restaurantes de la misma tabla que la carta.

> **La aplicación no trae semilla ni mocks.** Las pruebas tampoco usan mocks: van contra los
> servicios reales, y los datos de su base temporal están en los `*Seed` y `DatabaseSeeder` de
> `tests/AuraStay.Tests/Support/Fixtures/`. Una base nueva, también la local, se prepara con `--setup` y se llena
> desde las pantallas. Reservas exporta el **padrón de reservas activas en CSV**
> (`ActiveBookingsExport`).

---

## Estructura

```text
AuraStay.sln
├── SPEC.md                                   # Especificación V1 (fuente de verdad)
├── README.md
├── .gitignore
│
├── src/
│   ├── AuraStay.Web/                         # Host único: Blazor Admin (Vyzor) + Minimal APIs
│   │   ├── AuraStay.Web.csproj
│   │   ├── Program.cs                        # Wiring del tema Vyzor, tal cual lo trae el template
│   │   ├── appsettings.json
│   │   │
│   │   ├── Common/
│   │   │   ├── Domain/                       # ✅ Enums canónicos del dominio
│   │   │   ├── Persistence/                  # ✅ AppDbContext multi-esquema
│   │   │   │   ├── Entities/                 #    Auth, Core, Module, Ops
│   │   │   │   ├── Configurations/           #    IEntityTypeConfiguration por entidad
│   │   │   │   ├── Interceptors/
│   │   │   │   ├── Seed/
│   │   │   │   ├── EnumMaps.cs               #    Mapa canónico enum ↔ cadena en BD
│   │   │   │   ├── TenantContext.cs          #    Aislamiento multi-propiedad
│   │   │   │   └── Migrations/               #    Historial de cambios del esquema
│   │   │   ├── Modules/                      # IFeatureModule, ModuleRegistry, EnabledModulesGuard
│   │   │   ├── Events/                       # Domain Events (MediatR INotification)
│   │   │   ├── Results/                      # Result<T>, Error
│   │   │   ├── Input/                        # ✅ InputSanitizer, PhoneCountries
│   │   │   ├── Validation/                   # ✅ [PhoneNumber], [PersonName], [Email]
│   │   │   └── Ui/                           # ✅ OverlayAnimator, Debouncer
│   │   │       ├── Forms/                    # ✅ TextField, EmailField, CodeField,
│   │   │       │                             #    TextAreaField, PhoneField, PhoneInput,
│   │   │       │                             #    SearchField
│   │   │       ├── Paging/                   # ✅ TablePager, PageSlice
│   │   │       └── Actions/                  # ✅ RowActions, RowAction, ActionTone
│   │   │
│   │   ├── Features/                         # Vertical slices por módulo
│   │   │   ├── Auth/                         # ✅ Identity/ (login, logout), Services/
│   │   │   ├── Hospitality/                  # [Core — siempre activo]
│   │   │   │   ├── Properties/               # ✅ Propiedad y configuración
│   │   │   │   ├── Units/                    # ✅ Unidades y galerías
│   │   │   │   ├── RateRules/                # ✅ Reglas de tarifa
│   │   │   │   ├── Addons/                   # ✅ Servicios premium
│   │   │   │   ├── Coupons/                  # ✅ Cupones (ruta /promo-codes)
│   │   │   │   ├── ManualBlocks/             # ✅ Bloqueos manuales en SQL
│   │   │   │   ├── Availability/             # ✅ Calendario y disponibilidad en SQL
│   │   │   │   ├── Pricing/                  # ✅ PricingEngine
│   │   │   │   ├── IcalSync/                 # ✅ IcalSyncService
│   │   │   │   ├── Payments/                 # ✅ Pagos y reembolsos
│   │   │   │   ├── Bookings/                 # ✅ Reservaciones — ver abajo
│   │   │   │   └── Reporting/                # ✅ Reportes
│   │   │   ├── Events/                       # ✅ Leads/, Agenda/
│   │   │   ├── Restaurant/                   # ✅ Menus/ y TableBookings/ en SQL
│   │   │   ├── Invoicing/                    # ✅ Invoices/ y Settings/, en modo de prueba
│   │   │   ├── Luggage/                      # ✅ Storage/ y LostProperty/ en SQL
│   │   │   ├── Cms/                          # ⬜ [Módulo CMS]
│   │   │   └── Notifications/                # ✅ Centro de notificaciones y webhooks
│   │   │
│   │   ├── Components/                       # Tema Vyzor
│   │   │   ├── App.razor, Routes.razor, _Imports.razor
│   │   │   ├── Layout/                       # MainLayout, MainHeader, NavMenu, SubNavMenu,
│   │   │   │                                 # Switcher, Footer, CustomLayout
│   │   │   └── Pages/
│   │   │       ├── Home.razor                # Lienzo en blanco ("/" y "/home")
│   │   │       ├── Error.razor
│   │   │       └── Authentication/Error401.razor
│   │   │
│   │   ├── Services/                         # Servicios del tema Vyzor (estado, menú, scripts)
│   │   └── wwwroot/                          # assets/ (css, scss, js, libs, images, icon-fonts)
│   │
│   ├── AuraStay.Invoicing/                   # Reglas fiscales, una carpeta por país (hoy Mexico/)
│   └── AuraStay.Modules.Contracts/           # Contratos compartidos para módulos V2 (POS, CFDI)
│       ├── Hospitality/  Cms/  Events/  Restaurant/  Notifications/
│
└── tests/
    └── AuraStay.Tests/                       # xUnit — 1543 pruebas en la última ejecución
        ├── Addons/  Availability/  Bookings/  Common/  Events/
        ├── IcalSync/  Luggage/  ManualBlocks/  Notifications/
        ├── Payments/  Pricing/  Properties/  RateRules/
        ├── Reporting/  Restaurant/  Units/
        └── Infrastructure/
```

---

## Requisitos

- **.NET 10 SDK** (ver nota abajo)
- **SQL Server** (local, Express o contenedor). La cadena va en
  `appsettings.Development.json`; las migraciones se aplican con
  `dotnet ef database update --project src/AuraStay.Web`
- **Node 22+ / npm 10+** solo si hay que recompilar el SCSS del tema

---

## Arrancar

```bash
dotnet build AuraStay.sln
dotnet run --project src/AuraStay.Web --launch-profile http    # depurar contra dev: http://localhost:5153
```

dev (`http://localhost:5152`) y UAT (`http://localhost:5162`) corren como servicios de Windows que instala el CI/CD: un merge a `develop` despliega dev y un cherry-pick a `uat` despliega UAT. Ver [CI/CD y versionado](docs/cicd.md).

### Dos ambientes: dev y UAT

No hay QA aparte: **UAT es el ambiente preproductivo**. La base, las cookies, las claves y el
comportamiento de diagnóstico se separan por ambiente. Ver [la guía de ambientes](docs/environments.md)
para actualización, evidencia de UAT y preparación de CI/CD.

| | Dev (`Development`) | UAT (`UAT`) |
|---|---|---|
| Base | `AuraStay`, preparada con `--setup` | `AuraStay_UAT`, **limpia** |
| Configuración propia | `appsettings.Development.json` | `appsettings.UAT.json` (solo la cadena de conexión) |
| iCal automático | Apagado | Cada 15 minutos, como en producción |
| SQL en el log | Cada consulta | No |
| Errores | Detallados | Página amigable, como en producción |

- **Los dos conviven en la misma máquina y en el mismo navegador.** UAT lleva sufijo propio en la
  cookie de sesión (`AuraStay.Auth-UAT`), en el nombre de la app de Data Protection y en la carpeta
  de claves (`App_Data/keys-UAT`). Lo pone `Program.cs` según el ambiente, no un ajuste.
- **Toda base nace con `--setup`**, y no hay semilla: migra y crea solo la
  propiedad, el rol Administrador, su cuenta y el usuario de sistema. Ni unidades ni reservas.
  Si la base ya tiene una propiedad, no toca nada.
  ```bash
  dotnet run --project src/AuraStay.Web --launch-profile uat -- --setup "<nombre del negocio>" <correo> <contraseña>
  ```
  Este comando es de primera instalación, no de actualización. No borrar ni volver a sembrar
  `AuraStay_UAT` para desplegar código; aplicar únicamente las migraciones pendientes.
- `UseStaticWebAssets()` en `Program.cs` hace que UAT arrancado con `dotnet run` sirva lo que
  genera la compilación (`_framework/blazor.web.js`, el CSS aislado). Fuera de Development
  ASP.NET no lo busca solo; en una app publicada no hace nada.

> El perfil `https` queda en `https://localhost:7201`. El tema trae el pipeline de assets
> ya compilado en `wwwroot/assets/css` y `wwwroot/assets/libs`, así que **no hace falta npm**
> para arrancar. Solo si se modifica el SCSS:
> ```bash
> cd src/AuraStay.Web && npm install && npm run vyzor
> ```

Tests:

```bash
dotnet test AuraStay.sln     # 1543 pruebas en la última ejecución; las de persistencia requieren SQL Server
```

> **La app levantada bloquea su propio `.exe` y su `.dll`**, y la compilación siguiente falla con
> `MSB3027`/`MSB3021` hablando de un fichero en uso. Para iterar sin bajarla:
> ```bash
> dotnet build src/AuraStay.Web/AuraStay.Web.csproj -t:Compile   # compila Razor y C# sin copiar a bin/
> ```
> Para `dotnet test` y para `dotnet ef` **hay que detenerla**: las dos necesitan el `.dll` en su sitio.

---

## Chasis compartido

`Common/Ui/OverlayAnimator.cs` — secuencia las fases de un overlay de Bootstrap
(offcanvas y modal) para que la transición CSS tenga de dónde partir. Sin esto
el nodo entra en el DOM ya con `.show` y el panel aparece de golpe.

`Common/Ui/Actions/RowActions.razor` — la columna «Acciones» de todas las
tablas. Recibe una lista de `RowAction` (texto, icono, tono, qué hace, y si está
desactivada con su motivo). Toda acción es icono + texto + color: hasta tres
van como botones, y con cuatro o más van todas a un menú de tres puntos. Las
etiquetas son de una o dos palabras («Duplicar», «Devolver») y el matiz largo
va en `Hint`, que sale como tooltip. El color sale del tono y de ningún otro
sitio (`RowAction.Color` y `RowAction.ButtonClass`; el botón de utilidad es
`btn-light`, porque `btn-dark-light` casi no tiene fondo en Vyzor):

| Tono | Color | Para |
|---|---|---|
| `View` | `primary` | Ver detalle, JSON, comprobante, galería |
| `Edit` | `info` | Editar, configurar, horarios |
| `Utility` | `dark` (gris) | Copiar, duplicar, QR, compartir |
| `Positive` | `success` | Avanzar, confirmar, entregar, probar, reintentar |
| `Caution` | `warning` | No-show, mantenimiento, regenerar token, liberar |
| `Danger` | `danger` | Eliminar, cancelar, devolver dinero |

Dos detalles. Una acción que solo cambia el estado de la propia tabla (el
«¿Eliminar?» en la fila) tiene que llamar a `StateHasChanged()`: el clic llega
desde `RowActions`, y Blazor repinta el componente que recibe el evento, no a su
padre. Y el menú usa `strategy: fixed` para que `.table-responsive` no lo
recorte en la última fila.

`wwwroot/assets/css/aurastay.css` — lo poco que no cabe en CSS aislado de
componente: el calendario de Flatpickr se monta al final del `<body>`, fuera del
componente, así que sus colores de marca se definen aquí.

## Saneado de entradas

Todo lo que teclea un usuario pasa por dos capas que hacen cosas distintas
a propósito.

| Capa | Dónde | Para qué |
|---|---|---|
| `Common/Input/InputSanitizer.cs` | Servidor | **La autoridad.** Corre en cada ida y vuelta y antes de persistir. |
| `wwwroot/js/input-guard.js` | Navegador | Solo comodidad: filtra al teclear para que no se vea entrar lo que se va a borrar. |

El guardia de JS no es una medida de seguridad — se puede desactivar el JS o
mandar la petición a mano — así que el servidor vuelve a limpiar siempre. El
filtro del navegador repone el cursor donde estaba, así que escribir en medio
de un número ya tecleado no lo manda al final.

**Formatos**

| Campo | Qué acepta | Cómo se guarda | Cómo se muestra |
|---|---|---|---|
| Teléfono | Solo dígitos, los que pida el país | `3055550123` + `US` | `+1 305 555 0123` |
| Nombre | Letras (con acentos), espacios, `'`, `-`, `.` | Espacios colapsados | Igual |
| Correo | Letras, dígitos, `.` `_` `-` `+` y **una** `@` | Minúsculas | Igual |
| Código (cupón, referencia) | Alfanumérico, `-`, `_` | Mayúsculas | Igual |
| Texto / notas | Sin controles ni invisibles | Espacios colapsados | Igual |

**Teléfonos con país.** Un hotel recibe extranjeros, así que el número no
puede estar clavado a diez dígitos mexicanos. El país vive aparte del número:
el modelo guarda `GuestPhone` (dígitos nacionales pelados) y
`GuestPhoneCountry` (ISO alfa-2). Así el mismo dato sirve para mostrarlo
agrupado, para `tel:` y para WhatsApp sin adivinar después dónde acaba la lada.

El catálogo está en `Common/Input/PhoneCountries.cs`: 21 mercados más una
entrada comodín, cada uno con su lada, su rango de dígitos y su agrupación.
No es la lista de los 200 países del mundo a propósito — un desplegable así
estorba en recepción — y añadir uno es una línea.

México lleva dos agrupaciones porque de verdad las tiene: `2-4-4` para CDMX
(55/56), Monterrey (81) y Guadalajara (33), y `3-3-4` para el resto
(`998 123 4567`). Con un solo patrón, la mayoría de los números salían
partidos donde no toca.

El campo tolera que peguen el número con su lada dentro
(`+52 55 1234 5678`, `+1 305 555 0123`, o el `+521 55…` heredado de México) y
la quita, porque la lada ya la pone el selector. Al cambiar de país el número
se vuelve a recortar en ese momento, no al guardar, que es cuando el usuario
ya no está mirando.

`Booking.PhoneDisplay` y `Booking.HasReachablePhone` encapsulan el par
número+país, así que la tabla y el panel no tienen que acordarse de pasar los
dos. El botón de WhatsApp se deshabilita si el número no está completo, y el
país comodín (sin lada) no genera enlaces.

El saneado **no quita HTML**: Blazor ya escapa al renderizar, y hacerlo aquí
solo mutilaría textos legítimos (`5 < 10`). Lo que sí se va son los
caracteres de control y los invisibles (ancho cero, anulación bidi), que no
aportan nada y sirven para disfrazar contenido.

**Campos listos para usar** (`Common/Ui/Forms/`) — heredan de `InputBase<string?>`,
así que entran en `EditForm` con `@bind-Value`, `ValidationMessage` y las clases
`modified`/`valid`/`invalid`:

```razor
<TextField     IsPersonName="true" MaxChars="80" @bind-Value="draft.GuestName" />
<EmailField    @bind-Value="draft.GuestEmail" />
<CodeField     MaxChars="24" @bind-Value="draft.CouponCode" />
<TextAreaField Rows="2" MaxChars="500" @bind-Value="draft.Notes" />

@* Teléfono + selector de país en un solo input-group. *@
<PhoneInput @bind-Value="draft.GuestPhone"
            @bind-CountryIso="draft.GuestPhoneCountry" />
```

`PhoneField` es el input suelto (ya sabe cuántos dígitos admite su `Country`);
`PhoneInput` es el que se usa normalmente, porque lleva el desplegable y
reenvía `Value`/`ValueChanged`/`ValueExpression` para que la validación de
`EditForm` siga apuntando a la propiedad del modelo.

### El buscador y su freno

`SearchField` es la caja de búsqueda de las **trece barras de filtros** del panel: la lupa, el
campo y el freno en un solo sitio.

```razor
<SearchField MaxChars="60"
             Placeholder="Nombre o identificador web"
             AriaLabel="Buscar unidades por nombre o identificador web"
             Value="@Filter.Search"
             ValueChanged="OnSearchChanged" />
```

Filtra **al teclear**, no al salir del campo, pero espera `DebounceMs` (350 ms por defecto) desde
la última pulsación; `Enter` no espera. El freno lo implementa `Common/Ui/Debouncer.cs`, y entra
**apagado por defecto** en `TextField`: encenderlo para todos convertiría cada modal en una
ráfaga de repintados. Desechar el componente **cancela lo pendiente**, que en Blazor Server es la
diferencia entre un buscador y una excepción en el circuito del usuario cuando alguien cierra la
pestaña a media escritura.

> **Cuidado con el `@`.** En Razor, un parámetro de tipo `string` toma el valor del atributo
> **literalmente**; los `bool`, `EventCallback` y `Func` de la misma etiqueta sí se evalúan como
> C#. `Placeholder="Store.Hint"` compila sin una queja y pinta `Store.Hint` en pantalla. Los
> parámetros `string` llevan arroba: `Placeholder="@Store.Hint"`.

La validación del teléfono también es por país:
`[PhoneNumber(CountryProperty = nameof(GuestPhoneCountry))]` lee la propiedad
hermana, así que un número de nueve dígitos vale en España y no en México.

**Validación** (`Common/Validation/InputAttributes.cs`): `[PhoneNumber]`,
`[PersonName]` y `[Email]`. `[PersonName]` compara el valor con su versión
saneada en vez de llevar su propia expresión regular, así la regla vive en un
solo sitio. `[Email]` hace lo mismo y además es más estricto que el
`[EmailAddress]` del framework, que da por buenos `a@b` o un dominio sin punto:
rechaza lo que habría que sanear, así que `ana$ruiz@x.com` o `ana@@x.com`
avisan en vez de arreglarse en silencio. Lo único que se perdona callando son
las mayúsculas.

> Al crear componentes Razor fuera de `Components/` hay que repetir los
> `@using` del framework en un `_Imports.razor` local. Sin
> `Microsoft.AspNetCore.Components.Web`, Razor no reconoce `@onchange` como
> directiva y lo escribe como atributo HTML literal — **sin dar error ni
> warning**, y el componente queda mudo.

> Dos trampas más de Razor, las dos silenciosas:
>
> - En un parámetro **de tipo `string`**, un valor entrecomillado sin `@` es un
>   literal, no una expresión: `Value="Value"` pasa la cadena `"Value"`. Con
>   parámetros de otro tipo sí se interpreta como C#, que es lo que engaña.
> - Un comentario `@* … *@` dentro de la lista de atributos de una etiqueta se
>   convierte en un nombre de atributo, y el render muere en el navegador
>   (`InvalidCharacterError`), no al compilar. Van siempre encima de la etiqueta.
>
> Y un detalle de orden: un atributo explícito en el marcado del componente
> gana a `@attributes="AdditionalAttributes"` si va después, así que un
> `type="search"` puesto desde fuera se perdía. Por eso `TextField` tiene un
> parámetro `Type`.

---

## Referencia histórica del primer slice: `Features/Hospitality/Bookings`

Esta sección conserva el diseño de la primera maqueta, sus datos de ejemplo y sus cifras de
pruebas de entonces. **No describe el estado operativo actual:** Reservas usa SQL y el motor
compartido de cotización. Consultar [Reservaciones](docs/modules/bookings.md) para el contrato vigente.

```text
Features/Hospitality/Bookings/
├── Bookings.razor              # @page "/hospitality/bookings" — único que habla con el store
├── BookingKpiRow.razor         # 4 mini-KPIs, reactivos al filtro de fechas
├── BookingFilterBar.razor      # Barra de una línea (búsqueda, rango, estado, origen, unidad)
├── BookingTable.razor          # Tabla + paginación local (8 por página)
├── BookingDetailPanel.razor    # Offcanvas derecho de detalle (con animación)
├── BookingStatusPill.razor     # Píldora de estado
├── BookingSourceBadge.razor    # Badge de canal
├── NewBookingModal.razor       # Modal a 2 columnas con cotización en vivo
├── Models/
│   ├── Booking.cs              # record inmutable + totales calculados
│   ├── BookingGuest            # (en Booking.cs) acompañante: nombre + adulto/menor
│   ├── BookingEnums.cs         # estados, canales, métodos de pago + helpers de display
│   ├── BookingFilter.cs        # filtro + resolución de presets + KPIs
│   └── Money.cs                # formato es-MX centralizado
└── Services/
    ├── BookingService.cs       # Reservas contra SQL Server
    ├── BookingLifecycle.cs     # Máquina de estados (qué transición permite cada estado)
    └── PricingEngineMock.cs    # Singleton sin estado: noches, fin de semana, cupón, impuestos
```

**Datos de prueba** (solo en las pruebas, `tests/AuraStay.Tests/Support/Fixtures/`). `BookingSeed` siembra ocupación secuencial por unidad
sobre una ventana de −60/+75 días (8 unidades), con semilla fija para que la demo
sea reproducible. El mes en curso muestra ~45 reservas.

**Máquina de estados** (`BookingLifecycle`): Pendiente → [Confirmar, Cancelar];
Confirmada → [Check-in, Cancelar]; Check-in → [Check-out]; Check-out y Cancelada
son terminales. Los botones del panel se derivan de aquí, no se escriben a mano.

**Decisiones de Blazor aplicadas**

- Modelos `sealed record` inmutables; las mutaciones devuelven copias con `with`.
- La página es el único componente con estado; los hijos son presentacionales y
  se comunican hacia arriba con `EventCallback<T>`.
- `@key` en todos los bucles, `[Parameter, EditorRequired]` en lo obligatorio.
- Los cálculos van en `OnParametersSet`, nunca en el marcado.
- El offcanvas y el modal se abren aplicando clases CSS desde C#, **sin** el JS de
  Bootstrap: dejar que Bootstrap manipule el DOM choca con el renderer de Blazor.
- Panel y modal son excluyentes: abrir uno cierra el otro.
- Formularios con `EditForm` + `DataAnnotationsValidator`; el borrador de nueva
  reserva implementa `IValidatableObject` para las reglas entre campos.
- La cotización del modal la calcula siempre `PricingEngineMock`; el total nunca
  es editable a mano.
- Los overlays se animan con `Common/Ui/OverlayAnimator`: monta primero el estado
  cerrado y solo en el fotograma siguiente añade `.show`, que es lo que le da
  origen a la transición CSS; al cerrar espera a que acabe antes de desmontar.
- Las fechas usan Flatpickr, el calendario que ya trae la plantilla
  (`FlatpickrBlazor`), en modo rango y con locale `es`, en lugar del datepicker
  nativo del navegador.
- La reserva lleva lista de alojados (`Booking.Companions`): titular más
  acompañantes, con aviso de cuántos nombres faltan por capturar.

**Cobertura de pruebas**: 111 tests (de los 150 del proyecto). En `tests/AuraStay.Tests/Common/`, 101
sobre el saneado y la validación: teléfonos, nombres, correos, códigos e
invisibles; los teléfonos internacionales (longitud por país, lada pegada
dentro del número, agrupación, enlaces `tel:`/WhatsApp, el país comodín que no
genera enlace, y que las agrupaciones del catálogo cuadren con las longitudes
que declara cada país); y la basura de símbolos que destapó el agujero del
correo, con el string exacto que se colaba.

En `tests/AuraStay.Tests/Bookings/`, 10 sobre el seed — los 4 canales y los 5
estados presentes, volumen suficiente en el mes en curso, ninguna unidad con
doble ocupación, los importes cuadrando con el desglose, la lista de alojados
sin pasarse de la ocupación declarada, y los teléfonos: al menos 5 países
distintos, todos completos para el suyo, solo dígitos y sin lada pegada, y
todos contactables.

---

## Referencia histórica del calendario: `Features/Hospitality/Availability`

El detalle de maquetación y semilla de esta sección es histórico. La disponibilidad actual usa
SQL y el calendario integrado de Vyzor; ver [Disponibilidad](docs/modules/availability.md).

Calendario maestro tipo **tape chart** en `/hospitality/availability`. La
pregunta que contesta en tres segundos: qué está libre, qué entra y sale hoy,
y dónde quedan huecos por vender.

```
Availability/
├── Availability.razor            # Página: el único punto que habla con los stores
├── AvailabilityToolbar.razor     # Hoy · ‹ › · 7/14/30 días · categoría · acciones
├── AvailabilityLegend.razor(.css)# Tira de leyenda + los 3 datos del periodo
├── TapeChart.razor(.css)         # La rejilla
├── QuickBlockModal.razor         # Bloqueo manual
├── Models/AvailabilityModels.cs  # ManualBlock, AvailabilityHold, UnitFamily
├── Models/TapeChart.cs           # Ventana, columnas, filas, segmentos y su geometría
└── Services/AvailabilityService.cs
```

**Reutiliza, no duplica.** El panel de detalle (`BookingDetailPanel`) y el
modal de alta (`NewBookingModal`) son los mismos del slice de Reservaciones:
es la misma reserva, así que tiene que abrirse igual desde los dos sitios. Y
`AvailabilityService` **no guarda reservas**: se las pide a
`BookingService`, que es su dueño. Con dos copias, un check-in hecho desde
el panel no se vería en el calendario y nadie sabría cuál de las dos miente.
Lo propio de esta vista son solo los bloqueos y las retenciones.

### Medias celdas

El detalle que hace legible un tape chart de hotel: una barra **empieza a
mitad del día de entrada y acaba a mitad del día de salida**. Si un huésped
sale el 14 a las 12:00 y otro entra el 14 a las 15:00, la primera ocupa la
mitad izquierda de esa columna y la segunda la derecha: conviven sin
encimarse.

La aritmética vive en `TapeSegment.Place`, fuera del marcado, porque es la
única parte de la vista con cálculo de verdad y conviene poder probarla sin
navegador:

```csharp
var rawStart = (from.DayNumber - windowStart.DayNumber) + 0.5;
var rawEnd   = (to.DayNumber   - windowStart.DayNumber) + 0.5;
// recortado a [0, windowDays], marcando qué lado quedó cortado
```

El mismo criterio gobierna los conflictos: `[a,b)` choca con `[c,d)` si
`a<d && c<b`, así que entrar el día que otro sale **no** es conflicto. Si las
dos reglas no coincidieran, el calendario enseñaría un hueco que el servidor
rechaza, o al revés.

El CSS posiciona con las mismas unidades (`--tape-off` y `--tape-w`, en días),
de modo que la aritmética del servidor y la del navegador no pueden
desincronizarse. Las columnas son porcentajes sobre un `flex-basis` mínimo:
llenan la tarjeta cuando sobra ancho y hacen scroll cuando no cabe, con la
columna de unidades y el encabezado en `sticky`.

### El arrastre va en JS

`wwwroot/js/tape-chart.js` recoge el gesto y `.NET` se entera una sola vez, al
soltar, con el rango ya resuelto. Con `@onmouseenter` por celda serían 30 × 8
= 240 handlers y una ida y vuelta por el circuito en cada movimiento del
ratón: el rectángulo de selección iría a tirones. El servidor sigue decidiendo
—comprueba conflictos y abre el popover—; el JS solo pinta.

No se puede arrastrar por encima de una barra existente, ni saltar de fila a
mitad de gesto: un bloqueo o una reserva son de una sola unidad.

### Qué se ve

| Color | Qué es |
|---|---|
| Teal | Web Directa |
| Azul | Booking (iCal) |
| Rosa | Airbnb (iCal) |
| Gris con rayado diagonal | Bloqueo manual |
| Ámbar punteado | Checkout en proceso |

El **checkout en proceso** es la retención del motor de reservas directas
(`sp_getapplock` en producción, 15 minutos): alguien está pagando en la web y
la unidad le queda apartada. Recepción necesita verlo para no vender por
teléfono lo que la web está cobrando. Caduca de verdad, y no se puede abrir:
no hay reserva todavía y tocarla por detrás de quien está pagando es justo lo
que no hay que hacer.

Una **cancelada no aparece**: no ocupa la unidad. El punto rojo junto al
nombre significa mantenimiento activo hoy, y se deduce de los bloqueos en vez
de guardarse en la unidad, para que no haya dos sitios que mantener.

### Detalles con criterio

- **Leyenda en una tira, no en cuatro tarjetas de KPI.** Lo que más escasea en
  esta pantalla es alto vertical, y el calendario se lo merece todo.
- **"Libres hoy" siempre mira hoy**, aunque se esté viendo otra ventana: es el
  dato que recepción necesita para contestar el teléfono.
- **El filtro de categoría baja el total de la columna** (`2/3`, no `2/8`), o
  el porcentaje de ocupación mentiría sobre un inventario que no se ve.
- **Lleno no es una alarma, es la meta**: el dato de ocupación sube de
  intensidad, no de gravedad, y el rojo no aparece.
- **Al cambiar de tamaño de ventana se reancla en hoy** si hoy estaba visible.
  Pasar de 7 a 30 días dejando el ancla pegaría hoy al borde izquierdo.
- **Crear una reserva fuera de la ventana mueve la ventana hasta ella**: crear
  algo y no verlo aparecer deja dudando de si se guardó.

### El seed se coloca en huecos reales

Los bloqueos y las retenciones de prueba hacen falta en sitios concretos —uno
activo hoy para el punto rojo, otro cruzando el borde izquierdo para probar el
recorte— pero **no pueden ir en fechas fijas**: el seed de reservas ocupa las
unidades a su aire y un bloqueo encima de una reserva pintaría dos barras
superpuestas, que es justo lo que el calendario tiene que hacer imposible. Por
eso cada uno busca un hueco de verdad antes de colocarse. El test
`Dentro_de_una_fila_ninguna_barra_se_encima_con_otra` encontró esto con fechas
fijas y es la razón de que el seed funcione así.

**Cobertura de pruebas**: 39 tests. En `tests/AuraStay.Tests/Availability/`,
15 sobre la geometría de las medias celdas (incluido un barrido que comprueba
que ningún tramo, por largo que sea, pinta fuera de la ventana en 7, 14 o 30
días) y 24 sobre el servicio: la rejilla, el solape imposible dentro de una
fila, que una cancelada deje de ocupar, los límites de la ocupación, el filtro
por familia, los conflictos, y que crear y liberar un bloqueo deje el
calendario como estaba.


---

## Desviaciones respecto al SPEC (y por qué)

1. **`net10.0` en lugar de `net9.0`.** En esta máquina solo está instalado el SDK y el runtime
   **.NET 10.0.14/10.0.403**; no hay runtime de .NET 9, así que un proyecto `net9.0` compilaría
   pero no arrancaría. La documentación oficial del tema Vyzor para Blazor también pide .NET 10.
   Para volver a .NET 9 basta cambiar `<TargetFramework>` en los tres `.csproj` e instalar ese runtime.

2. **Nombres `AuraStay.*` en lugar de `Resort*`.** El SPEC usa `ResortPlatform.sln` / `Resort.Web`;
   se aplicó el requisito de marca (el nombre debe llevar *aura*) manteniendo la misma forma del árbol.
   El mapeo es directo: `Resort.Web` → `AuraStay.Web`, `Resort.Modules.Contracts` →
   `AuraStay.Modules.Contracts`, `Resort.Tests` → `AuraStay.Tests`.

3. **Las 4 pieles Penpot todavía no tienen carpeta.** El SPEC las lista como Minimal APIs públicas
   (`aura-cabanas`, `auralps-beach`, `aurea`, `coastal-almanac`) dentro del host único, pero el árbol
   no les asigna ubicación. Queda por decidir dónde viven sus endpoints.

4. **Son 17 vistas, no las "9 vistas operativas" del SPEC.** El SPEC pide podar Vyzor a 9 vistas
   pero **no las enumera**, así que el sidebar se fue construyendo por slice en
   `Services/MenuData.Service.cs`. Las nueve de las que hablaba el SPEC son, con toda
   probabilidad, el núcleo de Hospitalidad; las otras ocho salen de los módulos CMS, Eventos,
   Restaurante y Guardaequipaje, que el propio SPEC lista aparte.

5. **Las rutas van en inglés, aunque el SPEC las escriba en castellano.** El SPEC nombra rutas
   como `/modulos/equipaje/guardaequipaje`; la convención del repositorio
   ([`CLAUDE.md`](CLAUDE.md)) es que **todo identificador va en inglés** —rutas y nombres de
   fichero incluidos— y solo la prosa va en castellano. De ahí `/luggage/storage`.

---

## Personalización aplicada

**Color de marca.** El primario pasó del morado de Vyzor a un **teal oceánico
`rgb(15, 118, 110)`** (#0F766E), y el secundario del rosa a un **coral `rgb(182, 74, 49)`**
(#B64A31) para que no choque. Ambos en `wwwroot/assets/scss/_variables.scss`; todo el tema
deriva de `--primary-rgb`, así que es el único punto a tocar. Tras cambiarlo: `npm run vyzor`.
El teal da 5.4:1 de contraste con texto blanco encima (AA para texto pequeño en botones).

**La marca de cada negocio encima.** El teal es solo el valor por omisión. Cada
propiedad puede poner su color (`core.Properties.BrandColor`) y su logo en dos
formas (`core.PropertyLogos`), desde Configuración › Apariencia
(`Features/Configuration/Appearance/`):

- `App.razor` pinta `--primary-rgb` en el `<html>` desde el servidor, con
  `BrandingCache` (singleton, 5 minutos, se invalida al guardar), y
  pone de favicon el logo cuadrado.
- **Sin sesión** (login, portal, carta) se usa la única propiedad activa de la
  instalación (`BrandingCache.InstallationPropertyAsync`). Con dos o más, o si
  la lectura falla, queda el teal.
- El resto de la marca vive en `core.PropertyBrandSettings`:
  - textos de login, portal, ticket, QR y carta, Wi-Fi, mensajes rápidos,
    teléfonos y ancho del ticket;
  - `BrandingService.SaveAsync` lo guarda con el color, de una
    vez, validado por `BrandDefaults.Validate`.
- `StateService.retrieveFromLocalStorage` **ya no restaura el primario** que
  el panel de Vyzor guardaba por navegador: lo pisaba, y con un valor vacío lo
  borraba. El color es de la marca, no de cada equipo.
- `BrandingService` guarda con el permiso *Apariencia · editar* y deja la
  acción en la bitácora. El color se normaliza a `#RRGGBB`; uno poco legible
  se guarda igual, y `BrandRules.IsReadable`/`ReadableShade` (WCAG, 4.5:1
  contra blanco) le dan a la pantalla el aviso y una sugerencia.
- Las imágenes: PNG, JPEG o WebP por firma, **sin SVG**.
  - Los logos (`wide` y `square`), hasta 1 MB; la
    portada (`cover`), hasta 4 MB.
  - Viven en Cloudinary; `/branding/{propiedad}/logo/{forma}?v={subida}` redirige sin sesión,
    con caché pública de un día.
- **Los QR, de una sola pieza:** `BrandQr` (puro) y `BrandQrService`, sobre
  QRCoder, en SVG.
  - Con logo, corrección H, mínimo versión 4, logo cuadrado ≤ 20 % del lado
    sobre placa blanca.
  - Color del negocio solo en pantalla y a 7:1 del blanco. En térmica y
    grabado, negro y el logo a una tinta con un filtro SVG.
  - Los usan la carta, las placas, las etiquetas y los tickets, con
    `BrandQrCode.razor`.
  - Las pruebas los vuelven a leer con ZXing.Net (solo en el proyecto de
    pruebas), con ruido en el hueco del logo.

**Menú abierto por defecto.** `AppState.LayoutStyles` pasó de `"doublemenu"` a `"default-menu"`
(en `Services/StateService.cs`, tanto el valor inicial como el de `reset()`), y `App.razor` ya no
fija `data-toggled` en el `<html>`. En móvil (<992px) `NavMenu` lo cierra solo en el primer render.
`App.razor` ahora traduce `LayoutStyles` al valor que espera el CSS (`data-vertical-style`) con el
mismo mapeo que `StateService.layoutStylesFn`, para que el render SSR y el JS coincidan.

**Menú.** `Services/MenuData.Service.cs` refleja 1:1 los módulos y slices del SPEC, con iconos
Tabler (`ti ti-*`). Convención de `type`: `sub` = agrupador, `link` = vista ya construida,
`empty` = vista pendiente (se ve pero no navega, así nada da 404). Cada entrada ya lleva su `Path`
definitivo, así que **publicar una vista es cambiar su `type` de `"empty"` a `"link"`**.

Corregido en `NavMenu.razor`: el `<li>` de primer nivel solo recibía la clase `.slide` para los
tipos `link` y `sub`, no para `empty`/`external`, y sin ella el ítem perdía el padding del tema y
quedaba desalineado. Ahora usa la misma regla que `SubNavMenu.GetMenuItemClasses`.

Secciones del sidebar: `PRINCIPAL`, `HOSPITALITY`, `OPERACIÓN`, `MÓDULOS`. Ojo: **`OPERACIÓN`
(Pagos, Sincronización iCal, Reportes) sigue siendo parte del módulo Hospitality** — sus slices
viven en `Features/Hospitality/{Payments,IcalSync,Reporting}`. Es solo un subtítulo visual, porque
esos tres no cuelgan de ningún agrupador y si no quedaban sueltos bajo la cabecera de Hospitality.

**Logo.** «Techo», elegido por el usuario el 23 de diciembre de 2026: la «A» es también un techo y el
sol ocupa el lugar de su barra. SVG en `wwwroot/assets/images/brand-logos/`: `desktop-logo.svg`
(150×35) y `toggle-logo.svg` (36×36), sus variantes `-dark` y `favicon.svg`.

| | Techo | Sol | Letras |
|---|---|---|---|
| Fondo claro | `#0F766E` | `#E59A2F` | `#011A42` |
| Fondo oscuro | `#2CC4B3` | `#F4BD68` | `#FFFFFF` |

Las letras son Space Grotesk 600 **convertidas a trazos**, porque un SVG cargado desde un `<img>` no
puede usar la webfont del tema. Para cambiar el texto hay que volver a convertirlo. `favicon.svg`
cambia de color según el modo del navegador. Un negocio con logo propio ve el suyo.

## Notas sobre el tema Vyzor

- Los PNG originales del logo (`desktop-logo.png`, `toggle-logo.png` y variantes) siguen en la
  carpeta pero **ya no se usan**: venían vacíos (177B/143B), Spruko distribuye el template así.
  Se pueden borrar.
- El menú enseña solo lo que el perfil permite consultar. Hasta 20 pantallas es una cinta (barra inferior en el teléfono); con más, el sidebar. Ver [`docs/technical/common/modules.md`](docs/technical/common/modules.md#menú).
  Ese guard va en `Common/Modules/`.
- El `Switcher` (panel de personalización del tema) se monta desde `MainLayout.razor`
  y `CustomLayout.razor`; si no se quiere en producción, se quita de ahí y de `MainHeader.razor`.
- Las páginas de demo del starterkit (Counter, Weather, dashboard de ventas) se eliminaron.
  El menú conserva la estructura de ejemplo del template como referencia de cómo declarar
  ítems y submenús; se reemplazará al construir las 9 vistas operativas.
