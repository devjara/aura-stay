# AuraStay — Progreso

**Última actualización:** 1 de enero de 2027 · apartado 233, timbrar desde la pantalla.
**Base integrada:** `develop` hasta el PR #82: paquete de observaciones del apartado 200, salvo lo que sigue pendiente, y Facturación para México en modo de prueba. Nada a UAT ni a producción.
**Trabajo en curso:** `feature/invoicing-xml-fixes`, apartado 231, en el PR #83 a `develop`, y `feature/invoicing-signing`, apartados 232 y 233, que sale de ella y todavía no tiene PR. `frontendhandoff.md` contiene el relevo de frontend.
**Última validación registrada:** 3288 pruebas correctas en local (1 de enero de 2027), con el apartado 233.
**Dónde empezar:** los apartados 233, 232 y 231, «Para retomar el 1 de enero de 2027» del 230 y «Para continuar» del 198; después, apartado 194, **«Pendientes vigentes»** y **«Pendientes del usuario»**. Las listas «Para continuar» anteriores son históricas. Servidores, contenedores y decisiones técnicas: [`aurastayinfrastructure.md`](aurastayinfrastructure.md).

> **Nota de lectura:** las entregas de abajo, de «Última entrega de frontend»
> en adelante, son el historial de cabeceras anteriores. Para el estado actual
> vale la línea de arriba.

**Última entrega de frontend:** **Portal móvil del huésped** (apartado 52),
en `/guest/{UnitSlug}` y `/guest/{PropertySlug}/{UnitSlug}`, con `GuestLayout`,
acceso real, chat SQL, revocación y servicios compartidos temporalmente.

**Entrega de frontend anterior:** **Compras y costos de Insumos y almacén** (apartado 47),
con formas de pago, comparativo de costo, gasto por categoría y entradas que
actualizan existencias, costo e historial de compras en la misma operación mock.

**Entrega de frontend anterior:** **Insumos y almacén** (apartado 46),
en **Hospitality → Inventario**, ruta `/hospitality/supplies` y alias
`/hospitality/inventario/insumos`. Catálogo, mínimos, entradas/salidas y conteos
con historial inmutable sobre datos en memoria; sin integración con POS ni EF.

**Entrega de frontend anterior:** **Atención al huésped** (apartado 45),
con menú **Servicios → Atención al huésped**, ruta `/services/guest-care`
y alias solicitado `/modulos/atencion-huesped`. Inbox, pedidos mixtos,
PINs temporales, cargos a folio y tickets sobre memoria local en esa entrega;
chat y acceso conectados posteriormente en 50–51. Los cargos siguen pendientes.

**Entrega de frontend anterior:** **Red local y modo offline** (apartado 44),
en `/configuration/offline`, con alias `/configuracion/offline`. Simulador
interactivo, cola saliente, configuración LAN, disco y respaldos sobre un mock
por página. Las rutas inglesas del menú de Configuración ya son reconocidas
por Notificaciones, Dispositivos y Usuarios y roles. Sin persistencia ni
integraciones reales para esta vista nueva.

**Lectura del historial:** los apartados 35–40 documentan la entrega y conexión
de las cuatro vistas anteriores; los apartados 41–43 fijan los controles
compartidos actuales. Los recuentos y pendientes de apartados antiguos son
históricos y deben contrastarse con los posteriores antes de iniciar trabajo.

**Última integración con SQL de las cuatro vistas anteriores:** **las cuatro pantallas de Codex dejan de vivir en
memoria**: Objetos perdidos (36), Notificaciones (37), Dispositivos (38) y
Usuarios y roles (39). Migraciones octava a undécima.
- Los webhooks se envían de verdad, firmados con HMAC y con bloqueo de destinos
  internos. El correo se encola pero no hay emisor.
- Dispositivos gestiona `ops.LuggageTags`, el mismo inventario del
  guardaequipaje, sin crear otro.
- **Por primera vez hay autorización por módulo**: cada pantalla pide su
  permiso al servidor.
- **Las cuatro probadas pulsando en el navegador** (apartado 40). n8n y el portal
  del huésped al que apuntan las placas QR se quedan pendientes a propósito:
  todavía no hay n8n.

**Entrega de frontend anterior:** cuatro vistas nuevas completas contra mocks locales:
**Objetos perdidos, Notificaciones y webhooks, Dispositivos y hardware IoT,
y Usuarios y roles**. Menú habilitado, rutas compatibles, formularios,
simuladores y pruebas de interacción; **todavía sin conexión a persistencia,
Identity ni hardware real**. El apartado 35 deja los contratos y el punto de
partida para Claude. Codex no hizo el commit; lo hizo Claude el 1 de
diciembre, tras revisar la entrega y volver a pasar la suite.

**Última integración con persistencia:** el **guardaequipaje deja de vivir en memoria**.
Entra `LuggageService` sobre `AppDbContext` y la semilla —3 bodegas, 40 tags,
5 folios—, y `LuggageMockService` pasa a ser solo fuente de la semilla, como
`BookingMockService`. Un resguardo nuevo ya sobrevive al recargado, probado
pulsando (apartado 34). Antes, la **séptima migración** había creado el
esquema `ops` con sus cuatro tablas, y el **README** dejó de decir que el
repositorio «contiene solo la estructura» para listar las 17 vistas con su
origen de datos (apartado 33). Antes entró **Guardaequipaje NFC/QR**, la primera vista que no
tenía ninguna tabla debajo, con resguardo pieza por pieza, pool de 40 tags
reutilizables y entrega verificada anti-olvidos (apartado 32), y los **trece
buscadores del panel** pasaron a filtrar al teclear con un freno de 350 ms y
un `SearchField` compartido (apartado 31).
**Entrega al repositorio:** integración en `main` y creación de `develop` desde
la misma versión, en [devjara/aura-stay](https://github.com/devjara/aura-stay).
La revisión y validación de esa entrega se documentan en el apartado 28; el
trabajo del apartado 29 sale sobre `develop`.

Bitácora por sesiones, en el orden en que se hizo cada cosa. Para el detalle
técnico de cada pieza, el [`README.md`](README.md) es la referencia; esto es la
bitácora: qué se hizo, qué se decidió y por qué, y qué quedó pendiente.

> **Revisado el 26 de noviembre de 2026** contra el repositorio: build y tests
> reproducidos, cada decisión descrita comprobada en el código, y corregidos
> tres datos desfasados —el commit de cierre, el número de entradas de menú
> inertes y la supuesta centralización de la cultura monetaria— más cuatro
> hallazgos que no estaban anotados.
>
> **Corregido el 27 de noviembre de 2026**, esta vez porque el trabajo del día
> desmintió lo escrito: «`core.Addons` no guarda cómo se cobra» era falso —la
> columna estaba desde la migración inicial— y los dos ajustes que figuraban
> como hardcodeados a la espera de otros módulos ya no lo están. Apartados 17 y
> 18.
>
> **Revisado el 28 de noviembre de 2026**, segunda pasada del día: la cabecera
> se había quedado en la sesión del 27 —505 tests, 16 commits, tabla de
> sesiones hasta el apartado 18— mientras el cuerpo ya tenía los apartados 19
> al 24. Corregido contra el repositorio, y anotadas dos cosas que el
> documento no registraba: que ya existen **dos tipos llamados `Unit`** y que
> el consejo de mover `Unit` y `Money` «antes del mapeo de base» se quedó sin
> plazo, porque el mapeo ya va por diez vistas y cinco migraciones.

| Sesión | Secciones | Commit al cierre |
|---|---|---|
| 24 de noviembre de 2026 | 1 – 7 | `92c6cf2` |
| 25 de noviembre de 2026 | 8 – 9 | `e6e301d` |
| 26 de noviembre de 2026 | 10 – 16 | `8969d74` |
| 27 de noviembre de 2026 | 17 – 18 | `cb48b1e` |
| 28 de noviembre de 2026 | 19 – 24 | `ddba3e9` |
| 28 de noviembre de 2026 (tarde) | 25 | — |
| 28 de noviembre de 2026 (continuación) | 26 · Lista de invitados | Ya registrada en esta bitácora |
| 28 de noviembre de 2026 (corrección del flujo) | 27 · Invitaciones por WhatsApp y reversión del importador | Cambios pendientes en Git |
| 30 de noviembre de 2026 | 28 · Revisión y entrega al repositorio remoto | Integración en `main`; `develop` parte de esa versión |
| 30 de noviembre de 2026 (tarde) | 29 · Invitados en dos clases y Restaurantes y menús | `9659181`, sobre `develop` |
| 30 de noviembre de 2026 (cierre) | 30 · Reservas de mesa; módulo Restaurante completo | Sobre `develop` |
| 30 de noviembre de 2026 (noche) | 31 · Buscadores con freno en las trece barras · 32 · Guardaequipaje NFC/QR | Sobre `develop` |
| 30 de noviembre de 2026 (madrugada) | 33 · Las tablas del guardaequipaje (esquema `ops`, séptima migración) y el README puesto al día · 34 · El guardaequipaje deja de vivir en memoria | Sobre `develop` |
| 30 de noviembre de 2026 (noche, continuación con Codex) | 35 · Frontend de Objetos perdidos, Notificaciones, Dispositivos y Usuarios y roles; contratos para integrar | Sobre `develop`; commit de Claude el 1 de diciembre |
| 1 de diciembre de 2026 | 36 · Objetos perdidos contra SQL (octava migración) · 37 · Notificaciones y webhooks contra SQL y n8n (novena) · 38 · Dispositivos contra SQL, sobre el inventario de tags del guardaequipaje (décima) · 39 · Usuarios y roles sobre `auth.Users`, con autorización por módulo (undécima) | Sobre `develop` |
| 1 de diciembre de 2026 (continuación) | 40–43 · Pruebas de navegador, paginación y acciones compartidas · 44 · Red local y offline contra mock; rutas inglesas de Configuración · 45 · Atención al huésped y menú Servicios · 46 · Insumos y almacén | Sobre `develop` |
| 1 de diciembre de 2026 (noche) | 47 · Compras de Insumos · 48 · Traspaso · 49 · Insumos en SQL · 50–51 · Chat en SQL, filtros y cifrado · 52 · Portal móvil · 53 · Revisión y subida | `fe5d594`, `1718ab6` |
| 2 de diciembre de 2026 | 54 · Campana con avisos reales · 55 · Salidas del chat y cierre de PINs · Cierre frontend | Sin commit propio; entra en `aad745e` |
| 3 de diciembre de 2026 | 56 · Pedidos en SQL, cargo al folio y campana sin conflictos · 57 · Pendientes por mano | `aad745e`, `f3d9802` |
| 3 de diciembre de 2026 (tarde) | 58 · SQL Server en las pruebas, cortes de caja, conteo físico, anulación de entregas y aviso al pedido exacto | `75a7eee` |
| 3 de diciembre de 2026 (noche) | 59 · El alta cotiza con las reglas de tarifa · Reportes sin choques de contexto · Pestañas, metas y gráficas de Codex | `84e0b18` |
| 3 de diciembre de 2026 (noche) | 60 · Metas del personal en SQL: asignadas por gerencia, con permisos en el servidor | `99655f3` |
| 3 de diciembre de 2026 (noche) | 61 · Descuento por estancia larga en la propiedad · Disponibilidad y Bloqueos manuales en SQL | `2b83d37` |
| 3 de diciembre de 2026 (cierre) | 62 · Calendario mensual y filtros de Codex en Disponibilidad · Pendientes de backend para el 4 | `fd6a81a`, `a60be1f` |
| 4 de diciembre de 2026 | 63 · Error tipado de cotización vieja · Tarifas cotiza con el motor del alta | `0a9808b` |
| 4 de diciembre de 2026 | 64 · Restaurante en SQL (carta, mesas, catálogo del huésped) · mocks que solo siembran fuera del contenedor | `290383e` |
| 4 de diciembre de 2026 (tarde) | 65 · Catálogo propio de servicios · PDF de la carta | Ver `git log` |
| 4 de diciembre de 2026 (noche) | 66 · iCal de verdad: ruta de exportación, importación con Ical.Net, sincronización automática | Ver `git log` |
| 5 de diciembre de 2026 | 68 · Revisión del plan de Offline · la pantalla se reduce a lo que se garantiza | Ver `git log` |
| 5 de diciembre de 2026 (tarde) | 69 · Se retira la pantalla de modo offline · ambientes dev y UAT · `--setup` | Ver `git log` |
| 5 de diciembre de 2026 (tarde) | 70 · La marca del negocio, backend: color y logos | Ver `git log` |
| 5 de diciembre de 2026 (cierre) | 71 · Centro de Marca V1 de Codex · todo personalizable · reparto y pendientes del 6 | `fa3e799`, `93ceac1`, `e65aaba`, `9ff4411` |
| 6 de diciembre de 2026 | 72 · Centro de Marca en SQL · login con la marca de la instalación · una sola pieza de QR con la marca | Ver `git log` |
| 6 de diciembre de 2026 | 73 · Integración de Codex: Centro de Marca, archivos, QR, login, portal y comprobantes · 1543/1543 pruebas | `a8bb9c3`, `a727f14` |
| 6 de diciembre de 2026 (tarde y noche) | 74 · CI/CD en GitHub Actions · dev y UAT como servicios · cherry-pick a `uat` · `docs/` ordenada · solo `<summary>` en el código · 1543/1543 pruebas | PR #1, #2 y la guía del flujo |
| 7 de diciembre de 2026 | 75 · Correcciones operativas de frontend y servicio (Codex) | PR #4 |
| 8 de diciembre de 2026 | 76 · Revisión de las correcciones de Codex · 1624/1624 pruebas | PR #4, desplegada en dev |
| 8 de diciembre de 2026 (tarde y noche) | 77 · CMS pasos 1 a 5 · imágenes en Cloudinary · limpieza de offline, datos demo y mocks · 1651/1651 pruebas | `9798ad5`, PR #5 |
| 9 de diciembre de 2026 | 78 · Front de Penpot · sin semilla ni mocks en la app · webhook con la propiedad real · 1670/1670 pruebas | `8915ef3`, PR #6, en dev como `0.2.0-dev.35` |
| 9 de diciembre de 2026 (tarde) | 79 · Backend del panel de inicio · 1676/1676 pruebas | `feature/dashboard-backend` |
| 9 de diciembre de 2026 (noche) | 80 · Panel de inicio con las tablas de la casa y bloques de dirección · 1703/1703 pruebas | `feature/dashboard-backend` |
| 10 de diciembre de 2026 | 81 · Tarjetas por sección · atención por gravedad · cartera por cobrar · panel en cero · 1717/1717 pruebas | PR #7 a `develop` |
| 10 de diciembre de 2026 (tarde) | 82 · Vista Reservas y detalle de la unidad, fase 1 · 1735/1735 pruebas | PR #8, fusionada |
| 10 de diciembre de 2026 (tarde) | 83 · Vista Restaurante y detalle de la mesa, fase 2 · 1747/1747 pruebas | PR #9, fusionada |
| 10 de diciembre de 2026 (noche) | 84 · Pulseras por huésped, fase 3 (migración `WristbandAssignments`) · relevo de frontend · maqueta base documentada · 1760/1760 pruebas | PR #10, abierta |
| 11 de diciembre de 2026 | 85 · Análisis de la bitácora del 10 · cuenta y propina para la fase 4 · Guardaequipaje con la pulsera de la estancia · 1761/1761 pruebas | PR #10 |
| 11 de diciembre de 2026 (continuación) | 86 – 90 · Fase 4: servicio de mesa, cuentas y propinas | PR #11 |
| 12 de diciembre de 2026 | 91 – 92 · Cierre de la semana y relevo de frontend | Entra con el PR #12 |
| 14 de diciembre de 2026 | 93 – 96 · Rediseño de Codex · correo por Resend · perfiles y seguridad de cobros | PR #12 a #14 |
| 15 de diciembre de 2026 | 97 – 128 · Controles de caja · rediseño de tarjetas y modales · un contexto por operación (el 125 está repetido: uno de Codex y otro de Claude) | PR #15 y #16; el resto entra el 16 |
| 16 de diciembre de 2026 | 129 – 143 · La regla del contexto se vigila sola · tarjetas de indicadores v3 | PR #17 a #22 |
| 17 de diciembre de 2026 | 144 – 153 · Modales de alta en ocho módulos | PR #23, del día 22 |
| 22 de diciembre de 2026 | 154 – 158 · Servicio, Propinas y Agenda con sus maquetas | PR #23 y #24 |
| 23 de diciembre de 2026 | 159 – 165 · Toasts, vistas vacías, skeletons, logotipo y menú por permisos | Hasta el PR #29 |
| 25 de diciembre de 2026 | 166 · Menú homologado, «Mi actividad» y ficha por actividad | PR #30, del día 26 |
| 26 de diciembre de 2026 | 167 – 181 · Categorías, excepciones, sin dobles cobros, nomenclatura, Apariencia y correos al huésped | PR #30 a #42; el 181 entra con el #43 |
| 27 de diciembre de 2026 | 182 – 193 · Cabañas, Docker, eventos a n8n, Solicitudes de eventos, Oportunidades y «Tu zona» · 2600 pruebas | PR #43 a #52 |
| 28 de diciembre de 2026 | 194 · Bitácora al día y pendientes en una sola lista · 195 · Resumen del día y noches vacías hacia n8n · 196 · n8n conectado, validación de webhooks e historial de envíos · 197 · Buzón de pruebas y diseño nuevo de los correos al huésped · 2653 pruebas | PR #53 y #54; el 197, integrado el día 29 desde `feature/test-inbox` |
| 29 de diciembre de 2026 | 198 – 212 · Avisos hacia n8n, limpieza de cabañas, Caja y Reportes, Restaurante y Servicio, solicitudes de eventos, avisos de cocina, responsables y participantes · 2847 pruebas | PR #55 (apartado 197) a #65; el 212 entra con el #66 |
| 30 de diciembre de 2026 | 213 – 220 · Formularios homologados, mesas ilustradas, portal del huésped, reservar mesa y Facturación para México en modo de prueba · 3033 pruebas | PR #66 a #74, fusionadas |
| 31 de diciembre de 2026 | 221 · Contratos de la DLL de facturación · 3041 pruebas | PR #75 |
| 31 de diciembre de 2026 | 222 · Impuestos con base y tasa · 3046 pruebas | PR #76 |
| 31 de diciembre de 2026 | 223 – 225 · Forma y método de pago, el cliente pide su factura, y vista previa con PDF personalizado · 3119 pruebas | PR #77 a #79 |
| 31 de diciembre de 2026 | 226 – 228 · Pruebas con los sellos del SAT, tarjeta del sello y pestaña Impuestos · 3145 pruebas | PR #80 y #81 |
| 31 de diciembre de 2026 | 229 – 230 · Ver y descargar cada factura, y plan para timbrar en pruebas · 3222 pruebas | PR #82 |
| 1 de enero de 2027 | 231 · El XML corregido · 3238 pruebas | PR #83 |
| 1 de enero de 2027 | 232 · La firma de la factura · 3271 pruebas | `feature/invoicing-signing` |

---

## 1. Andamiaje del proyecto

Se levantó la solución a partir del template **Vyzor** (Bootstrap 5.3, Spruko)
siguiendo la estructura que fija [`SPEC.md`](SPEC.md): Vertical Slice
Architecture sobre un monolito modular.

- Solución de 3 proyectos: `AuraStay.Web`, `AuraStay.Modules.Contracts`,
  `AuraStay.Tests`.
- Árbol completo de `Common/` y `Features/` con `.gitkeep`, para que la forma
  del proyecto esté a la vista desde el primer día aunque las carpetas estén
  vacías.
- Paquetes del stack referenciados: EF Core SQL Server, MediatR,
  FluentValidation, xUnit, Testcontainers.
- Se eliminaron las páginas de demo del starterkit (Counter, Weather, el
  dashboard de ventas).

**Desviación conocida:** el SPEC pide .NET 9 y la máquina solo tiene el SDK
**.NET 10** (10.0.403), así que el proyecto va en `net10.0`. No afecta a nada
de lo escrito hasta ahora.

## 2. Identidad y navegación

- Color de marca cambiado a un **teal** acorde con un producto de reservas.
- Logo de AuraStay en lugar del recuadro gris del template (provisional,
  hecho a medida).
- Menú reorganizado en `Services/MenuData.Service.cs`: Hospitality abierto por
  defecto, y Pagos / Sincronización iCal / Reportes agrupados bajo
  **Operación**, porque no pertenecen a Hospitality y mezclarlos confundía la
  jerarquía. Se corrigió además su alineación, que no cuadraba con el resto.

Las entradas de menú de las vistas que aún no existen quedan como `type:
"empty"` (visibles pero inertes) y se pasan a `"link"` al implementarlas.
Al cierre del 25 de noviembre están activas **Reservas**,
**Disponibilidad**, **Bloqueos manuales** y **Reglas de tarifa**; las otras
**15** siguen inertes: 8 de Hospitality y 7 de los demás módulos.

## 3. Vista de Reservaciones — `/hospitality/bookings`

Solo vista y datos mock, como se pidió. `Features/Hospitality/Bookings/`:

| Pieza | Qué hace |
|---|---|
| `Bookings.razor` | Página; único punto que habla con el store |
| `BookingKpiRow` · `BookingFilterBar` · `BookingTable` | Presentacionales, avisan hacia arriba con `EventCallback` |
| `BookingDetailPanel` | Panel lateral: huésped, estancia, desglose, pagos, transiciones |
| `NewBookingModal` | Alta con cotización en vivo |
| `BookingMockService` | Datos en memoria, firma ya `async` para que pasar a EF Core no toque los componentes |

El store es **Scoped** (una copia por circuito, la demo de un usuario no se
filtra a otra sesión) y la semilla es fija, así que todos arrancan viendo lo
mismo.

### El seed estaba roto y lo encontraron los tests

Los primeros datos salían con 8 de 8 reservas del mismo canal y solo 13 al
mes. En vez de adivinar, se escribieron tests sobre el seed, que señalaron la
causa: el muestreo por rechazo era demasiado disperso y los sorteos del canal
estaban correlacionados. Se sustituyó por **ocupación secuencial por unidad**
y un **ciclo fijo de canales**. Resultado: 45 reservas al mes y los 4 orígenes
presentes.

## 4. Animación, grupos y calendario del tema

Tres encargos que cambiaron bastante el resultado:

**Animación suave al abrir el detalle.** El problema real es que Blazor mete
el nodo en el DOM ya con `.show`, y una transición CSS necesita un estado de
partida *pintado*. Se escribió `Common/Ui/OverlayAnimator.cs`, que secuencia
cuatro fases (`Hidden → Entering → Open → Leaving`) respetando la semántica
`showing`/`show`/`hiding` de Bootstrap. El panel se dibuja desde una copia
interna y no desde el parámetro, porque al cerrar hay que seguir mostrando el
contenido hasta que termine de salir.

Se hace **sin tocar el JS de Bootstrap**: su offcanvas mueve nodos y añade
backdrops por su cuenta, y eso pelea con el diffing de Blazor. Todo se
controla con clases desde C#.

**Familias y grupos.** Se añadió `BookingGuest` y la lista de acompañantes a
la reserva, con aviso de cuántos nombres faltan por capturar. La ocupación que
manda para tarifa y capacidad sigue siendo adultos + niños; los nombres se
capturan cuando se tienen.

**Calendario del tema.** Se descubrió que **FlatpickrBlazor ya estaba
referenciado y cargado** en el proyecto, así que no hacía falta nada nuevo: se
sustituyó el selector de fechas nativo del navegador por el del tema, en modo
rango y en español.

## 5. Saneado global de entradas

`Common/Input/` + `Common/Validation/` + `Common/Ui/Forms/`. Dos capas que
hacen cosas distintas a propósito:

| Capa | Para qué |
|---|---|
| `InputSanitizer.cs` (servidor) | **La autoridad.** Corre en cada ida y vuelta y antes de persistir |
| `wwwroot/js/input-guard.js` (navegador) | Solo comodidad: filtra al teclear, conservando la posición del cursor |

El guardia de JS no es seguridad —se puede desactivar el JS o mandar la
petición a mano—, así que el servidor vuelve a limpiar siempre. Se comprobó
pegando `+52 55 1234 5678` por asignación directa al DOM, saltándose el filtro
de tecleo: el servidor lo reescribió igual.

Campos listos para usar, todos heredando de `InputBase<string?>` para entrar
en `EditForm` con `@bind-Value` y `ValidationMessage`: `TextField`,
`EmailField`, `CodeField`, `TextAreaField`, `PhoneField`, `PhoneInput`.

El saneado **no quita HTML**: Blazor ya escapa al renderizar, y hacerlo aquí
mutilaría textos legítimos (`5 < 10`). Lo que sí se va son los caracteres de
control y los invisibles.

## 6. Correo estricto y teléfonos con país

Dos problemas reportados sobre lo anterior:

**El correo aceptaba basura.** `$%^$&^%&%^&$%#$%@#$@#$...` entraba tal cual: el
filtro de JS solo quitaba espacios y el de C# solo invisibles y controles.
Ahora ambos son **lista blanca** (letras, dígitos, `.` `_` `-` `+` y **una**
`@`), y el validador **rechaza lo que habría que sanear** en vez de arreglarlo
en silencio: `ana$ruiz@x.com` y `ana@@x.com` avisan. Lo único que se perdona
callando son las mayúsculas. Verificado tecleando el string exacto: queda en
`@8` y el campo se marca inválido.

**Faltaba el código de país.** Un hotel recibe extranjeros, así que el número
no podía estar clavado a 10 dígitos mexicanos. Se creó
`Common/Input/PhoneCountries.cs` con 21 mercados más un comodín, cada uno con
su lada, su rango de dígitos y su agrupación. El modelo guarda el número
nacional pelado y el ISO aparte, de modo que el mismo dato sirve para la
tabla, para `tel:` y para WhatsApp sin adivinar dónde acaba la lada.

> **México lleva dos agrupaciones** porque de verdad las tiene: `2-4-4` para
> CDMX (55/56), Monterrey (81) y Guadalajara (33), y `3-3-4` para el resto. Se
> descubrió al ver la tabla en el navegador: con un solo patrón salía
> `+52 24 0002 8511`, partido donde no toca.

Se aplicó además el saneado a los formularios que faltaban: buscador de
filtros, nombre de acompañante, notas, y topes `min`/`max` en los campos
numéricos (que ya validaban en servidor, pero no lo decían en el HTML).

## 7. Vista de Disponibilidad — `/hospitality/availability`

Calendario maestro tipo **tape chart**. `Features/Hospitality/Availability/`:
página, barra de control temporal, tira de leyenda, la rejilla, el modal de
bloqueo y su servicio.

**Reutiliza, no duplica.** El panel de detalle y el modal de alta son los
mismos del slice de Reservaciones: es la misma reserva, así que debe abrirse
igual desde los dos sitios. Y `AvailabilityMockService` **no guarda reservas**:
se las pide a `BookingMockService`, que es su dueño. Con dos copias, un
check-in hecho desde el panel no se vería en el calendario y nadie sabría cuál
de las dos miente.

### Medias celdas

El detalle que hace legible un tape chart de hotel: una barra **empieza a
mitad del día de entrada y acaba a mitad del día de salida**, de modo que quien
sale el 14 y quien entra el 14 conviven en la misma columna sin encimarse. La
aritmética vive en `TapeSegment.Place`, fuera del marcado, para poder probarla
sin navegador. Comprobado en el DOM: una barra de una noche cae en
`offset 3.5`, `ancho 1.0` columnas exactas.

El mismo criterio gobierna los conflictos (`[a,b)` choca con `[c,d)` si
`a<d && c<b`), así que entrar el día que otro sale **no** es conflicto. Si las
dos reglas no coincidieran, el calendario enseñaría huecos que el servidor
rechaza.

### El arrastre va en JS

`wwwroot/js/tape-chart.js` recoge el gesto y .NET se entera una sola vez, al
soltar, con el rango ya resuelto. Con `@onmouseenter` por celda serían 240
handlers y una ida y vuelta por el circuito en cada movimiento del ratón. El
servidor sigue decidiendo —comprueba conflictos y abre el popover—; el JS solo
pinta.

### Lo que se ve

| Color | Qué es |
|---|---|
| Teal | Web Directa |
| Azul | Booking (iCal) |
| Rosa | Airbnb (iCal) |
| Gris con rayado diagonal | Bloqueo manual |
| Ámbar punteado | Checkout en proceso (retención de 15 min del motor web) |

Columna de unidades y encabezado en `sticky`; columnas que llenan la tarjeta
cuando sobra ancho y hacen scroll cuando no cabe; punto rojo de mantenimiento
deducido de los bloqueos activos hoy; micro-dato de ocupación por día.

---

## 8. Vista de Bloqueos manuales — `/hospitality/manual-blocks`
_Sesión del 25 de noviembre_

La cara de tabla de lo que el tape chart enseña en forma de cinta.
`Features/Hospitality/ManualBlocks/`: página, tira de KPIs, barra de filtros,
tabla, dos badges y el servicio de lectura.

| Pieza | Qué hace |
|---|---|
| `ManualBlocks.razor` | Página; único punto que habla con el servicio |
| `ManualBlockKpiRow` | Unidades bloqueadas hoy · programados a 30 días · noches fuera de venta del mes · en mantenimiento |
| `ManualBlockFilterBar` | Buscador, alcance temporal, motivo, unidad y limpiar |
| `ManualBlockTable` | Unidad, motivo, periodo, notas, OTAs, autor y acciones |
| `ManualBlockKindBadge` · `ManualBlockPhasePill` | Badges semánticos, para que tabla y avisos no dupliquen markup |
| `ManualBlockMockService` | Filtro, orden y KPIs. **No guarda nada** |

**El dueño de los bloqueos sigue siendo `AvailabilityMockService`**, igual que
el de las reservas es `BookingMockService`. El servicio nuevo filtra, ordena y
mide, y delega cada mutación. Con dos copias, liberar un bloqueo desde la lista
no se vería en la cinta y nadie sabría cuál de las dos miente.

### El modelo creció para que la pantalla tuviera algo que enseñar

`BlockKind` pasó de 3 motivos a 6: se añadieron **Limpieza profunda**,
**Evento privado** y **Cierre de temporada**, que son los que pedía el diseño.
Los valores numéricos de los tres originales se dejaron quietos para que el día
de la migración no haya que reinterpretar datos ya guardados.

> **Corregido el 26 de noviembre:** ese cuidado resultó innecesario. El modelo
> relacional ([`staydatabase.md`](staydatabase.md)) persiste los enums **como
> cadena** (`HasConversion<string>()`), así que renumerar un enum en C# no
> reinterpreta nada. Lo que no se puede romper son las cadenas del mapa
> canónico de la sección 9 de ese documento, donde `BlockKind` son los seis
> motivos: `maintenance`, `deep_clean`, `owner_use`, `internal`,
> `private_event`, `seasonal_close`.

`ManualBlock` ganó cuatro cosas:

- `CreatedBy` — recepción pregunta quién lo puso antes que nada.
- `ExportToIcal` — decisión **por bloqueo**, no ajuste global: una unidad en
  obra tampoco se vende por Booking, pero una cortesía interna sí que debe
  seguir ofreciéndose en las OTAs. Publicarla regalaría disponibilidad que
  existe.
- `Phase(today)` — se deduce, no se guarda. Guardarla obligaría a recorrer la
  tabla cada medianoche para pasar los *Próximo* a *En curso*, y una fase
  guardada mal miente hasta que alguien la toca.
- `NightsWithin(from, to)` — noches recortadas a una ventana, que es lo que
  necesita el KPI del mes.

### Liberar hace dos cosas distintas, y eso no estaba en el diseño

El diseño decía «quita o acorta el bloqueo a hoy». Son dos operaciones y la
que toca depende de la fase:

| Fase | Qué pasa | Por qué |
|---|---|---|
| No ha empezado | Se borra | Nunca quitó nada de venta; un bloqueo de cero noches es basura en la tabla |
| En curso | Se **acorta**: `To = hoy` | Esas noches estuvieron fuera de venta de verdad y el KPI de inventario perdido tiene que seguir contándolas. Borrarlas falsearía la cifra que usa gerencia |
| Finalizado | Se borra, y el botón dice **Quitar** | No hay nada que devolver a la venta; lo que se pide es quitar el registro |

Con `To` exclusivo, `To = hoy` deja la unidad vendible **esa misma noche**, que
es lo que pide recepción cuando la obra acaba antes de lo previsto.

### El alta en lote es todo o nada

Una fumigación de cuatro cabañas en la que entran tres y falla una deja la
cuarta vendiéndose sin que nadie se dé cuenta. Por eso se comprueban todas
antes de escribir ninguna, y los conflictos vuelven con el nombre de la unidad
delante: con varias seleccionadas, `AUR-2026-0087 del 27 al 29` no dice en cuál
está el problema.

La regla vive en el servicio dueño (`CreateBlocksAsync`) y no en la pantalla,
porque el calendario también crea bloqueos y tiene que aceptar lo mismo.

### El modal es el del calendario, extendido

No se clonó. `QuickBlockModal` ganó tres cosas y ahora sirve a las dos
pantallas en alta y en edición:

- **Alcance** *Una unidad | Varias unidades*, con lista de casillas y scroll
  propio: sin tope de alto, un hotel de treinta unidades estira el modal hasta
  sacar el botón de guardar fuera de la pantalla.
- **Switch de iCal**, encendido por defecto, con el texto de abajo cambiando
  para decir qué implica cada posición.
- **Modo edición**: la unidad queda fija. Mover un bloqueo de unidad es liberar
  una y bloquear otra, y quien lo haga debería ver antes los conflictos de la
  destino.

El botón de guardar queda **deshabilitado mientras haya conflictos**: pintar el
aviso y dejar el botón activo invita a reintentar lo mismo, y el servicio lo
rechazaría igual. Cualquier cambio en fechas o unidades los limpia.

Editar obligó a un parámetro nuevo en `FindConflictsAsync`: `ignoreBlockId`. Un
bloqueo siempre solapa consigo mismo, y sin excluirlo no se podría alargar un
día una obra ya registrada, que es exactamente lo que pasa cuando el técnico
dice que necesita una jornada más.

### Lo que se ve

Badges suaves por motivo: ámbar mantenimiento, azul limpieza, morado uso del
dueño, teal evento privado, gris cierre e interno. **En la cinta no**: ahí
todos los bloqueos siguen en el mismo gris rayado, porque lo que el ojo tiene
que distinguir en un tape chart es «esto no es una reserva», no de qué tipo es.
Seis colores más la volverían ilegible.

---

## 9. Vista de Reglas de tarifa — `/hospitality/rate-rules`
_Sesión del 25 de noviembre_

`Features/Hospitality/RateRules/`: página, KPIs, filtros, tabla, chips de día,
pill de prioridad, modal y servicio. Es el primer slice que **no reutiliza el
modal de otra pantalla**: una regla no se parece a un bloqueo en nada salvo en
tener fechas.

| Pieza | Qué hace |
|---|---|
| `RateRules.razor` | Página; único punto que habla con el servicio |
| `RateRuleKpiRow` | Activas · vigentes hoy · próxima temporada · unidades cubiertas |
| `RateRuleFilterBar` | Buscador, unidad, estado (5) y días (4) |
| `RateRuleTable` | Las 8 columnas, switch en fila y borrado en dos pasos |
| `RateRuleDayChips` | Los 7 días; en la tabla son datos, en el modal son controles |
| `RateRulePriorityPill` | P1 / P5 / P10 con color por escalón |
| `RateRuleModal` | Alta en lote, edición y duplicado, con aviso de traslape |
| `RateRuleMockService` | **Dueño** de las reglas: las guarda, las resuelve y las mide |

### `Through` en vez de `To`, y es lo más importante del slice

La vigencia de una regla es **inclusiva por los dos extremos**. En reservas y
bloqueos el extremo final es exclusivo porque marca una salida: quien se va el
12 no durmió el 12. Una temporada no es una estancia: «del 18 de diciembre al 5
de enero» incluye la noche del 5, y así lo dicta gerencia y así se lee en la
tabla.

Mantener el nombre `To` con el otro significado habría sido la forma más rápida
de cobrar una noche de más o de menos sin que nadie lo notara, así que el
segundo extremo se llama `Through`. El nombre distinto obliga a pensar en el
punto de uso, que es justo lo que hace falta cuando los dos convenios conviven
en el mismo dominio. El formulario además lo dice en voz alta: «las dos fechas
están incluidas».

### Quién gana un traslape

`Resolve(unidad, noche)` contesta la pregunta que da sentido a la pantalla:
**mayor prioridad** y, a igual prioridad, **la más reciente**.

El desempate por fecha de alta no es un adorno. Sin él, dos reglas iguales
dejarían el precio a merced del orden de la lista, que cambia al editar
cualquiera de las dos: el mismo hotel cobraría distinto antes y después de
corregir una errata. Que gane la última registrada coincide además con la
intención de quien la añade.

Por eso `CreatedOn` **no se refresca al editar**: hacerlo daría ventaja a una
regla solo por haberla retocado.

### El aviso de traslape no bloquea, y dice quién gana

A diferencia del modal de bloqueos, aquí el cruce no impide guardar: dos
temporadas que se pisan son normales y la prioridad existe para eso. Lo
contrario obligaría a borrar la regla de fin de semana para poder poner un
festivo encima.

Lo que sí hace falta es que quien guarda sepa qué se va a cobrar, así que el
aviso trae el veredicto redactado: *«Fin de Semana» (P5) · 3 noches compartidas
· con P10, esta regla tendrá preferencia.* Ámbar cuando la regla que se edita
**pierde** —lo que acaba de configurar no se notará— y azul cuando gana.

El veredicto lo calcula el servicio con **la misma comparación** que resuelve
el precio. Si lo redactara la página, el aviso y el cobro podrían discrepar, y
el aviso es exactamente lo que la gente usa para decidir qué prioridad poner.
Hay un test que ata las dos cosas.

### El traslape mira días, no solo fechas

Dos reglas se pisan si los rangos se cruzan **y** las máscaras de días
comparten algún bit. Comparar solo fechas daría un falso positivo diario entre
una regla de viernes a domingo y otra de lunes a jueves sobre el mismo
trimestre, y un aviso que salta siempre deja de leerse: entonces el traslape
que sí importa pasa desapercibido.

Los dos atajos del formulario llevan el rango en el nombre
(`FridayToSunday`, `MondayToThursday`) en vez de llamarse «fin de semana» y
«entre semana»: dónde empieza el fin de semana cambia por hotel, y el motor de
precios de la demo encarece viernes y sábado pero no domingo.

### Decisiones menores que cambian el uso

- **Chips en vez de texto.** Siete cuadros `L M X J V S D` se escanean
  comparando filas; «viernes, sábado y domingo» hay que leerlo. El mismo
  componente sirve de dato en la tabla y de control en el modal, así que las
  dos no pueden pintar semanas distintas.
- **Borrado en dos pasos en la propia fila.** El diseño pedía un botón suelto,
  pero eliminar una temporada de un clic al lado de «duplicar» es un error de
  un píxel de distancia y no hay deshacer. Un overlay sería demasiado.
- **Al borrar se dice qué queda cobrando**: «esas noches pasan a "Fin de
  Semana" (P5)» o «vuelven a la tarifa base». Se pregunta por la primera noche
  que la regla borrada cobraba de verdad, no por su fecha de inicio: una regla
  de solo viernes puede empezar un lunes.
- **Duplicar abre el alta sin unidades marcadas.** Precargar la de origen
  crearía dos reglas idénticas pisándose en la misma unidad, que no es nunca lo
  que se busca al duplicar.
- **Al apagar desde la fila se avisa si la regla se sale del filtro activo**,
  porque si no la fila desaparece y parece que se ha borrado.
- **«Probar en motor» queda desactivado**, con el porqué en el tooltip: el
  motor de precios es la siguiente vista y todavía no existe. Un enlace a una
  ruta inerte llevaría a una página en blanco y parecería un fallo.

### Lo que el motor todavía no sabe

`PricingEngineMock` sigue con su `+25%` de viernes y sábado **hardcodeado**: no
consulta estas reglas. Enchufarlo cambia la cotización del modal de alta de
Reservaciones y pide sus propios tests, así que es trabajo de la vista de Motor
de precios, no de esta. El servicio ya expone lo que hará falta:
`Resolve(unidad, noche)` y `RateFor(unidad, noche)`.

---

## 10. Autenticación — `/login`

Cookie `HttpOnly` y **no JWT en el navegador**, que es lo que pedía el brief.
En Blazor Server el estado vive en el circuito del servidor: un token
accesible desde JavaScript quedaría expuesto a cualquier XSS, y dentro del
circuito SignalR no hay respuesta HTTP donde escribir ni rotar una cookie. Los
JWT y `auth.RefreshTokens` siguen en pie para las Minimal APIs públicas de las
cuatro pieles, que no tienen circuito. Es la única desviación del diseño
entregado, y es deliberada.

**El login corre en renderizado estático** (`[ExcludeFromInteractiveRouting]`,
y `App.razor` elige el modo por petición). Una cookie se escribe en la
respuesta HTTP, y en un circuito interactivo esa respuesta ya se envió. El
resto de la aplicación sigue siendo `InteractiveServer`: verificado contando
los marcadores `<!--Blazor:{"type":"server"-->`, 0 en `/login` y 2 en
`/hospitality/bookings`.

| Defensa | Dónde | Qué evita |
|---|---|---|
| PBKDF2-SHA256, 600.000 iteraciones, sal por fila | `Common/Security/PasswordHasher.cs` | Probar contraseñas en masa; el coste por intento es el freno |
| Algoritmo e iteraciones **dentro** del hash | mismo | Subir el coste después sin invalidar las contraseñas guardadas |
| `FixedTimeEquals` | mismo | Un `==` sale en el primer byte distinto y filtra cuánto se acertó |
| Hash señuelo cuando el correo no existe | `AuthService` | Enumerar cuentas por tiempo de respuesta. Medido: 86/99 ms con correo real, 86/82 ms con uno inventado |
| Un solo mensaje para correo y contraseña | `Login.razor` | Que el formulario sea un comprobador de qué correos existen |
| "Cuenta inactiva" **después** de verificar la contraseña | `AuthService` | El mensaje que pedía el brief sin convertirlo en oráculo de existencia |
| Freno por cuenta (5) y por IP (30) | `Common/Security/LoginThrottle.cs` | Fuerza bruta. Límites distintos **a propósito**: todo el personal sale por una IP, y con el mismo límite una recepcionista que falla tres veces dejaría fuera a gerencia |
| Tope de entradas y poda en el freno | mismo | Que el propio freno sea el vector: un millón de correos inventados llenaría el diccionario |
| Token antiforgery | `EditForm method="post"` | CSRF. Verificado: POST sin token → **400** |
| Cerrar sesión por POST, nunca GET | `Logout.razor` | Un `<img src="/logout">` ajeno echando a recepción a mitad de un check-in |
| `ReturnUrl` solo local | `Common/Security/LocalUrl.cs` | Redirector abierto: enlace que empieza en el dominio real y acaba en una copia del panel. Cubre `//`, `/\`, esquema explícito y CRLF en la cabecera |
| `HttpOnly; Secure; SameSite=Lax` | `Program.cs` | Lectura por XSS y envío en POST de otros dominios. Lax y no Strict para no romper la llegada desde un enlace externo |
| `nosniff`, `DENY`, `no-referrer`, `Permissions-Policy` | `Program.cs` | Sniffing de tipo, clickjacking sobre el formulario, y que las URLs con identificadores de huéspedes viajen a sitios externos |
| `no-store` en `/login` y `/logout` | `Program.cs` | Que el botón "atrás" repinte el formulario en el equipo compartido de recepción |
| Contraseñas **rechazadas**, no saneadas | `PasswordHasher.IsAcceptable` | Limpiar una contraseña la cambia en silencio y la persona no vuelve a entrar. Es la diferencia con los campos de texto, donde sanear es lo correcto |
| Ninguna contraseña por defecto en el repositorio | `--set-password` | La semilla deja un centinela que no verifica nunca; la primera credencial real la pone quien administra, por consola |

**Verificado por HTTP, no afirmado:** raíz sin sesión → `302` a
`/login?ReturnUrl=%2F`; ruta protegida conserva el destino; cookie inválida
añade `&expired=true` (se detecta porque el navegador *mandó* cookie, que es
lo que distingue "se cerró tu sesión" de "nunca entraste"); acceso correcto →
`302` + cookie `httponly; secure; samesite=lax` **sin `expires`**; con
"mantener sesión" → `expires` a 14 días exactos; con sesión, `/login`
devuelve a `/`; `ReturnUrl=https://aurastay-falso.test/` acaba en `/`; sexto
intento fallido → "Demasiados intentos fallidos".

**La columna de atmósfera.** Fotografía real de Unsplash
(`photo-1757924382007-7b3228526d09`, alberca al atardecer), **guardada en el
repositorio** y no enlazada al CDN: la pantalla de acceso no debería depender
de un tercero ni enseñarle quién la abre. WebP de 348 KB, servida como fondo
de un pseudo-elemento y **no como `<img>`**, porque un `<img>` dentro de un
contenedor `display: none` lo descarga el navegador igual y en móvil, donde
esa columna no se ve, serían 348 KB tirados; un fondo CSS de un elemento que
no genera caja no se pide nunca. El degradado sigue debajo como red de
seguridad, así que si la foto no carga el panel es un teal intencionado y no
un hueco blanco — por eso tampoco hay JPEG de reserva. Velo teal de 0,42
arriba a 0,90 abajo más viñeta radial: deja ver los faroles y el agua, y
mantiene el texto blanco por encima de 9:1 de contraste sobre la zona más
clara. Deriva lenta tipo Ken Burns sobre `transform`, compuesta por la GPU y
apagada con `prefers-reduced-motion`.

**Desviaciones del brief, además del JWT:** el selector `ES | EN` se pinta con
`EN` desactivado y el motivo en el tooltip, porque la localización no existe
todavía y un botón que no cambia nada parece un fallo. Y **la recuperación no
envía ningún correo**: sin módulo de notificaciones no hay por dónde, así que
responde el mensaje genérico y lo deja en el log. Fingir el envío dejaría al
personal esperando un mensaje que no existe.

**Dos fallos de CSS que salieron al poner la foto**, los dos del mismo
malentendido sobre el CSS aislado:

1. `::deep .auth-split` compila a `[b-ámbito] .auth-split`, que exige un
   **ancestro** con el atributo de ámbito. `.auth-split` es la raíz del
   componente, así que su padre es el layout y **la regla no casaba nunca**:
   el split 45/55 no se estaba aplicando y el login se pintaba apilado. La
   forma sin `::deep` compila a `.auth-split[b-ámbito]`, que sí casa, porque
   Blazor pone el atributo en todos los elementos del componente. La regla de
   modo oscuro tenía el mismo defecto apuntando a `<html data-theme-mode>`,
   que el ámbito no puede alcanzar; se resolvió usando `--custom-white`, que
   ya cambia sola con el tema.
2. `Logout.razor` usa las mismas clases, pero el CSS aislado es **por
   componente**: se estaba pintando sin estilos.

Las dos cosas se arreglan igual, moviendo el armazón a `assets/css/aurastay.css`,
que es justo el caso que ese archivo dice cubrir.

---

## 11. Aislamiento multi-propiedad — `ITenantContext`

El relleno de desarrollo devolvía `SeedIds.Property` pasara quien pasara por el
login, así que los filtros globales aislaban por una **constante** y no por la
sesión. Ya no: `SessionTenantContext` lee la claim `property_id`.

**Ninguna consulta cambió.** Era justo la apuesta de poner los filtros globales
antes de la autenticación: solo cambió de dónde sale el valor que consumen.

### Dos orígenes, porque hay dos mundos

| Dónde | De dónde sale el principal |
|---|---|
| Petición HTTP (`/login`, `/logout`, futuras Minimal APIs) | `IHttpContextAccessor.HttpContext.User` |
| Circuito de Blazor Server | `AuthenticationStateProvider`, que el circuito rellena desde la cookie al arrancar |

En un circuito **no hay `HttpContext`**: la petición que lo abrió terminó hace
rato. Y la propiedad la consumen los filtros de EF Core, que son **síncronos**,
así que no se puede esperar la tarea del proveedor de estado: bloquear en el
hilo del circuito es como se cuelga una aplicación Blazor. Se lee solo si la
tarea ya está completada, que es el caso en la práctica porque el renderizador
fija el estado de autenticación antes de renderizar el componente raíz.

El alcance **se fija una sola vez por ámbito**. El de un circuito dura lo que el
circuito y la sesión no cambia por debajo: cerrar sesión navega con recarga y
tira el circuito entero.

### Todo lo dudoso cae en «no ve nada»

Claim ausente, vacía, basura, `Guid.Empty` o repetida dos veces: `TenantScope.None`.
Nunca «ve todo». El acceso total lo decide **el rol** `SuperAdmin`, no la
ausencia de la claim, porque una claim que falta por un error de programación no
debe poder leerse como permiso.

Comprobado en el SQL generado, que es donde se ve de verdad: sin alcance, el
procesador de nulos de EF Core borra `PropertyId = NULL` del predicado y deja
`WHERE @ef_filter__IsSuperAdmin = 1` con el parámetro **declarado en 0**. Un
WHERE que no puede casar. El fallo deja la pantalla vacía, no abierta.

Por eso la claim **se omite** en vez de ir vacía cuando el usuario es
`SuperAdmin`: una cadena vacía no se distingue de un valor corrupto, y el
alcance de los datos no es sitio para una ambigüedad.

### Las herramientas de consola

`--seed` y `--set-password` corren sin petición y sin sesión, así que con el
contexto de sesión no verían ninguna fila y no podrían sembrar. Usan
`SystemTenantContext`, que lo ve todo, y **lo decide el modo de arranque**:
`Program.cs` lee los argumentos antes de construir el contenedor. Un interruptor
de «ver todo» activable en caliente —por configuración o por una cabecera— sería
la forma más silenciosa de anular el aislamiento.

### Dónde está el JWT (en ningún sitio, y es correcto)

**No hay ningún paquete de JWT en el repositorio**, ni
`Microsoft.AspNetCore.Authentication.JwtBearer` ni nada que firme o valide
tokens. El panel entero va con la cookie `HttpOnly`, y es la decisión del
apartado 10.

`auth.RefreshTokens` existe como **tabla y configuración de EF, y nada más**:
ningún código emite, hashea, rota ni valida un token. Es el esqueleto reservado
para las Minimal APIs públicas de las cuatro pieles, que no tienen circuito y sí
necesitarán portador. El paquete entra con la primera de esas APIs, no antes:
añadir un esquema de autenticación que nadie usa es superficie de ataque sin
contrapartida.

---

## 12. ASP.NET Core Identity, como biblioteca

El panel ya no tiene autenticación propia: tiene **Identity por debajo de
nuestra pantalla**. No entra su interfaz generada, ni sus páginas Razor, ni sus
tablas de roles. Entra lo que de verdad aporta.

### Por qué, si el hasheo ya estaba bien

Lo estaba, y mejor de lo que suele asumirse: el hasher propio iba a **600 000
iteraciones** frente a las 100 000 que Identity trae de serie. El motivo de
migrar no era el hasheo.

Era **el hueco de la sesión**. `IsActive` solo se miraba al entrar, y la cookie
es deslizante: en el equipo de recepción, que nunca cierra el navegador, una
sesión podía durar indefinidamente. Desactivabas a alguien y seguía dentro.
Cambiarle la contraseña tampoco lo echaba.

Eso en Identity es el **sello de seguridad**, y detrás vienen tres cosas más que
son exactamente donde la autenticación hecha a mano se rompe: bloqueo
persistido, tokens de restablecimiento firmados y con caducidad, y segundo
factor.

| Pieza | Antes | Ahora |
|---|---|---|
| Invalidar sesiones abiertas | no existía | sello de seguridad, recomprobado cada 5 min |
| Bloqueo por intentos | en memoria, se borraba al reiniciar | `auth.Users.LockoutEnd`, sobrevive al reinicio |
| Tokens de restablecimiento | no existían | proveedores de token de Identity |
| Segundo factor | no existía | columnas y tablas listas, sin usar |

### Lo que se conservó porque Identity no lo trae

- **El freno por dirección IP.** Identity bloquea por cuenta, no por origen. Los
  dos límites son distintos a propósito: 5 por cuenta y 30 por IP, porque el
  personal del hotel comparte una dirección pública y con un límite único se
  bloquearían entre ellos.
- **El hash señuelo**, para que el formulario no delate qué correos existen.
  Identity no tiene nada equivalente —`CheckPasswordAsync` necesita un usuario—
  así que `LoginDecoy` construye el señuelo con **el mismo `IPasswordHasher`**
  que las cuentas reales, y lo calcula **una vez por proceso**: hacerlo en cada
  intento costaría dos pasadas de PBKDF2 en vez de una y un correo inexistente
  tardaría el doble que uno real, que es el mismo oráculo al revés.
- **Las 600 000 iteraciones**, puestas explícitamente. De paso se gana el PRF:
  Identity v3 usa **HMAC-SHA512** y el hasher propio era SHA256. Verificado
  decodificando la cabecera del hash guardado: `v1, prf=2 (HMACSHA512),
  600000 iteraciones, sal de 16 B, subclave de 32 B`.

### Los puntos de extensión, que es donde está el trabajo

**`AuraStayClaimsFactory`** no es un adorno: es **obligatoria**. El validador
del sello no solo comprueba el sello —cuando coincide, **regenera el principal**
con esta fábrica y reemplaza la cookie. Con los claims añadidos a mano al
iniciar sesión, como estaban antes, la primera revalidación los borraría y a los
cinco minutos `SessionTenantContext` se quedaría sin propiedad: **el panel se
vaciaría solo, sin ningún error**. Aquí los pone la fábrica, así que cada
regeneración los vuelve a escribir.

**`SecurityStampInterceptor`** rota el sello cuando cambia `IsActive`, `Role`,
`PropertyId` o `PasswordHash`. Va en un interceptor y no en los sitios que
escriben porque que una pantalla de administración futura se acuerde de rotarlo
es justo lo que no hay que confiar a la memoria de nadie: el día que se olvide,
el despido no tendrá efecto y no habrá ningún error que lo delate.

Tiene un detalle que hundía la primera versión: el almacén de Identity actualiza
con `Context.Update(user)`, que marca la entidad **entera** como modificada.
Mirando solo `IsModified`, cada intento fallido de contraseña —que únicamente
incrementa el contador— parecería un cambio de rol, de propiedad y de estado a
la vez, y le cerraría al usuario sus otras sesiones por equivocarse al teclear.
Se compara **valor original contra valor actual**, y hay un test dedicado a ese
caso.

**`AuraStaySignInManager`** añade `IsActive` a `CanSignInAsync`, pero **el login
del panel no pasa por `PasswordSignInAsync`**, y es deliberado:
`PreSignInCheck` corre *antes* de verificar la contraseña, así que responde «no
permitido» a quien solo acertó el correo de una cuenta desactivada —un oráculo
de enumeración—. `AuthService` compone los primitivos de `UserManager` en el
orden que no filtra nada: freno, bloqueo, contraseña y **solo entonces**
`IsActive`. Es lo que hace `CheckPasswordSignInAsync` por dentro, con los pasos
en otro orden.

**`AuraStayPasswordValidator`** conecta la regla del proyecto —tres clases de
cuatro— al punto de extensión de Identity, cuyos interruptores son «mayúscula Y
dígito Y símbolo». Los de Identity quedan apagados y la longitud mínima se deja
en los dos sitios, para que siga habiendo un suelo si algún día se quita el
validador.

**Un detalle del cableado que es una trampa:** `AddIdentityCookies()` engancha
el validador del sello asignando `options.Events = new CookieAuthenticationEvents
{ … }`. Nuestra configuración de la cookie asigna **la propiedad**
`options.Events.OnRedirectToLogin` y no el objeto entero; sustituirlo borraría
el validador en silencio y la sesión dejaría de revalidarse sin que nada lo
delatara. Está comentado en `Program.cs`.

### El modelo

`User` hereda de `IdentityUser<Guid>` y se mapea a **`auth.Users`**, así que las
claves ajenas desde bloqueos, reglas y reservas **no se tocaron**. El contexto
hereda de `IdentityUserContext` y no de `IdentityDbContext`: nada de
`AspNetRoles` ni `AspNetUserRoles`, que serían dos tablas y un JOIN para guardar
un enum de tres valores. Las auxiliares se renombran a `auth.UserClaims`,
`auth.UserLogins` y `auth.UserTokens`.

Decisión tomada: **una cuenta por persona, correo único global**, con la
propiedad en el claim. Los dos índices son únicos **en la base** y no solo en
código: `RequireUniqueEmail` lo valida el `UserValidator` en memoria y antes de
insertar, así que dos altas simultáneas pasan las dos.

El centinela `NO-LOGIN::…` desapareció: la semilla deja `PasswordHash` en
**NULL**, que Identity ya entiende como que esa cuenta no puede entrar. Un
estado menos que inventar.

### La migración lleva SQL escrito a mano, y hacía falta

`20261126210208_IdentityEnAuthUsers` rellena las filas existentes antes de crear
los índices únicos. Dos motivos:

1. `UserName`, `NormalizedUserName` y `NormalizedEmail` entran como NOT NULL con
   `""` por defecto: tres usuarios con el mismo valor vacío y el índice único
   falla.
2. `PasswordHash` se pone a **NULL**. El formato anterior era propio
   (`pbkdf2-sha256$…`) y el hasher de Identity espera base64: no es que no
   verifique, es que `VerifyHashedPassword` lanzaría `FormatException`. Dejar el
   hash viejo convertiría cada intento de acceso en un error 500.

### Verificado corriendo, no solo compilado

- Migración aplicada sobre la base de desarrollo **con datos**; las tres filas
  quedaron con su `UserName`, su correo normalizado, su sello y `LockoutEnabled`.
- `--set-password` fija la contraseña por el token de restablecimiento, rechaza
  una de dos clases con el mensaje de la política y falla con código 1 si el
  correo no existe.
- Acceso correcto desde el navegador: entra al panel con el shell de Vyzor
  intacto.
- **El sello cierra la sesión abierta.** Con el intervalo de revalidación puesto
  temporalmente a cero, se rotó el `SecurityStamp` en la base con la sesión
  viva: la siguiente petición acabó en
  `/login?ReturnUrl=%2Fhospitality%2Fbookings&expired=true`, con el aviso ámbar y
  el destino conservado. Luego se restauró a 5 minutos.
- **El bloqueo sobrevive al reinicio.** Cinco fallos dejaron `LockoutEnd` en la
  base; se reinició la aplicación —lo que vacía el freno en memoria— y el acceso
  con la contraseña **correcta** siguió rechazado, con `Cuenta bloqueada por
  intentos` en el log, que es la rama de Identity y no la nuestra. Al vencer el
  minuto, entró.
- 340 pruebas en verde, 0 avisos. Las nuevas cubren la política, su traducción a
  `IdentityResult`, los claims del dominio, que el aislamiento multi-propiedad
  lee lo que la fábrica escribe, y las seis ramas del interceptor.

### Lo que no se probó con tests

`AuraStaySignInManager.CanSignInAsync` y la clase base de la fábrica necesitan
un `UserManager` con su almacén y una base detrás. La parte propia de la fábrica
se extrajo a `DomainClaims`, que es pura y sí se prueba; el resto es código del
framework y se comprobó en el navegador.

---

## 13. Reservaciones contra la base de datos

La primera pantalla que deja de leer un mock. `/hospitality/bookings` consulta
y escribe en SQL Server; el resto siguen en memoria.

### Lo que cambió en la vista: casi nada, y es el punto

`Bookings.razor` inyecta **`IBookingStore`** en vez de `BookingMockService`. El
contrato lo implementan los dos, así que cambiar de uno a otro es una línea en
`Program.cs`. Lo único que cambió de forma son los catálogos: unidades y extras
eran propiedades del mock —ya estaban en memoria— y leerlos de la base es una
consulta. Una propiedad que abre una conexión por dentro es la forma de
bloquear el hilo del circuito, así que son `GetUnitsAsync` y `GetAddonsAsync`,
y la página los guarda en campos al entrar.

Los KPIs también: tres salen del conjunto que la pantalla ya tiene, pero
«Check-ins hoy» mira el día de hoy aunque se esté filtrando otro rango, así que
es su propia consulta.

### El aislamiento no está en el servicio

`core.Bookings`, `core.Payments`, `core.Guests` y el inventario ya llevan filtro
global por propiedad, así que **ninguna consulta de `BookingService` nombra el
`PropertyId` al leer**. Si lo nombrara, el día que se olvide en una consulta
nueva se verían los datos de otro hotel. Al escribir sí hace falta, y sale de
`ITenantContext`.

La contrapartida: las hijas —acompañantes, extras, noches, bitácora— no llevan
filtro porque se leen a través del padre. Eso obliga a que **toda** lectura pase
por el mismo `Include`, que está en un solo sitio y es `AsSplitQuery`: con tres
colecciones, una sola consulta repetiría la fila de la reserva por cada
acompañante × extra × cobro.

### Lo que el mock no podía tener

- **Bitácora con autor.** Cada transición y cada cobro escriben su fila con
  quién lo hizo, en la misma transacción que el cambio. `ChangedByUserId` es
  anulable con un significado concreto —`null` quiere decir «no fue una
  persona»—, así que escribir `null` por no saberlo convertiría la única tabla
  que existe para saber qué pasó en ruido.
- **`SessionUser`.** De ahí sale ese id. La lectura del principal —`HttpContext`
  en una petición, `AuthenticationStateProvider` dentro de un circuito— salió
  de `SessionTenantContext` a **`PrincipalAccessor`**, que ahora comparten los
  dos: dos copias serían dos sitios que arreglar, y la que se olvidara seguiría
  compilando.
- **Concurrencia.** Dos transiciones a la vez las resuelve el `RowVersion` de la
  reserva. No se reintenta —el estado al que iba puede no ser legal desde el
  nuevo— y la pantalla muestra lo que hay escrito, con un aviso ámbar.
- **El alta rechaza solapes.** Ni reservas vivas ni bloqueos sin liberar. No lo
  impide la base, porque una cancelada o una salida sí pueden solapar con la
  siguiente entrada; lo que hay es el índice filtrado por los tres estados que
  ocupan inventario, que es justo el que sirve esa consulta.
- **Una sola excepción hacia la vista.** Los fallos de EF se traducen a
  `InvalidOperationException` con mensaje legible: una pantalla no tiene por qué
  saber que detrás hay EF Core, pero sí tiene que poder decirle a recepción qué
  pasó.

### La conciliación, que es lo que da confianza en los números

El modelo de la pantalla **recalcula** el folio; la fila lo tiene ya sumado, y
es la fila la que vale. Mientras coincidan, da igual cuál se mire. Así que cada
lectura compara las dos cuentas al céntimo y **avisa en el log cuando dejan de
coincidir**, con el código de la reserva. Avisa y no lanza: un céntimo no es
motivo para dejar a recepción sin pantalla, pero sí para que quede escrito.

En la verificación con las 46 reservas de la base, **cero avisos**.

### Dos fallos de dinero que esto destapó

Vivían en el mock desde antes y no se notaban porque los datos se perdían al
cerrar el circuito. Al empezar a escribirlos en `core.Bookings` dejan de ser
cosméticos.

1. **El descuento por estancia larga se perdía al guardar.** El motor cotiza un
   8 % a partir de siete noches, pero el borrador solo llevaba el porcentaje del
   cupón: el modal enseñaba un total y la reserva valía otro, un 8 % más.
2. **El alojamiento se derivaba de tarifa × noches**, y eso no puede representar
   un subtotal que no sea múltiplo exacto de una tarifa de dos decimales. Siete
   noches de 12.750,00 con recargo de fin de semana dan 1.821,43 por noche, y
   multiplicar devuelve 12.750,01.

Los dos se arreglaron en el mismo sitio: **`BookingPricing.WithQuote`** es ahora
el único traslado de una cotización a una reserva, `RoomSubtotal` se puede fijar
—y si no se fija se deriva, como antes— y ningún importe es `required`, para que
no invite a repartir el dinero entre asignaciones sueltas. La prueba llama a
**esa misma función**: comprobarlo con una copia del constructor del modal no
probaría nada, porque el día que al modal se le olvide un campo la copia seguiría
en verde.

### Lo que convive y se va a separar

`BookingMockService` sigue registrado porque **no es solo datos de prueba**: es
el generador de la semilla, y Disponibilidad y Reglas de tarifa le piden las
unidades y las reservas. Mientras tanto, Reservaciones y Disponibilidad irán
mostrando datos distintos: el mock regenera fechas relativas a hoy en cada
arranque y pierde los cambios al cerrar el circuito; la base guarda lo que pasó.
Coincidían el día que se sembró.

### Verificado corriendo, no solo compilado

Contra la base de desarrollo con sus 45 reservas sembradas:

- La tabla, los filtros (rango, estado, origen, unidad) y la búsqueda por
  código, nombre y correo salen de SQL. Los KPIs se recalculan sobre lo
  filtrado.
- El detalle cuadra con la fila al céntimo: `AUR-2026-0157`, 7 × $1.557 =
  $10.900,12, cupón `RESIDENTE20` −$2.180,02, impuestos $2.163,22, total
  $15.683,32.
- **Un cobro de $5.000 persistió**: tras recargar, la reserva sigue en
  $5.000 / $15.683. En la tabla quedó `pos_terminal`, `deposit`, `succeeded`,
  cobrado por `gerencia@aura-cabanas.test`.
- **La transición quedó firmada**: `pending → confirmed` en
  `core.BookingStatusHistory`, con el correo del usuario de la sesión.
- **El alta rechaza por reserva viva y por bloqueo**, con el modal abierto y lo
  escrito intacto: «Loft Salina ya tiene una reserva viva entre el 26/11 y el
  28/11» y «Suite Poniente está bloqueada entre el 26/11 y el 28/11».
- **El alta completa escribe todo el grafo**: `AUR-2026-0164` con su huésped
  nuevo (nombre partido igual que en la semilla, nacionalidad en `null` porque
  el formulario no la captura), dos filas de noche y su fila de bitácora.
- **El descuento por estancia larga llega a la base**: `AUR-2026-0165`, ocho
  noches, subtotal 52.700,00, descuento 4.216,00, total 56.241,44 — las mismas
  cifras que el modal mostró antes de aceptar.
- 385 pruebas, 0 avisos.

### Lo que no se probó en el navegador

La etiqueta «Estancia larga (−8 %)» del desglose: el importe sí se vio en
pantalla y en la base, pero la atribución al cubo que no es del cupón solo está
cubierta por prueba unitaria. El selector de año del rango personalizado no
acepta un valor fijado por script y vuelve a 2026, así que no se pudo filtrar a
marzo de 2027 para abrir esa reserva.

---

## 14. Hora de la estancia, captura en grupo y cupones de verdad

### La hora se guarda solo si se pactó

`core.Properties` ya tenía el horario de la casa; `core.Bookings` solo tenía
los días. Ahora tiene `CheckInTime` y `CheckOutTime`, **anulables**, y el
`null` significa algo concreto: «sin acuerdo especial, vale la de la casa».

Guardar una copia de la hora estándar en cada fila habría sido más cómodo de
leer y habría perdido dos respuestas:

- si alguien **negoció** una entrada a las 11:30 o simplemente heredó las 15:00;
- qué pasa con las reservas vivas el día que la propiedad cambie su política
  —las que no pactaron nada se mueven con ella, que es lo correcto; las
  pactadas no.

La pantalla nunca enseña un hueco: `EffectiveCheckInTime` resuelve contra el
horario de la casa, que viaja dentro del modelo (`HouseTimes`) en vez de
leerse allí donde se pinta. Si cada vista tuviera que ir a buscarlo, la que se
olvidara enseñaría las 00:00.

En el modal los dos campos arrancan con la hora de la casa y, en cuanto se
cambian, aparece un enlace para volver a ella. Volver a poner la hora estándar
guarda `null`, no una copia: la fila solo dice «pactado» cuando lo hubo.

De paso, las tres consultas de una columna que `BookingService` hacía a
`core.Properties` —impuesto, moneda y ahora horario— se unificaron en una
sola lectura cacheada por ámbito. Eran campos de la misma fila pedidos en el
mismo render.

### Ocupación: el tope estaba escrito donde no frena nada

El campo de adultos aceptaba `2343298792`. El `max` del HTML es una sugerencia
y el `[Range]` solo salta al enviar, así que entre una cosa y otra se podía
teclear un número de diez dígitos y no enterarse hasta el final.

Ahora el recorte ocurre **en la tecla**: tres dígitos como mucho, con aviso. Lo
que lo hace funcionar de verdad es un detalle: cambiar el modelo no basta,
porque el DOM ya tiene escritos los diez dígitos y Blazor no repinta un valor
que para él no cambió. Hace falta que cambie la `@key` del campo. Esa es la
razón de `_occupancyGeneration`.

El suelo no se aplica mientras se escribe, a propósito: subir un `0` a `1` en
mitad de la escritura impediría teclear «05». Eso se arregla al salir del
campo.

### Cien personas no se teclean de una en una

A partir de tres dígitos de ocupación el botón «Añadir acompañante» deja de
tener sentido y se cambia por **«Subir Excel»**. No se ponen los dos: el de
uno en uno queda deshabilitado, porque ofrecer las dos vías para capturar a
ciento treinta personas es ofrecer una que nadie debería tomar.

El lector —`CompanionSheet`— entiende `.xlsx` y `.csv` **sin ninguna
librería**: un `.xlsx` es un ZIP con XML dentro y .NET trae las dos cosas, así
que meter una dependencia para leer dos columnas de texto no se pagaba sola. A
cambio entiende el subconjunto que importa (cadenas compartidas, cadenas en
línea y números) y lo que no sabe leer lo deja en blanco en vez de adivinar.

Tres decisiones que no son obvias:

- **La columna sale de la referencia de celda (`B7`), no del orden.** Excel se
  salta las celdas vacías en vez de escribirlas, así que contar posiciones
  corre todos los nombres una columna a la izquierda. Hay una prueba
  exactamente para eso.
- **La cabecera se salta solo si lo parece.** Hay listas que empiezan
  directamente con un nombre, y saltar siempre la primera fila perdería a una
  persona sin decir nada.
- **La subida sustituye la lista, no se suma a ella.** Subir dos veces el mismo
  fichero por no estar seguro de que entró es lo normal; duplicar a ciento
  treinta personas por eso sería peor que volver a subirlo.

Lo que no cabe se descarta **y se dice**: «5 acompañantes cargados; 1 fila
descartada por no ser un nombre». Recortar en silencio dejaría a recepción
creyendo que entró la lista entera. Los nombres pasan por el mismo saneado que
los tecleados a mano, que es justo donde aparecen los invisibles de una lista
traída de fuera.

La lista, además, tiene alto máximo y scroll a partir de cinco filas: sin eso
el modal se estira hasta que los botones se van de la pantalla.

### El modal se queda abierto y se limpia

En recepción se dan de alta varias reservas seguidas. Ahora el alta no cierra
el modal: enseña el resultado **dentro**, en el hueco que quedaba bajo el
pago, y si salió bien deja el formulario limpio para la siguiente.

Eso obligó a que `OnCreate` sea un `Func<>` y no un `EventCallback`: el modal
necesita saber si la reserva entró. Es el mismo motivo —y la misma
contrapartida, que Blazor no redibuja solo— que ya tenía `Availability.razor`.

El mensaje vive en el modal y no en la cinta de la página por una razón
práctica: **la cinta queda detrás del backdrop y no la lee nadie**. Eso ya
pasaba con los errores de alta, que se escribían en una cinta tapada.

Disponibilidad sigue cerrando el modal al crear, y es correcto: allí el alta
nace de pinchar una celda concreta y lo siguiente que se mira es esa celda ya
ocupada.

Al limpiar, el calendario se remonta cambiando su `@key`: Flatpickr guarda el
rango por dentro y sin eso seguiría enseñando el de la reserva anterior. El
preset tampoco se conserva, porque valía para la reserva que ya entró.

### Los cupones salen de la base

`PricingEngineMock` tenía su propia tabla de tres cupones. Coincidía con
`core.PromoCodes` **porque la semilla salió de ese mismo fichero**, pero no
tenía vigencia, ni usos máximos, ni forma de desactivar uno. Dos consecuencias
reales:

1. El modal aceptaba un cupón caducado o desactivado en la base.
2. Peor: el alta lo detectaba, **lo avisaba en el log y seguía**. La reserva se
   guardaba con el descuento aplicado y con `PromoCodeId` en `null`: dinero
   descontado sin nada a lo que apuntar.

Ahora el catálogo lo sirve el store ya filtrado —activo, vigente, con usos
disponibles y de porcentaje—, así que lo que el modal acepta es exactamente lo
que el alta admite. Y si aun así el código no resuelve, **el alta falla** con
mensaje en vez de guardar el descuento huérfano.

Los de importe fijo no se ofrecen: la cotización aplica porcentajes sobre el
alojamiento, y enseñar un cupón que se cotizaría a cero sería prometer un
descuento que no se descuenta.

### Verificado corriendo

- **La hora llega a la base tal y como se diseñó.** `AUR-2026-0167`:
  `CheckInTime = 11:30` (pactada), `CheckOutTime = NULL` (la de la casa). El
  detalle enseña «15:00» y «12:00» para las reservas sembradas, que es el
  horario real de `core.Properties`, no un valor por defecto del código.
- **El recorte de ocupación**: tecleado `2343298792`, el campo quedó en `234`,
  salió «Como mucho 999 adultos: tres dígitos.» y la botonera cambió a «Subir
  Excel» con el contador en «1 de 234».
- **La subida**: un CSV de 6 filas dejó 5 acompañantes con su tipo correcto,
  descartó `!!!` y lo dijo; «Castro, Elena» entró entera en vez de partirse en
  dos columnas.
- **El anticipo negativo** ya avisa en español.
- **El error de alta** se ve dentro del modal con todo lo escrito intacto:
  «Suite Amanecer ya tiene una reserva viva entre el 26/11 y el 28/11».
- **El alta correcta** dejó el mensaje dentro y el formulario limpio, con los
  dos acompañantes y el anticipo de $2,088 escritos.
- 422 pruebas, 0 avisos, y cero avisos de conciliación en toda la sesión.

## 15. Vista de Motor de precios — `/hospitality/pricing`

Sexta vista del módulo y la que cierra el slice de Tarifas. **Solo diseño**: no
toca la base, no guarda nada y no cotiza ninguna reserva de verdad.

Contesta la pregunta que Reglas de tarifa deja abierta. Allí se ven las reglas
una a una; aquí se ve **qué hacen juntas** sobre una estancia concreta. Por eso
la mitad derecha no es un total sino una auditoría: la tabla noche por noche
nombra la regla que fijó cada precio y, cuando hubo traslape, a quién le ganó.

### Lo que la compone

| Pieza | Fichero | Qué resuelve |
|---|---|---|
| Página | `PricingEngine.razor` | Único punto que habla con los servicios; los hijos son presentacionales |
| Tira de KPIs | `PricingKpiRow.razor` | Impuesto, anticipo, moneda y criterio de traslape **antes** de las cifras: cualquier número de abajo se lee distinto si esos cuatro no son los que uno supone |
| Tabla noche a noche | `NightlyRateTable.razor` | Noche · base · regla aplicada · tarifa final, con la nota «ganó a P5 …» |
| Ticket | `QuoteTicket.razor` | Desglose, total, y las dos cajas de anticipo y saldo |
| Simulación | `Models/PricingSimulation.cs` | `EngineSettings`, `AddonCharge`, `PremiumAddon`, `PromoCoupon`, `NightLine`, `QuoteBreakdown` |
| Cálculo | `Services/PricingSimulator.cs` | Estático y puro: recibe las reglas, devuelve el desglose |
| Catálogo | `Services/PricingCatalog.cs` | Los datos falsos, todos juntos en un sitio |

### Datos falsos: los mínimos, y aislados

Las unidades y las reglas son las de `RateRuleMockService`; los conflictos de
disponibilidad, los de `AvailabilityMockService`. Lo único inventado vive en
`PricingCatalog`, y es lo que las tablas todavía no guardan:

- **El tipo de cobro de los cinco extras** (`por estancia` / `por noche` /
  `por huésped`). No es decorativo: un desayuno cobrado por huésped y noche
  frente a una sola vez son dos facturas distintas, y `core.Addons` no tiene
  la columna. Sin el tipo, la simulación se equivoca en silencio.
- **Cuatro cupones con vigencia y mínimo de noches**, uno de ellos caducado a
  propósito. Una pantalla que solo sabe enseñar el caso bueno no deja ver cómo
  avisa del malo, y «cupón expirado» es la respuesta que recepción más
  necesita entender.

### La decisión de fondo: el mínimo de noches

`RateRuleMockService.Resolve` resuelve **una noche suelta**, así que no puede
comprobar `MinNights`: le pondría la tarifa de una temporada alta de tres
noches mínimo a quien se queda una. El simulador sí tiene la estancia entera,
de modo que descarta esas reglas y deja ganar a la siguiente.

Esto no era un adorno. Sin ello la pantalla se contradecía: el aviso ámbar
decía «P10 no aplica por mínimo de noches» mientras la tabla de al lado la
estaba aplicando. Ahora el aviso nombra exactamente las reglas que el
resolutor acaba de descartar, que es lo que explica su ausencia de la tabla.

### Lo que avisa pero no bloquea

Dos cintas, y ninguna impide ver el precio: el precio de unas fechas ocupadas
sigue siendo una respuesta útil cuando se está negociando por teléfono.

- **Ámbar**: reglas que cubren el rango pero piden más noches de las que hay.
- **Azul**: la unidad ya tiene reserva o bloqueo en esas fechas, con el código
  y el nombre, y la coletilla de que esto es una simulación y no una reserva.

### Verificado en el navegador

- **Traslape real.** Cabaña Marea, 18–21 dic 2026: las tres noches con
  `P10 Temporada Alta Invierno`, +45 %, y debajo «ganó a P5 Fin de Semana».
  $3.480 × 3 = $10.440, IVA $1.670,40, total **$12.110,40**.
- **Mínimo de noches.** La misma unidad 18–19 dic (una noche) cae a tarifa
  base $2.400 y la cinta ámbar nombra las dos reglas descartadas con su
  mínimo.
- **Tipos de cobro.** 3 noches, 2 huéspedes: desayuno $320 × 2 = **$640**,
  limpieza $180 × 3 = **$540**. Los dos multiplicadores correctos a la vez.
- **Cupón caducado.** `INVIERNO25` avisa en rojo con su fecha y **no**
  descuenta.
- **Parámetros del motor.** Subir el anticipo al 50 % se propaga al KPI, al
  pie «El 50% restante…» y a las dos cajas, que pasan a $5.011,20 cada una.
- **Copiar para WhatsApp** deja la cotización en el portapapeles y lo confirma
  con una cinta verde.
- **Crear reserva con esta cotización** abre el alta con Cabaña Marea y las
  fechas puestas.

### Lo que se destapó al enchufar el botón

Para la misma estancia, **el motor cotiza $8.640 y el modal de alta $8.400**.
No es un fallo de esta vista: `PricingEngineMock` lleva un `+25 %` de fin de
semana escrito a mano y **no consulta las reglas**, mientras que el simulador
resuelve contra ellas. La divergencia ya existía; lo nuevo es que ahora se ve.

Mientras siga así, cambiar una regla de tarifa no cambia lo que se cobra al
crear una reserva. Es el siguiente trabajo del slice, y la razón por la que el
botón solo arrastra **unidad y fechas**: llevar también extras y cupón, que
salen de un catálogo de diseño, sería prometer que ya están conectados.

### Enganches

`MenuData.Service.cs` pasa la entrada de `type: "empty"` a `"link"`, y el botón
«Probar en motor» de Reglas de tarifa deja de estar desactivado. Reservaciones
acepta `?nueva=1&unidad=…&entrada=…&salida=…`, validando que la unidad exista y
que las fechas se entiendan y vayan en orden: un enlace viejo abre el modal con
los valores por defecto en vez de con una estancia imposible.

## 16. Vista de Cupones — `/hospitality/promo-codes`

Séptima vista del módulo. Administra lo que el alta de reservas y el motor de
precios solo consumían.

**Es la primera vista que nace contra SQL Server**, sin pasar por un mock. No
es incoherencia con Reglas de tarifa o Disponibilidad: aquellas manejan datos
que el modelo relacional no tenía, mientras que `core.PromoCodes` existe entera
—tipo, valor, mínimo de noches, vigencia, límite y contador de usos, activo,
borrado lógico y `RowVersion`— desde la migración inicial. Un mock habría sido
un almacén paralelo de algo ya guardado, y luego habría que migrarlo.

Lo que la pantalla tiene que dejar claro de un vistazo no es cuántos cupones
hay, sino **cuáles se pueden canjear hoy**: un cupón encendido puede estar
agotado, caducado o aún sin empezar, y las tres cosas se ven igual en una lista
que solo pinte el interruptor.

### Lo que la compone

| Pieza | Fichero | Qué resuelve |
|---|---|---|
| Página | `Coupons.razor` | Único punto que habla con el servicio |
| Tira de KPIs | `CouponKpiRow.razor` | Activos, canjes, en riesgo y ahorro del mes |
| Filtros | `CouponFilterBar.razor` | Buscador, seis estados y tipo de descuento |
| Tabla | `CouponTable.razor` | Código copiable, pill de descuento, barra de usos, interruptor y acciones |
| Modal | `CouponModal.razor` | Alta, edición y duplicado, con resumen en vivo |
| Modelo | `Models/PromoCode.cs`, `Models/CouponFilter.cs` | Estados derivados y predicados del filtro |
| Servicio | `Services/CouponService.cs` | EF Core: lectura, KPIs, alta, edición, interruptor y borrado lógico |

### Por qué hay dos tipos llamados casi igual

`Bookings.Models.Coupon` ya existía y **no se reutiliza**. Aquel es lo que la
cotización necesita de un cupón *ya filtrado* —código, porcentaje y mínimo de
noches— y por eso ni siquiera tiene fechas. El nuevo `Coupons.Models.PromoCode`
administra el cupón entero, incluido justo lo que lo deja fuera de aquel
catálogo: la vigencia, el límite y el interruptor.

Darle los dos papeles a un solo tipo obligaría a que la cotización cargara con
campos que no debe mirar, y el día que alguien los mirara estaría cobrando con
un cupón caducado.

### Reglas que la pantalla hace cumplir

- **El código no se edita.** Está impreso en anuncios y pegado en
  conversaciones; renombrarlo rompería los que circulan sin dejar rastro. El
  campo sale deshabilitado diciéndolo, y para cambiarlo está duplicar y apagar
  el viejo.
- **Un cupón redimido no se borra.** El botón sale deshabilitado con el motivo
  en el tooltip, y el servicio lo vuelve a comprobar: un botón deshabilitado no
  es una garantía. Borrarlo dejaría un descuento cobrado sin nada a lo que
  apuntar, que es el mismo fallo que el alta tuvo con `PromoCodeId` en `null`.
- **El límite no puede bajar de lo canjeado.** Lo exige
  `CK_PromoCodes_Uses`, y llegar hasta la base para que lo rechace daría un
  error ilegible. Se recorta en el campo y se repite en el servicio.
- **Aviso al pasar del 50 %.** Un 70 % casi siempre es un 7 % con un dedo de
  más. No bloquea —hay campañas así— pero pregunta.
- **El borrado es lógico** y en dos pasos en la propia fila, como en Reglas de
  tarifa. El filtro global de `AppDbContext` ya esconde `IsDeleted`, así que
  desaparece de todas las consultas sin que ninguna tenga que acordarse.

### El filtrado se hace en memoria, a propósito

Los predicados de estado —canjeable, agotado, por vencer— son los derivados de
`PromoCode`. Traducirlos a SQL significaría escribirlos dos veces, y el día que
discreparan la tabla y el aviso de «ya no entra en el filtro» dirían cosas
distintas de la misma fila. Un catálogo de cupones son decenas de filas; cuando
deje de serlo, la vuelta es paginar, no duplicar las reglas.

### La semilla tenía que cambiar

Los tres cupones sembrados eran **idénticos**: todos porcentaje, sin mínimo,
sin límite y con `CurrentUses` en cero. Con eso los seis filtros y los cuatro
indicadores salían vacíos. `SeedPromoCodes` pasó de 3 cupones a 8, uno por
estado, y los tres originales conservan código y porcentaje porque
`BookingMockService` los reparte entre las reservas y varias pruebas los
nombran.

**`CurrentUses` sale ahora de las reservas**, no de un número inventado. Es un
contador derivado: estaba en 0 mientras 74 reservas apuntaban a esos tres
cupones, así que la barra de usos habría mentido desde el primer arranque. Los
cinco cupones nuevos son la excepción declarada —ninguna reserva los nombra—, y
sin ellos los estados «agotado» y «no se puede borrar» no se podrían ver nunca.

El servicio no tenía nada que arreglar: `BookingService.CreateAsync` ya suma al
contador al redimir. El cero venía de que la semilla escribe las reservas
directamente en la tabla, sin pasar por el servicio.

El sembrador solo corre con la base vacía, así que la base de desarrollo ya
existente se puso al día con un script aparte, con las mismas ids deterministas
y las mismas fechas relativas. Quedó así:

| Código | Qué estado enseña |
|---|---|
| `AURA10` | Sin mínimo, ilimitado, 23 canjes reales |
| `VERANO15` | Mín. 3 noches, 26/66 |
| `RESIDENTE20` | 25/26 → barra ámbar, «por agotarse» |
| `BIENVENIDA500` | **Monto fijo** $500, vence en 5 días → «por vencer» |
| `NAVIDAD25` | Programado: su vigencia aún no empieza |
| `TIKTOK10` | 25/25 → barra roja, «agotado», y no se deja borrar |
| `SEMANASANTA12` | Expirado |
| `PRENSA30` | Apagado, sin canjes: el único que sí se puede borrar |

### Verificado en el navegador

- **Los ocho estados** se distinguen a la vez con el filtro en «Todos».
- **KPIs**: 4 activos, 120 canjes, 2 en riesgo, $10.705 de ahorro del mes.
  Los 120 son la suma de los encendidos; los 2 son `RESIDENTE20` al 96 % y
  `BIENVENIDA500` a cinco días.
- **Alta completa**: «Generar» dio `AURA-Q5PN`, el 70 % disparó el aviso ámbar,
  desmarcar «Usos ilimitados» habilitó el campo con 50, y el resumen en vivo
  siguió los seis campos frase a frase.
- **Código repetido**: escribir `tiktok 10` quedó en `TIKTOK10` por el saneador
  y el servicio lo rechazó **dentro del modal**, no detrás del backdrop.
- **Borrado en dos pasos** del cupón de prueba, y los cuatro redimidos con el
  botón deshabilitado y su motivo.
- **Edición** de `RESIDENTE20`: código bloqueado con su explicación y el aviso
  «ya se canjeó 25 veces: el límite no puede bajar de ahí».
- **Interruptor**: encender `PRENSA30` con el filtro en «Inactivos» lo sacó de
  la lista y lo dijo; se devolvió a apagado y la base quedó como estaba.

### Enganches

`MenuData.Service.cs` pasa la entrada de `type: "empty"` a `"link"`. Se respeta
la ruta que el menú ya reservaba, `/hospitality/promo-codes`, con el nombre de
la tabla, aunque el slice lleve el de la vista como `RateRules` o
`ManualBlocks`. El botón «Probar en motor» lleva al motor de precios, igual que
desde Reglas de tarifa.

## 17. Vista de Servicios premium — `/hospitality/addons`

Octava vista. Administra el catálogo de extras que el alta de reservas y el
motor de precios ya ofrecían sin que nadie pudiera editarlo.

**Nace contra SQL Server**, como Cupones y por el mismo motivo: `core.Addons`
está entera desde la migración inicial.

### Esta bitácora decía que faltaba una columna, y la columna estaba

La fila «El catálogo de extras no guarda cómo se cobra» afirmaba que
`core.Addons` tenía el precio pero no si se cobra por estancia, por noche o por
huésped. **Es falso**: `PricingType` existe desde la migración inicial, con su
enum y su configuración. Lo que faltaba eran dos cosas mucho más pequeñas:

| Qué fallaba de verdad | Dónde |
|---|---|
| La semilla escribía los seis extras **sin** tipo de cobro ni descripción | `DatabaseSeeder.SeedAddons` |
| La traducción fila → modelo **tiraba** el tipo de cobro | `BookingMapping.ToModel` |

Es la diferencia entre «falta una migración» y «faltan cuatro líneas», y la
bitácora apuntaba a la primera. El reparto por estancia/noche/huésped vivía en
`PricingCatalog`, que es dato de diseño, y por eso parecía que no había otro
sitio donde estuviera.

### Un solo sitio donde se multiplica

La regla de dinero —`PerNight` × noches, `PerGuest` × huéspedes, `PerStay` tal
cual— ya existía en `PremiumAddon.TotalFor`, del motor de precios. El catálogo
necesitaba la misma cuenta para su simulador, y copiarla habría creado una
segunda verdad que coincide hoy y no mañana. Se escribió
`AddonPricingType.TotalFor` y **una prueba la ata a la del motor** para los tres
tipos sobre cuatro estancias: `El_catalogo_y_el_motor_multiplican_igual`. El día
que una de las dos cambie, la prueba lo dice.

### Decisiones

| Decisión | Por qué |
|---|---|
| El simulador del modal usa un ejemplo **fijo**, «3 noches · 2 adultos» | El tipo de cobro es invisible en el precio: $320 por huésped y $320 por estancia se escriben igual. Con una estancia concreta delante, $1.920 y $320 no |
| Precio **0 permitido**: es cortesía, no un error | «Cuna para bebé» cuesta $0 y tiene que seguir apareciendo en el alta. La etiqueta pasa a «Gratis» |
| Borrar solo si **nunca se vendió** | `BookingAddons` tiene `DeleteBehavior.Restrict`: la base lo impediría de todos modos, pero con una violación de FK en vez de una frase. El botón sale deshabilitado con su motivo |
| El buscador mira nombre **y** descripción | Las descripciones son comerciales —«Traslado privado desde el aeropuerto»— y es por donde se busca cuando no se recuerda el nombre |
| El modal recibe el catálogo **sin filtrar** | El aviso de nombre repetido tiene que ver los extras que el filtro esconde. Si no, guardar un duplicado parece correcto hasta que se quita el filtro |
| El `_Imports` **no** importa `Common.Domain` | `BookingStatus` y `BookingSource` existen en los dos sitios. Se usa el alias `D =` dentro del modal, como en Cupones |

### Verificado en el navegador, y una medición propia mal hecha

- **KPIs**: 6 activos, 19 contratados este mes, $32.610 de ingresos por extras,
  «Traslado aeropuerto» como más vendido.
- Primero se reportaron **50 ventas y $82.180**, de una consulta exploratoria
  con `LEFT JOIN` que contaba también extras de reservas canceladas y de otros
  meses. La cifra buena sale del `INNER JOIN` con agregación condicional que es
  lo que hace el servicio. **El error estuvo en la consulta de comprobación, no
  en la pantalla**: la pantalla decía 19 desde el principio.
- Alta, edición, interruptor y borrado en dos pasos; los cinco extras vendidos
  con el borrado deshabilitado y su motivo.

### Enganches

`MenuData.Service.cs` pasa «Servicios premium» de `"empty"` a `"link"`. La
semilla gana un sexto extra, «Limpieza diaria» ($180, por noche), que es el que
hace visible la diferencia entre los tres tipos de cobro en una estancia larga.

---

## 18. Vista de Propiedad — `/hospitality/properties`

Novena vista, y la primera que **no administra una lista**: es una sola fila de
`core.Properties`, la de la sesión. Por eso no hay tabla, ni filtros, ni KPIs
—no hay nada que contar— y el formulario es la pantalla entera: 60 % los
campos, 40 % un resumen de cómo queda.

Tampoco hay alta ni borrado. Crear una propiedad es montar un hotel entero
—semilla, usuarios, unidades, piel pública— y no un formulario de ajustes;
ponerlo aquí dejaría el botón de borrar el negocio al lado del de cambiar la
hora de salida.

### Esta pantalla es la que faltaba para que tres ajustes dejaran de ser decorado

Las filas «Los parámetros del motor no se guardan» y «`whatsapp_enabled = true`,
espera al módulo CMS» describían lo mismo: columnas pobladas en la base que
ningún código leía.

| Ajuste | Antes | Ahora |
|---|---|---|
| `DepositPercent` | `* 0.3m` escrito a mano **en dos sitios** del modal de alta | Llega por parámetro desde `core.Properties` |
| `WhatsAppEnabled` | `private const bool WhatsAppEnabled = true` en Reservaciones y en Disponibilidad | La columna real |
| `TaxRatePercent`, horario, moneda | Ya se leían | Ya se leían, y ahora se pueden cambiar sin SQL |

El `0.3m` y el `30.00` de la base **coincidían por casualidad**, no porque nada
los atara; igual que el `const true` y el `1` de la columna. Mientras
coincidieran, el fallo era invisible: cambiar el porcentaje en la base no
cambiaba el anticipo que se le propone a recepción, y no había ningún error que
lo delatara.

### La caché de la propiedad dura el circuito entero

`BookingService` cachea impuesto, moneda y horario en un campo —son columnas de
la misma fila, pedirlas por separado eran tres viajes— y el servicio es
*scoped*, que en Blazor Server significa **el circuito entero**. Sin hacer nada
más, cambiar el impuesto en esta pantalla y volver a Reservaciones seguiría
cotizando con el valor viejo hasta cerrar el navegador, **con las cifras bien
formadas y mal**.

El remedio es `InvalidatePolicy()`, que la pantalla llama al guardar. Lo que no
es obvio es el registro que hace falta para que funcione:

```csharp
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<IBookingStore>(sp => sp.GetRequiredService<BookingService>());
```

Dos líneas y no una, porque hay **dos formas de pedirlo** —Reservaciones pide el
contrato, Propiedad pide la clase— y tienen que dar la misma instancia. Con dos
`AddScoped` independientes serían dos objetos por circuito y se invalidaría la
caché del que no cotiza: otro fallo silencioso, del mismo tipo que el que se
estaba arreglando.

### El resumen dice qué está conectado y qué no

La columna derecha lleva una lista de ocho ajustes con su estado real: **en
uso**, **parcial** o **se guarda, aún sin efecto**. No es un adorno. En esta
pantalla conviven ajustes que mueven dinero con otros que todavía no los lee
nadie —plantilla web, idioma— y en un formulario **se ven exactamente igual**.
Un ajuste guardado e inerte es peor que uno ausente: el ausente se nota.

La moneda está en «parcial» por un motivo concreto: viaja en la reserva, pero
`Money.Culture` sigue fijado a `es-MX`, así que cambiarla a EUR guarda el código
y sigue pintando pesos.

**Dos pruebas vigilan esa lista** y fallan a propósito el día que algo se
conecte o se desconecte sin actualizarla.

### Una trampa de Razor nueva: `@code` como nombre de variable

```razor
@foreach (var (code, label) in PropertyCurrencies.All)
{
    <option value="@code">@label</option>   <!-- rompe el fichero entero -->
}
```

`@code` en posición de valor se lee como **la directiva `@code`**. Tres errores
—`RZ9979`, `RZ2005`, `RZ1017`— que señalan a la columna del `<option>` y hablan
de bloques de código delimitados, que es lo último que uno está escribiendo
ahí. Es de la misma familia que el `P@Priority` del apartado 9: Razor
interpretando como sintaxis algo que iba literal. Se renombró la variable.

### Decisiones

| Decisión | Por qué |
|---|---|
| Sin propiedad en la sesión, **no se inventan valores por defecto** | Es lo contrario de lo que hace `BookingService`, y a propósito: allí un impuesto supuesto deja la pantalla andando con un aviso en el log; aquí se enseñaría **dentro de un formulario**, y guardarlo escribiría el dato inventado encima del real |
| Apagar el switch **no borra** el número de WhatsApp | Lo normal es apagar el concierge una temporada, no cambiar de teléfono |
| El botón de guardar compara el formulario entero contra lo guardado | Con una bandera en cada `@onchange`, teclear 17 y volver a dejar 16 seguiría ofreciendo guardar algo que ya no cambia nada |
| El resumen lleva un ejemplo con cifras: «$10.000 → $11.600, anticipo $3.480» | Dos porcentajes sueltos se leen igual de plausibles. Un 1,6 % tecleado como 16 solo se delata con el importe delante |
| Se avisa, y **no se impide**, que la entrada vaya por delante de la salida | El hotel puede querer eso; el inventario sigue cuadrando porque las medias celdas cuentan noches y no horas. Lo que no puede es pasar desapercibido |
| El slug quita acentos por descomposición Unicode | «Cabañas» tiene que dar `cabanas`. Una tabla de reemplazos escrita a mano se queda corta en cuanto aparece una diéresis |
| El menú pasa a **«Propiedad»**, en singular | «Propiedades» prometía un listado que la pantalla no tiene. La ruta `/hospitality/properties` se respeta como estaba, igual que con `/hospitality/promo-codes` |

### Verificado en el navegador, contra la base real

- Anticipo al **40 %** → guardar → el alta propuso **$1.972** sobre $4.930. Con
  el 30 % de antes, $1.479.
- Concierge **apagado** → navegando por el menú (mismo circuito, sin recargar)
  el botón de WhatsApp del panel de detalle salió deshabilitado **con su
  motivo**. Es la prueba de que `InvalidatePolicy()` hace lo que dice.
- El botón de guardar nace deshabilitado y se apaga al descartar los cambios.
- La fila quedó **exactamente como estaba**: 16,00 · 30,00 · 1 · 15:00 · 12:00.

**Durante esa comprobación el anticipo salió $1.479 en vez de $1.972**: había un
segundo `* 0.3m` en `SetDepositMode` que el primer barrido no vio. Lo cazó el
navegador, no el compilador ni las pruebas —las dos cuentas eran válidas, solo
que una usaba la constante vieja— y es el motivo por el que esta pasada no se
podía saltar.

---

## 19. Vista de Unidades — `/hospitality/units`

La primera de las cuatro que faltaban de Hospitality, y la que cierra el
inventario. Nace contra SQL Server, como Cupones, Extras y Propiedad.

### Cinco tablas que ya estaban enteras

`core.Units`, `core.UnitCategories`, `core.Amenities`, `core.UnitAmenities` y
las fotos existen desde la migración inicial con todo lo que la pantalla
necesita: portada, orden, texto alternativo, clave de icono, estado, m²,
borrado lógico y `RowVersion`. Montar un mock habría sido un almacén paralelo
de algo ya guardado.

El aislamiento no se repite en el servicio: las tablas llevan filtro global por
propiedad y por borrado lógico en `AppDbContext`, y `core.UnitAmenities` lo
hereda navegando a su unidad. Por eso ninguna lectura de `UnitService` nombra
`PropertyId` ni `IsDeleted`.

### Lo que esta pantalla destapó

Es el tercer caso del mismo patrón, después de `core.Addons.PricingType` y del
switch de WhatsApp. **La semilla escribía las unidades con lo justo para
cotizar** —nombre, categoría, tarifa y capacidad— y dejaba en blanco m²,
descripción, fotos y amenidades, con las ocho en `Active`. No era una
limitación del esquema: las columnas y las dos tablas hijas estaban desde el
principio.

Dicho de otro modo: la pantalla no reveló que faltara nada en la base, reveló
que **nadie había escrito ahí** porque no existía la vista que lo hiciera.

### Lo que se ve

Tira de indicadores, barra de filtros, y dos modos —tabla y tarjetas— porque
una unidad se repasa en lista pero se compara por su foto. Modal de alta y
edición, menú de estado en la fila, y las amenidades como relación real y no
como texto.

**81 pruebas** en `tests/.../Units/`.

---

## 20. Vista de Pagos — `/hospitality/payments`

El libro de cobros y reembolsos contra `core.Payments`. La tabla existe desde
la migración inicial, está sembrada desde las reservas, y tiene dos cosas que
un mock no podría imitar:

- El **índice único de `(Provider, ProviderEventId)`**, que es lo que da
  idempotencia al webhook: el mismo evento repetido no cobra dos veces.
- Las **tres claves foráneas `Restrict`**, que impiden que una fila de dinero
  desaparezca por arrastre al borrar otra cosa.

### Todas las escrituras recalculan `Bookings.PaidAmount`

No suman ni restan el importe del movimiento: **releen y suman las filas de
pago de la reserva**. Esa columna es una caché de lo que dice `core.Payments`,
y mantenerla por incrementos acumula desvíos en cuanto un reembolso falle a
medias o una fila se corrija a mano. Recalcular cuesta una consulta y no puede
divergir.

### Un reembolso es una fila nueva, no una fila tocada

El libro es un registro de hechos y **el cobro ocurrió**. Devolver dinero
escribe un movimiento aparte; el cobro original solo cambia de estado a
`Refunded` cuando ya no queda nada por devolver. Así un reembolso parcial deja
las dos verdades visibles —lo que entró y lo que salió— en vez de sobrescribir
la primera.

### La migración que hizo falta: `RefundLinkAndReason`

Dos columnas en `core.Payments` y un índice:

| Añade | Para qué |
|---|---|
| `RefundsPaymentId` (`Guid?`) | Ata el reembolso al cobro que devuelve. Sin esto, la fila nueva es dinero que sale sin decir de dónde |
| `RefundReason` (`string?`) | El motivo, que es lo primero que se pregunta al revisar una devolución |
| `IX_Payments_RefundsPaymentId` | Para traer los reembolsos de un cobro sin recorrer la tabla |

### Lo que se ve

Indicadores, tira de métodos de cobro, filtros, tabla, y tres modales: cobrar,
reembolsar y el detalle del movimiento. El modal de cobro usa el calendario del
tema y **mantiene en C# el tope de «no se cobra en el futuro»**: la regla de
negocio no puede depender de que el control la respete.

**68 pruebas** en `tests/.../Payments/`.

---

## 21. Vista de Reportes — `/hospitality/reporting`

Cuatro pestañas sobre los mismos datos: **Finanzas**, **Canales**,
**Ocupación** y **Hoja del día**.

### El `.xlsx` es un libro de verdad, no un CSV renombrado

La diferencia no es cosmética. Aquí **los importes son números** con formato de
moneda, no texto con signo de pesos: se suman, se ordenan y se grafican sin
tocarlos. En un CSV, «$1,234.00» llega como texto en cuanto la configuración
regional de quien lo abre no coincide con la de quien lo generó, y entonces no
se puede sumar una columna.

Son **cuatro hojas** en vez de un bloque largo, porque cada sección tiene una
forma distinta y mezclarlas obliga a dejar columnas vacías entre ellas, que es
justo lo que rompe el autofiltro y las tablas dinámicas. Lo construye
`ReportWorkbook` con ClosedXML, la única dependencia nueva del paquete.

### Lo que se imprime no es lo que se ve

La hoja del día y el reporte entero se imprimen, y las tablas paginadas
tendrían que dejar fuera lo que no cupiera en la página actual. Por eso cada
pestaña paginada acepta un parámetro `Printing`: al imprimir se expande a la
lista completa, se pinta, y se vuelve a cortar en el `finally`. Verificado
contando filas del DOM en el momento de la llamada —9 en pantalla, 10 en
papel—, espiando `auraStayPrint` para no abrir el diálogo bloqueante del
navegador.

El pie de la tabla de ocupación **suma todas las unidades, no la página**: un
total que cambia al pasar de página no es un total.

**44 pruebas** en `tests/.../Reporting/`.

---

## 22. Vista de Sincronización iCal — `/hospitality/ical-sync`

Importar y exportar calendarios con Booking, Airbnb, Expedia y otras OTAs.
Alcance V1: solo iCal bidireccional, sin Channel Manager XML ni mapeo de
tarifas.

### `core.IcalFeeds` ya existía; faltaban dos columnas

La tabla estaba desde la migración inicial, con su índice único
`(UnitId, Platform)` y el enum de plataformas completo. La migración
`IcalExportTokenAndEventCount` añade lo justo:

| Columna | Por qué |
|---|---|
| `Units.IcalExportToken` | **El enlace que se exporta es uno por unidad**, no uno por feed: el mismo se pega en Booking y en Airbnb. El `ExportToken` que ya existía vive en el feed, o sea uno por plataforma, lo que obligaría a dar de alta una importación solo para poder exportar |
| `IcalFeeds.LastEventCount` | El «4 eventos» que la tabla enseña junto a la última sincronización |

`BlockKind.ExternalIcal` no tocó el esquema: los enums se guardan como cadena
por `ValueConverter`, así que bastó una entrada en el mapa.

### Qué es real y qué está simulado

Conviene tenerlo claro porque la pantalla no lo aparenta:

- **Real**: los feeds, el interruptor de activo, los tokens y el resultado de
  cada sincronización. Todo sobrevive a recargar.
- **Simulado**: la descarga del `.ics`. No sale ni una petición HTTP.

La simulación es **determinista a partir de la URL**, no aleatoria. Con un
resultado al azar un feed sano se pondría rojo solo, y «Reintentar fallidos»
parecería arreglar cosas que nunca se rompieron. Cuatro reglas: la dirección
tiene que ser `https://`, tiene que acabar en `.ics`, un host bajo `.invalid`
—el TLD que el RFC 2606 reserva para que nunca exista— siempre falla, y el
resto es válido con un número de eventos derivado del hash de la URL. Así el
feed roto de la semilla **falla igual en cualquier máquina**.

### La simulación no inventa bloqueos, a propósito

`BlockKind.ExternalIcal` existe y está documentado como el sitio donde la
sincronización real escribirá, pero **hoy nada escribe en `core.ManualBlocks`**
desde aquí. Esa tabla la leen Disponibilidad, el calendario y el reporte de
ocupación: meterles bloqueos inventados por una simulación haría que tres
pantallas enseñaran fechas ocupadas que nadie reservó, indistinguibles de las
de verdad.

Por eso el indicador de bloqueos externos sale de `LastEventCount`: dice lo que
los feeds declararon traer, que es lo único que aquí se sabe.

### El `.ics` que se exporta

Es real, generado desde reservas y bloqueos manuales. Lo que más fácil se rompe
y por eso se verificó a mano: `DTSTART;VALUE=DATE:20261126` con
`DTEND;VALUE=DATE:20261128`, y la reserva siguiente empezando el 28. **Fin
exclusivo**, sin hora, que es lo que evita el desfase de un día entre husos.

El token se genera con `RandomNumberGenerator` la primera vez que alguien copia
el enlace, y regenerarlo invalida el anterior con su confirmación.

---

## 23. Vista de Agenda del resort — `/events/agenda`

La primera del módulo Events. Actividades públicas: yoga, sonoterapia, DJ al
atardecer, cine en la playa.

### Cero migración

`events.ResortActivities` existe desde la migración inicial con **exactamente**
los ocho campos que la pantalla necesita: título, descripción, fecha, hora de
inicio, hora de fin opcional, ubicación, cupo opcional y publicada. Hasta el
índice por `(PropertyId, ActivityDate)` estaba puesto. La tabla solo estaba
vacía.

### La semilla es relativa a hoy

Se siembran la semana en curso y la siguiente **contando desde el día en que se
ejecuta**. Con fechas escritas a mano la agenda sería pasado en dos semanas, y
«Actividades hoy» y el cuadrante semanal —que es lo que esta pantalla enseña—
saldrían siempre vacíos.

Dos casos están sembrados porque son los que rompen el render: una actividad
**sin hora de fin** (enseña solo la de inicio) y otra **sin cupo** (pill
«Acceso libre» en vez de «Máx. N personas»).

### La semana empieza en lunes, y el domingo es el caso que rompe

`DayOfWeek` numera el domingo como 0, así que usarlo tal cual mueve el cuadrante
entero una casilla y nadie lo nota hasta que alguien busca el taller del jueves
y le sale en miércoles. `AgendaWeek.Of` desplaza el índice para que el lunes sea
0, y hay una prueba dedicada al domingo.

### El atajo de repetir

Al crear —nunca al editar— se pueden marcar días de la misma semana con siete
chips `L M X J V S D`. El día de la propia actividad sale marcado y bloqueado, y
las fechas se deduplican: marcar el día que ya tiene la actividad no crea dos
clases idénticas a la misma hora y en el mismo sitio.

No aparece al editar a propósito: convertir una actividad en siete al guardar un
cambio de hora no es lo que nadie espera de un botón que dice «Guardar cambios».

### Duplicar crea un borrador, y un día después

Duplicar sirve para repetir una clase. Una copia publicada encima de la original
dejaría dos actividades idénticas a la vista del huésped hasta que alguien
corrigiera la fecha.

### Tres cosas que solo se vieron mirando la pantalla

1. **`ti-calendar-week` y `ti-users-group` no existen** en esta versión de
   Tabler: dos indicadores salían con el círculo de color vacío. Un icono
   inexistente no da error, mide 0 px de ancho. Desde aquí, los iconos nuevos se
   comprueban midiendo antes de darlos por buenos.
2. **`bg-secondary` en esta plantilla es naranja**, no gris. La ubicación y la
   pill «Pasada» salían como si avisaran de algo. La convención del proyecto para
   un badge neutro es `bg-light text-muted`, con 20 usos frente a 1.
3. **Los puntos de publicada medían 0×0.** Un `.badge` sin texto dentro colapsa.
   Ahora llevan tamaño propio.

---

## 24. Vista de Solicitudes privadas y bodas — `/events/leads`

Bandeja de leads: bodas, lunas de miel, cenas privadas y grupos de más de 20
huéspedes. Alcance V1: recibir, seguir, confirmar o descartar. Sin banquetes,
sin cotizador de platillos y sin facturación.

### La regla de una boda por día la impone la base, no la pantalla

Esto es lo importante de este apartado. `events.PrivateEventInquiries` ya traía
dos restricciones de verdad desde la migración inicial:

```
UX_PrivateEventInquiries_OneWeddingPerDay
  unique, filtrado: [BlocksWeddingDate]=1 AND [Status]='confirmed'
CK_PrivateEventInquiries_Guests  ->  [EstimatedGuests] >= 1
```

Comprobado **saltándose la aplicación por completo**, con un `UPDATE` directo
contra SQL Server:

```
SQL lo rechazó, error 2601
Cannot insert duplicate key row ... with unique index
'UX_PrivateEventInquiries_OneWeddingPerDay'
estado tras el intento: in_review
```

Eso cambió el diseño del servicio. La comprobación previa existe solo para
**poder nombrar la otra boda** en el mensaje —«Ya existe una boda confirmada
para el 15 dic 2026 (Boda Sofía & Marc)»—; la que de verdad impide el choque es
la del índice. Y como entre comprobar y guardar cabe otro coordinador
confirmando la misma fecha, **el guardado atrapa el error 2601** y lo traduce.
Sin eso, el segundo coordinador vería una traza de SQL en pantalla.

Nota de método: `sqlcmd` deja `QUOTED_IDENTIFIER` en `OFF` por defecto y los
índices filtrados exigen `ON`. Hace falta la bandera `-I`, o el `UPDATE` falla
con el error 1934 antes de llegar a la restricción que se quería probar.

### Los coordinadores son usuarios reales

`AssignedToUserId` es clave foránea contra `auth.Users`, así que no se puede
inventar una lista de nombres. Salen los activos, que hoy son **Recepción y
Gerencia**. Dar de alta coordinadores de verdad es gestión de usuarios y vive en
otra pantalla, la misma que sigue sin existir.

### El tablero no es de arrastrar y soltar

Mover una tarjeta a «Confirmada» puede chocar con la regla de bodas, y un
arrastre que se deshace solo al soltar, sin poder enseñar el motivo, se siente
roto. Los botones dicen a dónde va la tarjeta y pueden explicar la negativa.

Desde «Nuevas» se avanza o se descarta; desde las columnas finales el único
movimiento es volver a revisión, que es lo que se hace cuando un cliente
reaparece.

### «Abiertas» es el estado de arranque, y no es un estado de la base

El filtro abre en Nuevas + En revisión. Una bandeja de leads que abre enseñando
también las descartadas hace que lo urgente —lo que lleva horas sin respuesta—
comparta sitio con lo que se cerró hace meses. Por eso `StatusFilter` es un tipo
aparte de `InquiryStatus`, y «Limpiar» vuelve a Abiertas, no a Todas.

### Precarga por URL, y el lado que falta

La pantalla lee `?newInquiry=true&guests=25&date=2026-12-10` y abre el alta
rellena. El caso es una reserva de más de 20 huéspedes, que deja de ser una
reserva normal. **Hoy nada manda a nadie aquí**: está implementado el lado que
recibe, para que el modal de reservas solo tenga que enlazar cuando se le añada
el aviso.

### `Bloquear unidades` salta, pero no precarga todavía

El botón navega a `/hospitality/manual-blocks` con `from`, `to`,
`kind=PrivateEvent` y `note` en la URL. **Bloqueos manuales no los lee**: sigue
montada sobre `ManualBlockMockService`. El salto lleva al sitio correcto; la
precarga entrará cuando esa slice pase a SQL, sin tocar nada de Solicitudes.

### Un fallo propio de Blazor, distinto a los otros tres

La precarga llamaba a `NavigateTo` dentro de `OnInitializedAsync` para limpiar
la query. Navegar mientras el componente se monta **descarta el estado que la
precarga acababa de poner**, y el modal no llegaba a abrirse nunca: la URL
quedaba limpia y la pantalla, vacía. Movido a después del primer render.

**64 pruebas** entre Agenda (29) y Solicitudes (35), en `tests/.../Events/`.

---

## 24-bis. Lo transversal de estas seis vistas

### El mismo fallo tres veces: `OnSubmit` es un `Func`, no un `EventCallback`

En iCal, en Agenda y en Solicitudes pasó lo mismo: **se guardaba en la base y la
tabla seguía enseñando la lista de antes, con el modal abierto encima**. Blazor
repinta el componente que lanzó el evento —el modal— pero no la página que lo
contiene, porque un `Func<,>` no es un `EventCallback`.

Cupones ya llamaba a `StateHasChanged()` por esta razón, y las tres veces fue
copiar el patrón sin copiar la línea que lo hace funcionar. Es la trampa más
cara de la sesión: el fallo no se ve en el build, no se ve en las pruebas, y en
la base los datos están bien.

### El paginador sale de Reportes a `Common/Ui/Paging`

`PageSlice<T>` y `TablePager` nacieron dentro de la slice de Reportes. Con cinco
componentes usándolos, dejarlos ahí obligaba a Agenda y Solicitudes a depender
de Reportes, que es justo lo que la arquitectura por slices evita. Van a
`Common/Ui/Paging/` con su propio `_Imports.razor`, porque las carpetas fuera de
`Components/` no heredan los usings del framework, y un `@using` en
`Features/_Imports.razor` los deja disponibles en todas las slices.

Dos reglas que el paginador hace cumplir, las dos salidas de verificar:

- **Se ve aunque todo quepa en una página**, con los botones desactivados. Antes
  se escondía, y el resultado era peor: unas tablas lo tenían y otras no según
  el día, lo que se lee como un olvido.
- **Filtrar desde la última página no deja una página vacía**: `PageSlice.Of`
  recorta al total. Y al revés, **cambiar un dato no te devuelve a la página 1**,
  porque trabajar una bandeja larga sería imposible.

### Los calendarios pasan al Flatpickr del tema

Cupones, Pagos y Motor de precios. En Cupones las dos fechas se vuelven **un
rango**, y desaparece el apaño que empujaba la fecha de fin cuando quedaba antes
que la de inicio.

`OnChange` de `FlatpickrBlazor` es un `Action<List<DateTimeOffset>>`, **no un
`EventCallback`**: los manejadores devuelven `void` y tienen que volver al
contexto del circuito con `InvokeAsync` para repintar. Es la misma familia de
trampa que la de `OnSubmit`.

Las **horas** siguen con `<input type="time">` del navegador, como en
Reservaciones y Propiedad: es un reloj, no un calendario.

### Los identificadores pasan a inglés

Nombres de migración (`Inicial` → `Initial`, `IdentityEnAuthUsers` →
`IdentityInAuthUsers`, `HoraDeEntradaYSalidaEnLaReserva` →
`BookingCheckInAndCheckOutTime`) y nombres de métodos de prueba. El castellano
se queda donde se lee: la prosa, los comentarios y todo lo que ve el usuario.

> **Reforzado el 28 de noviembre**, porque esto escrito así no bastó: en el
> apartado 25 y en el 26 se colaron **diez métodos de prueba en castellano**
> —`Un_telefono_que_no_sirve_no_produce_enlace`,
> `El_bit_cero_es_lunes_y_no_domingo`— en un repositorio donde las otras
> ochocientas estaban en inglés.
>
> **El punto que se escapa son siempre los tests**, y tiene explicación: el
> nombre de un test es una frase descriptiva, así que sale en el idioma en que
> se piensa el caso. No es una excepción: **si la frase en inglés pierde el
> matiz, el matiz va en el `<summary>`**, que para eso está.
>
> La regla pasó a [`CLAUDE.md`](CLAUDE.md), que es donde la lee quien empieza,
> con el `grep` que la comprueba antes de cerrar un cambio. Una convención que
> solo vive en un párrafo a mitad de una bitácora de 2.300 líneas no es una
> convención, es un recuerdo.

### Una trampa de Razor nueva

Dentro de un atributo delimitado por comillas **no hay forma de escribir `""`**
—la cadena vacía de C#— sin pelearse con el escapado: `@oninput="e => _x =
e.Value?.ToString() ?? """` da `CS1525`. La salida es extraer el manejador a un
método. Se repitió en los dos modales nuevos antes de aprenderlo.

---

## 25. Reglas de tarifa contra la base — el primer mock que sale

Cuatro vistas leían de mocks. Sale la primera, y se elige **Reglas de tarifa**
en vez de Disponibilidad —que es la que esta bitácora venía poniendo primera—
por dos motivos: es la única de las cuatro que **no comparte almacén con
ninguna otra** (Disponibilidad y Bloqueos manuales se reparten la misma lista
de bloqueos, así que tienen que pasar juntas), y es la que desbloquea el
pendiente de dinero: mientras las reglas se regeneraran en cada arranque, no
tenía sentido enchufarlas al motor.

`core.RateRules` ya estaba entera y sembrada: 15 filas, 14 activas, sobre 5 de
las 8 unidades. No hizo falta migración.

### Lo que se hizo, y lo que deliberadamente no

| | |
|---|---|
| **Nuevo** | `RateRuleService` sobre `core.RateRules`, y `RateRuleResolution` con el criterio |
| **Repuntado** | `/hospitality/rate-rules` y `/hospitality/pricing` |
| **Conservado** | `RateRuleMockService`, que sigue siendo el generador de la semilla |
| **Sin tocar** | `PricingEngineMock`. Las reglas ya persisten; que el motor las lea es el paso siguiente |

### La decisión de fondo: el criterio no se reescribió, se sacó

Al escribir el servicio nuevo había dos caminos. El corto era reimplementar
dentro de él la resolución —prioridad, desempate por fecha de alta, veredicto
del traslape, orden de la lista, KPIs—. El resultado habrían sido **dos copias
del mismo criterio**: una en el servicio que cobra y otra en el que siembra.

Esa es exactamente la forma de fallo que esta bitácora lleva anotada cuatro
veces: los dos `* 0.3m` del modal de alta, los dos `CultureInfo("es-MX")`, los
dos catálogos de cupones, el `RoomSubtotal` derivado. **Dos cuentas válidas de
las que solo una usa el dato bueno**, y ni el compilador ni las pruebas
distinguen cuál.

Así que el criterio se extrajo a `RateRuleResolution`: estático, puro, se le
pasan las reglas y contesta. Lo usan el servicio de SQL y el mock de la
semilla, y tiene un efecto que no se buscaba y es el mejor de los tres: **las
33 pruebas que ya existían sobre el mock cubren hoy la lógica que ejecuta la
pantalla contra la base.** Lo que cambió de dueño fue el almacén, no el
criterio, y las pruebas lo demuestran sin haberlas tocado.

### La instantánea en memoria, y por qué no es pereza

El servicio lee reglas y unidades **una vez por circuito** y las escrituras
refrescan la copia. No es el patrón de las otras diez vistas, y la razón es
que la pregunta que hace esta pantalla no es «dame una página de filas» sino
«¿quién cobra esta noche?», una vez por noche de la estancia —y el simulador
del motor la hace para los catorce días de la cinta—. Resolver contra SQL
sería un viaje por noche.

Es el mismo razonamiento con el que Cupones y Servicios premium filtran en
memoria, y el mismo límite: vale porque son decenas de filas. Cuando dejen de
serlo, la salida es paginar la tabla, **no** resolver fila a fila contra SQL.

### Tres cosas que el paso a SQL cambió de verdad

**`CurrentStaff = "Gerencia"` desapareció.** Llevaba en la tabla de
hardcodeados «a la espera de otros módulos», y lo que faltaba no era un módulo:
era que la tabla guardara el autor. `core.RateRules.CreatedByUserId` es una FK
a `auth.Users`, así que ahora la regla la firma quien está en la sesión y el
nombre se lee con un `LEFT JOIN`, igual que en Pagos y Solicitudes. Quedan dos
constantes iguales en `ManualBlocks.razor` y `Availability.razor`, que salen
con su slice.

**El alta en lote se volvió todo-o-nada sin pedirlo.** En el mock era un
`AddRange` sobre una lista y la distinción no existía. Contra la base es una
sola `SaveChangesAsync`, así que o entran las cuatro cabañas o ninguna.

**Y una escritura ahora puede negarse.** `CreatedByUserId` no admite `null`:
sin sesión no hay a quién atribuir la regla, y el servicio lo rechaza en vez de
inventar un GUID. Es el mismo criterio que `SessionUser` aplica en
Reservaciones —ante la duda, `null` y no un identificador fabricado—.

### La prueba que faltaba: el cast entre las dos máscaras de días

La traducción de los días de la semana es `(RuleDays)(byte)row.DaysOfWeekMask`,
y se apoya en que **las dos enumeraciones ponen el lunes en el bit 0**. Es
cierto hoy, son dos enumeraciones independientes, y reordenar cualquiera de las
dos **seguiría compilando sin un warning**.

Lo que pasaría es que las reglas cobrarían en días distintos de los que
gerencia marcó: un recargo de fin de semana aplicado de lunes a miércoles.
Misma familia que la insignia «finde» que no coincidía con su propia fila.
`RateRuleMaskMappingTests` ata los valores: los siete bits uno por uno, los dos
atajos compuestos, el ida y vuelta, que `All` sean exactamente siete, y que el
bit 0 sea lunes y no el domingo de `DayOfWeek`.

**28 pruebas nuevas. De 776 a 804, todas en verde.**

### Verificado contra la base real, y dónde está el límite

Build limpio —0 errores, 0 warnings— y 804/804. Y la pantalla se pidió por
HTTP con sesión de Gerencia, contra SQL Server:

| Qué | Resultado |
|---|---|
| KPIs | 14 activas · 5 vigentes hoy · «Puente de Noviembre» (05 dic, Cabaña Marea) · 5 / 8 unidades |
| Tabla | 14 reglas, paginadas 1–10 de 14 |
| Chips de día | **41 encendidos de 70** |
| Autores | salen de `auth.Users` («Sistema» en las sembradas) |
| Motor de precios | resuelve «P5 Fin de Semana» el domingo 29 y tarifa base el lunes y el martes |

Los **41 de 70** son el dato que importa: es exactamente la cifra que la
verificación de la era del mock había anotado. Las máscaras cruzaron a SQL y
volvieron sin perder un bit —`Entre Semana Baja` = 15, `Fin de Semana` = 112,
las de temporada = 127— y el cast queda comprobado de punta a punta, no solo
por la prueba unitaria.

Un KPI sí cambió, y **no es un fallo**: «Vigentes hoy» pasó de 3 a 5. La
verificación anterior se hizo un jueves, en el que cobran las tres reglas de
`MondayToThursday`; esta es un sábado, en el que cobran las cinco de
`FridayToSunday`. La cifra depende del día de la semana a propósito, y esa es
justamente la distinción entre `Phase` y `AppliesOn` que el modelo lleva
documentada.

> **El límite, dicho claro: solo está verificada la lectura.** Alta, edición,
> interruptor de fila y borrado compilan y siguen el patrón de los otros diez
> servicios, pero **no se han ejercitado**. Las escrituras van por el circuito
> interactivo de Blazor, que no se puede conducir por HTTP, y la extensión del
> navegador no estaba conectada. La pasada de navegador de esta pantalla sigue
> pendiente, como ya estaba —ahora con más que comprobar, porque antes las
> escrituras iban a una lista en memoria y ahora van a la base.

### Lo que queda de los mocks

| Vista | Estado |
|---|---|
| Disponibilidad | mock · **va junta con la siguiente** |
| Bloqueos manuales | mock · comparte el almacén de bloqueos con Disponibilidad |
| Motor de precios | lee las reglas de SQL, pero `PricingEngineMock` sigue cotizando con su recargo fijo |

**Once vistas leen de SQL Server y tres no.** Y el reparto de las dos que
quedan ya no es «pasar una vista»: es decidir quién es el dueño de
`core.ManualBlocks`, que es la nota de arquitectura (1) de esta bitácora. El
momento natural que anunciaba —«al entrar EF Core»— es ahora.

---

## Fallos encontrados y corregidos

Los que costaron tiempo y conviene no repetir:

| Fallo | Causa | Dónde quedó documentado |
|---|---|---|
| `@onchange` renderizado como atributo HTML literal, **sin error ni warning**; el componente quedaba mudo | Las carpetas fuera de `Components/` no heredan su `_Imports.razor`; sin `Microsoft.AspNetCore.Components.Web`, Razor no reconoce la directiva | README, sección de saneado |
| `Value="Value"` pasaba la cadena literal `"Value"` | En un parámetro **de tipo `string`**, un valor entrecomillado sin `@` es literal. Con otros tipos sí se interpreta como C#, que es lo que engaña | README, trampas de Razor |
| El render moría en el navegador con `InvalidCharacterError`, no al compilar | Un comentario `@* … *@` dentro de la lista de atributos de una etiqueta se convierte en nombre de atributo. **Ocurrió dos veces** | README, trampas de Razor |
| Un `type="search"` puesto desde fuera se perdía | Un atributo explícito en el marcado del componente gana a `@attributes="AdditionalAttributes"` si va después. Por eso `TextField` tiene un parámetro `Type` | README, trampas de Razor |
| El bloqueo se creaba pero el modal no cerraba ni la cinta se redibujaba | `OnSubmit` es un `Func<>` (hace falta para devolver los conflictos; un `EventCallback` no devuelve nada), así que Blazor no re-renderiza la página | Comentario en `Availability.razor` |
| El seed colocaba bloqueos encima de reservas | Fechas fijas contra un seed de reservas que ocupa las unidades a su aire. Lo cazó el test `Dentro_de_una_fila_ninguna_barra_se_encima_con_otra`; ahora cada bloqueo busca un hueco real | README, sección de Disponibilidad |
| Regla CSS muerta: `.flatpickr-calendar { z-index: 1060 }` | El tema ya trae `.flatpickr-calendar.open { z-index: 105 !important }`. Se quitó en vez de dejarla sin efecto | — |
| Sombreado de fin de semana invisible | Usaba `--light-rgb`, que en el tema es casi blanco. Se cambió a un tinte sobre `--dark-rgb` | — |
| El modal de edición cambiaba de título a mitad del cierre | La página soltaba el bloqueo editado en `CloseModal`, pero el título y el botón se leen del parámetro y el modal sigue pintándose durante la animación de salida. Se suelta al abrir el siguiente. **Es el mismo fallo que el panel de detalle ya tenía documentado**, cometido otra vez en sitio nuevo | Comentario en `ManualBlocks.razor` |
| Ids del multi-select hechos con `GetHashCode()` | Dos unidades pueden colisionar y emparejar una etiqueta con la casilla de otra. Se pasó a índice del bucle | Comentario en `QuickBlockModal.razor` |
| La pill de prioridad salía literalmente como `P@Priority`, **sin error ni warning** | Razor ve el patrón de una dirección de correo —palabra, `@`, palabra— y deja el `@` tal cual para no obligar a escapar los correos en el marcado. Hace falta `P@(Priority)`. Solo se vio al mirar el HTML; un `-@` delante (como en `id="rr-active-@rule.Id"`) sí funciona, porque el guion no es carácter de palabra | Comentario en `RateRulePriorityPill.razor` |
| El alta guardaba el descuento de un cupón que no existía | `ResolvePromoAsync` avisaba en el log y seguía: la reserva quedaba con el importe descontado y `PromoCodeId` en `null`. El origen estaba antes, en que el modal validaba contra la tabla de cupones del motor y el alta contra `core.PromoCodes`. Ahora el catálogo sale del store ya filtrado y, si aun así no resuelve, el alta falla | Apartado 14 |
| El campo de adultos aceptaba diez dígitos | El `max` del HTML no frena nada y el `[Range]` solo salta al enviar. Lo que no es obvio del arreglo: recortar el modelo no repinta el campo, porque para Blazor el valor no cambió respecto a lo que él cree que hay. Hace falta cambiar la `@key` | Apartado 14, comentario en `NewBookingModal.razor` |
| El mensaje de error del alta se escribía detrás del backdrop | La cinta vive en la página y el modal se queda abierto encima, así que el aviso de «unidad ocupada» no lo leía nadie. El modal pasó a tener su propio hueco de mensajes, lo que obligó a que `OnCreate` devuelva el resultado | Apartado 14 |
| El descuento por estancia larga se cotizaba y **no se guardaba** | El modal llevaba el porcentaje del cupón al borrador, pero no el 8 % de las siete noches: el total en pantalla y el que se escribía diferían en un 8 %. Invisible mientras los datos vivían en memoria; un error de facturación al pasar a SQL. El arreglo no fue añadir el campo que faltaba, sino que **haya un único traslado** de cotización a reserva (`BookingPricing.WithQuote`) al que llamen el modal y la prueba | Apartado 13, comentario en `Booking.cs` |
| El subtotal de alojamiento se derivaba de `tarifa × noches` | Con recargo de fin de semana la tarifa media tiene decimales que no reparten: 7 noches de $12.750,00 dan $1.821,43 y multiplicar devuelve $12.750,01. Un derivado no puede representar un dato; `RoomSubtotal` pasó a fijarse, conservando la derivación como respaldo. Lo cazó la prueba de cotización al comparar contra el motor | Apartado 13 |
| `CurrentUses` llevaba en cero con 74 reservas apuntando a esos cupones | **No es el servicio**: `BookingService.CreateAsync` sí incrementa el contador al redimir. Es la semilla, que escribe las reservas directamente en la tabla —sin pasar por el servicio, que es lo suyo— y ponía el contador a 0 a mano. Nadie lo notó porque ninguna pantalla lo enseñaba; la barra de usos de Cupones lo habría enseñado mintiendo. La semilla ahora lo deriva de las propias reservas que siembra, y la base existente se cuadró con el script | Apartado 16 |
| El aviso de mínimo de noches contradecía la tabla de al lado | `Resolve` mira una noche suelta y no puede comprobar `MinNights`, así que aplicaba una tarifa de tres noches mínimo a una estancia de una. La cinta decía «P10 no aplica» con P10 pintada en la fila. El simulador sí conoce la estancia entera y ahora la descarta | Apartado 15, comentario en `PricingSimulator.Contenders` |
| La insignia «finde» no coincidía con la regla de su propia fila | Se escribió viernes-sábado por costumbre, pero el resto de la aplicación define el fin de semana como `RuleDays.FridayToSunday`. El domingo salía con la regla «Fin de Semana» y sin insignia, y la tabla se leía como si el motor se hubiera equivocado | Comentario en `NightLine.IsWeekend` |
| Las casillas de los extras se pintaban medio fuera de su caja | `form-check` en el contenedor trae un `padding-left` que la casilla compensa con margen negativo; dentro de una caja con borde, eso la saca. Se quitó la clase del contenedor y se dejó solo en el `input` | Comentario en `PricingEngine.razor` |
| El fichero `.razor` entero no compilaba por llamar `code` a una variable de bucle | `value="@code"` se lee como **la directiva `@code`**. Tres errores —`RZ9979`, `RZ2005`, `RZ1017`— que señalan a la columna del `<option>` y hablan de bloques de código delimitados. Misma familia que el `P@Priority`: Razor interpretando como sintaxis algo que iba literal | Apartado 18, comentario en `Properties.razor` |
| El anticipo seguía saliendo al 30 % con la propiedad puesta al 40 % | Había **dos** `* 0.3m` en el modal de alta y el primer barrido solo cambió uno: el de `Recalculate`, no el de `SetDepositMode`. Ni el compilador ni las pruebas lo ven, porque las dos cuentas son válidas; solo una usa el dato bueno. Lo cazó la pasada de navegador | Apartado 18 |
| `RateRuleKpis` se comparaba por referencia | Un `record` con un miembro `IReadOnlyList<>` usa el comparador por defecto de ese miembro, que para una lista es igualdad de referencia: dos cálculos del mismo estado salían distintos. Un record que promete semántica de valor y no la cumple es peor que una clase que no la promete. Lo cazó el test `Los_kpis_no_cambian_al_filtrar`; se escribieron `Equals` y `GetHashCode` a mano | Comentario en `RateRuleKpis.cs` |

**Dos falsas alarmas propias**, corregidas en su momento: se afirmó que el
backdrop del panel no atenuaba (la inspección del DOM probó que sí) y que los
checkboxes de extras estaban rotos (un script propio los había pulsado dos
veces).

## Datos de desarrollo que dejó la verificación

Probar contra la base real deja rastro, y la semilla **no lo limpia**: solo
siembra si la base está vacía, así que volver a arrancar no deshace nada.

| Qué | Dónde | Cómo se quita |
|---|---|---|
| Cobro de $5.000 y paso a `confirmed` | `AUR-2026-0157` | Borrar la fila de `core.Payments`, la de `core.BookingStatusHistory`, y devolver `PaidAmount` a 0 y `Status` a `pending` |
| Reserva «Prueba Solape», Cabaña Coral, 26–28 nov | `AUR-2026-0164` | Borrar la reserva y su huésped nuevo |
| Reserva «Prueba Estancia Larga», Villa Arena, 8–16 mar 2027 | `AUR-2026-0165` | Igual |
| Reserva «Grupo Pereda Olvera», Cabaña Marea, 27–29 nov, con dos acompañantes, anticipo de $2.088 y entrada pactada a las 11:30 | `AUR-2026-0167` | Igual |

`AUR-2026-0166` **no** es de estas pruebas: la creó el usuario probando la
aplicación. No se toca.

Las dos reservas de prueba ocupan inventario, así que el guardia de solapes las
tendrá en cuenta hasta que se borren.

### El catálogo de cupones se tocó a mano

La semilla enriquecida del apartado 16 solo corre con la base vacía, así que a
esta base —ya sembrada— se le aplicó un script equivalente: mismas ids
deterministas, mismas fechas relativas a hoy. Lo que cambió:

| Qué | Por qué | Cómo se deshace |
|---|---|---|
| `CurrentUses` de los tres cupones originales, de 0 a 23, 26 y 25 | Es un contador derivado y había 74 reservas apuntando a esos códigos: era un dato falso, no un dato de prueba | No hace falta deshacerlo. Lo que había antes era el error |
| `VERANO15` pide 3 noches y `RESIDENTE20` pide 2, y las dos tienen límite de usos | Tres cupones idénticos dejaban los seis filtros y los cuatro indicadores vacíos. Ahora la base dice lo que `PricingCatalog` ya suponía | `UPDATE core.PromoCodes SET MinNights = 1, MaxUses = NULL` sobre esos dos códigos. **Es el cambio que puede sorprender**: el alta de reservas los sigue ofreciendo en cualquier estancia, mientras el motor ya los descarta en las cortas |
| Cinco cupones nuevos: `BIENVENIDA500`, `NAVIDAD25`, `TIKTOK10`, `SEMANASANTA12` y `PRENSA30` | Uno por estado, para que cada filtro de la pantalla tuviera algo que enseñar. Sus usos no tienen reservas detrás, y la semilla dice por qué en cada uno | Borrarlos. Sus ids van de `0199C0DE-0004-7000-8000-000000000003` a `...007` |

Lo que dejó la verificación de la pantalla **ya se deshizo**: el cupón
`AURA-Q5PN` que se creó para probar el generador está borrado, y `PRENSA30`
volvió a quedar apagado.

### El catálogo de extras también se tocó a mano, y por el mismo motivo

La semilla del apartado 17 —tipo de cobro, descripciones y el sexto extra— solo
corre con la base vacía. A esta base se le aplicó el script equivalente: los
seis extras tienen ya su `PricingType` y su descripción, y existe «Limpieza
diaria» ($180, por noche). No hace falta deshacerlo: el reparto escrito es el
mismo que `PricingCatalog` ya suponía, y antes la columna estaba en su valor
por defecto para todos.

> El script hay que correrlo con `sqlcmd -f 65001`. **No es opcional**: sin
> eso, sqlcmd lee el fichero como ANSI y los acentos entran mal —«dÃ­as»—, y
> como el `IF NOT EXISTS` ya no vuelve a tocar la fila, el texto malo se queda.

**Los apartados 17 y 18 no dejaron ningún otro rastro.** La fila de
`core.Properties` se cambió dos veces durante la verificación (anticipo al 40 %,
concierge apagado) y se devolvió a sus valores originales; se comprobó leyendo
la tabla, no la pantalla.

## Incidencias de la sesión

- **Bloqueo de `AuraStay.Web.exe`.** Dejar la aplicación corriendo bloquea el
  binario y rompe la compilación siguiente (`MSB3027`/`MSB3021`). Se detiene el
  proceso antes de cada build.
- **El `README.md` se vació** por un `perl -0pi` mal construido (manipular
  `@ARGV` dentro de una edición in-place). Se recuperó íntegro del fichero
  temporal donde había acabado el contenido. Entonces el repositorio no tenía
  git y no había red de seguridad; **ya está inicializado** (`fea44a3`,
  `92c6cf2`). Desde la sesión del 25 las ediciones in-place quedan prohibidas:
  se escribe a un temporal, se compara el tamaño y se mueve encima.

- **La red de seguridad es local y nada más.** `git remote -v` sale vacío: no
  hay copia fuera de este disco, que es justo lo que faltaba el día que se
  vació el `README.md`. Y el trabajo del 25 vive en la rama
  `bloqueos-manuales-y-reglas-de-tarifa`, 1 commit por delante de `main` y sin
  fusionar. Poner un remoto y empujar va **antes** del mapeo de base: escribir
  migraciones sobre un repositorio sin copia es el mismo riesgo otra vez.

- **La aplicación corriendo también bloquea el `.dll`, no solo el `.exe`.**
  `dotnet build -t:Compile` sirve para iterar con la app levantada —compila
  Razor y C# sin copiar nada a `bin/`—, pero `dotnet test` no: necesita el
  `.dll` en su sitio. Para cerrar una sesión con build y tests limpios hay que
  detener el proceso antes. El error que lo anuncia es
  `Failed to bind to address http://127.0.0.1:5152: address already in use`, y
  se despeja con `taskkill /IM AuraStay.Web.exe /F`, que libera el puerto y el
  binario de una vez.

- **Una medición de comprobación mal hecha, reportada como dato.** Al verificar
  los KPIs de Servicios premium se dijeron 50 ventas y $82.180 a partir de una
  consulta exploratoria con `LEFT JOIN`, que contaba extras de reservas
  canceladas y de otros meses. Lo bueno son 19 y $32.610, que es lo que la
  pantalla decía desde el principio. La consulta de comprobación tiene que
  reproducir la del servicio —`INNER JOIN` y agregación condicional—, no
  parecerse a ella.

---

## 26. Lista de invitados de un evento privado — la tabla que faltaba

Pedido así: en Solicitudes privadas, una opción nueva en Acciones —por ejemplo
en «Luna de miel Peralta»— que abra un modal con los invitados como avatares de
niños, niñas, mujeres, hombres, abuelos y abuelas, con buena iconografía y un
neutro.

### Lo primero que apareció: no había de dónde sacarlos

`events.PrivateEventInquiries` guarda `EstimatedGuests`, un entero, y nada más.
No hay lista de invitados de un evento privado en ninguna parte del esquema. La
única lista de personas que existía era `core.BookingGuests`, la de
acompañantes de una reserva, y esa solo lleva `Name`, `IsChild` y `SortOrder`:
ni siquiera para las reservas había con qué pintar seis avatares distintos.

Así que la pantalla no era una pantalla, era **una tabla nueva y su migración**.

### `events.InquiryGuests`

| Columna | Tipo | Por qué |
|---|---|---|
| `Id` | `uniqueidentifier` | |
| `InquiryId` | FK → `PrivateEventInquiries`, **Cascade** | Sin su solicitud un invitado no significa nada, y aquí no hay nada que auditar: es una lista de trabajo, no un pago |
| `Name` | `nvarchar(150)` | |
| `Kind` | `nvarchar(20)` | El avatar. `EventGuestKind` por `EnumMaps` |
| `Notes` | `nvarchar(200)` | Alergias, movilidad, con quién se sienta |
| `SortOrder` | `int` | El orden de captura es el que se enseña |

Índice por `(InquiryId, SortOrder)`, que es exactamente la consulta que sirve la
ficha entera.

**Sin `CHECK` que ate el número de filas a `EstimatedGuests`**, y es deliberado:
en una boda los nombres llegan con semanas de diferencia, así que la lista
incompleta es el caso normal, no el error. Y que lleguen **más** de los
estimados tampoco lo es —la estimación salió del primer correo y la lista es la
realidad—, así que la ficha lo dice («1 más de lo que estimó el cliente») y no
lo impide.

### El filtro global que EF Core pidió por su nombre

La tabla no tiene `PropertyId`: cuelga de su solicitud. La primera migración
salió con este aviso:

> EF10622: Entity 'PrivateEventInquiry' has a global query filter defined and is
> the required end of a relationship with the entity 'InquiryGuest'.

No es ruido. Significa que un `db.InquiryGuests` suelto **devolvería invitados
de solicitudes de otra propiedad**, porque el filtro del padre no viaja solo. Se
retiró la migración, se añadió el filtro navegando al padre —la segunda
excepción a la regla de no navegar en un filtro, después de `UnitAmenity`— y se
volvió a generar. Sin avisos.

La regla de compilar con cero warnings se ganó aquí el sueldo: el aviso era una
fuga de aislamiento, no un detalle de configuración.

### `EventGuestKind` y qué **no** es

Siete valores: `Unspecified`, `Girl`, `Boy`, `Woman`, `Man`, `SeniorWoman`,
`SeniorMan`.

**No es un campo de sexo ni de edad, y nada en el sistema decide a partir de
él**: no cobra, no restringe, no calcula. Es lo que un coordinador anota para
organizar un evento —cuántos menús infantiles, cuántas tronas, quién necesita
entrar sin escalones—, y el `<summary>` del enum lo dice con esas palabras para
que nadie lo tome después por otra cosa.

`Unspecified` es **el valor por defecto y una respuesta legítima**, no un hueco
por rellenar. Una lista que el cliente manda por correo trae nombres y nada más;
el avatar neutro es la respuesta correcta a eso. Un valor por defecto que fuera
una persona concreta —«Adulto», «Hombre»— convertiría la ignorancia en un dato.
La semilla lo enseña a propósito con dos invitados así en la boda.

### Iconografía: el fallo que solo se vio mirando

Primer intento: `ti-user` para mujeres y para hombres, separados por el color.
En pantalla eran **dos círculos idénticos**. Un color no es una categoría para
quien no distingue ese par de tonos, y la cuadrícula del resumen no tiene otro
trabajo que dejar contar de un vistazo.

| Clase | Icono | Color |
|---|---|---|
| Mujer | `ti-woman` | primary |
| Hombre | `ti-man` | success |
| Abuela | `ti-user-heart` | purple |
| Abuelo | `ti-user-star` | warning |
| Niña | `ti-mood-smile` | pink |
| Niño | `ti-mood-boy` | info |
| Sin especificar | `ti-user-question` | `bg-light` |

Dos decisiones que quedan escritas en el código:

- **Las personas mayores no se dibujan encorvadas ni con bastón.** Tabler no
  tiene icono propio para ellas, y la salida fácil era inventarse una postura.
  La vejez como silueta es la clase de icono que envejece mal, nunca mejor
  dicho, y lo que la ficha necesita saber es a quién sentar cerca y por dónde
  entra, no cómo camina.
- **`bg-secondary` no aparece.** Suena neutro y en este tema es naranja; ya
  estaba anotado. El neutro de verdad es `bg-light` con texto apagado.

Los siete iconos se comprobaron contra el CSS del tema **antes** de usarlos: un
`ti-*` inexistente no da error ni warning, mide 0 px y deja un hueco en blanco.
`ti-users-group`, que era el candidato para el menú, no existe en este tema;
`ti-users` sí, y es el que lleva la opción.

### Un sitio para icono, color y etiqueta

`GuestKindText` tiene las tres cosas y el orden de presentación. Lo pintan tres
sitios —la cuadrícula del resumen, cada fila de la lista y el formulario—, y
repartirlo garantizaba que un día el resumen y la lista enseñaran distinto al
mismo invitado, que es la forma de fallo que este proyecto lleva encontrándose
una y otra vez (los dos `* 0.3m`, las dos `CultureInfo("es-MX")`, los dos
catálogos de cupones).

El recuento por clase **se deriva de la lista, no se guarda**. La última vez que
aquí se guardó un contador aparte —`CurrentUses` de los cupones— acabó con
setenta y cuatro reservas apuntando a un cero.

### Dos fallos que las pruebas no podían ver

Los dos aparecieron pulsando, no compilando:

- **`@onchange` en vez de `@oninput`.** `onchange` solo dispara al perder el
  foco. El botón de añadir se quedaba apagado mientras se escribía el nombre, y
  **escribir y pulsar Enter guardaba una lista vacía**: el campo tenía texto y
  `_name` seguía en blanco. No es cosmético, es pérdida de datos.
- **La lista no se repintaba tras el alta.** El invitado entraba en la base y la
  ficha seguía enseñando la de antes. `OnAdd` es un `Func` y no un
  `EventCallback`, así que Blazor repinta el modal —que lanzó el evento— pero no
  la página, que es la dueña del recuento. Falta un `StateHasChanged()`, y
  **esta misma página ya lo tenía documentado** en `DetailStatusAsync`: la nota
  estaba escrita y aun así se repitió el fallo al lado.

Un test de lógica pura no renderiza un botón ni dispara un evento de Blazor. Las
25 pruebas nuevas cubren todo lo que la ficha **calcula**; estos dos estaban en
lo que la ficha **hace**, y de ahí que haga falta la pasada por pantalla.

### Verificado contra SQL Server, esta vez también al escribir

El apartado 25 dejó las escrituras sin comprobar con clics. Aquí no:

- La opción «Ver invitados» aparece en Acciones con su icono.
- «Luna de miel Peralta»: 2 de 2, «La lista está completa», barra llena.
- «Boda Sofía & Marc»: 14 de 65, «Faltan 51 nombres por capturar», con «3
  menores» y «4 mayores», las siete clases pobladas y los dos neutros.
- Alta con Enter → fila en `events.InquiryGuests` con su `Kind` y su
  `SortOrder`, y el recuento pasando a «3 de 2 capturados · 1 más de lo que
  estimó el cliente».
- Borrado → la fila desaparece y el recuento vuelve a «2 de 2».

La base quedó en las 23 filas sembradas.

### La semilla, y por qué solo tres de nueve

Tres solicitudes con invitados y seis vacías, a propósito, porque la ficha tiene
que enseñar cuatro situaciones y con todas llenas no se vería ninguna:

| Solicitud | Capturados | Qué enseña |
|---|---|---|
| Luna de miel Peralta | 2 de 2 | La lista completa y pequeña |
| Cena privada Molina | 7 de 12 | La lista a medias, con las dos alergias que las notas de la solicitud ya mencionaban |
| Boda Sofía & Marc | 14 de 65 | Las cuatro generaciones, tres menores y dos neutros |
| Las otras seis | 0 | «Todavía no hay nombres», que es mejor verlo en la demo que descubrirlo en producción |

Se siembran por **título** y no por posición: el plan de solicitudes se reordena
y un índice fijo acabaría colgándole los invitados de una boda a una convención.

### Lo que no se hizo

- **`EstimatedGuests` no se toca nunca.** Es lo que el cliente pidió al
  principio y el pie del modal lo dice. Sincronizarlo con la lista borraría el
  dato original justo cuando sirve para comparar.
- **No se comprueba que el nombre sea único.** En una boda hay dos «María
  García», y rechazar la segunda obligaría a inventarle un apellido falso.
- **El borrado no pide confirmación.** Una fila aquí no la referencia nada y
  volver a teclear un nombre cuesta tres segundos; confirmar cada uno
  convertiría en un suplicio corregir una lista de noventa.
- **La lista no sale en el detalle ni en el tablero.** Vive donde se pidió.

---

## 27. Invitaciones por WhatsApp — corrección del flujo y reversión en la base

Continuación del apartado 26, el 28 de noviembre de 2026. El trabajo previo de
Claude añadió al modal de invitados un bloque de confirmaciones con dos pasos:
«Reparte el enlace» y «Pega lo que contestaron». El primero encajaba con el
negocio; el segundo introducía un trabajo manual que el usuario no había pedido.

### Regla de negocio confirmada

El hotel envía el enlace al WhatsApp del titular de la solicitud. El titular lo
comparte con sus invitados y estos responden al WhatsApp del hotel con una de
tres opciones: **sí, no o aún no lo decido**. Esas respuestas servirán para
analítica cuando se conecte la recepción de mensajes.

**Por ahora es una maqueta del envío mediante enlaces `wa.me`: no hay conexión
con WhatsApp Business ni API, recepción automática o analítica de respuestas.**
El usuario confirmó que ese alcance es suficiente en esta etapa. Compartir un
enlace abre el chat y prepara texto; no acredita que se haya enviado el mensaje
ni registra la respuesta en AuraStay.

### Qué había añadido Claude y qué se retiró

Además de la interfaz para pegar conversaciones, el cambio pendiente incluía un
parser de mensajes, importación con deduplicación, identificación de nombres y
respuestas, mensajes sin interpretar y actualización o alta de invitados desde
el chat. También incorporaba estados de respuesta, origen, teléfono y fecha de
respuesta, con recuentos derivados, pruebas del parser y persistencia nueva.

Se retiró ese circuito completo: textarea, botón de importar, mensajes sobrantes,
callbacks, métodos del servicio, parser, sus pruebas, enums y conversiones de
persistencia, campos de confirmación y tabla de mensajes. También se eliminaron
los dos archivos de `20261128171900_RsvpConfirmations` y se devolvió el snapshot
al modelo sin esa migración. Se conservaron la lista de invitados y su migración
`20261128161423_InquiryGuests`.

### Qué queda en el código

- El bloque «Reparte el enlace», con «Enviar al titular», «Probar» y el enlace
  de invitados visible. El botón que despliega el bloque dice «Compartir».
- `RsvpShare` y `LeadService.RsvpShareAsync`: preparan los enlaces usando el
  teléfono del titular y el WhatsApp habilitado de la propiedad. Sin número
  utilizable del hotel se muestra el aviso y no se genera un enlace roto.
- El texto para el titular indica las tres respuestas posibles. El enlace del
  invitado prepara el título, una referencia a la solicitud y «Mi respuesta es:».
  **No hay botones ni interpretación automática de esas tres opciones.**
- La referencia se deriva del `Id` completo de la solicitud: preparar el enlace
  no escribe un código en la base ni necesita una migración.
- `InquiryRow.WhatsAppDigitsOf` comparte la normalización del teléfono entre la
  ficha y la invitación, manteniendo los prefijos internacionales.

La revisión posterior quitó comentarios que todavía describían recuentos de
respuestas o una escritura del código al compartir, y eliminó la propiedad de
texto constante que había quedado en el modal. No se encontraron referencias
restantes al importador, archivos de respaldo del código ni marcadores de
conflicto en las fuentes revisadas. Los cambios funcionales siguen pendientes
en Git; «limpio» aquí describe la retirada del flujo descartado, no un árbol de
trabajo sin modificaciones.

### La migración sí estaba aplicada: reversión comprobada en SQL Server

Eliminar los archivos de migración no había deshecho la base. Una consulta de
solo lectura encontró `20261128171900_RsvpConfirmations` en
`core.__EFMigrationsHistory`, la tabla `events.RsvpMessages`, las cuatro columnas
de confirmación de `events.InquiryGuests` y `PrivateEventInquiries.RsvpCode`.

El usuario pidió revertirlo. Antes se comprobaron los datos: **5 mensajes,
25 invitados —2 con datos de respuesta— y 9 solicitudes —1 con código—**.
Se guardó una copia JSON local de mensajes, invitados, solicitudes e historial
en `%LOCALAPPDATA%/Temp/aurastay-rsvp-before-revert-20261128.json`. Es una copia
de seguridad temporal de esta máquina, no un archivo del repositorio.

Como los archivos de la migración descartada ya se habían retirado, se ejecutó
su reversión mediante SQL dentro de una transacción, comprobando que no hubiera
migraciones posteriores. Se eliminaron la tabla de mensajes, el índice del
código, las restricciones predeterminadas y las columnas `Rsvp`, `Source`,
`Phone`, `RespondedAtUtc` y `RsvpCode`, y se retiró únicamente el registro de
`RsvpConfirmations` del historial. La transacción comprobó que no cambiara el
número de invitados ni de solicitudes.

La consulta final, después de confirmar la transacción, devolvió **cero restos
de la migración, tabla, columnas e índices del importador**. La última migración
aplicada vuelve a ser `20261128161423_InquiryGuests`. Se conservaron los
**25 invitados y las 9 solicitudes**; no se borraron personas al retirar sus
metadatos de respuesta. La cifra de 23 invitados del apartado 26 describe el
cierre de aquella verificación, no el estado actual ni una limpieza de estos
dos invitados adicionales.

### Validación y alcance pendiente

Después de retirar el importador, pasaron **842/842 pruebas** usando una salida
de compilación independiente, porque la aplicación en ejecución bloqueaba sus
binarios. Tras limpiar los comentarios se compiló con
`dotnet build src/AuraStay.Web/AuraStay.Web.csproj --no-restore -t:Compile`:
**0 errores y 0 advertencias**. La reversión de base se verificó con consultas
de esquema, historial y recuentos, no solo con el resultado del comando SQL.

No se hizo una nueva pasada de navegador del bloque de WhatsApp ni se envió un
mensaje real. La futura recepción por API, el registro de las tres respuestas
y su analítica siguen sin implementar y no forman parte de esta maqueta.

---

## 28. Revisión y entrega al repositorio remoto

El 30 de noviembre se revisaron la bitácora, los cambios pendientes y el estado
de Git antes de publicar en `https://github.com/devjara/aura-stay.git`, por
instrucción del usuario. El remoto estaba vacío y todavía no había ningún
remoto configurado en la copia local. La rama
`bloqueos-manuales-y-reglas-de-tarifa` tenía **23 commits sobre `main`**, no los
18 que seguía indicando la cabecera, además de los cambios del apartado 27.

Se volvió a ejecutar `dotnet test AuraStay.sln --no-restore --verbosity minimal`:
**842 pruebas correctas, ninguna fallida ni omitida**. Esta ejecución recompiló
los tres proyectos. No se repitieron las verificaciones de navegador ni las
consultas de SQL Server de sesiones anteriores.

El alcance funcional sigue siendo el registrado: Hospitality tiene sus vistas,
pero Disponibilidad, Bloqueos manuales y Motor de precios todavía conservan
mocks; la cotización necesita unificarse antes de confiar en los importes de
altas reales. Events cuenta con Agenda, Solicitudes y lista de invitados; el
envío por WhatsApp sigue siendo una maqueta sin recepción ni analítica.

La entrega conserva el historial existente, incorpora los cambios pendientes
y avanza `main` hasta esa versión. `develop` se crea desde el mismo commit.
Los accesos locales de desarrollo permanecen excluidos por `.gitignore`.

---

## 29. Invitados en dos clases, y Restaurantes y menús

Sesión del 30 de noviembre, por la tarde, ya con el repositorio publicado.
Dos encargos: rehacer la pantalla de invitados y construir la vista de
Restaurantes y menús.

### Siete clases de invitado pasaron a dos

`EventGuestKind` tenía siete valores —mujer, hombre, adulto mayor en sus dos
formas, niña, niño y sin especificar—. El encargo fue tajante: **adultos y
menores, nada más**. La razón no es de código y conviene dejarla escrita,
porque es la que explica por qué no se vuelve atrás: *fuera, la mayoría de la
gente es susceptible con su orientación*, y una lista de boda que obliga a
clasificar a cada invitado por sexo le pide al coordinador que tome esa
decisión por ciento cuarenta personas.

Lo que queda separa por lo único que cambia la operación: **menús infantiles,
tronas y asientos**. El texto de ayuda del formulario lo dice en la pantalla,
para que nadie reabra la discusión: «Todo el mundo entra como adulto; se marca
«Menor» solo a quien lo sea, que es lo que cambia menús y tronas».

El cambio tocó seis ficheros de producción y uno de pruebas. También se cayó
`RsvpShare`, con `RsvpShareAsync` en `LeadService` y los parámetros `Share` y
`OnPrepareShare` de `Leads.razor`: el flujo que generaba un enlace para
reenviar al titular ya no existe. Ninguno tenía pruebas, así que no hubo que
borrar ninguna.

**Lo que casi rompe la pantalla.** `EnumMaps.Parse` **lanza** `InvalidOperation`
cuando no reconoce la cadena; no cae a un valor por defecto. En
`events.InquiryGuests` había **25 filas** con `woman`, `man`, `senior_*`,
`girl`, `boy` y `unspecified`, que con el enumerado nuevo no se podían leer:
la pantalla no habría salido mal, habría reventado al abrirse. Se exportaron
las 25 filas a CSV antes de tocar nada y se actualizaron en una transacción
—`girl` y `boy` a `minor`, el resto a `adult`— verificando el recuento dentro
de la misma transacción. Quedaron **20 adultos y 5 menores**, con las 9
solicitudes intactas.

Que el conversor lance en vez de tolerar es lo correcto y así se queda; lo que
hay que recordar es la consecuencia: **colapsar un enumerado persistido es
siempre una migración de datos**, aunque la columna no cambie de tipo.

### El hover que escondía el texto

El usuario reportó que el bloque «Invitaciones por WhatsApp» solo se leía al
pasar el ratón. La causa está en el tema, en
`wwwroot/assets/scss/util/_background.scss:367`:

```scss
.bg-light-transparent {
    background-color: rgba(var(--light-rgb), 0.1) !important;
    color: variables.$light !important;          // casi blanco
    &:hover { color: variables.$default-text-color !important; }
}
```

Texto casi blanco sobre fondo casi blanco, y el `:hover` lo arregla. La clase
es una trampa: **se llama «light» y lo que fija es el color del texto, no el
del fondo.** Se quitó y el bloque pasó a `border rounded`.

No era la primera vez: `UnitModal.razor:254` ya llevaba un comentario sobre
esta misma clase. Lo que faltaba era que estuviera en la bitácora, y esta es
la anotación. **`NewBookingModal.razor:359` todavía la usa** y quedó fuera del
alcance de la sesión.

### El scroll de la lista de invitados

Con 140 personas estimadas el modal crecía sin fin. La lista recibió
`overflow-auto` con `max-height: 38vh`: el contador, el bloque de WhatsApp y
el formulario de alta se quedan quietos y solo corre la lista. Verificado con
la boda de 14 invitados, que es la más poblada de la semilla.

### Restaurantes y menús — `/restaurant/menus`

Vista nueva, entrada número doce del menú, **3.703 líneas en 14 ficheros**.
Dos pestañas: centros de consumo con sus horarios, y carta digital con sus
platillos. Cuatro restaurantes, 168 comensales por turno, 44 platillos.

**Es la primera vista que entra a propósito como maqueta teniendo tablas en la
base**, y la razón merece quedar escrita porque contradice la regla del
apartado 24-bis. `restaurant.Restaurants` y `restaurant.RestaurantSchedules`
existen **y están vacías**, y **no existe tabla de platillos**. Poblar las dos
primeras es una semilla; la tercera es una migración que nadie ha hecho.
Repartir la pantalla —los centros
desde SQL, la carta desde memoria— dejaría media vista que persiste y media
que no, sin **nada en la pantalla que distinga cuál es cuál**. Apagar un
platillo y que reaparezca al recargar, mientras apagar un restaurante aguanta,
es peor que una maqueta entera y honesta. El aviso azul de la cabecera lo dice
y se puede cerrar.

Decisiones que se tomaron mirando la bitácora, no de cero:

| Decisión | Por qué |
|---|---|
| El modelo de vista se llama `Venue`, no `Restaurant` | Para no repetir lo de `Unit`: ya hay **dos tipos con el mismo nombre** en la solución y no hacía falta un tercero chocando con la entidad EF |
| Los días del horario son `IReadOnlyList<DayOfWeek>`, no una máscara de bits | Reglas de tarifa ya tiene su convención de máscara. Una tercera forma de decir «lunes» en el mismo repositorio es deuda, no eficiencia |
| El borrado de un centro con reservas sale deshabilitado, no falla al pulsarlo | Es `DeleteBehavior.Restrict` contado antes y no después, con el motivo en el `title` del botón |
| El QR es un dibujo, no un código generado | No hay carta pública que escanear. Un QR de verdad que lleva a un 404, impreso en cuarenta mesas, es peor que ninguno |

**Dos desvíos del encargo**, los dos por coherencia con el resto del proyecto:

- La ruta es `/restaurant/menus` y no `/modulos/restaurante/centros-y-menus`.
  Las rutas van en inglés en las doce vistas anteriores, y la entrada del menú
  ya apuntaba ahí: solo hubo que pasarla de `empty` a `link`.
- Los iconos son Tabler `ti-*` y no Remix `ri-*`. El encargo pedía Remix; el
  tema carga Tabler y un icono que no existe **no da error, mide 0 px**, que
  es justo el aviso del apartado 24-bis.

### Dos trampas de Razor que costaron la sesión

**La variable del bucle no se puede llamar `code`.** Esto:

```razor
@foreach (var code in DressCodes)
{
    <option value="@code">@code</option>
}
```

compila con **cinco errores** —`RZ9979` sobre bloques `@{...}` que nadie
escribió, dos `RZ2005` y dos `RZ1017`— y **ninguno menciona la palabra
`code`**. Razor lee `@code` en el marcado como la directiva `@code`. Renombrada
a `dress`, con el comentario puesto en el fichero.

**Un `Func<>` no repinta al padre.** El modal de restaurante guardaba bien pero
se quedaba abierto encima de una lista ya actualizada. El hijo llama al padre
por `Func<Venue, Task<string?>>` y no por `EventCallback`, y un delegado suelto
no dispara el ciclo de render del padre: `_showVenueModal = false` se ejecutaba
y nadie volvía a pintar. Se arregló con `StateHasChanged()` al final de los dos
envíos, que es **exactamente lo que `Addons.razor` ya hacía** sin que estuviera
anotado en ningún sitio. Ahora lo está.

Las dos se encontraron pulsando, no leyendo. La segunda no la habría visto
ninguna prueba: el guardado es correcto, lo que falla es el repintado.

### Verificado con clics

| Qué | Resultado |
|---|---|
| KPIs de la vista | 4/4 centros · 168 comensales · 44 platillos (3 agotados) · 4/4 PDF |
| Filtro «Agotados hoy» | deja una fila y aparece el botón de limpiar |
| Borrar un centro con reservas | deshabilitado, con su motivo |
| Horarios de Olivo | abre en su pestaña; Cena sin lunes ni martes; «Agregar turno» mete Desayuno, el único libre |
| Guardar horarios | cierra el modal y avisa en verde |
| Scroll de invitados | 14 nombres corren dentro de la lista; contador y WhatsApp no se mueven |
| Lápiz de editar invitado | **ejercitado**: `StartEdit` → `UpdateGuestAsync` contra SQL, que era el pendiente anotado en el apartado 26 |

### Lo que esta sesión deja pendiente

- **La contraseña de desarrollo de `recepcion@aura-cabanas.test`** sigue puesta.
  Tenía `PasswordHash = NULL` y hubo que darle una para entrar a verificar. Si
  se quita, va por `UserManager` y no por SQL: `SecurityStampInterceptor` no se
  dispara en escrituras masivas.
- **`NewBookingModal.razor:359`** sigue con `bg-light-transparent`.
- **La carta no tiene tabla.** Mientras no la tenga, la vista es maqueta entera.

---

## 30. Reservas de mesa — la última vista de Restaurante

`/restaurant/table-bookings`, **2.645 líneas en 11 ficheros**, la entrada
número trece del menú. Con ella **el módulo Restaurante queda completo** y en
`type: "empty"` solo quedan tres: Secciones y Multimedia del CMS, y
Notificaciones.

Dos modos sobre los mismos datos: **Tabla**, una fila por reserva en el orden
en que transcurre el servicio, y **Agenda por turno**, agrupada por
restaurante y horario con el cupo en la cabecera de cada bloque. La segunda es
la que se mira de pie en la puerta, así que todo lo que hace falta —cuánto
queda, quién viene, qué no puede comer— se ve sin abrir nada.

### Lo que la base ya sabía, y lo que no

Se abrió `staydatabase.md` y la tabla antes de escribir una línea, que es la
regla. El resultado esta vez fue mixto y conviene anotar las dos mitades:

| Ya existía | Faltaba |
|---|---|
| `restaurant.RestaurantReservations` **con todas las columnas que la pantalla usa**: `BookingId` nullable, `ReservationDate`, `TimeSlot`, `PartySize`, los tres de contacto, `DietaryNotes`, `Status` | Las **filas**: 0 en las tres tablas del esquema |
| El enumerado `TableStatus` con sus cinco valores y su conversor en `EnumMaps` | — |
| La entidad `RestaurantReservation` mapeada | — |
| `DeleteBehavior.Restrict` desde `Restaurants`, y `SetNull` desde `Bookings` | — |

Así que **no falta un módulo ni una migración: falta una semilla.** La vista
entra como maqueta por una razón mecánica y no por falta de esquema: una mesa
cuelga de un restaurante, y `restaurant.Restaurants` está vacía. Mientras los
centros vivan en el mock de la carta, las mesas no pueden ir a SQL sin colgar
de una FK a filas que no existen. El aviso de la cabecera lo dice con esas
palabras, y distingue lo que sí es real: **las estancias del desplegable salen
de `core.Bookings`**, porque Reservaciones lleva en la base desde el
apartado 13.

### Un solo dueño de los restaurantes

`TableBookingMockService` **depende de `MenuMockService`**; no tiene su propia
lista de centros. Dos listas en la misma aplicación acabarían discrepando el
día que alguien apague un restaurante en la carta, y la hostess seguiría
sentando gente en un comedor cerrado. Es el mismo invariante que la nota de
arquitectura (1) defiende para los bloqueos.

De ahí sale también el nombre: el modelo de vista es `TableBooking`, no
`RestaurantReservation` —que ya es la entidad— ni `Reservation` a secas, que
en este panel sin apellido es la de alojamiento. Es la precaución que el
problema de los dos `Unit` dejó aprendida.

### Los horarios se generan, no se guardan

La base guarda el turno con su apertura y su cierre, no una lista de sentadas.
`SlotPlan` las reparte **cada hora desde que abre, dejando una hora libre
antes del cierre**: un turno de 18:30 a 23:00 ofrece 18:30, 19:30, 20:30 y
21:30, y nadie se sienta a cenar a las 22:45 en una cocina que cierra a las
23:00.

**Esto costó la primera versión de la semilla.** Se escribieron las cenas a
las 19:00, 20:00 y 21:00 —las horas redondas—, el restaurante abre a las 18:30,
y la guarda que comprueba que el horario exista las descartó las siete **en
silencio**. La guarda hizo lo correcto; el resultado fue una agenda medio
vacía sin un solo error en pantalla ni en el log. Es exactamente el fallo que
las pruebas nuevas vigilan.

### Lo que decide el color

El aforo es por turno (`MaxCapacityPerSlot`) y lo pintan tres estados: verde
hasta el 80 %, **ámbar «Casi lleno» a partir de ahí** y rojo «Lleno» al 100 %,
con el botón `+` de ese horario deshabilitado. Los tres se verificaron con
clics llenando un turno a 40/48 y luego a 48/48.

Dos decisiones que no se ven pero mandan:

- **Las cancelaciones y los no-show liberan la mesa.** Si contaran, el comedor
  diría «lleno» con media sala vacía y la hostess rechazaría gente sin motivo.
- **La tira de aforo enseña el turno más cargado, no el promedio del día.** Un
  comedor al 50 % de media puede tener la cena llena, y la cena es lo que hay
  que saber antes de aceptar un grupo. Un restaurante que no abre ese día dice
  «Cerrado» y **no pinta barra**: una barra al 0 % se lee como «abierto y sin
  nadie», que es lo contrario.

### El modal

El cupo que enseña es real sin que el modal hable con el servicio: la página
le pasa los `Slots` y él avisa con `OnContextChanged` cuando cambian el
restaurante o la fecha. Así los chips dicen «19:30 · 16 disp.» con el número
de verdad y el reparto de siempre se mantiene —la página es lo único que habla
con el servicio—.

- **Al editar, la propia reserva se excluye del recuento.** Sin eso, subir un
  grupo de 4 a 5 se compararía contra un cupo que ya incluye a esos 4 y se
  rechazaría sola.
- **El aviso rojo bloquea el guardado; el ámbar de más de 12 personas no.** Un
  grupo de catorce es raro pero legítimo, y no le toca a esta pantalla
  prohibirlo: sugiere Eventos → Solicitudes privadas y deja guardar.
- **Apagar el switch de «huésped hospedado» suelta la estancia pero no borra
  el contacto.** Quien se equivoca de interruptor no quiere perder el nombre y
  el teléfono que ya estaban puestos.
- **Los chips de dieta trabajan sobre el textarea, no sobre una lista aparte.**
  `DietaryNotes` es texto libre y tiene que seguir siéndolo: «alergia al
  marisco salvo langostino» es una frase, no una casilla. Los chips solo
  ahorran teclear lo que más se repite, y lo escrito a mano sobrevive a
  pulsarlos.

### 41 pruebas, y por qué estas sí

Las reglas de tarifa no ganaron pruebas al pasar a SQL porque no les hacían
falta. Estas sí, y el motivo es el fallo de la semilla: **un desfase de treinta
minutos en el reparto de horarios no se ve mirando la pantalla**, se ve en una
aserción. `TableBookingTests` cubre el reparto de sentadas, los dos umbrales
del aforo, el sobrepasado que no devuelve negativos, los cinco estados con su
acción de un clic, los chips de dieta y el filtro. Una de ellas,
`No_status_colour_uses_the_theme_classes_that_hide_text`, vigila que ningún
estado use `bg-secondary` ni `bg-light-transparent`: es más barato que volver a
descubrir el hover invisible del apartado 29.

### Dos trampas más de Razor

Las dos del apartado 29 tuvieron hermanas, y las dos las cazó el compilador:

- **`BookingStatus` es ambiguo** entre `Common.Domain` y `Bookings.Models`. Lo
  avisaban los `_Imports` de la carta y volvió a pasar en el servicio, que es
  C# normal y no tiene esos imports. Se resuelve con un alias y el porqué está
  escrito encima.
- **La variable de un `@if` choca con la de un `@foreach` lejano.** Razor
  compila todo el marcado en **un solo método**, así que dos bloques que en
  HTML parecen independientes comparten ámbito. Un `slot` en el pie del modal
  no podía llamarse igual que el `slot` de los chips.

### Verificado con clics

| Qué | Resultado |
|---|---|
| KPIs | 49 comensales · 13 activas (2 pendientes en ámbar) · 5 mesas / 16 comensales · 6 alertas |
| Agenda por turno | agrupa por restaurante y hora, con medidor, pill y `+` por horario |
| Kōji un lunes | «Cerrado · No abre este día», sin barra |
| Modal desde el `+` | abre con restaurante y horario puestos, y el cupo real en cada chip |
| 50 comensales en un turno con 42 libres | alerta roja y **Guardar deshabilitado** |
| Más de 12 comensales | aviso ámbar que sugiere Eventos, sin bloquear |
| Switch de hospedado | autorrellenó nombre, teléfono y correo desde `AUR-2026-0011` |
| Alta | banner verde y **los cuatro KPIs, la tira, la agenda y el cupo al momento** |
| Confirmar de un clic | la tarjeta pasa a «Confirmada» y su botón a «Sentar» |
| 40/48 y 48/48 | ámbar «Casi lleno» y rojo «Lleno», con el `+` del turno lleno apagado |

### Lo que queda de esta vista

- **La semilla de `restaurant.Restaurants`.** Es lo único que separa a esta
  pantalla y a la carta de SQL, y es trabajo de semilla, no de esquema.
- **La tabla de platillos** sigue sin existir; es lo único que necesita
  migración de todo el módulo.
- El modo Tabla tiene paginación pendiente para el día que un servicio pase de
  cincuenta mesas; hoy el máximo sembrado es trece.

---

## Estado de las pruebas

**878 tests, todos en verde.** Las 41 del apartado 30 son
`TableBookingTests`, y existen por el fallo que ese apartado cuenta: una
semilla con las horas redondas en un restaurante que abre a y media se
descartó entera sin un solo error visible.

Antes eran **837.** Eran 842 al cerrar el apartado 28: las de
invitados se reescribieron con el enumerado de dos valores y bajaron de 38 a
**20**, porque desaparecieron los casos de las cinco clases retiradas. Entre
las nuevas está `No_label_names_a_sex_or_a_family_role`, que es la que impide
que las siete clases vuelvan por descuido.

Eran 776 al cerrar el apartado 24. Las 28 del
apartado 25 son `RateRuleMaskMappingTests`; las 38 del apartado 26 son
`EventGuestTests` y las ocho de contacto de `LeadTests`.

La retirada del importador del apartado 27 volvió a dejar las **842 pruebas**:
las pruebas específicas del parser descartado se eliminaron con su lógica.
La suite pasó tras esa retirada; la limpieza posterior de comentarios y texto
constante se verificó además compilando, sin añadir pruebas nuevas.

Las reglas de tarifa no ganaron pruebas al pasar a SQL **porque no les hacían
falta** —el criterio salió a `RateRuleResolution` y las 33 que ya existían lo
siguen cubriendo—, y lo único que se añadió es lo que antes no existía: el
puente entre las dos máscaras de días.

`EventGuestTests` cubre lo que la ficha de invitados **calcula**: el recuento
por clase, lo que falta o sobra frente a la estimación, y que las seis clases
con persona detrás tengan icono y color propios. Lo que la ficha **hace** —el
botón que se habilita, el Enter que envía, la lista que se repinta— no lo ve un
test de lógica pura, y ahí es donde aparecieron los dos fallos del apartado 26.

El desglose de abajo sigue siendo el de las 776, que eran 505 antes: las 271 de
esa tanda son de los apartados 19 al 24 y del paginador compartido.

| Área | Tests | Qué cubren |
|---|---|---|
| `tests/.../Common/` | 184 | Saneado y validación (101): teléfonos (incluidos los internacionales: longitud por país, lada pegada dentro del número, agrupación, enlaces, país comodín), nombres, correos (con el string exacto de basura que se colaba), códigos, invisibles. Autenticación (31): política de contraseña y su traducción a `IdentityResult`, freno de intentos, redirección local. Identity (21): los claims del dominio, que el aislamiento lee lo que la fábrica escribe, y las seis ramas del interceptor del sello. Aislamiento multi-propiedad (23): la claim de propiedad y el SQL que sale de ella. Usuario de la sesión (9): el id que firma la bitácora, y que ante la duda salga `null` en vez de un GUID inventado |
| `tests/.../Availability/` | 39 | 15 de geometría de medias celdas (con un barrido que comprueba que ningún tramo pinta fuera de la ventana en 7, 14 o 30 días) y 24 del servicio |
| `tests/.../ManualBlocks/` | 42 | 9 de fases y recorte de noches, 13 del filtro, 20 del servicio: las tres ramas de liberar, todo-o-nada del lote, editar sin chocar consigo mismo, KPIs estables al filtrar e invariantes del seed |
| `tests/.../RateRules/` | 69 | 20 de modelo (vigencia inclusiva, máscara de días, traslape que mira días, porcentaje contra la base), 16 del filtro (los 5 estados y los 4 grupos de días) y 33 del servicio: resolución por prioridad y desempate, que el veredicto del aviso coincida con quien cobra, alta en lote, edición que no refresca la fecha de alta, apagado, borrado y KPIs |
| `tests/.../Addons/` | 44 | 22 de modelo (la etiqueta «Gratis» del precio 0, el ticket medio, cuándo se puede borrar, y **la prueba que ata `AddonPricingType.TotalFor` a `PremiumAddon.TotalFor`** para los tres tipos sobre cuatro estancias) y 22 de filtro (los tres ámbitos, los cuatro tipos de cobro, el buscador sobre nombre y descripción, y los KPIs) |
| `tests/.../Properties/` | 39 | Porcentajes (el 16 se guarda como 16 y se usa como 0,16; el anticipo redondeado a céntimos), ventana de limpieza en sus tres casos, el enlace de WhatsApp —incluido que un número a medio teclear **no** produzca uno roto—, los catálogos cerrados con sus longitudes de columna, y **dos pruebas que vigilan el cartel de «qué usa el panel hoy»**: fallan a propósito el día que un ajuste se conecte o se desconecte sin actualizarlo |
| `tests/.../Bookings/` | 51 | El seed (10): canales, estados, volumen, doble ocupación imposible, importes, alojados, teléfonos. Traducción fila ↔ modelo (31): los enums en los dos sentidos, que la cuenta que se pinta sea la que está escrita, reembolsos y cobros fallidos fuera del cobrado, reserva sin huésped, los `Include` que faltan, el folio siguiente. Cotización contra borrador (10): que la reserva guarde lo mismo que el modal enseñó, llamando a la misma función que llama el modal |
| `tests/.../Units/` | 81 | Modelo de unidad y filtro: estados, categorías, capacidad, el buscador y los indicadores |
| `tests/.../Payments/` | 68 | Movimientos y filtro: los estados del cobro, el reembolso como fila aparte, los métodos y los totales |
| `tests/.../Reporting/` | 44 | Modelos y filtro del reporte: los tramos de fecha, los canales, la ocupación y los rankings |
| `tests/.../Events/` | 64 | Agenda (29): que la semana empiece en lunes —con el domingo, que es el caso que rompe si se usa `DayOfWeek` tal cual—, que repetir el propio día no duplique la actividad, y los tramos del filtro. Solicitudes (35): «Abiertas» como Nuevas + En revisión, los cuatro horizontes, las fechas de boda contadas sin repetir, y el resumen que se le copia al cliente, incluido que no prometa importes |
| `tests/.../Common/PageSliceTests.cs` | 14 | El corte en páginas: recorte al total, ventana con puntos suspensivos, etiqueta de rango |

### La cobertura está invertida respecto al riesgo

El reparto de arriba no sigue al tamaño del código:

| Slice | Código | Tests |
|---|---|---|
| `Availability` | 3.391 líneas | 504 líneas · 39 tests |
| **`Bookings`** | **3.400 líneas** | **810 líneas · 51 tests** |
| `RateRules` | 2.694 líneas | 1.148 líneas · 69 tests |
| `Addons` | 1.936 líneas | 436 líneas · 44 tests |
| `Properties` | 1.312 líneas | 293 líneas · 39 tests |
| `ManualBlocks` | 1.066 líneas | 779 líneas · 42 tests |

**Esto ya se corrigió**, y no por prolijidad: al pasar Reservaciones a la base,
`PricingEngineMock` dejó de ser «el número que se le enseña al usuario» para ser
el número que se guarda. Las dos pruebas nuevas —traducción y cotización— son
las que destaparon los dos fallos de dinero de la sección 13. Sigue sin cubrirse
`OverlayAnimator`, y `Money` solo de refilón.

Además de los tests, Reservaciones y Disponibilidad se verificaron en el
navegador: apertura del detalle, alta de punta a punta con huésped extranjero
(`AUR-2026-0169 · Mary O'Connor · +1 305 555 0123`), arrastre y creación de
bloqueos, filtros, navegación de fechas, columna fija al hacer scroll, y modo
oscuro.

Cupones, Servicios premium y Propiedad también se verificaron con clics, contra
SQL Server: alta, edición, interruptor y borrado en dos pasos en las dos
primeras, y en la tercera el recorrido completo de guardar un ajuste y
comprobar su efecto en otra pantalla del mismo circuito. En Propiedad **esa
pasada encontró un fallo que ni el compilador ni las 505 pruebas veían**, el
segundo `* 0.3m`, porque las dos cuentas eran válidas y solo una usaba el dato
bueno.

**Bloqueos manuales y Reglas de tarifa están verificadas solo en render, no con
clics.** La extensión del navegador no estaba conectada, así que se comprobaron
pidiendo las páginas por HTTP.

- *Bloqueos manuales*: las 7 columnas, los 4 KPIs (1 unidad bloqueada hoy ·
  5 programados · 12 noches en noviembre · 1 en mantenimiento), 7 filas con 6
  «Sincronizado» y 1 «Solo interno», badges de 5 motivos y autores con fecha de
  alta.
- *Reglas de tarifa*: las 8 columnas, los 4 KPIs (14 activas · 3 vigentes hoy ·
  «Puente de Noviembre» · 5 de 8 unidades cubiertas), 10 filas con sus 70 chips
  (41 encendidos), 8 «Vigente» y 2 «Próxima», pills P1/P5/P10, los cuatro
  deltas contra base incluido el −10% en azul, y el aviso de cobertura en ámbar.
  **Aquí apareció el fallo del `P@Priority`**, que solo se veía en el HTML.

En las dos, los modales, los toggles y los avisos están cubiertos por tests en
su lógica, **no en su pintado**: queda pendiente la pasada de navegador.

---

## Por dónde seguir — después de la sesión del 28

Lo de hoy son **seis vistas**, apartados 19 al 24, en `5dc4fd1`, más esta
bitácora; después, el apartado 25 —el primer mock que sale a SQL— y el 26 —la
lista de invitados, que trajo la tabla 32—. Con las seis vistas **Hospitality
queda completo**: no quedan vistas del módulo por hacer.

**Actualización posterior, apartado 27:** el envío de invitaciones por WhatsApp
queda como maqueta y la migración de su importador fue revertida también en la
base. El esquema conserva las 32 tablas; no queda una tabla de mensajes RSVP.

**Actualización posterior, apartado 29:** los invitados pasan a dos clases
—con los 25 registros de la base migrados— y entra Restaurantes y menús. El
esquema sigue con 32 tablas: la vista nueva no trajo ninguna, y **la que le
falta —la de platillos— es lo que la mantiene en maqueta**.

**Actualización posterior, apartado 30:** entra Reservas de mesa y **el módulo
Restaurante queda completo**, como Hospitality y Events. Quedan tres entradas
inertes en el menú: Secciones y Multimedia del CMS, y Notificaciones. El
esquema sigue con 32 tablas y el pendiente del módulo cambió de forma: para
las mesas y los centros **falta una semilla, no una migración**, y sembrar
`restaurant.Restaurants` saca a las dos vistas de la maqueta a la vez salvo
por la carta.

Prioridades existentes:

1. ~~**Poner un remoto y empujar.**~~ **Hecho en el apartado 28**, en
   [devjara/aura-stay](https://github.com/devjara/aura-stay). El trabajo sale
   ahora sobre `develop`.
2. **Enchufar el alta de reservas al motor.** Es lo que ha subido de puesto:
   `PricingEngineMock` cobra un `+25 %` fijo de fin de semana y no consulta las
   reglas —$8.640 contra $8.400 para la misma estancia—, y con ello caen el
   mínimo de noches del cupón y los cupones de importe fijo. **Ya no hay excusa
   de datos**: desde el apartado 25 las reglas viven en `core.RateRules` y
   `RateRuleResolution.Resolve` contesta quién cobra cada noche, que es
   exactamente lo que el alta necesita preguntar. Es el único pendiente de la
   lista que *escribe* números equivocados en la base; los mocks que quedan
   solo *enseñan* calendarios desfasados.
3. **Disponibilidad y Bloqueos manuales, juntas.** Son los dos mocks que
   quedan, y **no se pueden separar**: comparten el almacén de bloqueos, así
   que liberar uno en una pantalla tiene que verse en la otra. Eso obliga a
   decidir primero lo de la nota de arquitectura (1) —quién es el dueño de
   `core.ManualBlocks`—, que es trabajo de diseño y no de traducción. Su mock
   recalcula las fechas relativas a hoy, así que se separan de Reservaciones un
   día más cada día.
4. **Que el motor lea los cupones de la base.** Una línea: inyectar
   `CouponService` en vez de la lista escrita a mano de `PricingCatalog`.

> **Por qué el orden cambió.** Esta sección decía «los cuatro mocks» en el
> puesto 2 y «Disponibilidad primera». El apartado 25 sacó Reglas de tarifa en
> su lugar, y fue la decisión correcta por una razón que no estaba escrita
> aquí: Disponibilidad **no es una vista, son dos**, porque arrastra Bloqueos
> manuales con ella. Reglas de tarifa era la única de las cuatro que se podía
> mover sola, y además la que desbloquea el punto 2.

Y antes de enseñarle la aplicación a alguien, en «Datos de desarrollo» siguen
las cuatro reservas de prueba —dos ocupan inventario— y **tres movimientos de
Pagos**: un cargo de $2.000 por terminal sobre `AUR-2026-0164` y dos reembolsos
de $500 y $1.500. Las verificaciones de hoy sí se limpiaron: las actividades y
la solicitud de prueba se borraron, y los estados de las solicitudes se
devolvieron a los de la semilla, comprobado en SQL.

### Deuda que dejan estas seis vistas

| Qué | Dónde |
|---|---|
| **`IcalFeed.ExportToken` se quedó sin lector** | Sigue siendo obligatorio y único, así que al crear un feed se le genera un token que no usa nadie: el enlace publicado es el de la unidad. Quitarlo es una migración sobre una columna existente, por eso no se hizo de paso |
| **`BlockKind.ExternalIcal` existe y nada lo escribe** | A propósito: la simulación no inventa filas en `core.ManualBlocks`, que leen tres pantallas. Es el sitio reservado para cuando la sincronización sea real |
| **Bloqueos manuales ignora la query de `Bloquear unidades`** | Solicitudes ya manda `from`, `to`, `kind` y `note` en la URL. Entra solo cuando esa slice pase a SQL |
| **Nada enlaza a `?newInquiry=true`** | El lado que recibe está hecho en Solicitudes; falta el aviso de +20 huéspedes en el modal de reservas |
| **El tablero de Solicitudes no limita el alto de sus columnas** | Con cincuenta «Nuevas» la columna crece sin fin. Las tablas ya paginan; al tablero le faltaría scroll con altura máxima |

### Lo que estas seis vistas dejan dicho para las próximas

**La base sabía más de lo que las pantallas enseñaban, otra vez.** Es el mismo
patrón de los apartados 17 y 18, ahora repetido cuatro veces: Unidades, iCal,
Agenda y Solicitudes encontraron las tablas ya hechas —y en Solicitudes, con
dos restricciones que nadie había usado—. De las seis vistas, **tres no
necesitaron migración y una necesitó dos columnas**.

La regla práctica ya no es una sospecha: **antes de dar por pendiente algo, o
de montar datos en memoria, hay que abrir `staydatabase.md` y la tabla.**

Y una segunda, nueva: **antes de usar un icono o una clase de color del tema,
conviene medirlo.** Un `ti-*` que no existe no da error, mide 0 px; y
`bg-secondary`, que suena neutro, aquí es naranja.

---

## Lo que queda

> Inventario histórico anterior a los apartados 31–44. No representa el estado
> actual: Guardaequipaje, Notificaciones, Dispositivos y Usuarios y roles ya
> tienen persistencia; las políticas de lectura por módulo ya están aplicadas.
> Mantener este registro permite seguir las decisiones sin reabrir tareas
> resueltas. Los pendientes de la entrega nueva están en el apartado 44.

| Pendiente | Nota |
|---|---|
| `AppDbContext`, esquemas y migraciones | Modelo relacional ya definido y revisado en [`staydatabase.md`](staydatabase.md): 6 esquemas, 32 tablas, `DeleteBehavior` por relación y las reglas de mapeo. Los servicios mock ya tienen firma `async` para que el cambio no toque los componentes. El orden de trabajo y lo que el código actual tiene que cambiar están en su sección 10 |
| **`Unit` no tiene `Id`: la clave es el nombre** | Hoy hay **dos tipos `Unit`**: la entidad EF, con `Id`, y el record de vista, sin él. `UnitName` aparece **287 veces en 60 ficheros** —eran 180 en 27, más 36 en tests, antes de las seis vistas nuevas— y todas las FKs del esquema apuntan a `Units.Id`. Va junto con mover `Unit` y `Money` fuera del slice de Bookings. **El plazo de «antes del mapeo» ya pasó**: ver la nota de arquitectura (2) |
| **Tres vistas siguen en mocks** | ~~Reglas de tarifa~~ salió en el apartado 25. Quedan Disponibilidad, Bloqueos manuales y Motor de precios: **once vistas leen de SQL Server y tres no**. Las dos primeras dependen de `BookingMockService`, que regenera las fechas relativas a hoy en cada arranque, así que enseñan calendarios distintos de los de Reservaciones y la diferencia crece cada día. **Van juntas**, porque comparten el almacén de bloqueos; separarlas haría que liberar un bloqueo en una no se viera en la otra. Eso obliga a resolver primero la nota de arquitectura (1): quién es el dueño de `core.ManualBlocks` |
| ~~4 vistas de Hospitality restantes~~ | **Resuelto: Hospitality está completo.** Unidades, Pagos, Reportes y Sincronización iCal salieron en los apartados 19 al 22, y el módulo Events empezó con Agenda y Solicitudes privadas (23 y 24) |
| **Enchufar las reglas de tarifa al motor** | `PricingEngineMock` sigue con su `+25%` de viernes y sábado hardcodeado y no consulta `RateRuleMockService`. **Ya no es una sospecha: para la misma estancia el motor cotiza $8.640 y el modal de alta $8.400** (apartado 15). Mientras siga así, cambiar una regla no cambia lo que se cobra. El simulador de `/hospitality/pricing` ya hace la resolución bien, con el mínimo de noches incluido; el trabajo es que el alta llame a eso en vez de a su tabla de recargos |
| ~~El catálogo de extras no guarda cómo se cobra~~ | **Era falso y está resuelto.** `core.Addons.PricingType` existía desde la migración inicial; lo que faltaba era que la semilla lo escribiera y que la traducción fila → modelo dejara de tirarlo. Apartado 17 |
| **El alta de reservas no respeta el mínimo de noches del cupón** | Ya no es por falta de datos: `core.PromoCodes.MinNights` está poblado de verdad desde el apartado 16 —`VERANO15` pide 3 noches y `RESIDENTE20` pide 2—, y `GetCouponsAsync` lo trae en el modelo. Quien no lo mira es el modal de alta, que ofrece el cupón sea cual sea la estancia. El simulador del motor sí lo comprueba, así que las dos pantallas discrepan |
| **El motor de precios y Cupones leen cupones de sitios distintos** | `PricingCatalog` lleva su propia lista con vigencias escritas a mano, mientras Cupones lee `core.PromoCodes`. Coinciden hoy porque se escribieron para coincidir, no porque nada lo garantice. Es una línea: el motor debe inyectar `CouponService` |
| **La pantalla de cupones no ofrece los de importe fijo al alta** | `BIENVENIDA500` ya existe en la base y se administra bien, pero `GetCouponsAsync` filtra por `DiscountType.Percentage` porque la cotización solo sabe de porcentajes. Ahora hay un cupón fijo de verdad con el que probarlo, que es lo que faltaba |
| ~~Los parámetros del motor no se guardan~~ | **Resuelto**: la pantalla de Propiedad los edita y los guarda (apartado 18). El modal de `/hospitality/pricing` sigue dejándolos cambiar solo para esa simulación, que es lo correcto para un simulador; ahora hay un sitio donde el cambio es de verdad, y el botón «Probar en motor» va de uno al otro |
| Tests del simulador de precios | `PricingSimulator` es estático y puro —se le pasan las reglas, devuelve el desglose—, así que se prueba sin montar nada. Los casos que importan ya están identificados por haberlos verificado a mano: traslape por prioridad, descarte por mínimo de noches, los tres tipos de cobro y los cuatro veredictos de cupón |
| Vistas de los módulos restantes | Quedan **3** entradas en `type: "empty"` —eran 11—: Secciones y Multimedia (CMS) y Notificaciones. **Hospitality, Operación, Events y Restaurante ya no tienen ninguna**: las dos de Restaurante salieron en los apartados 29 y 30. Lo que falta del panel es el CMS entero y el módulo de notificaciones |
| Minimal APIs de las 4 pieles | — |
| Wiring en `Program.cs` | EF, MediatR, FluentValidation, SignalR. EF ya está; faltan MediatR, FluentValidation y SignalR. El `AddSession()` duplicado se quitó al cablear la autenticación: la llamada suelta no configuraba nada y la de abajo es la que manda |
| Pasada de navegador de Bloqueos manuales | Modal, multi-unidad, banner de conflicto y liberar, con clics |
| Pasada de navegador de Reglas de tarifa | Modal, chips de día, atajos, aviso de traslape, switch en fila, duplicar y borrado en dos pasos. **Ahora pesa más que antes**: desde el apartado 25 esas escrituras van a `core.RateRules`, no a una lista en memoria, y son lo único de esa pantalla que no se ha ejercitado. La lectura sí quedó verificada contra SQL por HTTP |
| ~~Lista de invitados: falta la edición con clics~~ | **Resuelto en el apartado 29**: el lápiz se ejercitó contra SQL, con `StartEdit` → `UpdateGuestAsync` |
| Invitaciones por WhatsApp: ni botón ni API | Apartados 27 y **29**, que le dio la vuelta al flujo: **el cliente nos pasa su lista y es el hotel quien manda el mensaje**, no el titular. Hoy el bloque es una tira con la etiqueta «Sin conectar» y **sin ningún botón**, a propósito: no hay columna de teléfono por invitado —la migración se revirtió en el 27— ni WhatsApp Business conectado, y un botón que no envía le hace creer al coordinador que avisó a cien personas. Falta la API, el teléfono por invitado, registrar **sí / no / aún no lo decido** y su analítica |
| **El esquema `restaurant` está vacío** | Las tres tablas existen —`Restaurants`, `RestaurantSchedules` y `RestaurantReservations`, esta última con **todas** las columnas que su pantalla usa— y las tres tienen **0 filas**. Por eso las dos vistas del módulo (apartados 29 y 30) son maqueta. Lo que falta son **dos cosas distintas y conviene no confundirlas**: para los centros, los horarios y las mesas falta una **semilla**; para los platillos falta una **tabla**, que es lo único del módulo que necesita migración. Sembrar los centros desbloquea las mesas de golpe, porque una mesa solo cuelga de un restaurante |
| **`recepcion@aura-cabanas.test` tiene contraseña de desarrollo** | Tenía `PasswordHash = NULL` y se le puso una para verificar las pantallas del apartado 29. Quitarla va por `UserManager`, no por SQL: `ExecuteUpdate` no dispara `SecurityStampInterceptor` |
| **`NewBookingModal.razor:359` usa `bg-light-transparent`** | Es la clase del tema que pinta el texto casi blanco y solo lo deja leer al pasar el ratón (apartado 29). En invitados ya se quitó; aquí sigue |
| Aislamiento multi-propiedad: falta el caso negativo | Ya hay una vista contra EF —Reservaciones, apartado 13— y el filtro global actúa sobre datos reales. Lo que sigue sin probarse es lo único que importa de un filtro: que **oculte** algo. Para eso hace falta la fila de abajo |
| Segunda propiedad para probar el aislamiento | La semilla trae **una sola** propiedad y sus tres usuarios, así que no existe el escenario donde el filtro tiene algo que ocultar. Hace falta una segunda propiedad con su usuario para ver que no se cruzan |
| Recuperación de contraseña sin envío | Responde el mensaje genérico y escribe en el log; no hay módulo de notificaciones por donde mandar el correo. El token ya se puede generar: los proveedores de Identity están registrados y `auth.UserTokens` existe |
| **Sin pantalla de usuarios** | El interceptor del sello está probado y cableado, pero **nada en la interfaz cambia `IsActive`, el rol ni la propiedad todavía**: hoy solo se puede hacer por SQL, y por SQL el interceptor no se dispara. La pantalla de administración es lo que cierra el círculo |
| `ExecuteUpdate` no dispara el interceptor | Es la contrapartida de usar el rastreador de cambios como fuente de verdad. `--set-password` ya se pasó a `UserManager` por eso; quien escriba en lote sobre `auth.Users` tiene que rotar el sello a mano |
| Segundo factor sin activar | Las columnas (`TwoFactorEnabled`) y los proveedores de token están, pero nada lo ofrece ni lo exige. Entra con la segunda etapa, junto al envío de correo |
| Roles sin usar | La cookie lleva `ClaimTypes.Role`, pero ninguna vista exige rol todavía: `AuthorizeRouteView` ya tiene el mensaje de "no tienes acceso" preparado para cuando se declaren |
| **Importe fijo en cupones, sin cotizar** | La base admite `DiscountType.Fixed` y la cotización solo sabe de porcentajes, así que esos cupones no se ofrecen en el alta. Mientras no haya ninguno sembrado no se nota; en cuanto se cree uno desde la pantalla de cupones, habrá que enseñarlo o decir por qué no está |
| **La hora pactada no se puede cambiar después del alta** | `core.Bookings` ya guarda `CheckInTime`/`CheckOutTime` y el modal de alta las escribe, pero el panel de detalle solo las muestra. Un check-in temprano que se negocia por teléfono al día siguiente hoy no se puede registrar |
| Tests de `OverlayAnimator` y `Money` | Lógica pura sin cubrir. `PricingEngineMock` **ya salió de esta fila**: sus 10 pruebas de cotización son las que destaparon el descuento por estancia larga que se perdía al guardar |

| **Sin pantalla de coordinadores** | Solicitudes privadas asigna el lead a un usuario de `auth.Users`, que hoy son dos: Recepción y Gerencia. Dar de alta personas de verdad es la misma pantalla de usuarios que ya falta más arriba, y ahora tiene un segundo consumidor |
| **La sincronización iCal no sale a la red** | Los feeds, los tokens y los estados son reales y persisten; la descarga del `.ics` está simulada de forma determinista a partir de la URL. Falta el `BackgroundService` que la haga cada 15–30 min de verdad, y que escriba los bloqueos importados con `BlockKind.ExternalIcal` |

Dos cosas hardcodeadas a propósito, a la espera de otros módulos:

| Hardcodeado | Espera a | Dónde |
|---|---|---|
| Cultura monetaria `es-MX` | Multi-moneda del CMS | `Money.Culture` **y una copia suelta** en `BookingKpiRow.razor:70` (`new CultureInfo("es-MX")`): dos fuentes de verdad en el dato que esta fila existe para vigilar. Unificar en `Money.Culture` es una línea. **Es lo que mantiene la moneda en “parcial”** en el resumen de la pantalla de Propiedad: se puede guardar EUR y los importes siguen saliendo en pesos |
| `CurrentStaff = "Recepción"` / `"Gerencia"` | **Ya no espera a nada, y ahora hay de dónde sacarlo**: `SessionUser.FullName` (apartado 13) devuelve el nombre de quien opera. `RateRules.razor` **salió de aquí en el apartado 25** —firma quien está en la sesión, por la FK a `auth.Users`—, y resultó que lo que faltaba no era otro módulo sino que la tabla guardara el autor. Quedan dos, y salen con su slice | `ManualBlocks.razor`, `Availability.razor` |

`whatsapp_enabled = true` **salió de esta tabla** en el apartado 18. No esperaba
al módulo CMS: la columna llevaba poblada desde la migración inicial y lo que
faltaba era una pantalla que la escribiera. Conviene leerlo como advertencia
sobre el resto de la tabla —«espera a otro módulo» puede significar «nadie ha
mirado si ya está»— y es el mismo descubrimiento que el apartado 17 hizo con
`core.Addons.PricingType`.

**Nota de arquitectura (1): el dueño de los bloqueos.** Los bloqueos viven en
`Availability/Models` y su dueño
es `AvailabilityMockService`, decidido cuando Disponibilidad era la única vista
que los tocaba. Ahora que existe el slice `ManualBlocks`, el nombre del dueño ya
no describe lo que guarda. El invariante que importa —un solo dueño— se
mantiene, así que no es urgente; si se renombra, el momento natural es al
entrar EF Core.

**Nota de arquitectura (2): `Bookings` se volvió el núcleo compartido, y nadie
lo decidió.** Los tres slices restantes importan `Bookings.Models` —por `Unit`,
`Money` y `Booking`— y dos de ellos importan además `Bookings.Services`:

| Slice | Importa de `Bookings` |
|---|---|
| `Availability` | `Models` y `Services` |
| `RateRules` | `Models` y `Services` |
| `ManualBlocks` | `Models` |
| `Pricing` | `Models` |

Un tipo que cruza slices no debería vivir dentro de uno de ellos: `Unit` y
`Money` no son de Reservaciones, solo nacieron ahí. Y el proyecto que existe
para esto, **`AuraStay.Modules.Contracts`, tiene 0 ficheros `.cs`**.

Aquí decía que el momento de moverlos era **antes del mapeo de base**, porque
el `AppDbContext` y sus migraciones iban a fijar los tipos donde estuvieran.
**Ese plazo ya pasó y el consejo se quedó escrito en futuro**: el mapeo lleva
cinco migraciones y diez vistas leyendo de SQL. Lo que queda no es prevenir la
deuda, es pagarla con las migraciones ya puestas.

Y pasó lo que el aviso anunciaba, en una forma que no estaba prevista: **hoy
existen dos tipos llamados `Unit` en la misma solución.**

| | Entidad EF | Record de vista |
|---|---|---|
| Dónde | `Common/Persistence/Entities/CoreEntities.cs:58` | `Features/Hospitality/Bookings/Models/Booking.cs:22` |
| Clave | `Id` (`Guid`) | **ninguna**; se identifica por `Name` |
| Tarifa | `BasePrice` | `BaseRate` |
| Además | `PropertyId`, `UnitCategoryId`, `Slug`, `Description` | — |

No es ambigüedad de compilación —viven en namespaces distintos y el seeder los
alias (`E.Unit` / `MBook.Unit`)—, es que **el mismo concepto tiene dos verdades
y la de la vista no tiene identidad**. Mientras el record siga siendo el que
ven las pantallas, cualquier cosa que necesite una FK tiene que volver a buscar
la unidad por nombre.

El recuento de `UnitName` también creció: la cifra anotada más abajo —180 sitios
en 27 ficheros, más 36 en tests— es de antes de las seis vistas nuevas. Hoy
aparece **287 veces en 60 ficheros** contando vistas y pruebas.

---

## 31. Buscadores que filtran al teclear, en las trece barras

Antes de esta sesión los trece buscadores del panel estaban en tres estados
distintos: uno teclaba en vivo con freno, tres teclaban en vivo **sin freno
ninguno** —una consulta por pulsación— y nueve solo buscaban al salir del
campo o con Enter. Ahora los trece hacen lo mismo.

### El freno

`Common/Ui/Debouncer.cs`: cada tecla cancela el reloj anterior, así que una
ráfaga acaba en una sola consulta, al parar. **Enter no espera**: quien lo
pulsa ya decidió, y hacerle aguantar el retardo es justo el medio segundo que
se nota.

**350 ms.** Por debajo de 250 una mecanógrafa rápida vuelve a disparar entre
palabra y palabra; por encima de 500 se nota el retraso y parece que el
buscador no responde.

En `TextField` entró como parámetro **opcional y apagado por defecto**:
encenderlo para todos convertiría cada modal del panel en una ráfaga de
repintados.

Las seis pruebas del freno se escriben contando, no mirando: en el navegador
un buscador con freno y uno sin freno se ven idénticos. La que más importa es
que **desechar el componente cancele la búsqueda pendiente** —salir de la
pantalla con una tecla en el aire tocaría el estado de un componente que ya no
existe, y en Blazor Server eso es una excepción en el circuito del usuario.

### La otra mitad: no ir a la base a cada rato

El freno solo arregla una mitad. En Reservas de mesa, **una búsqueda disparaba
cuatro consultas y tres devolvían lo mismo**: los indicadores y el aforo
hablan del día entero, no de lo que el filtro deja ver. `ReloadAsync` recibe
ahora si cambió el día. Escribir «Camila Gallardo» pasó de unas 60 consultas a
2.

El valor por defecto sigue siendo recargarlo todo: sentar o cancelar una mesa
**sí** mueve los indicadores, y así un camino nuevo no se queda con el aforo
viejo por olvido.

### `SearchField`, y una rayita que no puede volver

Las trece barras repetían las mismas doce líneas de marcado **en dos versiones
distintas**: diez con la lupa pegada al campo y tres con un separador visible
en medio. Se extrajo `Common/Ui/Forms/SearchField.razor`, con los 350 ms
dentro, y cada barra pasó a una línea. **−115 líneas**, y la diferencia visual
desapareció sola porque el envoltorio existe una sola vez.

Lo que **no** se unificó es el manejador de una línea, trece veces: hay trece
records de filtro distintos y `with { Search = … }` se resuelve en compilación
contra cada tipo. Unificarlo pedía una interfaz que cada record implementaría
con esa misma línea: trece líneas por trece líneas más ceremonia.

`TableFilterBar` no entró en la conversión automática: usaba `input-group-sm`
y la verificación del script lo rechazó en vez de convertirlo a la fuerza. Al
mirarlo, **esa barra entera es la variante compacta** —`-sm` también en sus
tres selects y en el botón— porque mete buscador, navegador de fecha, tres
desplegables y limpiar en una fila. Se le añadió el parámetro `Small` al
componente. Es la razón de haber puesto verificación por fichero: el caso que
se salía del molde apareció solo.

---

## 32. Guardaequipaje NFC/QR — la primera vista sin tabla debajo

`/luggage/storage`, **3.416 líneas en 13 ficheros** más 784 de pruebas, la
entrada número catorce del menú y la primera del módulo Equipaje.

El resguardo no es del folio, es **de cada bulto**. Seis maletas son seis tags
y seis verificaciones, y toda la pantalla está construida sobre esa unidad: el
estado del folio se deduce de sus piezas, la ocupación de la bodega cuenta
bultos y no folios, y la entrega no se cierra hasta que las seis se leyeron
una a una.

### Lo que la base sabía esta vez: nada

Se abrió `staydatabase.md` antes de escribir una línea, que es la regla. Las
seis veces anteriores la base sabía más de lo que las pantallas enseñaban.
**Esta vez supo menos, y conviene anotarlo con precisión porque cambia lo que
falta.**

| | Reservas de mesa (apartado 30) | Guardaequipaje |
|---|---|---|
| Esquema | `restaurant` existe | **no hay esquema que guarde equipaje** |
| Tabla | `RestaurantReservations` con todas sus columnas | ninguna |
| Lo que falta | una **semilla** | una **migración** |

Los esquemas del modelo son `auth`, `core`, `cms`, `events` y `restaurant`.
Ninguno guarda equipaje por ninguna parte: no existe `ops.LuggageTickets` ni
nada equivalente, pese a que la especificación de la pantalla lo nombraba. El
aviso de la cabecera lo dice con esas palabras y distingue las dos
situaciones, para que no se lea como «otra maqueta más».

**Lo que haría falta migrar**, anotado aquí para que no se redescubra: una
tabla de folios, otra de piezas con su tag y su marca de verificación, otra
del pool de tags físicos y otra de bodegas. Las piezas **en su propia tabla y
no en una columna JSON**: la verificación es pieza por pieza y es lo que esta
pantalla consulta y escribe todo el rato.

### El pool de tags se deriva, no se guarda

Cuarenta tags físicos grabados y reutilizables. Cuáles están tomados **se
calcula de los folios activos en cada consulta** en vez de llevar una columna
de estado.

Un tag marcado «en uso» cuyo folio ya se entregó es un tag perdido del
inventario, y con cuarenta eso se nota en una semana: el mostrador deja de
poder recibir equipaje y nadie sabe por qué. Derivándolo, liberar los tags al
entregar no es un paso que se pueda olvidar: es la consecuencia de cerrar el
folio. Verificado con clics —al entregar un folio de dos piezas, el contador
pasó de 14/40 a 12/40— y con prueba.

### Dónde se decidió al revés que en Reservas de mesa

Allí se separó la recarga: teclear en el buscador no volvía a pedir los
indicadores, porque hablaban del día entero y no del filtro (apartado 31).
**Aquí se recarga todo junto a propósito**, y es la decisión contraria por una
razón distinta: cada escaneo mueve los cuatro a la vez. Verificar una pieza
baja los bultos en resguardo, puede cerrar el folio, libera tags y vacía un
hueco del rack. Refrescarlos por separado dejaría medio segundo en el que el
pool y la fila que acaba de cambiar se contradicen.

### El aviso de lo que falta dice cuáles

El modal de entrega no dice «faltan 2 piezas». Dice **«Faltan 2 piezas por
verificar: TAG-05 · Bolsa negra, TAG-06 · Mochila gris»**. Un número obliga a
ir a mirar cuáles, y en ese momento quien entrega tiene las manos ocupadas.

El botón de confirmar no se habilita hasta el 100 %, con una sola salida: el
interruptor de **entrega parcial con motivo obligatorio**, que queda escrito
en el folio. Mañana nadie se acuerda de por qué faltaban dos bultos, y lo que
queda sin eso es un folio raro sin explicación. Una entrega parcial **no
cuenta como entrega verificada** en el indicador del día: ese número promete
que salieron enteras.

### Marcar a mano es parte del diseño, no una concesión

Cada pieza se puede marcar sin leer el tag. Un tag mojado, doblado o un lector
sucio bloquearían la entrega entera, y la salida sería cerrar el folio mal.

Por el mismo motivo, un tag que **no pertenece al folio** avisa en vez de no
hacer nada: quien escanea mira la maleta, no la pantalla, y el silencio se
leería como pieza verificada. Es el peor fallo posible aquí y tiene prueba.

### Los simuladores son la pantalla, no un andamio

El lector NFC USB no está conectado todavía. Los botones de simulación —tap
del siguiente tag libre, escaneo de la siguiente pieza pendiente, desplegable
de tres tags de prueba— son lo único que permite enseñar y probar el flujo
completo, así que están integrados en la barra de hardware y no escondidos en
un modo de depuración.

La consola de lectura escucha **Enter y no cada tecla**, al revés que los
buscadores del apartado 31: un ACR122U en modo HID teclea el código entero de
golpe, y filtrar al teclear dispararía una lectura por cada carácter de un
código incompleto.

El «siguiente tag libre» **cuenta los que el modal abierto ya apartó** aunque
todavía no se hayan guardado. Sin eso, tres taps seguidos darían tres veces el
mismo código. Se comprobó con clics: TAG-11, TAG-12 y TAG-15, saltando el 13 y
el 14 porque los tiene EQ-0042.

### Tres cosas que se hicieron distinto de lo pedido

1. **La ruta.** La especificación pedía `/modulos/equipaje/guardaequipaje`.
   Las rutas van en inglés sin excepciones (`CLAUDE.md`), así que es
   `/luggage/storage`. La entrada del menú apuntaba a `/luggage/luggages`, que
   no existía; se corrigió, junto con su icono, que era el de cocina por copia
   y pega.

2. **Los iconos.** La especificación pedía Remix (`ri-*`) y a la vez «la misma
   estética que las demás vistas». Las demás usan Tabler (`ti-*`), así que
   mandó la consistencia. Los veintitantos iconos se comprobaron uno a uno
   contra la fuente compilada antes de escribir el marcado: `ti-rfid` y
   `ti-ski-jumping` **no existen** y se sustituyeron por `ti-nfc` y
   `ti-barbell`. Es la precaución que dejó aprendida el `ti-users-cog`
   invisible del apartado 29.

3. **El QR no se puede escanear, y lo dice.** Se dibuja en SVG nativo y sin
   librerías, con los tres cuadros de esquina y las bandas de sincronía reales
   y el resto derivado del folio de forma determinista. **No codifica nada.**
   Un generador de verdad es Reed-Solomon, enmascarado y bits de formato; cabe
   hacerlo, pero un QR mal generado decodifica a basura, que es peor que uno
   que admite no serlo. Es el mismo criterio que el QR de la carta
   (apartado 29). El folio impreso debajo sí sirve: es lo que se teclea en la
   consola del mostrador.

### El ancho del papel es el ancho de verdad

El conmutador 58 | 80 mm cambia el ancho en milímetros, no un recuadro
«parecido». A 58 mm la línea de estancia y la de bodega **se parten en dos**,
que es lo que hará el rollo: una vista previa que en pantalla cabe y en el
papel no, no sirve para decidir qué imprimir. Al imprimir, una regla
`@media print` manda solo el comprobante y no el panel entero.

### Un fallo propio, visto en pantalla

La barra de hardware imprimió literalmente `Store.LastRead` en la primera
pasada: en Razor, un parámetro de tipo `string` toma el valor del atributo tal
cual y hace falta la arroba. Los demás parámetros de la misma etiqueta
—`bool`, `EventCallback`, `Func`— sí se evalúan, así que el fallo era de uno
solo y el compilador no dijo nada. Se vio mirando la pantalla, no compilando.

### Pendiente

- **La migración.** Es el único trabajo que separa esta vista de la base.
  *(Hecha en el apartado 33, y el servicio y la semilla en el 34: esta vista
  ya persiste.)*
- **El generador de QR real**, si se quiere imprimir comprobantes escaneables.
- **Objetos Perdidos** (`/luggage/lost-property`) sigue sin pantalla. Pasó de
  `type: "link"` a `type: "empty"`, que es la convención del fichero para lo
  que se enseña pero no navega: antes era un enlace a una página inexistente.

---

## 33 · Las tablas del guardaequipaje, y el README puesto al día

El apartado 32 cerró diciendo que lo que faltaba era una migración. Esta es.
Entra la séptima, **`20261201013747_LuggageStorageTables`**, con el esquema
`ops` y cuatro tablas: `ops.StorageRacks`, `ops.LuggageTags`,
`ops.LuggageTickets` y `ops.LuggagePieces`. Están **aplicadas** en la base
local y verificadas con `sqlcmd` contra `sys.tables`. El apartado 11 de
[`staydatabase.md`](staydatabase.md) pasa de describir una propuesta a
describir un esquema, con sus columnas, índices y el por qué de cada decisión.

### Lo primero fue renombrar la vista, no escribir la entidad

El modelo de vista del apartado 32 se llamaba `LuggageTicket`. La tabla se
llama `ops.LuggageTickets`, así que su entidad se llama `LuggageTicket`. Dos
tipos con el mismo nombre en la misma solución.

Compilan sin problema: viven en namespaces distintos. Pero el apartado 11 de
esta bitácora lleva tiempo quejándose de que **hoy existen dos tipos llamados
`Unit`**, y el apartado 30 ya aplicó la lección al revés —el modelo de vista se
llamó `TableBooking` precisamente porque `RestaurantReservation` era la
entidad—. Crear el caso otra vez, una sesión después de escribir la vista y
con todo contenido en nueve ficheros, habría sido repetirlo a sabiendas en el
momento más barato para evitarlo.

Se renombró el lado de la vista, que es el menos autoritativo: `LuggageTicket`
→ `StorageTicket`, `LuggagePiece` → `StoragePiece`, `StorageRack` →
`RackOption`. 67 usos en nueve ficheros, con el patrón de CLAUDE.md —escribir
a temporal, comprobar que no quedó vacío, mover encima— y una comprobación de
número de líneas por fichero antes de cada movimiento. La entidad se queda con
el nombre de su tabla, que es la que manda.

### El pool de tags: la decisión se mantiene en SQL

`ops.LuggageTags` **no tiene columna de estado**, igual que el mock. Si un tag
está libre o tomado se deriva de los folios sin entregar. Una columna
`IsInUse` que diga «en uso» sobre un folio ya cerrado es un tag perdido del
inventario, y con cuarenta etiquetas eso deja al mostrador sin poder recibir
equipaje en una semana sin que nadie sepa por qué. Derivándolo, liberarlos al
entregar no es un paso que se pueda olvidar.

Y `LuggagePieces.Tag` es una **copia** del código, no una FK a esa tabla: el
tag se reutiliza, y el folio de hace tres meses tiene que seguir diciendo con
qué etiqueta se guardó aunque esa etiqueta esté hoy en otra maleta. Es un
*snapshot*, como `BookingNightlyRates.AppliedRuleName`.

### Lo que sí es nuevo respecto al mock

Tres cosas que la base puede y el mock no:

- **Índice filtrado** en (`PropertyId`, `ReceivedAtUtc`) `WHERE DeliveredAtUtc
  IS NULL`. La bandeja con la que se abre el turno es «lo que sigue en bodega»
  y es casi toda la carga de la pantalla; el filtrado la resuelve sin recorrer
  el histórico, que es lo que crece sin parar.
- **`CHECK`** de que `DeliveredAtUtc >= ReceivedAtUtc`, y otro de que la
  capacidad de una bodega sea al menos 1.
- **Filtro global** en `LuggagePieces` navegando al folio. Es la **tercera
  excepción** a la regla de no navegar, junto con `UnitAmenities` e
  `InquiryGuests`, y por lo mismo que la segunda: la tabla no tiene
  `PropertyId` pero sí navegación obligatoria al padre, y un
  `db.LuggagePieces` suelto —que es justo como se calcula el pool— contaría
  los bultos de otra propiedad. Sin él EF Core avisa con `EF10622`.

`ops.StorageRacks` es la **séptima tabla con soft delete**, y amplía esa lista
cerrada de las Convenciones Globales: una bodega que se cierra tiene folios
viejos apuntándola.

### La pantalla sigue en el mock, y es a propósito

Las tablas existen; `LuggageMockService` no ha cambiado. Cambiarlo es el
siguiente paso y necesita semilla —bodegas, los cuarenta tags, unos folios—.
Separarlo deja la migración revisable por su cuenta, en vez de mezclada con un
servicio nuevo en el mismo commit.

### El README llevaba 25 sesiones mintiendo

Decía, en su primer párrafo: «Este repositorio contiene **solo la estructura**
… no hay entidades, handlers, `DbContext`, endpoints ni vistas operativas
implementadas». Su tabla de estado daba **dos** vistas maquetadas, `Features/`
como «vacío (`.gitkeep`)» y el `AppDbContext` como pendiente. Hay 17 vistas,
35 entidades y siete migraciones.

No se añadió una fila: lo que mentía era el marco. Ahora lleva la tabla de las
**17 vistas con su ruta y de dónde sacan los datos** —12 de SQL, 5 de mock— y,
debajo, **por qué cada una de las cinco sigue en maqueta**, que no es lo mismo
en los cinco casos: dos esperan semilla, Restaurantes no tiene tabla de
platillos, Reservas de mesa tiene la tabla pero no las filas de las que
colgarían las mesas, y Guardaequipaje ya tiene sus tablas y solo le falta el
servicio.

Se corrigieron además el árbol de carpetas, el bloque de requisitos —que
pedía Docker para unos Testcontainers que la suite ya no usa— y la desviación
4 respecto al SPEC, que seguía hablando de «cuando se definan las 9 vistas».
Se añadió la trampa de **compilar con la app levantada** (`MSB3027`/`MSB3021`)
y una sección sobre `SearchField`, el freno y el `@` de los parámetros `string`
en Razor, que es el fallo que el apartado 32 encontró mirando la pantalla.

**Lo que el README no hace es documentar las 17 vistas una a una.** Eso es esta
bitácora, y duplicarlo garantiza que las dos copias se separen. Lleva un aviso
arriba diciendo dónde está cada cosa.

### Una fila caducada en el mapa de enums

Al tocar el apartado 9 de `staydatabase.md` para añadir `LuggagePieceKind` y
`StorageMoment`, `EventGuestKind` seguía listando los siete valores
—`unspecified`, `girl`, `boy`, `woman`, `man`, `senior_woman`, `senior_man`—
que el apartado 29 retiró y migró a `adult` y `minor`. El mapa canónico es
justo el documento donde una fila vieja hace daño, porque es el que alguien
consulta para escribir una consulta a mano. Corregida.

### Estado

Compila con 0 errores y 0 warnings, **958/958 pruebas en verde** y el grep de
idioma de identificadores de CLAUDE.md sin resultados. No hay pruebas nuevas:
el renombrado no cambia comportamiento y la migración no tiene lógica propia
—lo que la valida es que se aplique, y se aplicó—.

---

## 34 · El guardaequipaje deja de vivir en memoria

El apartado 33 creó las tablas y dejó la pantalla leyendo del mock. Esto la
conecta: entra `LuggageService` sobre `AppDbContext`, la semilla, y
`LuggageMockService` deja de servir pantallas.

### Primero hubo que deshacer un duplicado que yo mismo dejé

El apartado 33 movió `LuggagePieceKind` y `StorageMoment` a
`Common/Domain/Enums.cs` porque se persisten… y **no borró las copias del
slice**. Compilaba —namespaces distintos— y nadie se enteraba, pero eran dos
enums con los mismos miembros y ninguna garantía de que siguieran
coincidiendo: el día que alguien añadiera un tipo de bulto a uno de los dos,
el fallo saldría **al guardar y no al compilar**. Se borran los del slice y
se importan los del dominio con alias, que es lo que hace Reservas de mesa
con `TableStatus`.

### Lo que la base puede y el mock no

- **Índice filtrado** en (`PropertyId`, `ReceivedAtUtc`) `WHERE DeliveredAtUtc
  IS NULL`. La bandeja con la que se abre el turno es «lo que sigue en
  bodega»; el histórico entregado es lo que crece sin parar.
- Un `CHECK` de que la entrega no precede a la recepción.
- El filtro global de `LuggagePieces`, que navega al folio. Sin él, el cálculo
  del pool contaría bultos de otra propiedad.

Lo que **no** cambia es la decisión de fondo: el estado de un tag y el de un
folio se siguen **deduciendo**. No hay columna que pueda contradecirlos.

### Tres cosas que el mock no tenía que resolver

**La hora.** Las columnas son UTC y la pantalla habla en local. La conversión
ocurre en `LuggageService` y en ningún otro sitio, y en **dos pasos**: SQL
proyecta a un `record Row` y la conversión a local pasa en memoria, porque
`ToLocalTime` no tiene traducción a SQL. Construir el modelo de vista dentro
de la consulta habría dejado las horas en UTC y cada folio con seis horas de
antigüedad de más.

**Qué se filtra dónde.** La búsqueda baja a SQL —mira texto de columnas,
incluido el tag de cualquier pieza—. El alcance y el tipo se filtran en
memoria, porque «en resguardo», «verificando» y «frágil» son propiedades
*derivadas* de `StorageTicket`: traducirlas a SQL sería escribir las mismas
reglas dos veces, y el día que discreparan la tabla y la cabecera dirían cosas
distintas de la misma fila.

**Qué sigue siendo síncrono.** `RackName` y `NextFreeTag` se llaman **desde el
marcado** —el primero cinco veces, el segundo para decidir si el botón de
«Nuevo resguardo» está habilitado— y ahí no se puede esperar a una consulta.
El servicio es `Scoped` y guarda las tres bodegas y el conjunto de tags
tomados, refrescándolos en cada lectura y después de cada escritura. El resto
pasó a `async`.

El estado del lector NFC y de la impresora **no se persiste**: son aparatos de
*este* mostrador, y guardarlos haría que pausar el lector en recepción lo
pausara también en el bar.

### Un fallo propio, y costó verlo

Al hacer asíncrona la verificación quité un `_ = InvokeAsync(async () => { …
StateHasChanged(); })` que lanzaba la recarga suelta, y lo sustituí por un
`await` limpio. Mejor por un lado —una tarea suelta cuyo fallo no recoge
nadie, repintando mientras el siguiente escaneo ya escribe— y roto por otro:
**me llevé por delante el `StateHasChanged`**.

El modal llama a verificar por un `Func`, no por un `EventCallback`, así que
Blazor repinta el hijo y **no** el padre. El resultado en pantalla: se escanea
una pieza, la base la guarda, y el checklist se queda en 0/2; el siguiente
escaneo vuelve a elegir la misma pieza y avisa de que «ya estaba verificada».

No lo dijo ningún test ni el compilador. Salió al pulsar el botón dos veces y
mirar. Se arregla con el `StateHasChanged` explícito, y el comentario dice por
qué hace falta, que es lo que no se adivina leyendo el método.

### La semilla

3 bodegas, 40 tags, 5 folios y 16 bultos, traduciendo lo que genera el mock.

Lo que **no** se copia es el nombre del huésped cuando el folio tiene reserva:
el mock inventó los suyos y no cuadran con los códigos que cita.
`AUR-2026-0087` es de **Camila Castro en la Suite Poniente**, y el mock lo daba
como Camila Toledo en la Suite Aura; `AUR-2026-0031` es de Sofía Castro y el
mock decía Thiago Ferrer. Como la pantalla saca ahora el código y la unidad de
la FK, conservar el nombre inventado pintaría un folio que se contradice solo.
El único folio sin reserva —Giulia Santoro— sí conserva el suyo.

### Los mocks: ninguno sobraba, pero un registro sí

Se revisaron los ocho. Cuatro siguen sirviendo una vista
—`AvailabilityMockService`, `ManualBlockMockService`, `MenuMockService`,
`TableBookingMockService`— y el resto son la **fuente de la semilla**, que es
el papel que `BookingMockService` lleva haciendo desde que Reservaciones pasó
a SQL. `LuggageMockService` entra ahora en ese grupo: ninguna vista lo
inyecta, pero `DatabaseSeeder` lo construye y es el banco de pruebas de las
reglas del mostrador.

Lo que sí sobraba era su **registro en el contenedor**: el sembrador lo
construye con `new`, como a los demás. Un registro que nadie resuelve es justo
lo que hace pensar que la pantalla sigue leyendo del mock. Fuera.

### Una consecuencia que conviene decir en voz alta

Las reglas del mostrador —tag ya tomado, tag repetido, entrega parcial con
motivo obligatorio— están ahora escritas **dos veces**: en el mock y en
`LuggageService`. Las 46 pruebas ejercitan el mock, así que **ya no cubren el
código que se ejecuta**.

No es una situación nueva ni un descuido de esta sesión: es exactamente la de
`BookingService` desde el apartado 18, y en este repositorio **ningún servicio
sobre SQL tiene pruebas propias** —se prueban los modelos y los mocks, porque
probar EF Core pide una base o un proveedor en memoria que la solución no
monta—. Se comprobó a mano que las dos implementaciones coinciden en los
casos que importan, incluido que la comparación de tags siga siendo
insensible a mayúsculas (en SQL lo es por la colación de la columna, no por el
código).

Cambiar eso es una decisión aparte: o se extraen las reglas a un sitio puro
que usen los dos, o la suite aprende a levantar una base. Queda anotado.

### Comprobado pulsando, no solo compilando

Alta de un resguardo con reserva `AUR-2026-0088`: el nombre y el teléfono los
rellenó la estancia, dos taps dieron TAG-15 y TAG-16 —los primeros libres—, y
guardó como **EQ-0049**. **Recargando la página entera, seguía ahí**, que es
la única prueba que de verdad distingue esto de un mock. Después se verificó
pieza por pieza (1/2 con el aviso en singular, 2/2 al 100 %) y se entregó: los
dos tags volvieron al pool —14/40— y «entregas verificadas hoy» subió a 2.
Confirmado contra `sys.tables` y con `SELECT` en cada paso.

### Estado

0 errores, 0 warnings, **958/958 pruebas en verde** y el grep de idioma sin
resultados. El aviso de la cabecera decía «vive en memoria … los cambios se
pierden al recargar»; ahora dice lo contrario, porque un aviso caducado hace
dudar de datos que sí están guardados.

---

## 35 · Cuatro vistas de frontend listas para conectar — entrega de Codex a Claude

Continuación del 30 de noviembre de 2026, cerrada aproximadamente a las
22:20 locales. Se leyó `frontendhandoff.md` y se trabajó contra mocks locales,
con componentes presentacionales, parámetros y `EventCallback`. Los métodos
del mock que leen o escriben datos devuelven `Task`, para facilitar el cambio
posterior a servicios reales.

**Importante para retomar:** las cuatro páginas construyen su propio mock
con `private readonly ... _store = new();`. No están registradas en DI ni
conectadas a SQL. El estado dura mientras existe esa instancia de la página;
al abrir una instancia nueva vuelve la muestra inicial. Los chips de módulos
y permisos de Usuarios y roles son una demostración, **no autorización real
del backend**.

### Rutas y menú

| Vista / archivo raíz | Ruta del menú | Rutas adicionales compatibles |
|---|---|---|
| `Features/Luggage/LostProperty/LostProperty.razor` | `/luggage/lost-property` | `/modulos/equipaje/objetos-perdidos` |
| `Features/Notifications/Center/NotificationCenter.razor` | `/configuracion/notificaciones` | `/notifications` |
| `Features/Devices/Registry/DeviceRegistry.razor` | `/configuracion/dispositivos` | `/devices` |
| `Features/Admin/Roles/StaffAccess.razor` | `/configuracion/usuarios-y-roles` | `/admin/roles`, `/adminroles` |

Las carpetas anteriores están bajo `src/AuraStay.Web/`. Las páginas usan
InteractiveServer y mantienen tarjetas Vyzor, Bootstrap 5, Remix Icons y la
paleta verde/teal. El CSS se añadió al final de `wwwroot/assets/css/aurastay.css`
en bloques por vista.

Aunque el reparto inicial reservaba el menú a Claude, el usuario pidió
habilitarlo y corregir la navegación durante esta sesión. Se modificó
`Services/MenuData.Service.cs`: Objetos Perdidos y Notificaciones pasaron de
`type: "empty"` a `"link"`; Dispositivos y Usuarios y Roles apuntan a las
rutas de Configuración. **Añadir solo el `path` no basta si el tipo sigue
siendo `empty`**: ese fue el motivo de que Objetos perdidos no navegara.

### Objetos perdidos

- Mock: `LostPropertyMockService`; contrato principal: `LostPropertyCard`.
  Incluye categorías, valor alto, foto, hallazgo, almacén, plazo, huésped y
  estancia, estado, aviso, entrega y motivo de descarte. Se guardan
  `NotifiedAtUtc`, `ClaimedAtUtc` y `DisposedAtUtc` en el mock.
- Ocho objetos de muestra, incluidos uno próximo a vencer y otro vencido;
  tabla/galería, filtros, registro/edición, carga de imágenes y tres imágenes
  de prueba SVG locales. Artículos de alto valor van a Caja Fuerte.
- Búsqueda y lectura QR simulada, aviso por WhatsApp/correo simulado con
  mensaje editable, entrega presencial/paquetería y cierre por vencimiento
  con motivo obligatorio. KPIs y listas se recalculan tras cada acción.
- `PropertyQr` genera QR nativo SVG del **folio**, no un enlace público;
  etiqueta térmica de 58/80 mm e impresión con `window.print()`.

### Notificaciones y webhooks

- Mock: `NotificationCenterMockService`; contratos: `AlertCard`,
  `EventRuleRow`, `WebhookEndpointCard`, `WebhookDeliveryRow` y
  `NotificationKpis`, definidos en `Models/NotificationViews.cs`.
- Bandeja de diez alertas de los seis módulos, filtros y lectura individual
  o global; 14 reglas agrupadas, 11 activas inicialmente; dos endpoints n8n
  y doce entregas iniciales, una con HTTP 500 reintentable.
- Switches de canales y endpoints, prueba de eventos según canales y
  suscripciones activas, alta/edición/eliminación de webhooks, validación
  HTTPS, generación y copia de secreto, JSON de ejemplo y prueba de conexión.
  El reintento cambia el resultado a 200, conserva el 500 anterior e
  incrementa intentos; eliminar un endpoint conserva el historial.
- **No hay conexión SignalR, solicitudes HTTP a n8n, envío de correos ni
  firma/verificación HMAC real.** El secreto y el contrato JSON preparan la
  interfaz; todas las pruebas de entrega son simuladas. «Ir al registro»
  muestra el destino en un aviso, como permitía el alcance solicitado.

### Dispositivos y hardware IoT

- Mock: `HardwareMockService`; contratos: `PeripheralCard`, `ReusableTagRow`,
  `FixedPlateRow`, `HardwareKpis` y peticiones auxiliares, en
  `Models/HardwareViews.cs`.
- Cuatro periféricos, uno desconectado; 40 tags/pulseras: 14 en uso,
  23 disponibles, dos dañados y uno extraviado; ocho placas activas en
  unidades, mesas y un área común. Las incidencias iniciales son cuatro,
  contando el equipo desconectado.
- Pruebas de lectura e impresión, pausa/activación y configuración USB,
  navegador o IP/puerto. El simulador permite respuesta correcta o fallo.
  Una prueba de configuración exitosa se conserva al guardar; cambiar
  parámetros invalida la prueba anterior.
- Alta individual con UID simulado; lotes secuenciales de hasta 200 tags,
  con validación previa de duplicados y sin crear parcialmente el lote.
  **Los lotes dejan UID pendiente; no inventan la lectura de un chip físico.**
  Liberar exige confirmar, limpia la asignación y registra un ciclo de uso;
  también hay edición, daño, extravío, baja y recuperación de disponibilidad.
- Placas con alta, edición, filtros, activación, copia de enlace y eliminación.
  `HardwareQr` genera QR SVG monocromático nativo, versiones 1–5, nivel L,
  hasta 106 bytes de contenido; se probó la conservación del contenido y
  la corrección de errores. Exportación circular/rectangular con descarga
  real de `.svg` e impresión. Reutiliza los helpers existentes de
  `wwwroot/js/export-print.js`, sin añadir librerías ni modificar ese archivo.
- El QR de tag contiene su código; el de placa, la URL completa resuelta
  desde el destino y el origen de la aplicación. Los destinos mock
  `/guest/...` y `/r/...` **no suponen que se hayan construido esas páginas
  públicas en esta sesión**. No se conectó hardware físico.

### Usuarios y roles

- Mock: `StaffAccessMockService`; contratos: `StaffMemberRow`,
  `RoleProfileCard`, `ModuleGrantRow`, `ActivityAuditRow` y `AccessKpis`, en
  `Models/AccessViews.cs`.
- Ocho miembros: seis activos, una invitación pendiente y uno suspendido;
  seis roles operativos y matriz de 13 módulos. Andrea Morales es la cuenta
  principal/actual **del mock**, no el usuario autenticado real.
- Filtros de equipo, resumen exacto de módulos por rol en el editor,
  validación de correo/teléfono/PIN y duplicados, PIN opcional de cuatro
  dígitos, invitación/reenvío/restablecimiento simulados, edición,
  suspensión/reactivación y eliminación con confirmación.
- Cuenta principal protegida contra suspensión, eliminación y cambio de rol;
  Administrador tiene permisos completos bloqueados. Los roles con usuarios
  asignados, incluidos invitados o suspendidos, no pueden eliminarse.
- Matriz con maestros por columna; habilitar edición o acciones críticas
  habilita Ver, y quitar Ver retira esas acciones. Borradores independientes,
  aviso de cambios pendientes, confirmación antes de descartarlos al cambiar
  de rol, guardado, duplicación, creación en blanco y edición/eliminación de
  perfiles personalizados. Los cambios actualizan los accesos visibles del
  equipo y agregan entradas a la bitácora, igual que las operaciones de usuarios.
- Auditoría con filtros de usuario/acción, módulo y periodo. La suspensión
  revoca la sesión **simulada**; reactivar no inventa una sesión nueva. No se
  modifica Identity ni se envían invitaciones reales. El PIN es solo un campo
  de demostración: no trasladarlo en texto plano a persistencia.

### Validación y límites de lo comprobado

Compilación final con **0 errores y 0 warnings** mediante
`dotnet build src/AuraStay.Web/AuraStay.Web.csproj --no-restore -t:Compile`.
La suite completa terminó en **999/999 pruebas aprobadas**: 41 nuevas sobre
las 958 anteriores, repartidas en:

| Archivo bajo `tests/AuraStay.Tests/` | Casos nuevos |
|---|---:|
| `Luggage/LostPropertyTests.cs` | 7 |
| `Notifications/NotificationCenterTests.cs` | 10 |
| `Devices/HardwareMockTests.cs` | 13 |
| `Admin/StaffAccessTests.cs` | 11 |

Para no detener ni sobrescribir la aplicación que tenía abierta el usuario,
las pruebas se compilaron con `OutputPath` en directorios temporales. Se
revisaron los componentes con Playwright en un anfitrión temporal aislado,
usando los estilos reales del proyecto: escritorio y móvil, filtros,
formularios, confirmaciones, cambios de estado, portapapeles, descarga SVG,
invocación de impresión, permisos y bitácora. Sin errores de JavaScript ni
desbordamiento horizontal de la página en las revisiones móviles. Eso
**no prueba integración con SQL, Identity, SignalR, n8n, impresoras o lectores
reales**, ni la navegación autenticada completa de la aplicación principal.

Durante la revisión se corrigieron enlaces inertes del menú, parámetros de
texto Razor que se estaban pintando como literales y atributos booleanos que
bloqueaban indebidamente controles de Usuarios y roles. La última compilación
se hizo después de esas correcciones. Se detuvo el anfitrión de pruebas; no
se detuvo la aplicación del usuario. Para ver nuevas rutas o cambios de menú
puede ser necesario reiniciar/recompilar la aplicación principal.

### Por dónde partir mañana — Claude

1. Revisar estos contratos y `frontendhandoff.md`; sustituir la construcción
   local de los mocks en las raíces por servicios reales registrados en DI.
   Conservar los mocks como muestras/semillas y pruebas, según la convención
   del proyecto. **No se modificaron `Program.cs`, entidades, migraciones ni
   configuración de Identity en esta sesión.**
2. Contrastar primero con `staydatabase.md` y las entidades actuales:
   `auth.Users` y `auth.RefreshTokens` ya existen; también
   `notify.Notifications` y `notify.NotificationTemplates`. No asumir que
   esas tablas ya cubren roles personalizados, permisos por módulo, reglas,
   endpoints y auditoría: revisar campo por campo antes de decidir cambios.
   Aplicar autorización efectiva en servidor al conectar los permisos.
3. Resolver el inventario de tags con el Guardaequipaje existente:
   **`ops.LuggageTags` ya tiene persistencia y su propio pool**. El inventario
   de Dispositivos es un mock separado; no está sincronizado con él ni crea
   sus registros reales. Evitar duplicar inventarios o estados contradictorios.
4. Reconciliar huéspedes, unidades y folios antes de sembrar Objetos perdidos
   u otros mocks. Sus referencias son ilustrativas: sigue vigente el aviso
   del apartado 34 sobre `AUR-2026-0087` y otros nombres que no coinciden con
   las reservas reales. Los GUID de los mocks tampoco son identificadores
   definitivos de persistencia.
5. Definir las integraciones reales de avisos, HMAC/n8n, sesiones, PIN,
   hardware y destinos públicos QR con las reglas de propiedad/usuario del
   backend. No confundir los simuladores de esta entrega con esas integraciones.

**Git:** Codex dejó estos cambios locales, sin commit. Esta nota decía que el
usuario lo había pedido así; el usuario lo desmiente: la instrucción era
subirlos. Los commitea Claude el 1 de diciembre de 2026, después de revisar
la entrega, comprobar la regla del idioma y volver a pasar la suite
(999/999).

---

## 36 · Objetos perdidos deja de vivir en memoria

Primera de las cuatro pantallas de Codex conectada a la base. Va primero
porque es la más limpia: una tabla nueva en `ops`, sin Identity de por medio.
El orden de las otras tres está al final del apartado.

### Las reglas, escritas una sola vez

El apartado 34 dejó anotado un problema: en el guardaequipaje las reglas
quedaron escritas dos veces, en el mock y en el servicio sobre SQL, y las
pruebas, que ejercitan el mock, dejaron de cubrir el código que se ejecuta.
Aquí no se repite. Todo lo que valida —campos obligatorios, plazos, lugar,
caja fuerte para lo de alto valor, aviso con contacto, entrega con
identificación, descarte solo vencido y con motivo— está en
**`LostPropertyRules`**, una clase estática pura. El mock y
`LostPropertyService` llaman a esas funciones, así que **las 7 pruebas de
Codex prueban también el servicio real**. Las tablas de traducción entre las
etiquetas de la pantalla («Correo», «Envío por paquetería») y los enums de la
base viven en el mismo sitio, para que los dos no puedan discrepar.

Al sacarlas se añadió una regla que el mock no tenía: el método de entrega
tiene que ser uno de los dos conocidos. En el mock daba igual, pero en la base
es un enum y una cadena desconocida no tiene a qué traducirse.

### El esquema

`ops.LostItems` y `ops.LostItemPhotos`; el detalle está en `staydatabase.md`,
sección 11. Las decisiones que importan:

- **Sin columna de estado**, como el folio del guardaequipaje: se deduce de qué
  marca de tiempo está llena. Cinco CHECK impiden las combinaciones absurdas,
  por ejemplo un objeto devuelto y además donado, o una entrega sin
  identificación.
- **El huésped no se copia.** Sale de la reserva, así que si recepción corrige
  el teléfono, el aviso va al corregido.
- **El lugar es una FK a `core.Units` o un texto de área común**, uno de los
  dos. Las áreas (`Beach Club`, `Lobby`…) no existen en ningún otro sitio del
  modelo y no justifican tabla.
- **La foto va en tabla aparte, como bytes.** Es la primera vez que la base
  guarda una imagen: `core.UnitImages` solo guarda URLs. Avisar, entregar o
  descartar no la cargan. Si llega un almacén de ficheros, esta es la tabla
  que se migra a él.

### Un fallo mío, y lo destapó la semilla

Al escribir las reglas puse que un hallazgo en un área común perdía el vínculo
con la estancia: «en la alberca no hay huésped al que avisar». Es falso, y el
propio mock de Codex lo decía: `OP-0113` son unas gafas del Beach Club con su
dueño identificado. Lo vi al consultar las filas sembradas y lo quité. Un área
común también admite estancia.

### Lo que cambió en la pantalla

- La página inyecta `LostPropertyService` en vez de construir el mock con `new`.
- **Las unidades salen de `core.Units`.** El mock tenía cinco nombres fijos
  («Habitación 204», «Loft Marea»…) que en la base no existen. `PropertyEditor`
  las recibe por parámetro, y el borrador nuevo nace en la primera unidad real.
- **Las estancias para vincular son reales**: las que ya empezaron y acabaron
  hace como mucho 30 días. Una reserva futura no puede haber olvidado nada.
- **Dos textos que mentían.** «Datos de demostración · Cambios en memoria»
  pasa a «Guardado en la base de datos». El distintivo de n8n decía
  «Conectado»; ahora dice «Sin conectar», porque el aviso queda registrado en
  la fila pero **nadie lo envía todavía**.

### La semilla

8 hallazgos, 3 con foto, traducidos del mock. Lo que no se copió son las
estancias: el mock citaba `AUR-2026-0093` y `AUR-2026-0095`, que en la base son
reservas *futuras*. Cada hallazgo vinculado se ata a una estancia real que
estaba en curso el día que se encontró y toma la unidad de esa estancia. Quedan
6 vinculados. Es el mismo problema que tuvo la semilla del guardaequipaje con
los nombres, resuelto con el mismo criterio. Se comprobó con `SELECT` que las
fechas de hallazgo caen dentro de la estancia vinculada; en un caso cae dos
días después de la salida, que es el criterio de respaldo («la última que
había terminado»).

### Lo que no se comprobó

**La pantalla no se probó pulsando.** La extensión de Chrome no estaba
conectada y la contraseña de desarrollo de `recepcion@aura-cabanas.test` no
está apuntada en ningún sitio. Queda comprobado que compila, que la migración
crea las dos tablas, que la semilla escribe lo esperado y que las 1007 pruebas
pasan. **Falta registrar un objeto, recargar la página y ver que sigue ahí**,
que es la única prueba que distingue esto de un mock.

En el editor sigue el selector «Imágenes mock», que fue útil para la demo y en
producción sobra. No se quitó porque es una decisión de diseño.

### Siguientes, por este orden

1. **Notificaciones.** `notify.Notifications` y `notify.NotificationTemplates`
   existen. Faltan tablas para las reglas de evento, los endpoints de webhook y
   sus entregas, que la pantalla de Codex pinta y la base no tiene.
2. **Dispositivos.** Antes de crear tablas hay que decidir qué pasa con los
   tags: `ops.LuggageTags` ya es el inventario real, y el mock de Dispositivos
   lleva otro de 40 con estados propios. Dos inventarios acabarían
   contradiciéndose.
3. **Usuarios y roles.** Es la de más riesgo: roles personalizados y permisos
   por módulo no existen en `auth`, y conectarla de verdad significa
   autorización en el servidor, no solo chips en la pantalla. El PIN no puede
   guardarse en texto plano.

### Estado

0 errores, 0 warnings, **1007/1007 pruebas en verde** (8 nuevas en
`LostPropertyRulesTests`) y el grep de idioma sin resultados.

---

## 37 · Notificaciones y webhooks, contra SQL y contra n8n de verdad

Segunda pantalla de Codex conectada. Aquí el cambio no es solo de dónde salen
las filas: **los webhooks dejan de estar simulados.**

### Qué es real y qué no

| Canal | Ahora | Antes (mock) |
|---|---|---|
| Panel | Filas `in_app` de `notify.Notifications` | Lista en memoria |
| Webhook | **POST firmado de verdad**; el resultado real queda en `notify.WebhookDeliveries` | Siempre «200 OK · 128 ms» |
| Correo | Fila `email` en estado `pending` | «Correo simulado» |
| Tiempo real | No hay; el panel se ve al recargar | Se decía «SignalR» |

**El correo sigue sin enviarse.** No hay emisor, así que la fila se queda en
`pending` con el motivo escrito, y la pantalla lo dice («encolado, aún sin
emisor»). **Ningún módulo dispara eventos todavía**: lo único que emite es el
botón «Probar». `NotificationCenterService.PublishAsync` es la puerta por la que
deberán entrar reservas, pagos, iCal y los demás, y queda privada hasta que
alguno la use.

### Seguridad del envío

La URL del webhook la escribe quien lo da de alta. Sin barrera, el servidor se
podría apuntar contra `localhost`, la red del hotel o los metadatos de la nube
(`169.254.169.254`). Por eso:

- El `HttpClient` de webhooks tiene un `ConnectCallback` que **solo abre sockets
  contra IPs públicas**, comprobando la IP ya resuelta en el momento de
  conectar. Si se comprobara el nombre antes de enviar, un DNS que cambia de
  respuesta entre la comprobación y la conexión se colaría.
- **Sin redirecciones**: un 302 hacia una dirección interna sería la otra
  forma de saltarse la barrera.
- Un n8n en la red local del hotel queda fuera a propósito: se publica con su
  dominio HTTPS.
- Cada envío lleva `X-AuraStay-Signature: sha256=<HMAC del cuerpo>`, el evento
  y el id de la entrega, para que n8n compruebe el origen y descarte
  duplicados. La firma se probó contra el vector del RFC 4231.
- **El secreto se guarda cifrado con Data Protection**, no en claro. Si las
  claves se pierden, la pantalla abre igual el endpoint para generar otro.

Hay una prueba de punta a punta que manda a `https://127.0.0.1` y comprueba que
vuelve «Destino no permitido» sin llegar a conectar.

### Las reglas, otra vez una sola vez

Como en el apartado 36: el catálogo de los 14 eventos pasa a
`NotificationCatalog` y la validación de endpoints a `NotificationRules`, y el
mock usa los dos. Las 10 pruebas de Codex siguen pasando y ahora cubren también
lo que ejecuta el servicio real. La prioridad de una alerta sale del evento
(un error de iCal siempre es crítico); a la tarjeta se le añadió `EventKey`
para que la semilla no tuviera que adivinar de qué evento venía cada alerta.

### Lo que cambió en la pantalla

- Inyecta `NotificationCenterService`.
- «Ir al registro» **navega de verdad** al destino; antes solo lo enseñaba en
  un aviso.
- Los avisos dicen el resultado real: «Sin respuesta», «503 Error», o cuántos
  endpoints de cuántos respondieron bien.
- Tras un fallo también se recarga: un reintento fallido escribe un intento
  más, y sin recargar el historial enseñaría el anterior.
- Fuera «Datos de demostración», «Simulación local», «Respuesta simulada» y
  «Panel SignalR».

### La semilla, y dos alertas que mentían

Las 14 reglas, los 2 endpoints, las 10 alertas y las 12 entregas del mock. Los
nombres de las alertas se corrigen con los de cada folio («Camila Toledo en
Suite Aura» pasa a ser Camila Castro en Suite Poniente). Al leer las filas
sembradas aparecieron **dos contradicciones más** que la sustitución de
nombres no tapaba, y se arreglaron:

- «confirmó su estancia… **para el 4 de diciembre**»: esa reserva fue del 2 al
  4 de noviembre. Ahora la fecha sale de la reserva.
- «Reserva cancelada» citaba `AUR-2026-0091`, que está **confirmada**. Ahora se
  ata a la última reserva que de verdad se canceló (`AUR-2027-0103`).

Los endpoints sembrados apuntan a `*.aurastay.example`, que no existe. Su
historial dice 200 porque es muestra; **al primer «Probar» fallarán por DNS y
se pondrán en rojo**, que es la verdad.

### Lo que no se comprobó

La pantalla, pulsando, por lo mismo que la de Objetos perdidos. Tampoco hay un
n8n real contra el que mandar: se probó la firma, el bloqueo y el camino de
fallo, no una entrega 200 de verdad.

### Estado

0 errores, 0 warnings, **1026/1026 pruebas en verde** (19 nuevas en
`NotificationRulesTests`) y el grep de idioma sin resultados.

---

## 38 · Dispositivos contra SQL, sin un segundo inventario de tags

La tercera de las cuatro pantallas de Codex. Décima migración,
**`20261201145030_DeviceRegistryTables`**.

### La decisión: los tags son `ops.LuggageTags`

El mock de Codex tenía su propia lista de cuarenta tags, con su estado «en uso»
y a quién estaban asignados. El guardaequipaje ya tenía **su** lista de cuarenta
tags, y en ella «en uso» se deduce de los folios sin entregar (apartado 33).
Dos tablas del mismo objeto físico acabarían diciendo cosas distintas: el
mostrador da `TAG-07` por libre, Dispositivos lo da por asignado, y la maleta
está en la bodega.

Así que Dispositivos **gestiona la misma tabla**, y le añade lo que el
mostrador no sabía:

| Columna | Por qué |
|---|---|
| `Kind` (`luggage` / `wristband`) | Las pulseras viven en la misma tabla. **Solo las etiquetas de equipaje forman el pool** del guardaequipaje. |
| `Uid` | El UID del chip. Único por propiedad, con índice filtrado: un lote recién dado de alta los tiene todos en `NULL`. |
| `Material` | Acrílico, PLA, silicón. |
| `Condition` (`ok` / `damaged` / `lost` / `retired`) | Sustituye a `IsActive`. Un tag apagado no decía si se rompió o se perdió. |

**«En uso» sigue sin guardarse.** Sale de los folios abiertos: sus bultos para
las etiquetas y su `WristbandId` para las pulseras. El folio y el huésped de la
asignación, los ciclos de uso y la última lectura también se calculan del
historial de folios. No hay contador que mantener.

La migración convierte los datos antes de borrar `IsActive`: un tag apagado
pasa a `retired`, que es lo único seguro. El `Down` hace lo inverso y borra las
pulseras, que antes no existían.

`LuggageService` cuenta el pool con `Kind == Luggage && Condition == Ok`: un tag
dañado no se puede entregar aunque nadie lo tenga.

### Lo que esta decisión cambia en la pantalla

- **«Liberar» un tag en uso ya no libera.** Explica que el folio `EQ-xxxx`
  sigue en bodega y que el tag se libera al entregarlo. Liberarlo desde aquí
  dejaría una maleta con una etiqueta que el sistema da por libre.
- **No se cambia el estado, el código ni el tipo de un tag que un folio tiene
  ahora.**
- «Ver asignación» lleva al guardaequipaje.
- Los códigos nuevos van con **dos dígitos** (`TAG-41`), como los grabados.
  Codex usaba tres (`TAG-041`), y en orden alfabético `TAG-041` cae entre
  `TAG-04` y `TAG-05`.

### Periféricos y placas: dos tablas nuevas

`ops.Peripherals` y `ops.FixedPlates`, filtradas por propiedad, sin soft
delete.

**Probar un periférico.** El servidor solo puede probar de verdad lo que ve:

- **Impresora de red:** conexión TCP real desde el servidor, con 2 s de límite.
  Solo IPs privadas IPv4 y solo los puertos de impresión 9100, 515 y 631. Es lo
  contrario que en los webhooks, a propósito: allí el destino tiene que estar
  en Internet, aquí la impresora tiene que estar en la red del hotel. Si no, el
  formulario sería un escáner de puertos de la red interna.
- **USB y navegador:** están en el ordenador del mostrador y el servidor no los
  ve. La casilla «Simular equipo sin respuesta» pasa a ser «En el mostrador, el
  equipo no respondió»: quien está delante lo confirma.

«Conectado» significa **«respondió la última vez que se probó»**, con su hora.
No hay un agente en el mostrador que mande latidos. Si se cambia el tipo, la
conexión o la dirección, la prueba anterior deja de valer. Los usos de hoy se
reinician al cambiar de día.

**Leer el UID.** El mock se inventaba uno al azar. Aquí eso sería grabar el UID
de un chip que no existe. El botón pasa a «¿Cómo leerlo?»: los lectores USB
funcionan como teclado, y con el cursor en el campo, acercar el tag escribe su
UID.

**Placas.** Los escaneos de 30 días son **cero**: no hay página pública que los
registre, y una cifra sembrada sería inventada.

### La semilla

- 4 periféricos y 8 placas del mock.
- Los 40 tags existentes **se completan, no se crean**: material y UID por
  número. `TAG-26` y `TAG-38` pasan a dañado y `TAG-39` a extraviado, solo si
  ningún folio los tiene.
- Las 12 pulseras del mock.
- Las placas de alojamiento citaban unidades inventadas («Habitación 204»,
  «Villa Palma»). Se reasignan a unidades reales con su slug: `PLC-SUIT-01` →
  Cabaña Coral, `/guest/cabana-coral`.

### Comprobado contra la base

Una prueba temporal de solo lectura contra `localhost`, borrada después,
confirmó que las consultas de `GetTagsAsync` se traducen a SQL. Los datos
cuadran con el mostrador: `TAG-01`…`TAG-06` en uso por `EQ-0048`, Camila
Castro. Indicadores: 3/4 periféricos conectados, 52 tags vigentes, 15 en uso,
34 disponibles, 8 placas, 4 incidencias.

### Pendiente

- **Las placas apuntan a páginas que todavía no existen.** No hay ruta
  `/guest/…` ni `/r/…`: un QR impreso hoy lleva a un 404. Es el portal del
  huésped, y no se inventó aquí.
- La pantalla, pulsando en el navegador, como las dos anteriores.
- La prueba de impresora de red solo funciona si el servidor está en la red del
  hotel.

### Estado

0 errores, 0 warnings, **1050/1050 pruebas en verde** (24 nuevas en
`HardwareRulesTests`) y el grep de idioma sin resultados.

---

## 39 · Usuarios y roles sobre `auth.Users`, y por fin autorización por módulo

La cuarta y última pantalla de Codex. Undécima migración,
**`20261201150651_StaffAccessTables`**.

### Lo que había antes, y era peor de lo que parecía

**Ninguna pantalla comprobaba nada más que «tiene sesión».** La recepcionista
podía abrir Pagos, Propiedad o la gestión de usuarios igual que Gerencia: el
rol `Staff`/`Admin` viajaba en la cookie y nadie lo leía. La matriz de permisos
de Codex era, sobre un mock, una pantalla sobre algo que no existía.

### El modelo

| Tabla | Para qué |
|---|---|
| `auth.AccessRoles` | Los perfiles de la propiedad. Uno es de sistema, «Administrador» (índice único filtrado). |
| `auth.AccessRoleGrants` | La matriz: perfil × módulo → ver / editar / críticas. CHECK: nada sin Ver. Un módulo sin fila es un módulo sin acceso. |
| `auth.AuditEntries` | La bitácora. El nombre y el perfil del autor se copian al escribir; borrar la cuenta deja la FK en `NULL`, no la entrada. |
| `auth.Users` + `AccessRoleId`, `PinHash`, `InvitedAtUtc` | El teléfono usa el `PhoneNumber` de Identity, que ya existía. |

**`AccessRoleId` va junto a `Role`, no lo sustituye.** `Role` sigue siendo lo
que viaja en la cookie y decide el alcance. Asignar «Administrador» pone
`Role = Admin`; cualquier otro perfil, `Staff`. Sin tablas de roles de
Identity: el apartado 12 ya explicó por qué.

### La autorización

- Una política por módulo y nivel, `module:{clave}:{nivel}`. **Las construye un
  `IAuthorizationPolicyProvider` a partir del nombre**, sin registrarlas una a
  una.
- **Las 21 pantallas del panel llevan su `[Authorize(Policy = …)]`**, y una
  prueba recorre todas las páginas con ruta y falla si alguna nueva queda sin
  política.
- **Los permisos se leen de la base, no de la cookie.** Si viajaran como
  claims, quitarle un módulo a un perfil no surtiría efecto hasta que cada
  persona volviera a entrar. Una caché de 30 s; al guardar desde la pantalla se
  invalida y surte efecto al momento.
- **La consulta abre su propio ámbito.** En un circuito el `AppDbContext` es uno
  por pestaña y la pantalla puede estar usándolo. El ámbito nuevo no tiene
  sesión, así que salta los filtros y busca por id de usuario.
- Admin y SuperAdmin lo tienen todo sin consultar: su rol va firmado en la
  cookie y cambiarlo rota el sello.
- Cambiar de perfil rota el sello (`AccessRoleId` entra en los campos vigilados
  del interceptor).
- `AccessDeniedPath` deja de ser `/login`: era mandar a iniciar sesión a quien
  ya la tiene. Ahora es `/access-denied`.

**Lo que se aplica hoy y lo que no.** **Ver** se aplica en todas las pantallas.
**Editar y Críticas** se aplican solo dentro de Usuarios y roles. En el resto de
módulos se irán aplicando servicio a servicio. La pantalla de la matriz lo dice.

### Dentro de Usuarios y roles

- `users:view` para entrar; `users:edit` para dar de alta y editar;
  `users:critical` para suspender, borrar, restablecer claves y tocar la matriz.
  **Comprobado en el servicio**, no escondiendo botones.
- **Solo un administrador nombra, edita, suspende o restablece a otro
  administrador.** Sin esto, quien tuviera `users:edit` podría nombrarse
  administrador, o cambiar el correo de uno y quedarse con su cuenta.
- Nadie se suspende, se cambia de perfil ni se borra a sí mismo.
- **La propiedad nunca se queda sin un administrador activo.** Es el
  «propietario protegido» del mock, convertido en la regla que de verdad
  importa.
- **Las cuentas se tocan con `UserManager`**, así que pasan por la política de
  contraseña, el hash de 600.000 iteraciones y la rotación del sello.

**No hay correo de invitación.** Dar de alta, «Nueva clave temporal» y
«Restablecer clave» generan una contraseña temporal. Cumple la política, no
tiene caracteres ambiguos y **se enseña una sola vez** para entregarla en mano.
Restablecer cierra las sesiones abiertas de esa persona y levanta un bloqueo
por intentos.

**Borrar solo cuentas que nunca entraron.** Quien ha entrado puede haber
firmado reservas, cobros o cambios de estado, con FK `Restrict`. A esa cuenta
se la suspende.

**El PIN se guarda cifrado con el mismo hasher que las contraseñas, y nunca se
devuelve**, ni siquiera el hash: la pantalla solo sabe si hay uno. Aún no hay
pantalla que entre con PIN.

### La semilla, y lo que no se sembró

Se siembran los seis perfiles del mock con su matriz. **Sus ocho personas no se
siembran**: «Andrea Morales» o «Camila Ruiz» serían cuentas reales en
`auth.Users` con las que alguien podría intentar entrar. Las cuentas son las
que ya había:

- **Gerencia** pasa a Administrador.
- **Recepción** pasa al perfil Recepción.
- **Sistema**, la cuenta técnica que firma lo que entra por web o iCal, no sale
  en la lista.

La bitácora empieza vacía: la del mock contaba cosas que nunca pasaron.

**Esto cambia lo que ve Recepción.** Antes lo veía todo. Ahora ve lo que su
perfil le da: Reservas, Tarifas, Unidades, Pagos, Reportes, Equipaje y
Notificaciones. **Ya no ve** iCal, Eventos, Restaurante, Dispositivos ni
Usuarios. Si eso no es lo que se quiere, se ajusta en la matriz, sin tocar
código.

### Comprobado contra la base

Una prueba temporal contra `localhost`, borrada después, comprobó tres cosas:

- La caché de permisos lee la matriz real de Recepción módulo a módulo.
- El servicio lista a Gerencia (protegida, única administradora) y a Recepción.
- Sin sesión, el servicio rechaza una acción crítica.

### Pendiente

- La pantalla, pulsando en el navegador, como las otras tres.
- **El menú lateral sigue enseñando todos los enlaces.** Abrir uno sin permiso
  da «No tienes acceso»: es seguro pero tosco.
- Editar y Críticas en los demás módulos.
- Obligar a cambiar la contraseña temporal en el primer inicio de sesión.
- La pantalla de acceso por PIN.

### Estado

0 errores, 0 warnings, **1077/1077 pruebas en verde**: 26 nuevas en
`StaffAccessRulesTests` y un caso más en la prueba del sello. El grep de idioma
sin resultados.

---

## 40 · Las cuatro pantallas, probadas pulsando en el navegador

Con la cuenta de Gerencia, en `https://localhost:7201`, con Chrome.

| Pantalla | Qué se probó | Resultado |
|---|---|---|
| Usuarios y roles | Alta de una cuenta con perfil Limpieza | Contraseña temporal mostrada una vez; entrada en la bitácora |
| | Entrar con esa cuenta | Entra con la clave temporal |
| | Abrir Pagos y Usuarios con ella, recargando la página | `/access-denied` |
| | Abrir Pagos con ella desde el menú, sin recargar | «No tienes acceso» dentro del circuito |
| | Abrir Objetos perdidos con ella | Entra: su perfil incluye Equipaje |
| | Borrarla después de que haya entrado | Rechazado: «ya ha entrado… suspende su acceso» |
| | Suspenderla | Hecho, con el aviso de que sus sesiones se cierran |
| Dispositivos | «Probar equipo» en la impresora de red `192.168.1.81:9100` | «Sin respuesta» de verdad; pasa a sin conexión y los indicadores lo cuentan |
| | Tags | `TAG-01` en uso por `EQ-0048 · Camila Castro`, `TAG-26` dañado, `TAG-39` extraviado, pulseras disponibles |
| | «Liberar» un tag en uso | El servidor lo rechaza y explica que se libera al entregar el folio |
| Objetos perdidos | Registrar un objeto en Cabaña Coral, recargar | `OP-0120` sigue ahí y está en `ops.LostItems` |
| Notificaciones | La bandeja, las reglas y los webhooks | Cargan de la base |
| | «Probar» los webhooks | 0 de 2 respondieron: los `*.aurastay.example` sembrados no existen |

### Lo que la prueba encontró

Textos que todavía decían «simulación» o prometían lo contrario de lo que pasa:

- Dispositivos seguía con «Simulación local · Cambios en memoria».
- **El diálogo de «Liberar» prometía que el tag quedaría disponible**, y el
  servidor después se negaba. Ahora explica qué folio lo tiene y lleva a
  Guardaequipaje.
- Objetos perdidos decía «Aviso simulado» y «Lectura simulada». Ahora dice que
  el aviso queda registrado sin envío, y que el lector QR escribe el folio como
  un teclado.

### Limpieza

La cuenta «Prueba Limpieza» y el objeto `OP-0120` eran datos de la prueba y se
borraron con SQL. Se quedaron sus entradas en la bitácora y los dos intentos de
entrega de webhook, que son historial real de lo que se hizo.

### Pendiente, a propósito

- **n8n**: todavía no existe ninguno contra el que mandar.
- **El portal del huésped** al que apuntan las placas QR.
- El menú lateral sigue enseñando los módulos sin permiso.

### Estado

0 errores, 0 warnings, **1077/1077 pruebas en verde** y el grep de idioma sin
resultados.

---

## 41 · Paginador en placas QR/NFC, y un interruptor que mentía

- **Placas QR/NFC fijas** (Dispositivos) usa `TablePager`: diez por página,
  como el resto del panel. Al cambiar la búsqueda, el destino o el estado se
  vuelve a la primera página. Si no, la página 3 de un resultado de 4 filas
  enseñaría una tabla vacía.
- Al tocar esa tabla salió un fallo de Codex, repetido en tres sitios:
  `checked="plate.Active"` sin `@`. Razor lo toma como texto, así que el
  interruptor salía **encendido siempre**, también en las placas, periféricos y
  webhooks en pausa. Corregido en `FixedPlateTable`, `PeripheralGrid` y
  `WebhookConnections`.
- [`frontendhandoff.md`](frontendhandoff.md) recoge cómo terminó el reparto con
  Codex: qué se entregó, qué cambió del contrato y las dos trampas para la
  próxima vez.

Con Visual Studio depurando la app, el `bin/` estaba bloqueado. La compilación
se comprobó con `-t:Compile` y las pruebas con
`dotnet test --output <carpeta temporal>`: **1077/1077 en verde**, 0 warnings.

---

## 42 · Acciones de fila homologadas: `RowActions`

Las 21 tablas del panel tenían cada una su manera de pintar las acciones:
unas con «Editar» con texto y dos iconos grises, otras con «Ver detalle» y un
menú de tres puntos, otras con iconos de colores sueltos (`text-danger` en una,
`btn-danger-light` en otra, nada en la tercera).

**La regla, pedida así:** hasta tres acciones, botones de icono; más de tres,
todas al menú de tres puntos. En los dos casos, icono, acción y un color que
depende de la acción.

- `Common/Ui/Actions/RowAction.cs`: el registro (texto, icono, tono, qué hace,
  desactivada y por qué) y `ActionTone`, que es lo único que decide el color.
  `Utility` es `dark` y no `secondary`, porque en Vyzor `secondary` es rosa y
  «Duplicar» parecía otra forma de borrar.
- `Common/Ui/Actions/RowActions.razor`: el componente. El menú usa
  `strategy: fixed` para no quedar recortado en la última fila.
- Migradas: Usuarios, Placas, Tags, Agenda, Solicitudes, Extras, Reservaciones,
  Cupones, iCal (exportar y calendarios), Bloqueos, Pagos, Reglas de tarifa,
  Unidades, Objetos perdidos (tabla y galería), Guardaequipaje, reglas e
  historial de Notificaciones, Platillos, Restaurantes y Reservas de mesa.
- **Unidades**: el desplegable de estado (`UnitStatusMenu`) se fundió en el
  menú de la fila. Ahora son siete opciones y el estado actual queda
  desactivado. El componente viejo se borró.
- En Reservaciones y Reservas de mesa la misma tabla mezcla filas con tres
  botones y filas con menú, según el estado. Es la regla aplicada tal cual.

### Dos fallos que solo se vieron pulsando

1. **Ningún botón hacía nada.** `Common/Ui/Actions/` no tenía `_Imports.razor`,
   y sin `Microsoft.AspNetCore.Components.Web` Razor escribe `@onclick` como un
   atributo HTML literal, sin un solo warning. Es la misma trampa que ya
   explicaba el `_Imports` de `Paging/`. Nueva prueba
   `Every_component_folder_sees_the_web_directives`: falla si una carpeta con
   `.razor` no tiene esa directiva en ningún `_Imports` de su carpeta o de las
   de arriba.
2. **El «¿Eliminar?» en la fila no salía.** El clic llega desde `RowActions`, y
   Blazor repinta el componente que recibe el evento, no a su padre. Las
   acciones que van a la página por `EventCallback` repintan bien. Las seis
   tablas que confirman en la fila (Extras, Cupones, Tarifas, Unidades,
   Platillos y Restaurantes) pasan por un `AskDelete` que llama a
   `StateHasChanged()`.

Probado en el navegador con una copia en el puerto 7299, compilada en una
carpeta temporal porque Visual Studio tenía el `bin/` bloqueado:
- Reglas de tarifa: tres botones de colores, el «¿Eliminar?» aparece y «No» lo
  quita, y Editar abre el modal.
- Unidades: menú de siete opciones, sin recortar, y su Editar abre el modal.
- Solicitudes: menú en todas las filas.
- Reservas de mesa: tres botones o menú según el estado.

Se quedan fuera, a propósito, las vistas de tarjetas (Unidades y Restaurantes
en tarjetas, el tablero de solicitudes, la agenda por franjas, las tarjetas de
periféricos y webhooks). Sus botones llevan texto y no compiten por el ancho
de una columna.

**1086/1086 pruebas en verde**, 0 warnings, y el grep de idioma sin
resultados.

---

## 43 · Icono y texto en toda acción

Corrección al apartado 42: los botones de icono solos no bastaban. **Toda
acción lleva icono + texto + color**, dentro y fuera de las tablas.

- `RowActions` pinta los botones con su etiqueta. Para que tres quepan en la
  columna, las etiquetas pasaron a una o dos palabras («Ticket», «WhatsApp»,
  «Devolver», «No-show») y la explicación larga se movió a `Hint`, que sale
  como tooltip.
- El botón de utilidad (copiar, duplicar, QR) es `btn-light`: `btn-dark-light`
  en Vyzor casi no tiene fondo y «Duplicar» se leía como texto suelto. Lo
  decide `RowAction.ButtonClass`.
- Fuera de las tablas, con texto y color:
  - «Limpiar» en las 17 barras de filtros.
  - Editar/Eliminar del perfil de rol.
  - Copiar el enlace de una placa y el código de un cupón.
  - Agregar, Guardar, Cancelar, Editar y Quitar en la lista de invitados.
  - Quitar acompañante, generar slug, quitar turno.
  - Agregar, Quitar y Deshacer piezas en Guardaequipaje.
  - Leída/No leída en alertas, Eliminar webhook.
  - No-show y Editar en la agenda de mesas.
  - «Agregar» por día en la agenda semanal.
  - Los movimientos del tablero de solicitudes: verde avanzar, ámbar reabrir,
    rojo descartar.
- Siguen en icono, porque son controles y no acciones: anterior/siguiente, los
  +/− de cantidad, mostrar contraseña/PIN/secreto, cerrar el popover del
  calendario, tabla/tarjetas, reordenar y quitar fotos sobre la miniatura, y
  el indicador desactivado de WhatsApp.

Visto en el navegador, con la copia del puerto 7299:
- Tarifas: Editar, Duplicar y Eliminar con texto.
- El tablero de solicitudes.
- La agenda semanal: «Agregar» cabe en las siete columnas.
- «Limpiar» en Objetos perdidos.

**1089/1089 pruebas en verde**, 0 warnings, y el grep de idioma sin
resultados.

---

## 44 · Red local y modo offline: continuidad en una sola base de datos

Entrega de frontend del 1 de diciembre de 2026, solicitada después de revisar
el reparto de `frontendhandoff.md`. Slice nuevo:
`Features/Configuration/Offline/`. Ruta del menú `/configuration/offline` y
alias solicitado `/configuracion/offline`; Blazor InteractiveServer, Vyzor,
Bootstrap 5, Remix Icons, paleta teal y CSS añadido al final de `aurastay.css`.

### Contrato y reparto para conectar

- `OfflineNetwork.razor` es la raíz y posee su `OfflineMockService`. Los hijos
  reciben parámetros y comunican acciones mediante `EventCallback`.
- Contratos en `Models/OfflineViews.cs`: `NetworkDraft`, `OfflineSnapshot`,
  `OutboundEventRow`, `BackupHistoryRow` y `DailyOperationRow`.
- Servicio asíncrono: `GetSnapshotAsync`, `SaveConfigurationAsync`,
  `SetInternetAsync`, `RetryAsync`, `CreateBackupAsync`, `ProbeLanAsync`,
  `ProbeDiskAsync` y `GetDailyOperationsAsync`. Las instantáneas son copias:
  editar un formulario no modifica lo guardado hasta confirmar.
- La pantalla usa por ahora `ModuleAccess.ViewDevices`, un módulo que ya
  existe. Claude decidirá si continuidad requiere un módulo independiente.
  No se modificó `ModuleAccess`, `Program.cs`, EF, servicios reales ni esquemas.
- `staydatabase.md` no define tablas de configuración offline, volumen o cola
  general saliente. Al integrar, contrastar con las entregas de webhooks que
  ya existen en `notify`; evitar crear dos dueños del mismo envío.

### Lo que permite probar

- Cuatro KPIs y topología nativa de tres nodos. El corte conserva LAN/disco,
  pausa WAN y añade exactamente dos eventos por transición a desconectado.
  Restaurar internet inicia el envío cronológico, con spinner y actualización
  tras cada evento. Reintentar un evento ya enviado no lo vuelve a emitir.
- Cola con búsqueda al teclear (`SearchField`), filtros, paginación de diez,
  `RowActions`, error inicial recuperable, contador de intentos y modal con
  JSON/log copiable. Sin conexión se conservan los intentos y los reintentos
  quedan desactivados con explicación.
- Tres modos guardables. **Híbrido** mantiene la operación en LAN durante un
  corte; **Nube** solo ofrece el paquete operativo disponible, sin inventar
  escrituras locales sobre una segunda base; **Intranet** bloquea los envíos
  externos y conserva cualquier cola anterior. El modo no cambia la ubicación
  de una BD real: representa una elección del escenario.
- IP privada de los rangos solicitados, dominio `.local` sin IP/rutas,
  puerto válido, base de placas y switches del portal, degradación y ficha
  previa al viaje. Vista previa de canales del huésped: Wi-Fi local,
  WhatsApp atenuado cuando corresponde y extensión interna de recepción.
- Disco de 1 TB con segmentos proporcionales, ruta Windows/Linux editable,
  prueba de escritura, opciones de medios/respaldo/replicación y alerta al
  alcanzar el 85 %. Crear un respaldo aumenta uso e historial y agrega una
  réplica saliente cuando el modo la admite; nunca hace sincronización
  bidireccional de bases.
- Paquete diario con hora configurable, hoja de llegadas/salidas/ocupadas
  imprimible (PDF desde el navegador) y padrón CSV con acentos. Historial con
  descarga real de una **ficha JSON de prueba**; no se presenta un archivo
  vacío como respaldo `.bak` válido.

### Rutas de Configuración

El menú ya tenía cambios locales del usuario al comenzar. Se conservaron.
Se añadieron las rutas que faltaban en las páginas existentes:
`/configuration/notifications`, `/configuration/devices` y
`/configuration/users-and-roles`, conservando sus alias anteriores. Las cuatro
entradas de Configuración resuelven ahora a pantallas reales. Los cambios
previos de `MenuData.Service.cs` y `frontendhandoff.md` no forman parte del
commit de esta entrega.

### Validación

**1108/1108 pruebas aprobadas**, 19 nuevas: corte idempotente, bloqueo offline,
concurrencia sin duplicados, corte durante un envío, modos nube/intranet,
respaldo local con réplica pendiente, rangos privados, dominio y aislamiento
de borradores. Compilación de la solución sin errores ni warnings.

Prueba en Chromium con sesión real de Gerencia en una instancia temporal del
proyecto en el puerto 7299: corte/restauración, dos eventos, tabla actualizada,
reintentos bloqueados, detalle, búsqueda/limpieza, escritura, respaldo,
descargas CSV/JSON e impresión invocada. Revisión de escritorio y móvil de
390 px sin desbordamiento horizontal ni errores JavaScript; las tres rutas
inglesas y el alias offline también cargaron. Las pruebas de impresión
interceptan `window.print`: comprueban la invocación y el contenido, no una
impresora física.

### Pendiente de backend, a propósito

Todo el estado de esta vista vive en memoria por instancia de página. No hay
sondeo WAN/LAN, DNS/VLAN, túnel real, portal público, SignalR para huéspedes,
montaje/escritura de disco, compresión WebP, `.bak`, cifrado R2/S3, temporizador
nocturno ni envíos HTTP/correo reales. El distintivo superior identifica el
escenario de prueba. Las preferencias horarias se guardan en el mock; no
programan tareas. Los datos de operación son muestras y no reservas SQL.

Al conectar: preservar una sola BD autoritativa, resolver la ubicación de
despliegue antes de ofrecer offline, validar permisos de escritura/acciones
críticas en servidor, y llevar la cola e idempotencia a persistencia y a un
procesador duradero. Probar después una caída real y una recuperación tras
reiniciar el servidor, que el mock no demuestra.

### Retoques visuales de continuidad

Las conexiones de la topología se alinean con el centro de los iconos y
mantienen una sola flecha por enlace; en móvil quedan verticales. Los cuatro
KPIs usan `OfflineKpi`, presentacional: parpadeo suave de red en línea,
espera y giro de envío en cola, ondas LAN y actividad de lectura/escritura del
disco durante pruebas y respaldos. El texto del contador entra suavemente al
cambiar y los indicadores vuelven a reposo al terminar. No cambian el tamaño
de las tarjetas. `prefers-reduced-motion` desactiva todas estas animaciones.
La actividad se expone también con `aria-busy`, sin depender del movimiento.

Validación en salida temporal para no detener la aplicación abierta:
1108/1108 pruebas aprobadas y compilación sin errores ni warnings.
Chromium confirmó el parpadeo, la espera/envío, la prueba LAN, la escritura y
el respaldo, así como su regreso a reposo y la preferencia de movimiento
reducido. Sin errores JavaScript ni desbordamiento a 390 px.

---

## 45 · Atención al huésped: mensajería interna y servicios en estancia

Frontend nuevo del 1 de diciembre de 2026. Slice `Features/Services/GuestCare/`;
Blazor InteractiveServer, Vyzor y Remix Icons. Se creó el grupo **Servicios**
con enlace **Atención al huésped** bajo Módulos. Ruta en inglés
`/services/guest-care` y alias `/modulos/atencion-huesped`, pedido expresamente.
No se modificaron `Program.cs`, persistencia, servicios reales ni permisos.

### El contrato para Claude

`GuestCare.razor` es la raíz y orquesta un `GuestCareMockService` por instancia.
Sus componentes —inbox, hilo, tabla/tablero, editor, PINs, ticket y prueba de
portal— son presentacionales: parámetros y `EventCallback`, sin acceso a
datos. La página inyecta los mocks de catálogos que ya estaban registrados.

Los contratos viven en `Models/GuestCareViews.cs`: `InHouseStay`,
`CareConversation`, `CareMessageRow`, `CareCatalogItem`, `CareOrderRow`,
`CareOrderLine`, `CareOrderDraft`, `CareChargeRow`, `CareKpis` y `CareSnapshot`.
Los métodos de datos devuelven `Task`: inicialización, instantánea, lectura,
mensajes de staff/huésped, transcript del portal, regeneración de PIN,
check-out, registro, avance y cancelación de pedidos.

La autorización de entrada utiliza provisionalmente **`ViewBookings`**: un
permiso real que ya existe para la operación de huéspedes hospedados. Claude
deberá decidir el módulo propio de Servicios y los niveles de edición y
acciones críticas. No se inventó una política sin registrar.

### Un solo catálogo por origen

- Alimentos y bebidas se proyectan de `MenuMockService`, solo restaurantes
  activos y platillos disponibles. No se copia una lista de precios nueva.
- Spa y extras salen de `BookingMockService.GetAddonsAsync`, la misma fuente
  que sirve de semilla a `core.Addons`. «Masaje en suite» se presenta como
  «Masaje relajante 60 min», manteniendo su clave y precio de $1.200.
- Toallas, limpieza, hielo, falla de luz/agua y pedir cuenta son asistencia
  gratuita propia del módulo; se asignan a Limpieza, Mantenimiento o Recepción.
- La prueba incluye 1 masaje, 2 chilaquiles y 2 aguas del catálogo. El agua
  está incluida y cuesta $0 en su origen: no se le inventó un precio.
- Si se cierran todos los restaurantes, la bandeja sigue abriendo y no ofrece
  ni siembra platillos de esos centros.

### Lo que permite hacer

Inbox 35/65 en escritorio, apilado en móvil; búsqueda, filtros de no leídos y
pedido activo, extractos, PIN y hora relativa. Mensajes con Enter, respuestas
rápidas que se envían con un toque, notas internas ámbar y pedidos incrustados
en el hilo con sus ítems, estados y avance. Las llamadas dejan un evento y los
pedidos nuevos una nota interna al área responsable.

Tabla paginada de diez, filtros combinables, estados iniciales activo,
entregado y cancelado, más tablero de recibidas/en proceso/entregadas hoy.
`RowActions` gobierna las acciones. Cambiar al tablero abre el filtro de
estados para incluir entregadas; los cancelados se consultan en tabla.

Registrar permite mezclar carta, premium y asistencia en un pedido, cantidades
de 1 a 20, notas, entrega inmediata/programada y forma de cobro. El servidor
del mock resuelve el precio desde el catálogo: no acepta uno del formulario.
No permite declarar gratuito un consumo con precio ni programarlo después
del check-out; antes de la hora programada no se puede entregar.

Atender pasa de recibida a en proceso. Entregar un servicio con costo exige
confirmar la autorización del cargo a estancia o el cobro al entregar. El
cargo al folio se registra **una vez por pedido**, con referencia `CST-...`, y
solo al entregar; un cargo no se trata como un pago recibido. Los indicadores
se recalculan desde el estado. Los servicios gratuitos no crean pagos y el
cobro al entregar no infla los cargos a estancia. Cancelar requiere motivo,
lo registra en el hilo y solo se permite para pedidos activos.

PIN de cuatro dígitos, regeneración que invalida el anterior, caducidad por
hora de salida y revocación en `CheckoutAsync`. La prueba del portal valida
el PIN, muestra solo mensajes permitidos y deja enviar como huésped: las
notas internas se excluyen **en el servicio**, no ocultándolas con CSS.
El reloj visual se refresca cada 30 segundos y se cancela al salir de la vista.

Ticket real con ancho 58/80 mm, QR SVG nativo reutilizando `HardwareQr`,
ítems, folio de reserva, importe, estado, área y firma para cargos a estancia.
`auraStayPrint` imprime solo el comprobante. No es factura fiscal.

### Datos de muestra y límite de integración

Por petición expresa, **Roberto Méndez · Suite Aura · AUR-2026-0087 · PIN 4829**
es el escenario inicial, acompañado de toallas silenciosas y mantenimiento
telefónico en otras unidades. **No se debe sembrar esa identidad sobre SQL**:
el apartado 34 ya documenta que el código real de esa reserva pertenece a
otra persona y unidad. Claude debe reconciliar las referencias al conectar.

`staydatabase.md` no define conversaciones, PINs del portal ni pedidos/cargos
de Atención al huésped. `core.Addons`, reservas y pagos sí existen y deben
reutilizarse. El modelo para un cargo pendiente no debe confundirse con una
fila de cobro en `core.Payments` ni duplicar un extra que ya se haya facturado.

El badge solicitado de SignalR tiene contexto visible de **escenario local**.
El chat se actualiza en el circuito y la prueba de portal comparte ese mock:
no se agregó un Hub, una ruta pública ni difusión entre dispositivos. No hay
persistencia, avisos reales a áreas ni escrituras reales en Pagos. Al cambiar
de instancia vuelve la muestra. La validación del PIN es una prueba funcional;
sesiones del portal, protección de PINs, aislamiento por propiedad, control de
intentos, autorización de acciones y vinculación al check-out real quedan para
la integración. Sin WhatsApp, POS, KDS, recetas, insumos ni facturación fiscal.

### Validación

**1130/1130 pruebas aprobadas**, 22 nuevas: escenarios, catálogos compartidos,
restaurantes cerrados, lectura por conversación, privacidad de notas, PIN
propio/regenerado/caducado/revocado, llamadas, gratuidad, cantidades, claves
de catálogo, cargos únicos, cobro al entregar, programación, cancelación,
filtros mixtos y saneado. Compilación sin errores ni warnings en una carpeta
temporal para no detener ni sobrescribir la aplicación abierta.

Chromium con Gerencia: Enter, respuestas rápidas, nota interna ausente del
portal, rechazo y validación de PIN, mensaje del huésped, atender/entregar con
confirmación, cargo al folio, ticket QR en 58/80 mm e invocación de impresión,
pedido mixto telefónico, cancelación con motivo, búsqueda sin resultados,
tablero, copiar/regenerar PIN y rechazo del anterior. Revisiones de escritorio
y móvil de 390 px, sin errores JavaScript. Las dos rutas cargan. Imprimir se
verificó interceptando `window.print`, sin impresora física.

El commit del menú incluye solo el grupo Servicios añadido en esta entrega;
se mantienen fuera los cambios previos locales de Configuración y de
`frontendhandoff.md`.

---

## 46 · Insumos y almacén: control ligero con cada saldo respaldado por movimientos

Vista nueva dentro de **Hospitality → Inventario**, después de Propiedad y
Unidades. Ruta `/hospitality/supplies` con alias pedido expresamente
`/hospitality/inventario/insumos`. Slice `Features/Hospitality/Supplies/`,
Blazor InteractiveServer, Vyzor, Remix Icons y CSS añadido al final.

### Contrato y alcance de la entrega

La raíz `Supplies.razor` mantiene un `SupplyMockService` por instancia. Los
componentes `SupplyCatalog`, `SupplyHistory`, `SupplyEditor` y
`SupplyMovementEditor` reciben parámetros y emiten `EventCallback`.
Contratos en `Models/SupplyViews.cs`: `SupplyItemCard`, `SupplyMovementRow`,
`SupplySnapshot`, `SupplyKpis`, `SupplyDraft`, `SupplyMovementDraft` y los dos
filtros. Métodos de datos asíncronos: `GetSnapshotAsync`, `GetNextSkuAsync`,
`SaveAsync`, `RegisterMovementAsync` y `SetActiveAsync`.

La página usa provisionalmente **`ViewUnits`**, la política existente para
Inventario. No se cambió la matriz, `Program.cs`, EF ni tablas. Los destinos
opcionales de unidades vienen de `BookingMockService.GetUnitsAsync`; el
personal de los movimientos nuevos viene de **`SessionUser.FullName`**, sin
atribuir todas las operaciones a una persona fija.

`staydatabase.md` no tiene tablas de insumos ni movimientos de almacén. La
integración corresponde a Claude: catálogo, movimientos y control de versión
por propiedad; conservar referencias históricas con restricciones de borrado.
Las ubicaciones son un dato por artículo, sin inventario por múltiples bodegas
ni transferencias. El mock desactiva en lugar de borrar y nunca elimina el
historial; al conectar, decidir el mapeo de esa baja lógica de forma explícita.

### Muestra y comportamiento de las pantallas

12 insumos: café, agua embotellada, jabón, shampoo, toallas, leña, detergente,
focos, vino, papel higiénico, desinfectante y bolsas. **Cinco alertas incluyen
un agotado**; el mínimo es inclusivo (`existencia <= mínimo`) y el agotado no
se cuenta dos veces en el banner. Arranca con **8 movimientos de hoy: 3 entradas
y 5 salidas**, más los saldos de apertura de ocho días antes. La suma de los
deltas del historial coincide con la existencia de cada artículo.

Cuatro KPIs globales independientes del filtro. «Stock bajo» incluye a los
agotados y lo declara en su subtexto. Un ajuste de conteo también incrementa
Movimientos hoy y se distingue como `aj` en el resumen.

Catálogo con búsqueda al teclear (`SearchField`), categoría, ubicación,
estado, paginación de diez y botón del banner que muestra todas las alertas.
Las cuatro acciones de fila usan `RowActions`: Entrada, Salida, Editar y
Desactivar/Reactivar, agrupadas en el menú común. Las salidas de agotados y
los movimientos de inactivos se desactivan explicando por qué. «Incluir
inactivos» permite encontrarlos y reactivarlos. Se conservan saldo y SKU.

Las barras son CSS nativo, se completan al doble del mínimo y tienen estado
accesible; si el mínimo es cero no hay división por cero. Agotados se muestran
con estado rojo, mínimos en ámbar y óptimos en verde. Se respeta movimiento
reducido al actualizar las barras. Costo y proveedor son opcionales.

Historial con búsqueda por insumo/SKU/motivo/personal, tipo, área y periodo:
hoy, últimos siete días incluyendo hoy, mes actual o todo. Pagina de diez y
conserva nombre, SKU y medida como instantáneas, aunque se edite el catálogo.

### Lo que impide que un formulario rompa el saldo

- Alta con existencia positiva crea su entrada de apertura. Cambiar el saldo
  desde Editar crea un ajuste explícito, con el nombre de quien lo guardó;
  cambiar solo metadatos no inventa movimientos.
- Una entrada o salida exige cantidad positiva. **El conteo es un total
  físico**, no un delta; admite cero y guarda el cambio con su signo. Si
  coincide con el saldo, no genera una fila sin efecto.
- Salidas superiores a la existencia se rechazan en el servicio y en una
  alerta inline, sin modificar ni el saldo ni el historial. La vista previa
  muestra antes → después y avisa de mínimo o agotado antes de confirmar.
- Litros y kilogramos admiten hasta tres decimales. Las unidades discretas
  requieren enteros; importes de referencia admiten dos decimales. Hay topes
  de un millón y saneado de las cadenas.
- SKU único sin distinguir mayúsculas, también entre inactivos. La próxima
  clave se genera consultando todo el catálogo.
- La medida no puede cambiar después del primer movimiento: reinterpretar
  piezas como litros invalidaría la bitácora. El editor lo explica y desactiva
  el campo, y el servicio lo vuelve a validar.
- El formulario lleva la versión del artículo. Dos operaciones sobre el mismo
  saldo no se aplican como si ambas hubieran leído el último dato; una versión
  vieja pide reabrir el formulario. El mock agrupa cada escritura bajo un lock.
- Entradas y ajustes requieren referencia o motivo. Una salida lleva área y
  puede asociar una unidad válida del catálogo de unidades; ese destino no es
  una venta ni produce cargos de estancia.

### Validación y límites

**1155/1155 pruebas aprobadas**, 25 nuevas sobre balance del seed, mínimos,
agotados, entradas/salidas/conteos, no negativos, precisión, formularios
desactualizados, desactivación/reactivación, apertura y corrección auditadas,
metadatos históricos, unidad fija, SKU único, motivos, destinos, filtros,
periodos, autor y progreso con mínimo cero. Compilación final sin errores ni
warnings en una carpeta temporal, sin detener la aplicación abierta.

Chromium con Gerencia: filtros y alertas, páginas 1/2, menús de fila,
salida excesiva inline y registro bloqueado, salida válida a una unidad,
reposición de un agotado, conteo a cero, alta, edición con ajuste, SKU
duplicado, desactivar/incluir inactivos/reactivar, historial por tipo/periodo
y nombre real del personal. Rutas y formularios de catálogo/movimientos en
móvil de 390 px sin desbordamiento horizontal ni errores JavaScript.

El estado se pierde al abrir otra instancia de la página. No hay EF,
descuentos de POS/Restaurante/Atención al huésped, recetas, gramajes,
mermas fiscales, CEDIS, órdenes de compra ni facturas de proveedores. El
control de versión y la escritura conjunta de saldo/movimiento deben
trasladarse a persistencia al conectar; el mock no demuestra concurrencia
entre servidores ni durabilidad tras un reinicio.

El commit del menú contiene solo el nuevo enlace de Insumos y almacén;
conserva fuera los cambios locales previos de Configuración y
`frontendhandoff.md`.

---

## 47 · Compras y costos de Insumos y almacén — 1 de diciembre de 2026

La tercera pestaña de `/hospitality/supplies` y su alias
`/hospitality/inventario/insumos` agrega resumen de efectivo/caja chica,
transferencias, tarjeta y total; filtros por periodo, insumo/SKU/proveedor,
forma de pago y variación; barras CSS de gasto por categoría e historial
con costo anterior, nuevo, porcentaje y pago. Todos los importes y barras
usan el mismo conjunto filtrado y contemplan resultados vacíos.

El modal de entradas agrega costo unitario prellenado, variación en vivo,
forma de pago y total redondeado a centavos. Cambiar entre efectivo,
transferencia y tarjeta conserva el costo escrito. Las cortesías fijan el
costo en cero. Una entrada válida registra saldo, movimiento, nuevo costo
y compra juntos bajo el lock del mock, con control de versión para impedir
duplicados desde formularios viejos. Salidas, conteos y existencias iniciales
no generan gasto de compra. Los registros conservan nombre, SKU, categoría,
unidad y costos históricos aunque después cambie el catálogo.

Los cuatro indicadores muestran valor de existencias activas, compras del
mes con efectivo/banco, alertas de stock con agotados y subidas de costo
mensuales. Sus subtextos conservan cantidad de insumos y movimientos de hoy.
El menú `RowActions` de esta vista aparece sin la animación `slideIn` de
Vyzor; su posicionamiento y las acciones existentes se conservan.

Seis compras de ejemplo mezclan las tres formas de pago y aumentos,
reducciones y costo sin cambio. Tres corresponden a entradas de hoy y
tres son compras anteriores al saldo de apertura, sin volver a sumar stock.
El periodo inicial es «Este mes»; «Todo» permite consultar las seis.

**Validación:** 1167/1167 pruebas aprobadas, sin warnings de compilación.
Doce casos nuevos verifican compras enlazadas a movimientos, actualización
conjunta de costo/saldo/totales, versiones viejas, costo y pago inválidos,
cortesías, preservación del historial, filtros, periodos, conciliación,
variaciones con costo cero/desconocido y redondeo. Chromium comprueba compra
realizada desde la fila, stock/costo/KPIs actualizados, filtros combinados,
totales, estado vacío, campos exclusivos de entrada y acciones sin animación.
También se repite el recorrido de catálogo y movimientos existentes y se
revisa móvil a 390 px, sin desbordamiento ni errores JavaScript.

Alcance: frontend con datos en memoria por página; sin EF, caja contable
persistente, POS, recetas, CEDIS ni facturación de proveedores. La escritura
conjunta deberá trasladarse a una transacción al conectar persistencia.
Los cambios locales previos de menú y `frontendhandoff.md` quedan fuera.

---

## 48 · Traspaso actualizado para integraciones de Claude — 1 de diciembre de 2026

Por solicitud del usuario se actualizan esta bitácora y `frontendhandoff.md`
para que Claude encuentre el trabajo frontend posterior a la primera entrega.
El handoff conservaba una ficha «por definir» y el cierre de 1089 pruebas:
ahora quedan marcados como históricos y una sección vigente recoge los
apartados 44–47. No se modificó código, EF, migraciones ni configuración.

| Entrega frontend pendiente de conexión | Referencia | Punto de integración |
|---|---|---|
| Red local y offline | Apartado 44 · `Features/Configuration/Offline/` | Configuración, cola saliente persistente y deduplicación, mediciones reales, volumen y respaldos verificables; una única BD |
| Atención al huésped | Apartado 45 · `Features/Services/GuestCare/` | Reservas reales, acceso temporal, conversaciones/lecturas, Hub SignalR, pedidos/líneas y cargo único al folio |
| Insumos y almacén con Compras y costos | Apartados 46–47 · `Features/Hospitality/Supplies/` | Catálogo, movimientos, compras, costo de referencia, auditoría y concurrencia en SQL |

Se contrastaron `staydatabase.md`, `AppDbContext` y los contratos y métodos
actuales de los tres mocks. El modelo persistente no declara las tablas de
insumos/compras ni las de conversaciones/pedidos de esta nueva operativa.
La propuesta de `ops.SupplyItems`, `ops.SupplyMovements` y
`ops.SupplyPurchases` está identificada como propuesta para revisión de Claude,
no como esquema aprobado o migrado. Se permite evaluar una proyección de
compras desde entradas si evita duplicar la fuente del gasto.

El handoff especifica campos, relaciones y restricciones; índices únicos por
propiedad/SKU y compra/entrada; autor obtenido de sesión; FK de destino a
unidad real; `RowVersion`; tipos y precisión; aislamiento por propiedad e
historial inmutable. Stock, movimiento, nuevo costo y compra deben confirmarse
en una transacción. La cantidad de un conteo representa existencia final.
Se advierte que el producto de los máximos del mock supera `decimal(12,2)`:
Claude debe resolver precisión o límites antes de persistir.

También se deja explícito que «Efectivo / Caja chica» clasifica una compra:
no existe libro de caja ni saldo contable en el frontend. Una compra no es
un ingreso en `core.Payments`. Los cargos de Atención al huésped tampoco
equivalen a pagos y no deben duplicar extras. No sembrar Roberto Méndez sobre
la reserva real AUR-2026-0087. La cola offline debe revisar el mecanismo de
`notify.WebhookDeliveries` antes de crear otro dueño de los mismos envíos.

La ficha incluye firmas de servicios, rutas y alias, políticas provisionales,
dependencias de catálogos, pruebas de aceptación y qué sustituir al conectar.
Los mocks se construyen desde las raíces: registrar un servicio en DI no
basta para retirar la demostración. El cierre de cada integración debe
registrar evidencia de SQL, persistencia tras recarga, concurrencia,
aislamiento y, donde aplique, dos clientes SignalR y recuperación tras corte.

**Validación documental:** referencias y contratos contrastados con los
archivos actuales; última base funcional **1167/1167 pruebas**, commit
`25f2bf6`. No se repite la suite por un cambio exclusivo de documentación.
`frontendhandoff.md` conserva sus aportes locales anteriores y se incorpora
a esta actualización solicitada. Los cambios previos de
`MenuData.Service.cs` permanecen separados y sin modificar.


---

## 49 · Insumos y almacén conectado a SQL Server — 1 de diciembre de 2026

Primera de las tres entregas de Codex que se conecta. Las otras dos quedan
fuera por decisión del usuario: **Red local y offline no lleva backend todavía**
(hay que revisarla con lupa) y **el chat de Atención al huésped espera a la
integración con sockets**.

### Qué se creó

| Pieza | Dónde |
|---|---|
| Tablas `ops.SupplyItems` y `ops.SupplyMovements` | Migración `SupplyTables` |
| Enums de dominio `StockCategory`, `StockMeasure`, `StockPlace`, `StockMovementType`, `StockArea`, `StockPayment` | `Common/Domain/Enums.cs` y `EnumMaps` |
| Reglas compartidas mock / real | `Supplies/Services/SupplyRules.cs` |
| Servicio real | `Supplies/Services/SupplyService.cs` |
| Semilla | `DatabaseSeeder.CompleteSuppliesAsync` |

### Decisiones

- **Dos tablas y no tres.** Codex proponía `ops.SupplyPurchases` y dejaba
  abierta la proyección. Se eligió la proyección: una compra es una entrada con
  `Payment`, costo y costo anterior. Así el gasto tiene una sola fuente.
- **El total no se guarda.** El riesgo de `1,000,000 × 1,000,000` contra
  `decimal(12,2)` que señaló Codex desaparece: cantidades `decimal(12,3)`,
  importes `decimal(12,2)`, y el total se calcula en memoria.
- **Concurrencia con el `Version` que ya usaba la pantalla**, como token de EF.
  Dos personas sobre el mismo insumo: la segunda recibe «La existencia
  cambió…». Repetir un comando falla por versión y no duplica stock ni gasto.
- **Quién registra sale de la sesión** (`StaffUserId` + `StaffName`). El
  servicio real ya no recibe el nombre como texto.
- **El costo anterior se lee de la fila**, no del formulario.
- **Escribir pide `units:edit`** en el servidor. Se mantiene el módulo
  `units` («Unidades e inventario») que eligió Codex: uno nuevo dejaría sin
  acceso a los perfiles personalizados que ya existen.
- **Enums de dominio con nombres propios.** Mismos miembros y orden que los de
  la vista, y una prueba compara los nombres de cada par.
- **Las 3 compras «previas a la apertura» del mock no se siembran.** No tienen
  movimiento, y en este modelo eso obligaría a inventar entradas.
- **Destino de una salida:** el nombre de la unidad se resuelve contra
  `core.Units` y se guarda `UnitId`. Antes salía de `BookingMockService`.
- Fuera de la página quedó el aviso «Escenario local de almacén».

### Verificado

- 1184/1184 pruebas y 0 warnings, con 7 pruebas nuevas en `SupplyRulesTests`.
- Migración aplicada y semilla corrida en la base local: 12 insumos, 20
  movimientos y 3 compras.
- En el navegador, una entrada de Café en grano: 1 kg a $300 en efectivo, con
  referencia «Prueba de conexión · Nota #900». Resultado:
  - existencia de 3 a 4 kg
  - costo de referencia de $280 a $300
  - gasto del mes de $532 a $832
  - una compra nueva en la pestaña, «$280.00 → $300.00 ↑ +7.1%»
- Todo sigue igual tras recargar. **Esa entrada de prueba queda en la base
  local**: los movimientos son inmutables y no se borran.

### Pendiente

- Red local y offline: sin backend, a revisar a fondo.
- Atención al huésped: el chat espera a sockets. Pedidos, PIN y cargos al folio
  necesitan antes decidir cómo se registra el cargo (ver el traspaso).
- Los cambios del menú de Configuración que había en el árbol de trabajo
  (rutas en inglés y la entrada «Local Offline») coinciden con las rutas de
  las páginas.

### Revisión de las vistas nuevas antes de subir

- **Paginador en «Historial de compras y variaciones»**: diez por página, como
  el historial de movimientos. Cambiar un filtro vuelve a la primera página. El
  resumen por forma de pago y las barras por categoría siguen sumando todo lo
  filtrado, no solo la página visible.
- **Sin paginador, a propósito:**
  - los PINs activos: solo hay tantos como unidades ocupadas, y se ven en un
    modal;
  - la hoja de operación diaria de Local Offline: se imprime y tiene que salir
    completa.
- Las demás tablas nuevas ya lo tenían: catálogo y movimientos de insumos,
  pedidos de Atención al huésped, cola y respaldos de Local Offline.
- Los formularios de Insumos validan con `SupplyRules` y ya no con el mock.
- Sin `checked` literal y sin botones de acción solo con icono. Las tres páginas
  llevan `[Authorize]`.
- Atención al huésped y Local Offline siguen diciendo «de prueba» en sus
  avisos, y está bien: todavía corren sobre mock.
- 1184/1184 pruebas y 0 warnings. Las tres páginas cargan en el navegador.

### Rutas solo en inglés

Por regla del repositorio las rutas son identificadores y van en inglés, así
que se quitaron los siete alias en castellano que quedaban:

- `/configuracion/usuarios-y-roles`
- `/configuracion/offline`
- `/configuracion/dispositivos`
- `/configuracion/notificaciones`
- `/hospitality/inventario/insumos`
- `/modulos/equipaje/objetos-perdidos`
- `/modulos/atencion-huesped`

Ningún enlace del código los usaba: el menú ya apunta a las rutas en inglés.
Las menciones de esas rutas en apartados anteriores de esta bitácora son
historia y se dejan como están. Los comentarios en castellano del CSS son
prosa y también se quedan.

## 50 · Chat de Atención al huésped conectado: SQL y tiempo real — 1 de diciembre de 2026

Rama `feature/guest-care-chat`. Las decisiones de fondo están en
[`guestcarechat.md`](guestcarechat.md). Entra **solo el chat**: los pedidos y
sus cargos siguen en el mock, montados ahora sobre las estancias reales.

### Qué quedó

- **Cuatro tablas en `ops`**: conversaciones, mensajes, histórico y acceso
  del portal. Migración `GuestCareChat`. Detalle en `staydatabase.md`.
- **`IChatMessageStore`**, con una sola implementación, `SqlChatMessageStore`.
  Todo método recibe la propiedad y la aplica él mismo, porque el portal no
  tiene sesión de personal.
- **Tiempo real sin un Hub aparte.** El panel y el portal ya son circuitos de
  Blazor Server sobre SignalR. `InMemoryChatBroadcaster` (singleton) avisa
  entre circuitos, con el filtro puesto por el servidor: la propiedad del
  personal, o la reserva sin notas internas del portal. El aviso lleva ids,
  nunca texto, y quien lo recibe relee. Con varias instancias se cambia por
  Redis o Azure SignalR.
- **Primero se guarda y después se avisa.** El id del mensaje se genera antes
  de enviar: un reintento no duplica.
- **El portal del huésped** es `/guest/{unidad}`, el mismo enlace que ya
  llevaban las placas QR/NFC. Se entra con un PIN de 4 dígitos guardado con
  hash. Tras 5 fallos se bloquea 15 minutos, y el error no dice si falló el
  PIN o la estancia. El navegador guarda solo un token cifrado con Data
  Protection, que lleva la reserva y la marca de emisión del PIN, y que se
  vuelve a comprobar en cada acción. Tiene un límite de 10 mensajes por minuto
  y un aviso de no compartir tarjetas, contraseñas ni documentos.
- **El PIN se ve una sola vez**, al generarlo. El panel lo recuerda en memoria
  para copiarlo; si se recarga, ya no está, y eso es a propósito.
- **Archivado.** `ChatArchiveService` pasa al histórico, 24 horas después de
  la salida, los hilos de las estancias que ya no están en casa.
- **El panel** toma las estancias de las reservas `checked_in` reales, y
  mezcla por hora los mensajes de SQL con los avisos de pedidos del mock.
  «Probar portal» abre el portal real en otra pestaña. `CarePortalPreview` se
  borró.

### Decisiones en el camino

- **El hub `/_blazor` se abre sin sesión.** Sin eso el portal anónimo no
  podía ser interactivo (la negociación devolvía 302 al login). El panel no
  queda expuesto, porque `AuthorizeRouteView` comprueba el `[Authorize]` de
  cada página dentro del circuito. Para que eso se sostenga:
  - `Home`, `Error` y `AccessDenied` llevan ahora `[Authorize]` explícito;
  - `Error401` lleva `[AllowAnonymous]`;
  - `RouteAuthorizationTests` falla si una página interactiva no declara
    ninguno de los dos, o si aparece una puerta anónima nueva.
- **El PIN caduca a la hora de salida, aunque no se haga el check-out.** Es la
  regla que ya tenía el mock (la prueba
  `Pins_expire_at_checkout_time_even_without_a_manual_checkout`). Ahora
  también la aplica el servidor (`ChatRules.PortalOpen`). Una salida vencida
  sigue en la bandeja con «Salida vencida · PIN caducado», y no se le puede
  dar PIN nuevo hasta que se amplíe la salida en la reserva.
- **Regenerar el PIN avisa al portal abierto**, que relee y vuelve a pedir el
  PIN al momento.

### Comprobado en el navegador

Con un PIN equivocado, el portal lo rechaza. Con el bueno, se entra. Lo que
escribe el huésped llega al panel sin recargar, y la respuesta del personal
llega al portal. La nota interna no aparece en el portal. Al recargar se
conserva la sesión, y al reiniciar la app se conservan los mensajes.
Regenerar el PIN expulsa la sesión anterior, y para una salida vencida el
servidor se niega a generar PIN.

En la base local quedaron dos mensajes y una nota de prueba en la
conversación de Cabaña Marea. Se van al histórico solos cuando esa reserva
salga.

### Pendiente

- La prueba de carga y el umbral, la retención del histórico, el HTTPS en la
  red local, y cómo se registra el cargo al folio de un pedido
  (`guestcarechat.md`, sección 9).
- Las pruebas del almacén SQL (idempotencia y bloqueo por intentos) piden
  base real; se cubrieron en el navegador. Las reglas puras sí tienen prueba
  (`GuestCareChatTests`).
- La campana de notificaciones todavía no se entera de los mensajes nuevos.


### Revisión de seguridad antes de subir

**Se corrigió:** el contador de intentos del PIN se podía saltar. Se leía, se
sumaba y se guardaba sin control de concurrencia. Muchas pestañas en paralelo
leían todas «0 fallos», y el bloqueo no llegaba nunca: fuerza bruta abierta
sobre los 10 000 PINs. Ahora cada intento se reserva en SQL con un
`ExecuteUpdate` atómico **antes** de verificar el PIN, y el bloqueo también se
pone con un update condicionado. Se comprobó contra la base real:

- con el PIN bueno se entra y el contador vuelve a 0;
- cinco fallos ponen el bloqueo de 15 minutos;
- el sexto intento, con el PIN bueno, también se rechaza.

Revisado y sin hallazgos:

- aislamiento por propiedad y por reserva en el panel, el portal y los avisos;
- las notas internas nunca llegan al portal;
- los permisos de escritura del personal;
- los textos se codifican al pintarse;
- el token cifrado se revalida contra la base en cada acción;
- el PIN no se escribe en los logs.

**Riesgos aceptados por ahora:**

- Cualquiera puede abrir circuitos de Blazor sin sesión (como en la plantilla
  de Blazor) y bloquear a propósito el portal de una estancia probando PINs.
  Recepción lo libera regenerando el PIN. Si molesta, se añade un límite por
  IP.
- El límite de 10 mensajes por minuto cuenta y luego inserta, así que una
  ráfaga en paralelo puede pasarse por unos pocos mensajes.
- Un PIN de 4 dígitos con hash se rompe al instante si se filtrara la base.
  Se acepta porque dura solo la estancia.

1211/1211 pruebas, 0 warnings, la verificación de idioma sin resultados.

## 51 · Chat: filtro de basura, frenos y cifrado — 1 de diciembre de 2026

Petición: cuidar el rate limiting, el cifrado y los ataques de mensajes; no
admitir mensajes en blanco, y que el chat distinga el texto basura de las
peticiones reales.

### Filtro de basura (`ChatContentFilter`)

Son heurísticas locales, sin servicios externos, porque el chat corre en la
red del hotel y tiene que funcionar sin internet. Un modelo de lenguaje se
puede añadir después detrás de la misma función. Se rechaza:

- lo vacío, que incluye solo espacios o caracteres invisibles;
- lo que no tiene ni una letra, cifra o emoji;
- más de un enlace;
- lo repetitivo («jajajajaja», «hola hola hola hola»);
- el tecleo al azar: cinco consonantes seguidas, menos de 20 % de vocales o
  una fila del teclado;
- lo repetido: el mismo texto en los últimos 10 minutos, comparado sin
  mayúsculas, tildes ni signos.

Las tiradas de un carácter se recortan a tres, salvo las cifras.

**Se equivoca a favor del huésped.** Para ser basura, lo raro tiene que ser
el 60 % de las letras: «hace un ruido raro tipo brrrrrzzz» pasa. Las pruebas
llevan una lista de peticiones reales que nunca deben rechazarse (inglés,
horas, enlaces de mapas, emojis, «ok»).

Al personal solo se le aplican vacío y sin contenido, porque sus respuestas
rápidas se repiten a propósito.

### Frenos (`ChatThrottle`, singleton)

- **Un envío a la vez por conversación**, con 64 cerrojos repartidos por hash.
  Contar los mensajes del último minuto y después guardar ya no se puede
  saltar con una ráfaga en paralelo. Era el riesgo que había quedado
  aceptado en el apartado 50.
- **10 mensajes por minuto y 60 por hora**, contados en SQL.
- **Pausa de 5 minutos** tras tres mensajes basura en 10 minutos.
- **30 intentos de PIN por conexión cada 15 minutos**, sumando todas las
  unidades. La IP se lee en el prerender y viaja al circuito con
  `[PersistentState]`, que va protegido por el servidor. Sin IP conocida no
  se limita.
- Un reintento con un id ya guardado cuenta como éxito, antes que como
  duplicado.

### Cifrado

- **Las claves de Data Protection no estaban configuradas.** De ellas dependen
  la cookie del personal, el token del portal y el estado del prerender. Según
  el despliegue podían vivir en memoria, y cada reinicio cerraba todas las
  sesiones. Ahora llevan nombre de app fijo, están en
  `DataProtection:KeysPath` (por omisión `App_Data/keys`, fuera de git) y, en
  Windows, cifradas con DPAPI de la máquina. **Al desplegar esto, todos
  vuelven a iniciar sesión una vez** y los portales abiertos piden el PIN de
  nuevo.
- **`DetailedErrors` solo en desarrollo.** Con el hub abierto a anónimos, un
  desconocido podía ver el detalle de una excepción.
- **Los mensajes no se cifran con esas claves**, a propósito. Si se pierde la
  carpeta, solo hay que volver a iniciar sesión; si los mensajes dependieran de
  ella, el historial quedaría ilegible. El cifrado en reposo de la base es de
  SQL Server (TDE y respaldos cifrados).
- **Sin HTTPS en la red local, los mensajes viajan en claro por la wifi.**
  Sigue pendiente en `guestcarechat.md`.

### Comprobado contra la base real

Para esto se extendió un momento la salida de Cabaña Marea y luego se
restauró. En el portal:

- «asdfghjkl», «....» y «jajajajajaja» se rechazan cada uno con su motivo,
  y al tercero la estancia queda en pausa;
- «Necesito hielo, por favor» también se frena mientras dura la pausa;
- al intento 31 de PIN desde la misma conexión salió el aviso por conexión.

Ningún mensaje basura llegó a la tabla. La clave nueva quedó cifrada con DPAPI
y git no ve la carpeta.

1249/1249 pruebas, 0 warnings.

### Retoques en «Registrar pedido / llamada»

- **La lista de estancias salía vacía.** Filtraba con `HasAccess(now)`, que es
  la regla del PIN, y las cinco reservas en casa tienen la salida vencida. Los
  pedidos dependen de que la estancia siga en casa, no del PIN. Ahora lista
  las `CheckedIn` y marca «salida vencida» cuando toca; el mock acepta el
  pedido con `RequireInHouse`. Si no hay estancias, lo dice.
- **Entrega programada con el calendario del tema.** El día se elige con
  Flatpickr, limitado entre hoy y la salida, y la hora con el selector del
  navegador, igual que en la Agenda. La regla «después de ahora y antes del
  check-out» la sigue decidiendo el servicio.
- **Error de consola `JsonException … System.Int32`.** No era del chat. El JS
  del tema mandaba `window.scrollY` a métodos de .NET que esperan un `int`,
  y con zoom o escalado de pantalla distinto de 100 % el scroll llega con
  decimales. Saltaba en cada scroll, en cualquier página. Ahora se redondea en
  `javaScriptInterop.js`.

1250/1250 pruebas.

---

## 52 · Portal móvil del huésped sobre chat real — 1 de diciembre de 2026

Se leyeron las actualizaciones de Claude (49–51), `frontendhandoff.md` y
`guestcarechat.md` antes de intervenir. Se conservan la mensajería SQL,
el PIN con hash, el token protegido, el freno por IP y el filtro del servidor.
No se agregan mensajes de bienvenida persistidos ni respuestas automáticas.

`Chat/GuestLayout` sustituye al layout de autenticación por petición del
usuario. El portal usa colores explícitos teal, 100dvh ajustado al teclado,
máximo 480 px sobre fondo neutro y ningún componente de navegación Vyzor.
Cabecera, pestañas y compositor quedan visibles mientras el hilo o catálogo
se desplazan. Las hojas inferiores son `<dialog>` nativos con foco modal y
cierre por Escape; el directorio no contiene llamadas ni enlaces externos.

Tres estados: unidad sin estancia vigente (sin PIN), formulario de PIN y
sesión autenticada con Chat/Pedir servicios. `HasActiveStayAsync` consulta
reservas `checked_in` y la salida pactada; no revela nombre del huésped
antes del PIN. `GetStayAsync` valida token y expone al portal su reserva real.
El `ClientIp` persistido y el id de mensaje generado antes del envío se
mantienen en `GuestPortal.razor.cs`. Un rechazo conserva texto y conexión;
los chips de solicitudes pasan por el mismo `Portal.SendAsync` real.

Las notas internas se filtran en el servicio y defensivamente en la vista.
Los avisos entre circuitos siguen pasando por `IChatBroadcaster`, sin Hub
ni cliente SignalR nuevo. Regenerar PIN expulsa inmediatamente. Tras guardar
una transición de reserva que deja `checked_in`, `BookingService` publica
también el aviso de invalidación; un vencimiento por hora programa la
revalidación exacta. El refresco de 15 segundos y la reconexión respaldan
la comprobación de sesión. JS solo maneja DOM, scroll, foco, altura de
viewport y el estado nativo de reconexión de Blazor.

Catálogo de alimentos, spa/extras y asistencia; selección con cantidades,
total vivo, notas y entrega inmediata o programada. `GuestOrderService`
separa el handler temporal de la futura integración al folio. Valida el
token y obtiene propiedad/reserva del backend antes de registrar.
`GuestOrderMemoryStore` comparte pedidos entre portal y personal en el
mismo proceso, sin sembrar pedidos de ejemplo en el portal, con aislamiento
por propiedad/reserva, comando idempotente y estados revisados bajo lock.
Recepción los incorpora al hilo/bandeja y los atiende con `bookings:edit`;
el portal ve esos estados en vivo. Salida, catálogo y horario se validan
en servidor. No escribe en `Payments`, `BookingAddons` ni crea un cargo
contable al entregar: los consumos quedan pendientes de confirmar al folio.

**Verificación:** 1262/1262 pruebas, doce casos nuevos de pedidos compartidos:
precio de catálogo, reserva, idempotencia, aislamiento, cantidades, acceso,
asistencia gratis, confirmación/estado, programación y cancelación.
Compilación del proyecto sin warnings. La utilidad temporal de prueba tuvo
un aviso NU1900 al consultar vulnerabilidades de NuGet; no afecta al build
ni a la suite del repositorio y no se incorporó al código entregado.

Las cinco estancias locales estaban vencidas. Para no ampliar reservas
operativas se creó una copia SQL aislada, con una estancia de prueba vigente.
Chromium con dos sesiones verificó PIN real, mensajes persistidos tras
recarga, ida/vuelta en vivo, notas internas excluidas, rechazo de basura
con texto conservado, chips reales, indicador de no leídos, pedidos gratis
y con costo, avance de recepción, directorio, aviso offline/reconexión,
revocación por PIN y **check-out desde Reservaciones**. También unidad sin
estancia/enlace inválido, 320/390 px y escritorio con ancho 480 px, sin
desbordamiento ni errores JavaScript. La copia SQL se elimina y se comprueba
su eliminación al cerrar. Las reservas de desarrollo no se modificaron.

Pendiente para Claude: persistir pedidos/líneas y resolver el cargo al folio;
configurar extensiones reales en lugar del directorio inicial solicitado;
definir limpieza y límites de los pedidos temporales, y backplane si hay
varias instancias. El archivado comprimido del chat permanece en backend.
Sin adjuntos, audio, vídeo, WhatsApp, POS ni cambios de esquema.

### Cierre de entrega para Claude

Implementación guardada en **`63f3df7`**. Se confirmó la eliminación de las
dos bases SQL temporales usadas en las comprobaciones; no queda una
instancia de prueba del portal corriendo. Las reservas operativas no se
ampliaron ni se cerraron para validar la vista.

El commit separa los cambios de Codex de los ajustes de Claude que ya
estaban pendientes en el árbol. Esos ajustes siguen conservados, incluidos
filtros antiabuso, protección de claves y sus pruebas; el árbol no está
limpio por ese trabajo previo. **1262/1262 corresponde al árbol completo
validado**, no a una ejecución aislada del commit sin esos ajustes.

La siguiente integración es persistir los pedidos y definir el cargo al
folio, manteniendo la separación respecto a pagos recibidos. Contratos y
límites vigentes: sección «Portal móvil: entrega de Codex» de
`frontendhandoff.md` y apartado 10 de `guestcarechat.md`.

---

## 53 · Revisión de la entrega de Codex y subida a develop — 1 de diciembre de 2026

### Revisión del portal móvil (`63f3df7`, `0868da1`)

Antes de subir se comprobó que la entrega de Codex no rompiera lo del
apartado 51:

- `GuestPortal.razor.cs` conserva `[PersistentState] ClientIp` y pasa la IP a
  `SignInAsync`, así que el límite de intentos por conexión sigue activo;
- el filtro y los frenos siguen en el servidor; la vista solo enseña el rechazo;
- compila sin advertencias, **1262/1262 pruebas** y la comprobación de idioma
  sin resultados.

### Subida

- Commit **`fe5d594`**: filtro de basura, frenos, claves de Data Protection,
  retoques de «Registrar pedido / llamada», redondeo del scroll y documentación.
- `develop` subido con los dos commits de Codex y el mío; local y
  `origin/develop` en el mismo commit, árbol limpio.
- `App_Data/keys` queda fuera del repositorio (`.gitignore`).
- **`main` no se toca: es producción.** Pasar el chat a `main` es una decisión
  del usuario, con PR.

### Datos de prueba en la base local (no van en el repositorio)

Para que el usuario viera el portal con un PIN activo:

- **Cabaña Marea (AUR-2026-0010):** salida ampliada del 27/11 al **8/12**.
- PIN nuevo con hash V3 de Identity escrito en `ops.GuestPortalAccess`,
  intentos a 0 y sin bloqueo. El PIN se le dio al usuario en el chat; aquí no
  se apunta. Las sesiones con el PIN anterior quedan fuera.
- Probado en el navegador: entra, carga el hilo real y un mensaje del huésped
  se guarda y aparece.

Tropiezo a no repetir: Windows PowerShell 5.1 no carga las librerías de
.NET 10, y un `UPDATE` en el mismo script se ejecutó con el hash vacío. Con un
hash vacío nadie entra, así que no hubo riesgo, y se corrigió calculando el
formato V3 a mano (PBKDF2-SHA256). Para la próxima vez, comprobar que el hash
existe **antes** del `UPDATE`, o generar el PIN desde el panel.

### Pendiente (sin cambios)

Persistir los pedidos y decidir cómo se registra el cargo al folio, HTTPS en
la red local, retención del histórico, campana de avisos y backplane si hay
varias instancias.

---

## 54 · La campana se entera: avisos del huésped, con sonido — 2 de diciembre de 2026

Petición: que cada petición que nace en el chat del huésped suene en el panel
y se vea arriba; quitar el carrito y el engrane del header; y que las
notificaciones de ejemplo de la plantilla dejen sitio a las nuestras.

Cierra el pendiente que venía desde el apartado 50: «la campana de
notificaciones todavía no se entera de los mensajes nuevos».

### El header, limpio

- **Fuera el carrito.** Se fue la lista `<li class="header-element
  cart-dropdown">` entera y su bloque `@code` con `CartItem`, los cinco
  productos de muestra y los botones de cantidad. Era una tienda que este
  producto no tiene.
- **Fuera el engrane**, el `switcher-icon` que abría el panel de temas de
  Vyzor. El `<Switcher />` sigue montado en `MainLayout`: ya no se abre desde
  el header, pero no se tocó por no mover la configuración del tema.
- **Fuera «New Message from John Doe»**, «Task Reminder» y «File Uploaded».
  En su sitio va `<HeaderAlerts />`.

### La campana, con los avisos de verdad

`Components/Layout/HeaderAlerts.razor`. Lee `notify.Notifications`, las
**mismas filas** que enseña el centro de notificaciones: no hay una segunda
lista que acabe discrepando. Trae ocho y cuenta las que faltan en la base
(`GetBellAsync`), en vez de traerlas todas para contarlas en memoria.

- Contador rojo en el icono, con «9+» a partir de diez.
- Cada aviso lleva al módulo que lo emitió y se marca leído al abrirlo;
  «Marcar todo leído» vacía el contador.
- Interruptor para silenciar el sonido, guardado en `localStorage`.
- Pide **`módulo notificaciones: ver`**. Quien no lo tenga no ve la campana ni
  la oye: un aviso que no se puede abrir solo molestaría.
- Se refresca sola cada 60 s, por si un aviso se pierde o lo emite un módulo
  que no pasa por el chat.

### Dos eventos nuevos en el catálogo

`guestcare.message_received` y `guestcare.service_requested`. Con ellos, el
catálogo pasa de catorce a dieciséis y los dos salen en Notificaciones, con
sus interruptores por canal.

- **El panel llega encendido; el webhook, apagado.** Estos dos se emiten
  **dentro de la petición del huésped**, así que encender el webhook haría
  que su mensaje espere al POST (hasta los 5 s de `WebhookSender.Timeout`).
  Se puede encender, pero que se sepa lo que cuesta.
- **El aviso no repite lo que escribió el huésped.** Dice la unidad y el
  folio y manda al hilo. Copiar el texto a `notify.Notifications` lo sacaría
  de las reglas de retención del chat (`guestcarechat.md`, sección 2), que
  son las que archivan y borran.

### `ChatEventKind`: lo que no se podía distinguir

El aviso del chat llevaba autor pero no clase, así que **un pedido nuevo y un
PIN revocado llegaban igual** (`ChatAuthor.System`) y era imposible decidir si
sonaba. Ahora `ChatEvent` lleva `Kind`: `Message`, `OrderPlaced`,
`OrderUpdated` y `Session`. Suena lo que nace del huésped; lo que hace
recepción, no.

### El orden importa: primero escribir, después repartir

`GuestCareAlertService` escribe la fila **antes** de que el repartidor avise.
Al revés había carrera: la campana relee cuando recibe el aviso, y habría
leído una base que todavía no tenía la fila.

Para el pedido hizo falta una costura: el que reparte es
`GuestOrderMemoryStore`, que es singleton y no puede depender de un servicio
con base. `CreateAsync` admite ahora un `onPlaced` que corre dentro del mismo
camino y **solo cuando el pedido es nuevo de verdad**, así que un reintento
del mismo comando no avisa dos veces, igual que no repartía dos veces.

También se abrió la puerta que el propio centro de notificaciones anunciaba
como pendiente: `PublishAsync(propertyId, eventKey, …)` es pública y recibe la
propiedad a mano, porque el portal del huésped corre en un circuito anónimo y
no tiene sesión con la que filtrar. Las consultas de reglas y endpoints saltan
los filtros globales y llevan la propiedad explícita.

**Un aviso sin leer por conversación.** Diez mensajes seguidos del mismo
huésped no dejan diez filas; mientras nadie haya leído el primero, los demás
no dicen nada nuevo. El sonido sí vuelve a sonar, porque eso lo decide la
pantalla y no la base.

**Si el aviso falla, el mensaje no se cae.** El mensaje del huésped ya está
guardado cuando se intenta avisar: un fallo ahí se registra en el log y el
chat sigue.

### El sonido

`wwwroot/js/alert-chime.js`: dos notas con WebAudio, sin fichero que
descargar ni licencia que revisar, y suena igual en la intranet sin internet.
El navegador no deja sonar nada hasta que alguien haya tocado la pestaña, así
que el contexto se crea al primer clic o tecla; si aun así se niega, no se
insiste y el contador se ve igual.

### Comprobado en el navegador

Con el panel en el Dashboard —ni siquiera en Atención al huésped— y el portal
de Cabaña Marea en otra pestaña:

- el header ya solo tiene idioma, modo oscuro, campana, pantalla completa y
  perfil;
- un mensaje del huésped sube el contador de **5 a 6** al momento, sin
  recargar, y el aviso aparece arriba de la campana;
- un **segundo** mensaje deja el contador en 6: es la regla de uno sin leer
  por conversación;
- un servicio pedido desde el portal lo sube a **7**, con su propio aviso;
- `chime()` devolvió `true` y `isMuted()` `false`; sin errores de JavaScript.

En la base local quedaron esos dos mensajes y el pedido de prueba en Cabaña
Marea, con sus dos avisos. El pedido vive en memoria y desaparece al
reiniciar, que es justo el pendiente de persistirlos.

1271/1271 pruebas, 0 warnings, la comprobación de idioma sin resultados. Nueve
casos nuevos: siete de qué suena y qué no, y dos de que el pedido avisa una
sola vez y antes de repartir.

### Pendiente

Sigue igual que en el apartado 53, menos la campana: persistir los pedidos y
decidir el cargo al folio, HTTPS en la red local, retención del histórico y
backplane si hay varias instancias. Del aviso en sí queda el correo, que
sigue sin emisor, y decidir si recepción debería oír la campana con
`módulo bookings: ver` en vez de `módulo notificaciones: ver`.

---

## 55. Quien ya salió desaparece del chat, y el PIN se puede cerrar de verdad

Dos encargos en una frase: cubrir las decisiones que el apartado anterior dejó
abiertas, con cuidado en la revocación de los PINs, y que una conversación cuyo
huésped ya salió deje de verse.

### Lo que había en la base

El panel listaba las reservas en `checked_in`, sin mirar la hora. La base local
tenía cinco: Cabaña Marea, con salida el 8 de diciembre, y **cuatro con la
salida vencida desde el 28 y el 30 de noviembre**. Esas cuatro llevaban días en
la bandeja como si hubiera alguien dentro. No era una sospecha: era lo que se
veía al abrir la pantalla.

### La regla, que ahora es una sola

`ChatRules.StillInHouse(status, salida, ahora)` decide a la vez si el portal
abre y si la conversación se pinta. `PortalOpen` quedó como un alias suyo.

Tenerlas separadas no era solo desorden. El portal ya cerraba a la hora de
salida; la bandeja no. En esa franja recepción podía contestar a las 12:05 un
mensaje de las 11:55 **que el huésped no iba a poder leer nunca**, porque su
portal había cerrado a las 12:00. Nadie se habría enterado: en el panel la
respuesta se veía enviada.

Así que lo mismo que esconde la conversación impide escribirla:
`RequireInHouseAsync` comprueba ahora el estado *y* la hora, y de paso absorbió
la comprobación que `RegeneratePinAsync` hacía por su cuenta con tres consultas.

Para seguir atendiendo a quien sigue ahí a las 12:20 se amplía la hora de salida
en la reserva, que es la puerta que ya existía y que documenta `IsOverdue`.

### Lo que no podía desaparecer con ella

Un desayuno pedido a las 11:50 con salida a las 12:00 sigue en la cocina a las
12:05. Si la estancia se esfuma del panel, ese pedido se queda sin unidad, sin
nombre y sin botón de «entregado»: alguien lo prepara y nadie lo puede cerrar.

Por eso `StaffChatSnapshot` tiene ahora dos listas. `Conversations` son las que
se pintan. `Departed` son las que ya salieron hoy: sin mensajes —no se leen de
SQL—, sin PIN y sin enlace de portal, solo lo justo para poner nombre a un
pedido pendiente y dejar que `GuestOrderService` lo entregue o lo cancele. La
consulta se acota a `CheckOut >= hoy`: una reserva sin check-out desde la semana
pasada no es trabajo abierto, es un descuadre de recepción.

El promedio de respuesta del día sí cuenta a quien ya se fue. Contestarle a las
11:30 fue trabajo hecho hoy.

### Los PINs: tres formas de cerrarlos, y las tres cierran

Había una sola, y además mentía a medias.

**Regenerar** ya funcionaba: cambia `IssuedAtUtc` y el token guardado en el
navegador deja de cuadrar. Pero es lo único que había, y entrega un PIN nuevo
que funciona. Para el PIN que se perdió, o que el huésped le dictó a alguien,
hacía falta poder cerrar la puerta sin abrir otra.

**Revocar** (`RevokePinAsync`) borra la fila de `guest.GuestPortalAccess`. No es
un detalle de implementación: `ResumeAsync` cruza la reserva con esa tabla, así
que sin fila no hay sesión que resumir. Es la única acción en rojo del diálogo
de PINs y no exige que la estancia siga en casa —revocar el acceso de quien ya
salió es justo lo que hay que poder hacer—. También olvida el PIN que quedaba en
memoria de la pantalla para copiar: ya no abre nada y copiarlo engañaría.

**El check-out** borra la fila también, desde `BookingService`. Antes el hash se
quedaba en la base para siempre y lo único que lo tapaba era la condición
`checked_in` de las consultas del portal. Hoy `checked_out` es terminal y nadie
vuelve atrás, así que no era explotable; pero bastaba un `UPDATE` de arreglo en
la base —o un «deshacer check-out» que algún día se añada— para que el papelito
que el huésped se llevó volviera a abrir la puerta. El borrado va **después** de
guardar la transición y fuera de su transacción, a propósito: si falla, la salida
ya quedó registrada y el portal sigue cerrado por estado. Se registra como error
y se sigue. Lo que no puede pasar es que limpiar un hash deje un check-out sin
escribir.

Las tres publican `ChatEventKind.Session`. Comprobado con el portal abierto en
otra pestaña: al revocar, **sin recargar**, volvió a la pantalla del PIN con «Tu
acceso terminó»; el PIN viejo devolvió «PIN incorrecto o estancia sin acceso»; y
el nuevo entró con el hilo intacto.

### La campana de recepción

Quedaba decidir si recepción debía oírla con `módulo bookings: ver`. Las dos
respuestas simples eran malas: exigir `notifications: ver` deja sin avisar justo
a quien contesta el chat, y regalar la campana entera le enseña los pagos y los
errores de iCal de módulos que no puede abrir.

Así que la campana se acota. Con `notifications: ver`, entera. Con solo
`bookings: ver`, los dos eventos del chat y nada más —también al marcar todo
leído, que si no marcaría lo que no ve—, y su «Ver todos» lleva a Atención al
huésped en vez de a una pantalla que no puede abrir. `GuestCareAlerts.Events`
es la lista, y una prueba obliga a decidir si un tercer evento del chat entra
también ahí.

### Código muerto que quedó al descubierto

`CareChatThread` pintaba «Salida vencida · PIN caducado» y el editor de pedidos
ofrecía «solo cabe entrega inmediata». Ninguna de las dos ramas puede ejecutarse
ya: a la bandeja no llega una estancia vencida. Fuera las dos, y el hilo dice
ahora hasta cuándo está abierto el portal.

1281/1281 pruebas, 0 warnings, la comprobación de idioma sin resultados. Cinco
casos nuevos: la tabla de la regla única, que la vista y el servidor coinciden,
que un pedido pendiente se cierra aunque su estancia ya salió, que uno con
check-out hecho solo se puede cancelar, y el alcance de la campana de recepción.

### Pendiente

Igual que en el apartado 54, menos las tres decisiones cerradas aquí: persistir
los pedidos y decidir el cargo al folio, HTTPS en la red local, retención del
histórico, backplane si hay varias instancias y el canal de correo, que sigue
sin emisor.

Queda una decisión nueva, pequeña: las cuatro reservas con la salida vencida en
la base local ya no se ven, pero siguen en `checked_in`. Sus conversaciones no
se archivarán hasta que alguien les haga el check-out, porque `ShouldArchive`
exige salir de ese estado. Recepción tiene que cerrarlas, o hace falta decidir
qué pasa con una estancia que lleva días vencida sin check-out.

## Cierre frontend · 2026-12-02

Se dejó el traspaso de la jornada a Claude/backend en `frontendhandoff.md`,
apartado «Cierre de jornada · 2026-12-02 · Mensaje para Claude / Backend».
Incluye cambios de UI, límites actuales y orden de integración pendiente.

Atención al huésped admite enlaces a hilo/pedido, detalle y resaltado; se
reforzaron spinners, bloqueo durante envío y errores inline. Se ajustaron los
estados financieros visibles, la presentación de la campana y la recarga de
Pagos al cambiar de pestaña. **Pedidos persistidos, cargo/cobro/reversión,
proyecciones financieras y monitor real de caja siguen pendientes de backend**;
no se presentan como completados. La campana reproduce un conflicto de
`AppDbContext` compartido, detallado para Claude en el traspaso.

Validación: compilación sin advertencias, 1311/1311 pruebas y navegación
comprobada con Playwright. Instancia temporal detenida. Esta intervención no
modificó backend ni ejecutó migraciones. El usuario hará el push; no se realizó
commit ni push de cierre.

---

## 56. Pedidos de servicio en SQL, el cargo al folio y la campana que ya no choca

*3 de diciembre de 2026.* Codex dejó en `frontendhandoff.md` diez pendientes
de backend y un orden sugerido. Esta sesión resuelve los cinco primeros y
explica por qué los otros no se tocan todavía.

### 56.1 El contexto compartido de la campana

Codex reprodujo dos veces, al abrir Pagos, un
`A second operation was started on this context instance` desde
`NotificationCenterService.GetBellAsync`. Era un defecto de diseño de
`HeaderAlerts`, escrito en el apartado 55: `AppDbContext` es *scoped*, y en
Blazor Server eso es **uno por circuito**; la campana vive en el layout y
consulta por su cuenta —al abrir, cada 60 s y cuando el huésped escribe—, así
que antes o después cae en medio de una consulta de la pantalla. El `_busy`
de la campana solo la protegía de sí misma.

Se registra `AddDbContextFactory<AppDbContext>` con vida **scoped** y la
campana crea su contexto corto para las tres operaciones suyas: leer, marcar
una y marcar todas.

**La fábrica es scoped a propósito.** El apaño obvio —`CreateScope()`— habría
sido peor: `SessionTenantContext` depende del `PrincipalAccessor` del
circuito, así que un ámbito nuevo nace sin principal, `PropertyId` sale `null`
y los filtros globales **no fallan, devuelven cero filas**. Una campana vacía
sin un solo error en el log es más difícil de encontrar que una
desactualizada.

### 56.2 El aviso lleva al hilo exacto

El pendiente 5 de Codex estaba medio resuelto sin que lo supieran: la fila de
`notify.Notifications` ya guardaba la reserva en `RelatedEntityId` —la escribe
`GuestCareAlertService` y la usa para no repetir avisos sin leer—, pero
`AlertCard` no la proyectaba. Ahora sí, y `GuestCareAlerts.Destination`
construye `/services/guest-care?bookingId=…`, con `&tab=orders` para los
pedidos: los parámetros que el frontend ya sabe leer.

Del pedido solo se abre la pestaña, no el pedido: mientras su identificador
cambiara en cada arranque, guardarlo en un aviso que dura semanas era mandar a
recepción a algo que ya no existe. Con los pedidos en la base eso ya se puede
añadir.

De paso se fueron tres comparaciones muertas de `HeaderAlerts` contra
`guest.message_received` y `guest.service_order_created`: esos eventos no los
emite nadie.

### 56.3 Los pedidos dejan de vivir en memoria

Es la pieza que sostenía cinco de los diez pendientes. `ops.ServiceOrders` y
`ops.ServiceOrderLines`, con el detalle en `staydatabase.md` y las decisiones
en `guestcarechat.md`, apartado 11.

- **El cargo al folio es una columna propia**, `Bookings.ServicesAmount`,
  dentro de `TotalAmount` y fuera de `AddonsAmount`. Un extra se contrató al
  reservar y un desayuno se pidió el martes a las once: mezclarlos los haría
  indistinguibles en los reportes. Y entra en el total porque el saldo que
  cobra recepción es `TotalAmount - PaidAmount`: si no entrara, se liquidaría
  la estancia y el consumo se quedaría fuera.
- **Una transacción por entrega**: estado, cargo y —si se cobró en el
  momento— la fila de `core.Payments` con su `PaidAmount`, todo en un
  `SaveChanges`, con el `RowVersion` del pedido y el de la reserva como
  testigos. Partirlo dejaría pedidos entregados sin cargo, o al revés, y eso
  solo se arregla entrando a la base a mano.
- **Idempotencia en el índice**, no en el `if`: `CommandId` único por
  propiedad y reserva. La comprobación en C# está por cortesía con el
  reintento normal; la carrera de dos envíos simultáneos la gana el índice.
- **El panel y el portal pasaron a tener una sola lista.** Antes los pedidos
  de teléfono vivían en el mock de la pantalla y los del portal en el almacén
  compartido, y cada botón preguntaba de dónde venía el pedido. `GuestCare`
  ya no construye `GuestCareMockService`: de ahí solo sale el catálogo, que
  es lo único temporal que queda.
- **Las líneas copian nombre y precio.** El pedido de ayer costó lo que
  costó; si apuntaran al catálogo, subir la carta reescribiría folios
  cerrados.

Lo entregado es terminal. Deshacer una entrega es devolver dinero, y eso pide
autorización crítica y una reversión atómica: queda escrito como pendiente, no
improvisado.

### 56.4 El cobro y el pedido, unidos

`PaymentMovement.ServiceOrderCode` sale del vínculo
`ops.ServiceOrders.PaymentId`, no de leer la referencia tecleada: adivinar la
relación por texto libre falla justo en los cobros en efectivo, que son los
que no traen referencia. Con eso Pagos puede etiquetar el movimiento, que era
la mitad del pendiente 9.

Y `BookingService.GetServiceChargesAsync` proyecta, solo al abrir una reserva,
los pedidos entregados **con** referencia de cargo —la referencia es la prueba
de que el importe se escribió—, para el `SRV-… · resumen` que pedía el
pendiente 8. Consulta aparte y no un `Include`: la tabla de reservas no enseña
esto y no vale recorrer las líneas de cada fila para una columna que no
existe.

### 56.5 Lo que se corrigió de la pantalla, y por qué

Tres textos de Codex pasaron a ser falsos con este cambio y decían al usuario
lo contrario de lo que ocurre: «Confirmar entrega de prueba», «la entrega no
registra cargos ni pagos reales» y «cargo registrado en el folio de prueba».
Se reescribieron, y `CareFinancialStatus` ahora decide la etiqueta por lo que
está escrito —`ChargeReference` y `PaymentId`— y no por lo que se supone.

### 56.6 Lo que no se hizo, y hay que decirlo

- **No hay base de datos en las pruebas.** Las 1320 que pasan cubren las
  reglas puras (`ServiceOrderRules`), no la atomicidad, la idempotencia ni la
  concurrencia, que es justo lo que los tres contratos pendientes exigen. Se
  comprobó a mano contra SQL y con el navegador. Mientras no haya LocalDB o
  Testcontainers, «atómico e idempotente» es prosa.
- **Cortes de caja y conteo físico de insumos siguen en mock.** Son dos
  módulos enteros; el conteo es el más pequeño y tiene medio esquema hecho
  (`ops.SupplyMovements` ya admite conteos), pero le falta una cabecera para
  los conteos cuadrados, que no dejan movimiento.
- **El PIN declarado de las dos entregas de Codex no autentica a nadie.**
  Escribe «contó Ana López» en una auditoría sin comprobarlo. O se implementa
  el directorio de personal con verificación, o el campo se oculta: una
  auditoría que afirma lo que no verificó es peor que no tenerla.
- **El extracto del mensaje en la campana no es un pendiente, es una decisión
  tomada**: copiar el texto del huésped a `notify.Notifications` lo sacaría de
  las reglas de retención del chat.

### 56.7 Comprobación

Compilación sin advertencias y **1320/1320 pruebas** (se retiraron las 15 del
almacén en memoria, que ya no existe, y entraron 22 de reglas y dos del
folio). Migración `ServiceOrders` aplicada a la base de desarrollo.

En el navegador, con sesión real: pedido levantado desde el panel, atendido y
entregado con confirmación; `ServicesAmount` 390,00 y `TotalAmount` 5.130,70
en `AUR-2026-0010`, saldo exacto de 390,00. Pedido pedido desde el portal con
PIN: llega al panel en tiempo real por el repartidor y escribe su aviso con
`ReferenceCode` SRV-0003. El aviso de la campana abre
`/services/guest-care?bookingId=…` con el hilo seleccionado. Ni un
`A second operation` en el log tras recorrer Pagos, Reservas y Atención.

Los pedidos de prueba se borraron y el folio de `AUR-2026-0010` quedó como
estaba (4.740,70 / 4.740,70): la base de desarrollo no se queda con cargos
inventados.

---

## 57. Lo que queda para mañana

Escrito al cerrar la sesión del 3 de diciembre de 2026, para no empezar
mañana decidiendo por dónde. Dos listas separadas porque son dos manos
distintas: lo de backend lo hace Claude, lo de pantalla lo hace Codex, y
**ninguna de las dos se bloquea con la otra**.

### 57.1 Backend — en este orden

> **Actualizado en el apartado 58, la misma tarde:** del 1 al 5, hechos. Queda
> el 6.

1. **Base de datos en las pruebas.** Es lo primero porque es lo que falta
   para poder *afirmar* lo que ya está escrito. Hoy las 1320 pruebas cubren
   reglas puras; la atomicidad de la entrega, la idempotencia del
   `CommandId` y la carrera de dos recepciones entregando el mismo pedido
   solo se han revisado a mano. Con LocalDB o Testcontainers se prueban las
   tres. Mientras no exista, cualquier módulo nuevo que mueva dinero nace
   con el mismo agujero.
2. **Cortes de caja.** `CashShiftMockService` es lo único que sostiene hoy
   el panel de turno. Hace falta el esquema del turno con sus
   denominaciones, el vínculo con los cobros en efectivo del periodo —los
   de `core.Payments` y los de pedidos cobrados al entregar— y el monitor
   del turno abierto. Es el módulo más grande de los que quedan.
3. **Conteo físico de insumos.** El más barato: `ops.SupplyMovements` ya
   admite conteos y solo falta la cabecera para los conteos **cuadrados**,
   que no dejan movimiento y hoy desaparecen sin rastro. Mientras no esté,
   la vista de Codex seguirá siendo vista previa.
4. **Anular una entrega ya cargada.** Reembolso atómico —cargo, cobro y
   estado— con autorización crítica. Va después de la base de pruebas a
   propósito: es exactamente el caso que no se puede entregar sin poder
   probarlo.
5. **`orderId` en el aviso de la campana.** Ya se puede, porque el pedido
   dejó de ser efímero; abrir el pedido exacto y no solo la pestaña.
6. **Catálogo propio de servicios.** El último: las líneas ya copian nombre
   y precio, así que no corre prisa y nada se rompe por esperar.

### 57.2 Frontend — lo que tiene backend esperándolo

Lo primero de la lista ya tiene el servidor hecho: no hay que pedir nada.

1. **Modal de cobro al entregar.** `AdvanceAsync(order, confirmed: true,
   new CareCollection(method, reference))` escribe el pago y sube
   `PaidAmount` en la misma transacción. Entregar sin él sigue siendo
   válido —el importe queda cargado al folio—, así que es una mejora, no un
   arreglo.
2. **La etiqueta del movimiento en Pagos.** `ServiceOrderCode` e
   `IsServiceOrder` ya vienen en la proyección.
3. **Los cargos `SRV-…` en el detalle de la reserva.**
   `BookingService.GetServiceChargesAsync(bookingId)`, llamado al abrir el
   detalle y no en las listas.
4. **El PIN «declarado» de las dos entregas de ayer.** Hoy escribe «contó
   Ana López» en una auditoría sin comprobar nada. Ocultarlo o esperar al
   directorio de personal: lo decide el usuario, no cualquiera de los dos.
5. **Que la pantalla no prometa lo que sigue en mock.** Cortes de caja y
   conteo de insumos deben seguir marcados como vista previa hasta que los
   puntos 2 y 3 de backend estén.

---

## 58. SQL Server en las pruebas, y el backend de cortes, conteos y anulaciones

*3 de diciembre de 2026, tarde.* El usuario decidió no trabajar en paralelo
con Codex para no arriesgar conflictos: primero el backend entero, después la
bitácora, y que la pantalla quede lista para conectarse. Se hicieron los
puntos 1 a 5 de la lista 57.1, en su orden.

### 58.1 Una base de datos de verdad en las pruebas

`Testcontainers.MsSql` estaba en el `.csproj` desde el andamiaje y no lo usaba
nadie; Docker no estaba levantado en esta máquina. Se usa **LocalDB**, que
viene con Visual Studio: `Support/Database/SqlTestDatabase` crea una base con
nombre único, le aplica **las migraciones del proyecto** y la semilla, y la
borra al terminar. `AURASTAY_TEST_SQL` la cambia por otro servidor.

- **Por qué no el proveedor en memoria de EF:** no tiene índices únicos, ni
  `rowversion`, ni transacciones, que es justo lo que había que probar. Las
  pruebas habrían pasado sin demostrar nada.
- **Las carreras se escriben, no se sortean.** `BeforeSaveInterceptor` hace
  que la otra recepción termine su trabajo en el hueco entre leer y guardar.
  Dos tareas lanzadas a la vez casi nunca se cruzan donde importa; así la
  prueba falla siempre que falte la defensa.
- De paso queda probado algo que no lo estaba: **la semilla corre sobre una
  base recién migrada**.

Las tres cosas que el 56.6 dejó como «prosa» ya están probadas: la entrega
escribe estado, cargo y cobro juntos o nada; un reintento no crea dos pedidos
**aunque los dos envíos lleguen a la vez**; y dos recepciones no cobran dos
veces el mismo pedido.

### 58.2 Cortes de caja

Cinco tablas nuevas en `ops` (`CashShifts`, `CashOutflows`, `CashCuts`,
`CashCutDenominations`, `CashCutOutflows`) y una columna en `core.Payments`.
`CashShiftStore` sirve el mismo contrato que `CashShiftMockService`; la
pantalla no está conectada.

- **El cobro se sella con el turno al escribirse**, en
  `core.Payments.CashShiftId`. Deducirlo de `PaidAtUtc` fallaba en silencio:
  Pagos deja fechar un cobro en el pasado, y un pago de ayer registrado hoy
  habría caído en un turno ya cerrado sin que lo contara nadie. Son cuatro
  los sitios que escriben cobros desde recepción —alta de reserva, cobro y
  reembolso en Pagos, y entrega de pedido cobrada— y los cuatro sellan.
- **Una caja abierta por propiedad**, con un índice único filtrado. La carrera
  de dos aperturas la gana el índice, no el `if`.
- **El corte congela.** Esperado, contado, bancos, salidas e identidades se
  copian al guardar. El esperado lo recalcula el servidor; del navegador solo
  vale el conteo.
- **Las compras de Insumos en efectivo son egreso, leídas de su movimiento**,
  no copiadas: el traspaso pedía una sola fuente y era el sitio donde más
  fácil se duplicaba el dinero.
- **Una salida registrada mientras otro cuenta hace fallar el corte**, por el
  `RowVersion` del turno. El Z habría congelado un esperado sin ella.
- **Los nombres de muestra desaparecen.** Quien cuenta o recibe tiene que
  tener cuenta en la propiedad. Lo único comprobado es la sesión; si contó
  otra persona, el corte lo dice: «identidad declarada».

Tropiezo: SQL Server traduce `Guid.ToString()` **en mayúsculas**, y el
personal no casaba con el id de la sesión. Se convierte en memoria.

### 58.3 Conteo físico de insumos

`ops.SupplyCounts` y `ops.SupplyCountLines`: la cabecera que faltaba para
que un conteo cuadrado deje rastro. Cabecera, partidas, ajustes y existencias
van en un `SaveChanges`; una partida mal capturada rechaza el conteo entero.
El saldo y el costo se releen de la fila, y la versión de cada insumo tiene
que coincidir con la que tenía la pantalla.

### 58.4 Anular una entrega cargada

Estado nuevo, `reversed`. Retira el cargo del folio y, si se cobró,
reembolsa por el mismo canal, todo en una transacción; pide
`Pagos y cortes · crítico`. **No es una cancelación** —el servicio se dio—
y por eso conserva `ChargeReference` y `PaymentId`: el cargo y el cobro
existieron. Si el cobro ya tenía reembolsos hechos desde Pagos, se niega en
vez de adivinar cuánto falta devolver.

Se tocaron dos sitios de pantalla, a sabiendas: `CareLabels` y
`CareFinancialStatus.razor`. Sin ellos, un pedido anulado se habría pintado
«Cancelada» o «Cobrado al entregar». Queda anotado en el traspaso para que
Codex los revise.

### 58.5 La campana abre el pedido

El aviso guardaba el folio `SRV-…` en `ReferenceCode` desde el apartado 54, y
el folio es único: se resuelve a su id al leer la campana, con una consulta
por lista. No hizo falta columna nueva.

### 58.6 Comprobación

**1360/1360 pruebas** (eran 1320): 13 de pedidos contra SQL, 13 de caja contra
SQL, 7 de conteo, 6 de reglas de caja y 1 de destino de la campana.
Compilación sin advertencias, la comprobación de idioma sin resultados y
ninguna base temporal sobrante en LocalDB. Las tres migraciones están
aplicadas a la base de desarrollo, sin datos nuevos.

**Lo que no se hizo:** no se probó en el navegador, porque ninguna pantalla
nueva está conectada; lo que se probó es el servidor, contra SQL.

**Sin commit, a propósito.** El usuario decidió que el backend de este
apartado se suba **junto con la conexión de las pantallas**, cuando Codex
termine. Codex quedó avisado en el traspaso de que el trabajo vive en el
árbol sin commit y de que no lo descarte.

**Cierre (noche):** Codex conectó caja, conteo, cobro al entregar,
anulación, cargos en la reserva y la etiqueta en Pagos. Se recorrió en
Chrome sobre la base de desarrollo —apertura, salida, pedido cobrado,
corte X, anulación con reembolso— y la caja cuadró en cada paso. La espera
que Codex observó al crear pedidos era real: el repartidor esperaba a la
campana de circuitos desconectados, cuyo aviso sonoro tardaba un minuto en
rendirse. Ahora espera 2 s como mucho y el aviso tiene su propio plazo.
**1361/1361.** Subido a `develop` junto con lo de Codex. Quedó un turno de
prueba abierto en la base de desarrollo.

### 58.7 Lo que queda

**Backend:**

1. **Catálogo propio de servicios** (punto 6 del 57.1). No corre prisa: las
   líneas copian nombre y precio.
2. **El precio del alta de reservas.** Sigue cotizando con
   `PricingEngineMock` y su `+25 %` fijo, y es lo único que **escribe**
   importes equivocados en la base. No estaba en la lista del 57 y debería
   ir delante del catálogo. Toca `NewBookingModal.razor`, así que mejor
   cuando Codex no esté en `Bookings`.
3. **Un hueco conocido en caja:** un cobro que se sella en el mismo
   milisegundo en que se guarda el Z queda en un turno cerrado. Nadie lo
   pierde de la base, pero no sale en ningún corte. Se cierra haciendo que
   el cobro también toque el turno.

**Frontend (Codex), en el traspaso:** conectar caja y conteo, botón y
diálogo de anulación, y quitar los avisos de «vista previa» al conectar.

**Del usuario:** el PIN «declarado». El servidor ya no lo guarda en ningún
sitio; falta decidir si el campo se oculta o se construye el directorio de
personal con verificación.

---

## 59. El alta de reservas cotiza con las reglas de tarifa

*3 de diciembre de 2026, noche.* El pendiente que más tiempo llevaba en la
lista —desde el apartado 15— y el único que **escribía** importes equivocados
en la base.

### 59.1 Qué cambió

`PricingEngineMock` desapareció. Cobraba un `+25 %` fijo los viernes y sábados
y no miraba `core.RateRules`: para la misma estancia el simulador de tarifas
decía un precio y el alta guardaba otro, y cambiar una regla no cambiaba lo
que se cobraba. Lo sustituye **`BookingQuoteEngine`**, estático y puro:

- **Cada noche la resuelve `PricingSimulator.Contenders`**, el criterio que ya
  enseñaba `/hospitality/pricing`: mayor prioridad, a igual prioridad la más
  reciente, y fuera las reglas que piden más noches de las que tiene la
  estancia. Un solo criterio para las dos pantallas.
- **La cotización trae el desglose noche a noche** (`QuotedNight`: fecha,
  tarifa, regla) y el modal enseña qué regla puso qué precio.
- **`core.BookingNightlyRates` guarda la verdad.** Antes escribía la tarifa
  promedio en todas las noches con «Tarifa Base».
- **El impuesto sale de la propiedad** (`TaxRatePercent`), no de un 16 % fijo
  en el modal. Hoy es 16 % y el precio no cambia, pero ya no depende de ello.
- **El servidor comprueba al guardar.** `BookingService.CreateAsync` vuelve a
  resolver las noches con las reglas de ese momento y **se niega** si alguien
  cambió una regla entre cotizar y guardar. No recotiza para cambiar el
  precio: lo guardado sigue siendo lo que se enseñó.

Comprobado en Chrome: Suite Aura del viernes 11 al lunes 14 de diciembre
cotiza 3 × $4,560 con «Fin de Semana · 3 noches»; una sola noche de viernes
cobra la base, $3,800, porque la regla pide dos. El mock habría dicho $4,750
por esa noche.

### 59.2 Lo que se dejó igual, a propósito

- **El 8 % por estancia de siete noches** sigue siendo una constante del
  código (`BookingQuoteEngine.LongStayPercentFor`). Cambiarla o quitarla
  cambia precios: **decisión de gerencia**, no de código.
- **Los cupones** siguen en porcentaje, con su mínimo de noches. Los de
  importe fijo no existen todavía.

### 59.3 Las anotaciones de Codex

- **«A second operation was started on this context instance» en Reportes**:
  era real. Dos filtros seguidos lanzaban dos `BuildAsync` sobre el mismo
  contexto del circuito. `ReportingService` ahora atiende una consulta a la
  vez; la pantalla lee el filtro cuando le toca, así que gana el último
  cambio. La prueba nueva reproduce el error exacto sin el arreglo, y pasa
  con él.
- **Metas del personal** (`TeamGoalsState`): demostración en memoria, con
  contrato detallado para backend en el traspaso. **No se hizo**: es un
  módulo entero —tablas, atribución por integrante, agregaciones reales,
  permisos y notas privadas— y necesita decisiones antes de modelarlo (ver
  59.5).
- Homologación de pestañas, gráficas con ApexCharts y Finanzas: solo frontend,
  revisados por compilación y pruebas.

### 59.4 Comprobación

**1381/1381 pruebas** (1361 + 11 de metas de Codex + 9 mías: 6 del motor,
2 del alta contra SQL y 1 de concurrencia de Reportes). Compilación sin
advertencias y comprobación de idioma limpia.

### 59.5 Lo que queda

1. **Metas del personal, backend.** Antes de modelar, el usuario tiene que
   decidir de dónde sale cada métrica individual: «cortes cuadrados» o
   «conteos físicos» se pueden atribuir a quien los registró, pero
   «ocupación» o «RevPAR» son de la propiedad y no de una persona.
2. **Disponibilidad sigue en mock**, y el alta que se hace desde su
   calendario se guarda en `BookingMockService`, **no en SQL**. El modal ya
   cotiza bien también ahí, pero lo creado desde esa pantalla se pierde.
3. Catálogo propio de servicios, sin prisa.
4. El 8 % de estancia larga: ¿columna de la propiedad, regla, o se quita?

---

## 60. Metas del personal en SQL, asignadas desde arriba

El usuario lo resolvió así: **las metas son los objetivos que gerencia asigna**
desde arriba. Con eso dejó de importar la pregunta del 59.5 (de dónde sale cada
métrica individual): el sistema no mide a nadie por su cuenta. Gerencia asigna
el objetivo y gerencia registra el avance.

### 60.1 Qué cambió de modelo

- **Ya no hay métricas «automáticas» ni valores simulados.** `GoalOrigin` pasa
  de `Automatic/Manual` a `Catalog/Custom`. *Del catálogo* toma un indicador
  sugerido para el puesto (los mismos doce de Codex, ahora en
  `StaffGoalCatalog`). *Personalizada* es texto libre de gerencia. En las dos,
  el avance se captura en el expediente. Desaparecieron `SampleActual` y los
  avisos de «Valor simulado» y «Datos de demostración».
- **El equipo son los usuarios activos de la propiedad**, no cinco personas
  de ejemplo. `TeamMember.Id` y `StaffGoal.MemberId` pasan a `Guid` (el id del
  usuario). El puesto que se lee es el nombre del perfil de acceso, o el rol si
  no tiene perfil.
- **El área del puesto** (`auth.Users.TeamArea`, anulable) decide qué
  indicadores y qué plantilla le tocan a cada persona. Sin área fijada, Admin y
  SuperAdmin cuentan como Gerencia y los demás como Recepción. Solo Admin o
  Dueño la cambian, desde el expediente.
- `TeamGoalRules.Validate` es la validación de Codex sacada a una función
  pura. La llama el servidor antes de escribir, y las pruebas la usan sin
  base.

### 60.2 Tablas

`ops.StaffGoals` y `ops.StaffGoalNotes`, migración `StaffGoals`. El detalle
está en [`staydatabase.md`](staydatabase.md). Lo que sostiene la base por su
cuenta:

- Montos entre 0 y 100,000,000; los porcentajes, hasta 100.
- Unidad dentro de la lista.
- La vigencia empieza el día 1 y su fin no queda antes del inicio.
- Las metas de catálogo llevan clave y las personalizadas no.
- Un índice único filtrado impide asignar el mismo indicador con el mismo
  inicio dos veces, aunque lleguen dos pestañas a la vez.
- Una nota por persona y mes.
- `RowVersion` en las dos tablas.
- Filtro de propiedad en `AppDbContext`.

### 60.3 Seguridad (en el servidor)

`StaffGoalService` comprueba cada llamada; la pantalla solo esconde botones.

| Acción | Quién |
|---|---|
| Ver equipo y metas | `KPI y Reportes · ver` |
| Asignar, editar, aplicar plantilla, registrar avance | `KPI y Reportes · editar` |
| Tocar **sus propias** metas | Solo Admin o SuperAdmin: nadie se asigna ni se califica a sí mismo |
| Notas privadas y área del puesto | Solo Admin o SuperAdmin |

El almacén (`StaffGoalStore`) sostiene además lo que no depende de la sesión:

- La persona tiene que ser un usuario activo de esa propiedad.
- Una meta no cambia de persona ni de indicador.
- No se repite un indicador en vigencias que se cruzan. Lo mira dentro de una
  transacción serializable, que cubre también el caso que el índice no ve: una
  trimestral y una mensual que empieza dentro de ella.
- Quien guarda con una versión vieja recibe un aviso en vez de pisar el
  cambio de otro.

Cada escritura deja una línea en `auth.AuditEntries`, módulo `reports`. La de
la nota no copia su texto, porque la bitácora la leen más perfiles que la nota.

El almacén abre **un contexto propio por operación**, de la fábrica: comparte
pantalla con Reportes, y el choque de contexto del 59 no debe repetirse.

### 60.4 Pantalla

- `TeamGoalsState` ya no es una demostración: es el estado de la página,
  inyectado (transient). Se carga al abrir *Metas del Personal* y al cambiar
  de mes, y se relee de SQL después de cada cambio.
- Sin `KPI y Reportes · editar` la vista es de solo lectura.
- Quien no es Admin no se ve a sí mismo como destinatario posible.
- Las alertas de *Seguimiento prioritario* ahora toman cualquier meta fuera de
  objetivo, no solo las que eran automáticas.

Comprobado en Chrome como Gerencia:

1. Plantilla de Recepción aplicada: 3 metas.
2. Avance de $8,500 en «Ventas de extras»: 71 %.
3. Nota privada guardada.

Las tres cosas quedaron en SQL y en la bitácora. **Esos datos siguen en la
base de desarrollo** (diciembre de 2026, usuario Recepción).

### 60.5 Comprobación

**1399/1399 pruebas.**

- `TeamGoalsTests` se reescribió entero: las 11 de Codex dependían de la
  demostración. Ahora son reglas, validación y permisos puros.
- `StaffGoalStoreSqlTests` son 9 contra LocalDB:
  - alta y bitácora;
  - traslape con una trimestral;
  - indicador de otra área;
  - nadie se califica a sí mismo;
  - versión vieja;
  - plantilla sin duplicados;
  - otra propiedad;
  - notas;
  - cambio de área.

Comprobación de idioma limpia.

### 60.6 Lo que queda

1. **Disponibilidad sigue en mock**, y el alta desde su calendario no llega a
   SQL.
2. El 8 % de estancia larga: ¿columna de la propiedad, regla, o se quita?
3. Catálogo propio de servicios, sin prisa.
4. Si gerencia quiere que algún indicador se llene solo (por ejemplo «cortes
   cuadrados» de quien abrió el turno), se puede añadir después como
   *sugerencia* de avance. El objetivo y la última palabra siguen siendo de
   gerencia.

## 61. El descuento por estancia larga lo administra la propiedad; Disponibilidad en SQL

El usuario resolvió el 60.6 así: «esos descuentos los administra el que va a
operar», y pidió atender también el mock de Disponibilidad.

### 61.1 Descuento por estancia larga

- **Dos columnas en `core.Properties`** (migración `PropertyLongStay`):
  `LongStayMinNights` (2–365, default 7) y `LongStayPercent` (0–50, default
  8). El check `CK_Properties_LongStay` las acota. Con el default, nada
  cambia para la propiedad sembrada. `0` apaga el descuento. El sentinel de EF
  (`-1`) evita que guardar un 0 se confunda con «sin valor».
- **`LongStayPolicy(MinNights, Percent)`** sustituye a `LongStayPercentFor`, que
  tenía el 8 % fijo. `BookingQuoteEngine.Quote` la recibe como último
  parámetro, y `PricingQuote.LongStayPercent` dice qué porcentaje se aplicó.
- **Pantalla Propiedad:** dos campos nuevos en Operación, «Descuento por
  estancia larga» y «Desde N noches».
- **Permisos en el servidor.** Hasta ahora `PropertyService.SaveAsync` no
  comprobaba nada:
  - guardar pide *Unidades · editar*;
  - cambiar el descuento pide además *Tarifas · editar*;
  - la pantalla deshabilita lo que el perfil no puede tocar.
- **El alta vuelve a comprobarlo.** `BookingService.CreateAsync` lee la
  política fresca de la base. Si difiere de la cotizada, rechaza: «El descuento
  por estancia larga de la propiedad cambió desde que se cotizó esta reserva».
  Es la misma idea que las tarifas por noche del 59.

### 61.2 Disponibilidad y Bloqueos manuales en SQL

- **`ManualBlockStore`** (con fábrica de contextos y `propertyId` explícito)
  lee y escribe `core.ManualBlocks`. Los conflictos se buscan en tres sitios:
  - reservas vivas (Pending, Confirmed, CheckedIn), con su folio;
  - otros bloqueos;
  - retenciones web sin caducar en `core.BookingLocks`.

  El alta en lote es serializable y todo-o-nada. Liberar sigue la tabla de
  `staydatabase.md`: en curso se acorta a hoy y se marca `ReleasedAtUtc`;
  lo demás se borra. Todo queda en la bitácora (módulo `bookings`).
- **`AvailabilityService`** reúne en la sesión el store de reservas
  (`IBookingStore`, SQL) y el de bloqueos. Pide *Reservas · ver* y, para
  escribir, *Reservas · editar*. El autor del bloqueo es el usuario de la
  sesión: se acabó el «Recepción» fijo.
- **`TapeChartBuilder`** es la construcción del tape chart sacada del mock a
  una función estática. La usan el servicio real y el mock (que se queda para
  el seeder y sus pruebas).
- **`ManualBlockService`** mantiene la API de la pantalla. Su orden, filtro y
  KPIs están en `ManualBlockRules`, que son funciones puras.
  `ManualBlockMockService` se borró.
- **El alta de reservas desde el calendario ya llega a SQL**, por
  `IBookingStore.CreateAsync`. Pasa por las mismas comprobaciones que
  Reservaciones (disponibilidad, tarifas, descuento) y sus negativas vuelven al
  modal. Las transiciones y pagos desde el panel también van a SQL.
- **Motivo nuevo `BlockKind.ExternalIcal`** («Calendario de OTA»), para lo que
  traiga la sincronización iCal:
  - no se ofrece en el modal (`BlockKindRules.Selectable`);
  - no se edita ni se libera a mano (`ManualBlockStore.ExternalMessage`).
- **Tarifas** consulta la ocupación real. Quien ve Tarifas sin permiso de
  Reservas cotiza igual, solo que sin el aviso de ocupación.

### 61.3 Comprobación

**1405/1405 pruebas**, 0 warnings, comprobación de idioma limpia.

- `BookingQuoteTests`: política de la propiedad, y 0 % que apaga.
- `BookingCreateSqlTests`: descuento cambiado tras cotizar → rechazo.
- `ManualBlockRulesTests` (puras): orden, alcance por defecto, KPIs, semilla,
  y que ExternalIcal no se pueda elegir.
- `ManualBlockStoreSqlTests` (15, LocalDB):
  - lote completo;
  - todo-o-nada;
  - entradas inválidas;
  - choque con reserva (con folio);
  - retención viva sí, caducada no;
  - alargar sin chocar consigo mismo;
  - editar campos;
  - editar sobre una reserva;
  - inexistente;
  - liberar en curso, futuro, finalizado e inexistente;
  - ExternalIcal intocable;
  - otra propiedad.

En el navegador (localhost:5152):

- Se guardó 10 % desde 5 noches en Propiedad y quedó en SQL. Después se volvió
  a 8 % / 7 en la base de desarrollo.
- Desde Disponibilidad se creó un bloqueo, que llegó a `core.ManualBlocks`
  con la bitácora, y se liberó desde el panel.
- Bloqueos manuales lista lo de SQL.

### 61.4 Lo que queda

1. La sincronización iCal todavía no escribe bloqueos `ExternalIcal`: el motivo
   y sus reglas ya están listos para cuando lo haga.
2. Offline sigue en mock.
3. Catálogo propio de servicios, sin prisa.

## 62. Cierre del 3 de diciembre: subida del calendario de Codex y pendientes de backend

### 62.1 Qué se subió

El trabajo de Codex en **Reservas → Disponibilidad**, revisado antes de subirlo.
Está en su bitácora, `frontendhandoff.md`:

- **Calendario mensual** con BlazorCalendar (el de Vyzor) y panel del día.
- **Vista «Por unidad»**: la cinta de siempre, rediseñada.
- **Filtro por canal** en la leyenda.
- **`AppDatePicker`** reutilizable, sobre el Flatpickr del template.
- **Ventana de ±12 meses** (`AvailabilityDateWindow`, con 4 pruebas).

Lo que se comprobó del lado del backend:

- **Sigue sobre el backend del 61:**
  - usa `AvailabilityService` / `IBookingStore` reales;
  - no toca EF, stores ni contratos;
  - respeta `_canEdit` en las dos vistas;
  - el detalle de `ExternalIcal` sigue sin «Liberar».
- **El filtro de canal es solo de presentación:** la disponibilidad del día se
  calcula con todos los segmentos. Esa regla no se cambia.
- **No hay dos lecturas a la vez del mismo contexto:** ignora los filtros que
  llegan durante `_loading`.

**Comprobación:**

- 0 errores y 0 warnings;
- **1409/1409 pruebas**;
- comprobación de idioma limpia.

### 62.2 Pendientes de backend para el 4 de diciembre

Ordenados por lo que más estorba hoy.

1. **Error tipado cuando la cotización quedó vieja.** Es el bloque 3 de
   Codex: al rechazar el alta por tarifas o descuento cambiados, el modal
   tiene que volver a cotizar sin perder lo capturado. Hoy `CreateAsync`
   lanza un `InvalidOperationException` genérico, y la pantalla solo podría
   distinguirlo comparando el texto. El plan:
   - una `QuoteOutdatedException` (o un resultado tipado) que diga qué cambió:
     reglas de noche o política de estancia larga;
   - un método para volver a cotizar con lo fresco.

   Codex lo necesita antes de empezar su bloque 3.
2. **Motor de precios (Tarifas) desalineado con el alta.** `PricingSimulator`
   no aplica el descuento por estancia larga de la propiedad, y saca extras y
   cupones de `PricingCatalog`, que es estático. El resultado: la cotización
   de Tarifas y la del alta pueden dar importes distintos para la misma
   estancia. El plan:
   - que use `LongStayPolicy`;
   - idealmente, que use el mismo `BookingQuoteEngine`.
3. **La exportación iCal está recortada.** `IcalSyncService` solo exporta 6
   reservas (`Take(6)`) y 2 bloqueos (`Take(2)`) por unidad. Una OTA que lea el
   feed no vería el resto de fechas ocupadas, así que se podría sobrevender. Hay
   que exportar todo lo futuro y no cancelado, más los bloqueos con
   `ExportToIcal`.
4. **La importación iCal sigue simulada.** No descarga el `.ics` remoto.
   Cuando se conecte de verdad:
   - escribirá en `core.ManualBlocks` con `ExternalIcal`, que ya tiene sus
     reglas: no se elige a mano, no se edita y no se libera;
   - en cada sincronización tendrá que reemplazar los bloqueos de ese feed;
   - necesitará columna de origen (`IcalFeedId`) y UID del evento para no
     duplicar.

   Es la pieza más grande; requiere migración.
5. **Offline sigue en mock** (`OfflineMockService`).
6. **Restaurante sigue en mock** (`MenuMockService`, `TableBookingMockService`).
   - Los platillos no tienen tabla.
   - `restaurant.Restaurants` está vacía: para las reservas de mesa falta una
     semilla, no una migración.
7. **Mocks que solo siembran.** `BookingMockService`, `AvailabilityMockService`
   y `RateRuleMockService` ya no los lee ninguna pantalla; quedan registrados
   porque `DatabaseSeeder` los usa. Se puede pasar la semilla a datos propios y
   retirarlos del contenedor. Es limpieza, sin prisa.
8. **Catálogo propio de servicios**, sin prisa (viene del 60.6).

### 62.3 Lo que queda del lado de Codex

Sus tres bloques, en `frontendhandoff.md` («Pendientes para retomar el 4 de
diciembre»):

1. pulir tarifas y descuento;
2. pulir Metas;
3. recuperación al cambiar tarifas.

El 3 depende del pendiente de backend 1.

### 62.4 Reparto decidido por el usuario para el 4 de diciembre

- **Mañana:**
  - pendiente 1, el error tipado de cotización vieja;
  - pendiente 2, alinear la cotización de Tarifas con el alta;
  - pendiente 6, Restaurante a SQL;
  - pendiente 7, limpieza de los mocks que solo siembran.
- **Pendientes 3, 4, 5 y 8:** iCal (exportación e importación), Offline y
  catálogo de servicios. El usuario los analiza por su cuenta antes de decidir.
  No se empiezan sin su visto bueno.

## 63. La cotización vieja tiene tipo, y Tarifas cotiza igual que el alta

*4 de diciembre de 2026.* Pendientes 1 y 2 del 62.2.

### 63.1 `QuoteOutdatedException`

- **Un tipo propio**, `QuoteOutdatedException`, con `Changes`, una
  combinación de `QuoteChange`: `NightRates`, `LongStay` y `TaxRate`.
- **Hereda de `InvalidOperationException` a propósito.** Las pantallas que ya
  atrapaban esa excepción siguen enseñando el mensaje igual; la que quiera
  recuperarse la atrapa antes, por su tipo.
- **El alta mira las tres cosas antes de negarse** y las nombra todas.
  Antes paraba en la primera: quien recotizaba por la tarifa se encontraba
  después con que también había cambiado el descuento, sin que nadie se lo
  hubiera dicho.
- **El impuesto entra en la comprobación.** No estaba: el impuesto de la
  propiedad se cachea por circuito, así que si alguien lo cambiaba en
  Propiedad desde otra sesión, el alta guardaba sin protestar un impuesto que
  la propiedad ya no cobraba.
- **`BookingService.GetQuoteInputsAsync()`** devuelve reglas, impuesto y
  descuento leídos en ese momento, sin caché, en un `QuoteInputs`. Es el
  método para volver a cotizar, y es el mismo que usa el alta para
  comprobar. De paso vacía la caché de la propiedad del circuito.
- **Fontanería mínima de pantalla**, para que el tipo llegue al modal:
  `CreateOutcome.QuoteChanges` / `IsQuoteOutdated` y la fábrica
  `CreateOutcome.QuoteOutdated(ex)`. Reservaciones y Disponibilidad atrapan la
  excepción tipada antes que la genérica. **El modal no cambia de
  comportamiento**: la recuperación es el bloque 3 de Codex.

### 63.2 Tarifas y el alta, una sola cuenta

`PricingSimulator.Simulate` ya no hace sus propias cuentas de dinero: llama a
`BookingQuoteEngine.Quote`, el motor del alta, con una sobrecarga que recibe
la unidad por nombre y tarifa base, porque Tarifas trabaja con el otro tipo
`Unit`. El simulador se queda con lo que solo él explica: la regla que perdió
cada noche, los mínimos que no se alcanzan y por qué no entró un cupón.

- **El descuento por estancia larga de la propiedad** entra en Tarifas.
- **Extras y cupones salen de la base.** `PricingCatalog` deja de ser una
  lista escrita a mano y pasa a ser un servicio *scoped* que lee
  `core.Addons` (con su tipo de cobro) y `core.PromoCodes`.
- **Cupones: «aplicado» significa lo mismo en las dos pantallas.** Solo se
  aplican los de porcentaje, activos, vigentes y con usos disponibles, igual
  que en `GetCouponsAsync` del alta. Hay dos veredictos nuevos,
  `NotYetValid` y `Exhausted`, cada uno con su aviso: antes, un cupón agotado
  se habría aplicado en Tarifas y el alta lo habría rechazado.
- **El impuesto y el anticipo arrancan con los de la propiedad.** Los
  «Parámetros del motor» siguen dejando cambiarlos solo para simular, y
  «Volver a los de la casa» vuelve a los de la propiedad, no al 16/30 fijo.
- **La línea de descuento** del ticket y del texto para WhatsApp nombra lo
  que entró: «Descuento estancia larga 8 % + AURA10 10 %».

Diferencia que queda **a propósito**: en Tarifas los extras se multiplican
solos según su tipo de cobro, y en el alta la cantidad la pone recepción. Con
la misma cantidad, las dos pantallas dan el mismo importe (la prueba lo
comprueba). Que el modal proponga la cantidad según el tipo de cobro es una
mejora de pantalla, anotada para Codex.

### 63.3 Comprobación

**1425/1425 pruebas** (eran 1409), 0 warnings en una recompilación completa y
comprobación de idioma limpia.

- `BookingCreateSqlTests`: las dos pruebas existentes ahora esperan el tipo y
  su bandera. Hay tres nuevas contra LocalDB: cambio de impuesto, dos
  cambios a la vez informados juntos, y la recuperación completa (negativa,
  recotizar con `GetQuoteInputsAsync`, guardar), que deja una sola reserva y
  con la tarifa nueva.
- `PricingSimulatorTests` (13, puras): el simulador y el motor del alta dan
  el mismo hospedaje, extras, descuento, impuesto y total a 3, 7 y 10 noches;
  estancia larga sin cupón; los seis veredictos de cupón; y la traducción de
  los tres tipos de cobro.

**En el navegador** (localhost:5152, como Gerencia), Tarifas carga los 7
extras activos de `core.Addons`, incluidos los dos que el catálogo de diseño
no tenía, y el 16 % / 30 % de la propiedad. Suite Aura del 14 al 22 de
diciembre (8 noches) con `aura10`: hospedaje $23,520.00, «Descuento estancia
larga 8 % + AURA10 10 %» −$4,233.60, impuesto $3,085.82 y total $22,372.22,
que es la cuenta del motor del alta. Sin errores en la consola ni en el log
del servidor. El alta desde Tarifas no se probó con esas fechas porque la
unidad está ocupada; la igualdad de importes la cubren las pruebas.

### 63.4 Lo que queda

- **Codex, bloque 3:** ya puede empezar. Ver el traspaso.
- **Hoy, del reparto del 62.4:** pendiente 6 (Restaurante a SQL) y pendiente 7
  (los mocks que solo siembran).
- Sigue esperando el visto bueno del usuario: iCal (exportación recortada e
  importación), Offline y catálogo de servicios.

---

## 64. Restaurante en SQL, y fuera del contenedor los mocks que solo siembran

*4 de diciembre de 2026.* Pendientes 6 y 7 del 62.2.

### 64.1 La carta tiene tabla

La migración `RestaurantMenu` crea `restaurant.Dishes` y
`restaurant.DishDietTags`, que eran lo único que faltaba. `Restaurants` y
`RestaurantSchedules` existían desde la migración inicial, pero vacías.

- **`Dishes`:** nombre (120), descripción (500), categoría en snake_case,
  precio `(10,2)` con `CHECK >= 0`, foto opcional y `IsAvailableToday`.
  - Su nombre es único dentro de su restaurante.
  - Tiene filtro global por propiedad y borrado en cascada con su restaurante.
- **`DishDietTags`:** clave compuesta (platillo, etiqueta). Las seis etiquetas
  se guardan en snake_case.
- **`Restaurants`** gana un índice único por (propiedad, nombre), filtrado a
  los no borrados. Sustituye al índice simple por propiedad.
- **La semilla** (`RestaurantSeed` + `DatabaseSeeder.CompleteRestaurantsAsync`)
  siembra 4 restaurantes, 44 platillos y 23 reservas de mesa con fechas
  relativas a hoy.
  - Corre también sobre una base existente, solo si no hay ningún
    restaurante.
  - Las horas se validan contra `SlotPlan`.
  - Kōji, que no abre todos los días, recibe sus reservas en su primer día
    abierto.
  - Algunas reservas de hoy se vinculan a estancias en casa.

### 64.2 Los servicios

`MenuService` y `TableBookingService` sustituyen a `MenuMockService` y a
`TableBookingMockService` con la misma API. Las pantallas solo cambian el
`@inject`. Los dos mocks se borraron.

- **Un contexto por operación**, de la fábrica.
- **Los permisos se comprueban en el servidor.** Leer pide
  `Restaurante · ver`; escribir pide `Restaurante · editar`. Sin permiso, cada
  escritura devuelve el motivo y no toca la base.
- **Bitácora de auditoría** con módulo `restaurant` en cada cambio.
- **Un turno de la pantalla son varias filas de la base**, una por día. Se
  agrupan al leer y se reparten al guardar.
- **Borrar un restaurante es lógico** (`IsDeleted`). Si tiene reservas de
  mesa, se niega y se pide desactivarlo.
- **Las reservas de mesa no tienen `PropertyId`.** Toda lectura se une a
  `Restaurants`, que sí tiene filtro, y la tabla nunca se consulta suelta.
- **El cupo se comprueba en una transacción serializable.** Dos hostess que
  reservan a la vez el último lugar no pasan las dos. El servicio también
  rechaza una hora en que el restaurante no abre y una estancia vinculada de
  otra propiedad.
- **Las reglas puras salen del mock** a `MenuRules` (validación y «(copia
  N)») y a `TableBookingRules` (cupo, ocupación, indicadores, búsqueda). Las
  aplica el servicio y las prueban las pruebas sin base.
- Se quitó el aviso de «maqueta» de las dos pantallas: ya no es cierto.

### 64.3 Atención al huésped pide de la base

Antes, el catálogo del portal y del panel salía de las dos maquetas:
`MenuMockService` para los platillos y `BookingMockService` para los extras.

- **`GuestCareCatalog.BuildAsync`** arma ahora el catálogo con las mismas
  claves de siempre (`dish:`, `addon:` y `assist:`).
- **`PropertyMenuCatalog`** lee los restaurantes y platillos de la base y los
  extras activos de `core.Addons`, con la propiedad explícita.
  - El portal no tiene sesión del personal, así que esa propiedad sale de la
    sesión del portal.
  - Solo lee.
- **No es el pendiente 8.** Sigue siendo una proyección de la carta y los
  extras, no un catálogo propio de servicios.
- `GuestCareMockService` recibe ahora `IMenuCatalog` + `IBookingStore`. Las
  pruebas le pasan `SeedMenuCatalog`, la carta de la semilla en memoria, para
  que lo probado y lo sembrado no se separen.

### 64.4 Mocks fuera del contenedor

`BookingMockService`, `AvailabilityMockService` y `RateRuleMockService` ya no
se registran en `Program.cs`, porque ninguna pantalla los pedía. Siguen como
clases: `DatabaseSeeder` los construye con `new` para generar la semilla y
algunas pruebas los usan como datos.

### 64.5 Comprobación

**1438/1438 pruebas** (eran 1425). La comprobación de idioma no da
resultados. La migración y la semilla están aplicadas a la base de
desarrollo.

- **`RestaurantSqlTests` (9, contra LocalDB):**
  - semilla completa;
  - turno por día que vuelve como uno;
  - nombre repetido;
  - etiquetas y copias numeradas que entran agotadas, con su auditoría;
  - borrado con y sin historial;
  - sin permiso de edición no se escribe;
  - cupo que rechaza y cancelación que libera;
  - hora fuera de turno;
  - catálogo del huésped desde la base (un platillo agotado no aparece).
- **`MenuRulesTests` (4, puras).**
- **Detalle de las pruebas:** `HttpContextAccessor` guarda el contexto en un
  `AsyncLocal`. Si se fija dentro de un método `async`, el que llama no lo
  ve, así que el constructor del servicio en las pruebas tiene que ser
  síncrono.

**En el navegador** (localhost:5152, como Gerencia):

- **Restaurantes y menús** carga los 4 centros y los 44 platillos de SQL.
- **Reservas de mesa** enseña la agenda de hoy con las estancias vinculadas y
  su código. «Sentar» persiste tras recargar y queda en la auditoría.
- **Atención al huésped** ofrece en «Registrar pedido» los platillos de la
  base.
- El log del servidor quedó limpio, salvo un `ObjectDisposedException` que
  provoqué yo: navegué justo después de un clic y cerré el circuito mientras
  recargaba. Repetido sin navegar, no se reproduce.

### 64.6 Lo que queda

- Siguen esperando el visto bueno del usuario: iCal (exportación recortada e
  importación), Offline y catálogo de servicios (pendiente 8).

### 64.7 El QR de la carta funciona

Lo pidió el usuario el mismo día. Antes el modal enseñaba un dibujo, a
propósito: no había carta pública que escanear, y un QR impreso que lleva a un
404 es peor que ninguno. Los PDF de la carta (`/assets/menus/*.pdf`) tampoco
existen en `wwwroot`, así que apuntar ahí habría sido el mismo 404.

- **QRCoder 1.9.0** (NuGet, MIT, sin dependencias nativas) genera el PNG.
  Usa corrección de errores Q (25 %), para que un QR manchado en la mesa siga
  leyéndose.
- **La carta pública, `/menu/{id}`** (`PublicMenuPage` + `PublicMenuReader`):
  - Es anónima, estática (sin circuito ni websocket) y de solo lectura.
  - Solo muestra un restaurante activo y sus platillos disponibles hoy. Un
    restaurante apagado o un id que no existe muestran «Esta carta no está
    disponible».
  - Un precio cero se lee «Incluido en estancia», igual que en el panel.
- **Una puerta anónima nueva.** `RouteAuthorizationTests` y
  `StaffAccessRulesTests` la añaden a sus listas blancas a propósito.
- **El modal:**
  - El QR se arma con la raíz del sitio que se está usando, así que en
    producción apunta al dominio publicado sin configurar nada.
  - Tiene botones «Abrir» y «Descargar PNG» (`qr-carta-brasa-mar.png`).
  - En `localhost` avisa que ese QR solo abre en el equipo de desarrollo. Si
    el restaurante está desactivado, avisa que hoy llevaría a «no
    disponible».
- **Pruebas:** dos nuevas (carta pública contra LocalDB y PNG válido). Pasan
  **1440/1440**.
- **En el navegador:** el modal muestra el QR real de Brasa & Mar. Sin
  sesión, `/menu/…` responde 200 con 13 platillos (14 menos el agotado),
  mientras el panel sigue pidiendo sesión (302).
- Queda: «Ver PDF» y «Actualizar PDF» apuntan a archivos que no existen.
  Subir PDFs de verdad no formaba parte de esto.

---

## 65. Catálogo propio de servicios y PDF de la carta

*4 de diciembre de 2026, tarde.* Pedido del usuario: el pendiente 8 y el que
dejó abierto el 64.7 («Ver PDF» y «Actualizar PDF»). iCal y Offline siguen
sobre mock, sin tocar, mientras el usuario los investiga.

### 65.1 Lista de pendientes entregada al empezar

Se pasó a `frontendhandoff.md` («Pendientes al cierre del 4 de diciembre de
2026 · lista para Codex»):

- **Codex:**
  - los bloques 1, 2 y 3;
  - la cantidad de extras según su tipo de cobro en el alta;
  - ocultar las acciones de edición a quien solo puede ver Restaurante;
  - el diseño de la carta pública y del modal del QR.
- **Backend:** el catálogo de servicios y el PDF, que son este apartado.
- **En espera:** iCal (exportación e importación) y Offline.

### 65.2 Catálogo propio de servicios

Antes, el spa salía de los extras de reserva, y las asistencias de una lista
de cinco escrita en el código. Los extras sembrados incluían «Traslado
aeropuerto» y «Cuna para bebé», que el portal ofrecía bajo «Spa».

- **Tabla `ops.ServiceCatalogItems`** (migración `ServiceCatalogAndMenuPdf`):
  - nombre único por propiedad;
  - categoría spa, asistencia o mantenimiento, con un CHECK que impide
    `food`, porque los alimentos son de la carta;
  - área, precio ≥ 0, descripción, activo y orden.
  - Borrar es físico. Las líneas de pedido copian clave, nombre y precio,
    así que retirar un servicio no reescribe ningún folio.
- **La semilla** (`ServiceCatalogSeed`, por propiedad sin catálogo) trae:
  - 4 servicios de spa de verdad; el masaje de 60 minutos conserva sus 1 200;
  - las 4 asistencias con los nombres de antes;
  - «Falla de luz / agua».
- **`ServiceCatalogService`:** un contexto por operación y auditoría con
  módulo `services`.
  - Verlo pide `Reservaciones · ver`, el mismo permiso que Atención al
    huésped.
  - Cambiarlo pide `Tarifas · editar`, porque son precios y los fija quien
    fija los de los extras.
- **Atención al huésped** arma su catálogo con la carta (`dish:{id}`) más este
  catálogo (`service:{id}`). El portal lo lee con la propiedad explícita
  (`ActiveForAsync`).
  - La proyección vieja (`addon:…`, `assist:…`) queda solo en
    `GuestCareMockService`, que usan las pruebas.
- **Pantalla `/services/catalog`**, en el menú bajo Servicios.
  - Versión funcional: tabla por categoría, formulario, interruptor de
    «se ofrece» y borrado con confirmación.
  - Sin permiso de edición, esconde los botones y lo dice.
  - El pulido es de Codex.

### 65.3 PDF de la carta

La semilla del 64 había escrito rutas `/assets/menus/*.pdf` que nunca
existieron.

- **Tabla `restaurant.RestaurantMenuDocuments`:** un PDF por restaurante,
  guardado en la base como `varbinary`, de hasta 10 MB (CHECK).
  - En la base porque la aplicación no tiene almacén de archivos, y un PDF en
    `wwwroot` no sobrevive a un despliegue ni se respalda.
  - La migración vacía las rutas falsas, y la semilla ya no las escribe.
- **`MenuService.UploadPdfAsync` / `RemovePdfAsync`:**
  - comprueban la firma `%PDF-`, no la extensión;
  - cortan a 10 MB mientras leen;
  - limpian el nombre de descarga;
  - auditan.
  - `MenuPdfUrl` pasa a `/menu/{id}/pdf?v={ticks}`, para que un PDF
    sustituido no salga de la caché.
- **La ficha del restaurante ya no escribe `MenuPdfUrl`.** Si lo hiciera, un
  formulario abierto antes de subir el PDF lo borraría al guardar. Su campo
  de texto se cambió por un aviso de dónde se sube.
- **La ruta `/menu/{id}/pdf`** (`MenuPdfEndpoint`):
  - Sin sesión, sirve solo el de un restaurante activo. Con sesión, también
    el de uno apagado, filtrado por propiedad.
  - Se sirve `inline`, con su nombre y `nosniff`.
- **En pantalla:** «Subir PDF» o «Actualizar PDF» sube el archivo, y la
  papelera lo quita. La carta pública enlaza el PDF si existe.

### 65.4 Comprobación

**1450/1450 pruebas** (eran 1440). Son 0 warnings en una compilación completa,
la comprobación de idioma no da resultados, y la migración y la semilla están
aplicadas a la base de desarrollo.

- **`ServiceCatalogSqlTests` (5):**
  - semilla;
  - alta ofrecida y apagado con su auditoría;
  - nombre repetido, alimento y precio negativo;
  - cambio de precio y borrado;
  - sin `Tarifas · editar` no se escribe.
- **`RestaurantSqlTests` (+3):**
  - el PDF se sirve y sobrevive a guardar la ficha;
  - un archivo que no es PDF o pasa de 10 MB se rechaza;
  - el PDF de un restaurante apagado solo lo ve el personal, y quitarlo lo
    borra.
- La prueba del catálogo del huésped ahora exige claves `service:`.
- **`MenuRulesTests` (+2):** firma PDF y nombre de descarga, que también
  limpia rutas con `\` en Linux.

**En el navegador** (localhost:5152):

- El catálogo carga 9 servicios en tres grupos, y el Facial queda en $990
  tras editarlo.
- En «Registrar pedido», la pestaña de spa ofrece los 4 servicios nuevos con
  ese precio.
- **PDF:** se subió uno de prueba a Brasa & Mar.
  - Aviso de publicado, indicador en 1/4 y botones «Ver PDF» y «Actualizar
    PDF».
  - Sin sesión, `/menu/…/pdf` devolvió el mismo archivo, con
    `application/pdf` e `inline`.
  - La carta pública lo enlaza, y un restaurante sin PDF da 404.
  - Después se quitó con la papelera, para no dejar una carta falsa.
- Sin errores en el log del servidor.

### 65.5 Lo que queda

- **Codex:** pulir `/services/catalog` y los controles del PDF.
  - La papelera del PDF hoy no pide confirmación.
  - Ver el traspaso.
- **En espera del usuario:** iCal (exportación recortada e importación) y
  Offline.

### 65.6 Cierre del 4 de diciembre de 2026

- **Subido a `develop`:** `0a9808b` (apartado 63), `290383e` (64) y
  `7c8bbe6` (65). `main` no se tocó. `debug.log` sigue fuera del repositorio
  a propósito: es anterior a la sesión.
- **Traspaso a Codex:** `frontendhandoff.md` termina con «Mejoras visuales
  pendientes · lista única», una lista de verificación por pantalla. Junta
  los bloques 1 a 3, el perfil de solo ver en Restaurante y en Mesas, los
  controles del PDF (con la confirmación al quitarlo), el modal del QR, la
  carta pública y el catálogo de servicios.
- **Backend:** no queda nada pendiente fuera de lo que está en espera.
- **En espera de indicaciones del usuario:** iCal (exportación recortada e
  importación) y Offline. Siguen sobre mock y no se tocan hasta que el
  usuario diga.

---

## 66. Sincronización iCal de verdad: exportación completa e importación real

*4 de diciembre de 2026, noche.* El usuario dio paso a iCal (pendientes 3 y 4
del 62.2). Offline sigue sobre mock, sin tocar.

### 66.1 Lo que se encontró

- **La ruta de exportación no existía.** La pantalla publicaba
  `/api/ical/{unidad}/{token}.ics` para pegar en la OTA, pero `Program.cs` no
  la mapeaba: la OTA recibía un 404 y no veía ninguna fecha ocupada. El
  recorte de 6 reservas y 2 bloqueos solo afectaba a la vista previa.
- **«Probar enlace» y «Sincronizar» eran simulados.** Decidían por la
  dirección, y además exigían que acabara en `.ics`. El enlace real de
  Booking.com (`…/v1/export?t=…`) no acaba así, así que se habría rechazado.
- **Los feeds sembrados guardaban resultados inventados** («4 eventos») sin
  un solo bloqueo detrás.

### 66.2 Exportación

- **`GET /api/ical/{unitId}/{token}.ics`**, anónima y protegida por el token
  de la unidad. Un token equivocado da 404.
  - Cabeceras: `text/calendar; charset=utf-8`, `no-cache` y `nosniff`.
- **Lleva todas las noches ocupadas desde hoy:**
  - toda reserva no cancelada;
  - todo bloqueo con `ExportToIcal`, incluidos los que vienen de otra OTA,
    para que lo vendido en Airbnb bloquee Booking.
- **Sin datos del huésped:** el resumen dice «Reservado» y el UID usa el id,
  no el folio.
- **`IcalCalendar.Write` cumple el RFC 5545:** CRLF, `DTSTAMP`, texto
  escapado, líneas plegadas a 75 octetos sin partir un carácter UTF-8,
  `VALUE=DATE` y `DTEND` exclusivo.
- **La vista previa sale del mismo armado:** enseña exactamente lo que
  recibe la OTA.

### 66.3 Importación

- **Descarga real** con el `HttpClient` «ical»:
  - la misma barrera de los webhooks (`WebhookSender.ConnectPublicOnlyAsync`):
    solo IPs públicas, comprobadas al abrir el socket;
  - hasta 3 redirecciones, cada una pasa otra vez por la barrera;
  - 20 s de espera como máximo y 5 MB como tope.
- **Lectura con Ical.Net 5.2.4** (`IcalCalendar.Parse`). Descarta:
  - lo cancelado y lo transparente;
  - nuestros propios eventos devueltos por la OTA (UID `@aurastay`);
  - lo ya pasado y lo que empieza a más de 730 días.
  - Un evento sin UID recibe uno estable sacado de sus fechas: Ical.Net le
    inventaba uno al azar, y cada vuelta habría borrado y recreado el
    bloqueo. Lo destapó una prueba.
- **Bloqueos `ExternalIcal`** en `core.ManualBlocks`, con `IcalFeedId` y
  `ExternalUid` (migración `IcalImportedBlocks`). Cada vuelta deja
  exactamente lo que declara la OTA:
  - lo igual se queda;
  - lo movido o desaparecido se borra;
  - lo nuevo entra.
  - Lo ya terminado no se toca, porque es historia de ocupación.
  - CHECK: un bloqueo con feed es siempre `external_ical`.
- **Un fallo no libera fechas.** Si la OTA no contesta, quedan los bloqueos
  de la última vuelta buena y el feed pasa a «Error» con el motivo real:
  401, sin conexión, no es un calendario, destino no permitido…
- **Sobreventa visible.** Lo que choca con una reserva propia se bloquea
  igual y se avisa con el folio, en el aviso de la pantalla y en amarillo
  en la fila.
- **Al borrar un feed o cambiar su enlace o unidad,** sus bloqueos futuros
  se borran y los pasados quedan sin feed.
- **«Probar enlace»** descarga y lee sin guardar nada.
- **El KPI «Bloqueos externos»** cuenta los bloqueos reales de la base.
- **`IcalAutoSyncService`** sincroniza solo, cada 15 minutos, los feeds
  encendidos de todas las propiedades.
  - Se apaga con `Ical:AutoSync = false`, que viene así en
    `appsettings.Development.json`: la semilla apunta a calendarios
    inventados.
- **La migración vacía el estado simulado** de los feeds, que quedan
  «pendiente» hasta su primera vuelta real.

### 66.4 Comprobación

**1472/1472 pruebas.** Las 12 nuevas son de iCal. Son 0 warnings en una
compilación completa, la comprobación de idioma no da resultados y la
migración está aplicada a la base de desarrollo.

- **`IcalCalendarTests` (6, puras):**
  - formato RFC;
  - plegado con acentos que se vuelve a leer entero;
  - lo nuestro devuelto se ignora;
  - un feed típico (cancelado, pasado, con huso, sin fin, sin UID);
  - algo que no es calendario;
  - reglas de la dirección.
- **`IcalSyncSqlTests` (6, LocalDB, con una OTA falsa):**
  - importar y volver a sincronizar reemplaza;
  - un fallo conserva los bloqueos;
  - un choque con reserva propia se avisa;
  - la exportación lleva 8 reservas y 3 bloqueos, sin cancelados ni
    internos ni folios, y un token malo da `null`;
  - borrar el feed suelta sus bloqueos;
  - `https://127.0.0.1` da «Destino no permitido» sin conectar.

**En el navegador** (localhost:5152):

- **Exportación:** la ruta devolvió 10 eventos para Cabaña Coral, los mismos
  10 que hay en la base. Con token malo, 404.
- **«Probar enlace»** contra el calendario público de festivos de Google
  descargó de verdad 221 eventos. Todos son `TRANSP:TRANSPARENT`, así que el
  resultado correcto es «sin fechas ocupadas». No se guardó.
- **«Sincronizar todo»** sobre la semilla dio los errores reales:
  - Booking respondió 401, porque los tokens son inventados;
  - los hosts inexistentes dieron «No se pudo conectar»;
  - el feed pausado se saltó.
- Sin errores en el log del servidor.

### 66.5 Lo que queda

- **Offline** sigue sobre mock, en espera del usuario.
- ~~**Aviso al centro de notificaciones.**~~ Hecho en el 66.6. La razón que
  se dio aquí para no hacerlo era falsa: `PublishAsync` con la propiedad
  explícita ya funcionaba sin sesión (es la que usa el portal del huésped).
- **Semilla de feeds.** Sus direcciones son inventadas y en desarrollo darán
  siempre error. Para probar con una OTA real, se edita el feed con el
  enlace que da la extranet.
- **Codex:** el aviso amarillo de sobreventa en la fila es funcional y
  mínimo. Ver el traspaso.

### 66.6 Avisos de iCal al centro de notificaciones

A petición del usuario. Offline sigue sobre mock.

- **`IcalAlerts`** (detrás de `IIcalAlerts`) publica por
  `NotificationCenterService.PublishAsync` con la propiedad explícita. Por
  eso funciona igual desde el botón que desde el trabajo en segundo plano,
  que no tiene sesión.
- **Avisa de cambios, no de estados** (`IcalFeedSync.AlertAsync`):
  - **pasó a error** → `ical.sync_error`, una vez; mientras siga fallando, no
    vuelve a avisar;
  - **choque nuevo con una reserva propia** → `ical.sync_error` con el título
    «Posible sobreventa · {unidad}» y los folios; el mismo choque en la
    siguiente vuelta no avisa;
  - **volvió a funcionar, o funcionó por primera vez** →
    `ical.sync_completed`, que la propiedad trae apagado por defecto.
- **El texto lleva el motivo real** y dice qué implica: «…lo que venda
  Booking para Suite Aura no se bloquea aquí». La referencia es
  `ICAL-xxxxxx` y el registro relacionado es el feed.
- **Un aviso que falla no rompe la sincronización:** se deja en el log.
- **Arreglo:** el catálogo mandaba «Ir al registro» de los dos eventos iCal a
  `/ical-sync`, que no existe. Ahora va a `/hospitality/ical-sync`.

**Rutas del resto del catálogo, corregidas después:** otros 7 eventos
apuntaban a rutas que no existen. Ahora van a las páginas reales:

- `/bookings` → `/hospitality/bookings` (3 eventos);
- `/payments` → `/hospitality/payments` (2);
- `/units` → `/hospitality/units` (1);
- `/table-bookings` → `/restaurant/table-bookings` (1).

La prueba `Every_event_destination_is_an_existing_page` compara cada
destino con los `@page` reales, así que una ruta inventada ya no pasa.

**Comprobación:**

- **1476/1476 pruebas**, con 3 nuevas en `IcalSyncSqlTests`:
  - un feed caído avisa una vez y otra al recuperarse;
  - una sobreventa avisa una vez mientras siga igual;
  - el aviso real llega a `notify.Notifications` de la propiedad, sin sesión.
- 0 warnings y la comprobación de idioma sin resultados.
- **En el navegador:** se puso «Suite Aura · Booking» en pendiente en la base
  de desarrollo y se sincronizó.
  - En Notificaciones apareció «No se pudo sincronizar Booking · Suite Aura»,
    crítica, con el 401 y la referencia `ICAL-C65807`.
  - «Ir al registro» abrió `/hospitality/ical-sync`.

---

## 67. Plan de Offline: AuraStay en sitio con relevo en la nube

*4 de diciembre de 2026, noche.* Solo conversación y plan, sin código.

**El caso:** Zacatlán, unas cabañas donde casi no llega internet. Blazor
Server necesita **red** hasta el servidor, no **internet**. Si el servidor
está en la propiedad, recepción, cabañas y personal trabajan por el wifi
local aunque no haya internet.

**La propuesta, del usuario y afinada aquí:**

- **AuraStay como ejecutable en sitio.** Un `.exe` autocontenido como
  servicio de Windows, con SQL Server Express. Es la fuente de verdad.
- **Un relevo en la nube:**
  - sirve los `.ics` de exportación a las OTAs, porque la red celular no da
    IP pública;
  - guarda una copia de solo lectura y una bandeja de órdenes;
  - guarda los respaldos.
- **Una PWA para el dueño:** lee del relevo, y lo que manda son órdenes que
  el ejecutable aplica con las mismas reglas de recepción.
- **La regla:** nunca dos bases editables de lo mismo.

**Dónde está:** en `offline-plan.local.md`, en la raíz. No se sube a
propósito (`*.local.md`). Ahí están:

- la arquitectura y el equipo para el sitio;
- el consumo de datos;
- cuatro fases con su criterio de «listo»;
- qué pasa con la pantalla Offline actual;
- ocho decisiones pendientes.

Al lado está `ical-guide.local.md`, la guía de iCal para el usuario.

**Estado:** Offline sigue en mock. No se empieza nada hasta que el usuario
responda las decisiones del apartado 8 del plan.

---

## 68. Continuidad operativa: solo lo que se garantiza

*5 de diciembre de 2026.* A petición del usuario, tras revisar el plan de
Offline.

### 68.1 Lo que se decidió antes de tocar código

- **El plan deja de ser de una propiedad concreta.** Es para cualquier
  negocio de cabañas, o con red local, con internet débil. El equipo lo
  compra el cliente; a nosotros nos toca recomendarlo.
- **Blazor se queda.** El usuario planteó WPF porque «Blazor y MAUI
  necesitan nube». No es así: necesitan un **servidor**, que puede estar en
  la propiedad. WPF también lo necesita en cuanto hay más de un puesto, y
  ninguno de los dos evita el relevo para OTAs y dueño. WPF solo para
  recepción queda como opción si la prueba en sitio lo pide.
- **Se investigó cómo operan de verdad** las cabañas y el huésped. Está en
  los apartados 11 y 12 de `offline-plan.local.md`, con fuentes. Ninguna
  fuente cuenta qué vive el huésped cuando cae el internet a mitad de la
  estancia: ahí es donde AuraStay en sitio puede diferenciarse.
- **La pantalla `/configuration/offline` se queda**, se llama
  **«Continuidad operativa»** y enseña **solo lo que se puede garantizar**
  a cualquier cliente. Se llegó ahí en tres pasos:
  1. Primero, real arriba y simulado abajo. El usuario notó que perdía el
     hilo del offline.
  2. Después, tres pestañas por momentos del corte: antes, durante y al
     volver. Al revisar «Durante» salieron once errores en lo simulado
     (dominio `.local`, rutas `/u/` y `/r/` que no existen, «túnel» sin
     decidir, una extensión de recepción inventada…). Están en el apartado
     6 del plan. El usuario preguntó entonces cómo se probaría cada modo:
     la respuesta es que hoy no se puede, porque la app solo escucha en
     `localhost` y sin HTTPS no hay sesión en la red local.
  3. Decisión del usuario: **quedarse con lo que sí se garantiza**, el
     respaldo antes del corte y la puesta al día después, con otro nombre,
     y **borrar lo simulado**, pantalla y código.

### 68.2 Lo que se hizo

- **Nombre:** «Continuidad operativa» en el menú, el título y la ruta de
  navegación. La URL no cambia.
- **Estructura:** dos secciones lado a lado, sin pestañas.
  - **1 · Respaldo del día:** antes de que se vaya el internet. La hoja
    del día y el padrón.
  - **2 · Puesta al día:** cuando vuelve. La salud de los calendarios de
    las OTAs.
- **Las dos piezas:**
  - **Hoja del día:** abre en un diálogo la **misma** hoja de Reportes
    (`ReportingService.DaySheetAsync` y `DailySheetTab`), con su fecha y su
    botón de imprimir. No se escribió una segunda: dos hojas armadas por
    separado acabarían diciendo cosas distintas.
  - **Padrón de reservas activas (CSV):** `ContinuityService.ActiveBookingsAsync`.
    Trae lo que está en casa y lo que va a llegar, con teléfono y lada,
    saldo y hora de entrada y salida (la de la reserva o la de la casa).
    Fuera lo cancelado y lo cerrado. Una reserva de iCal sin huésped dice
    de qué OTA vino. El CSV va con punto y coma y decimales invariantes,
    como el de Pagos, y antepone un apóstrofo a lo que Excel tomaría por
    fórmula.
  - **Calendarios de las OTAs:** cuántos están al día, con error, sin
    sincronizar o en pausa, los problemas con su motivo real y desde
    cuándo se puede fiar uno de lo importado. Es la sincronización **más
    antigua** entre los feeds sanos. Los que fallan no cuentan, porque
    `LastSyncedAtUtc` se sella en cada intento, bueno o malo.
- **Permisos:** la pantalla la abre quien tiene Dispositivos, pero la hoja
  y el padrón llevan nombres y teléfonos. Solo aparecen con permiso de ver
  Reservaciones. El enlace a iCal, con permiso de iCal.
- **Lo simulado, borrado:** `OfflineMockService`, `OfflineViews.cs`, los
  componentes `OfflineKpi`, `NetworkTopology`, `OperationSettings`,
  `GuestContinuity`, `LocalStorage` y `SyncQueue`, sus 19 pruebas
  (`OfflineTests.cs`) y su CSS (queda solo `.offline-toast`). Nada más los
  usaba. Siguen en el historial de git, y el plan describe en qué se
  convierten con datos reales.

### 68.3 Comprobación

- **1475/1475 pruebas.** Eran 1494: se fueron las 19 del mock borrado.
  Las nuevas, en `ContinuityTests.cs`:
  - `ContinuitySqlTests` (3, LocalDB, con «hoy» a ocho años para no chocar
    con la semilla): el padrón solo trae estancias vivas; la fila lleva
    teléfono, saldo y horas de la casa, y la reserva de Airbnb dice de
    dónde vino; un feed caído sale con su motivo.
  - `ContinuityTests` (puras): el CSV, el escape de separadores y
    fórmulas, la cuenta de calendarios y la situación de cada fecha.
  - Una prueba falló solo en la corrida completa: un feed por unidad y
    plataforma es único, y otra prueba había usado la pareja. Ahora busca
    una libre.
- 0 warnings. Se arregló de paso un CS8602 que ya estaba en
  `IcalCalendarTests`. La comprobación de idioma no da resultados.
- **En el navegador** (localhost:5152): la tarjeta de calendarios marcó
  5 con error y 1 en pausa, con los mismos motivos que la pantalla iCal
  (la semilla apunta a enlaces inventados). La hoja de hoy salió con 1
  llegada, 0 salidas y 7 en casa. Sin errores en la consola ni en el log.
  No se probaron la impresión ni la descarga del CSV desde el navegador.
- **Incidente:** un `dotnet build --no-incremental -t:Compile` con la app
  levantada intentó limpiar `bin/` y borró `deps.json` y `runtimeconfig.json`.
  Se resolvió deteniendo la app y compilando. Con la app levantada, solo
  `-t:Compile` y nunca `--no-incremental`.

### 68.4 Lo que queda

- **La pantalla se retiró después**, en el apartado 69.
- **Placas simuladas de Dispositivos:** `HardwareMockService` sigue
  apuntando a `/u/...` y `/r/...`, rutas que no existen (son `/guest/...`
  y `/menu/...`).
- **Modo en sitio:** sin pantalla. Para probarlo en casa hace falta antes
  que la app escuche en la red local y una solución de HTTPS para la
  prueba (`mkcert` o un ajuste solo de desarrollo), sin decidir.
- **Paquete de llegada y pestaña de información del portal** (apartado
  12.4 del plan): propuestos, sin empezar.

---

## 69. Se retira el modo offline · dos ambientes, dev y UAT

*5 de diciembre de 2026, tarde.* A petición del usuario.

### 69.1 Lo que se decidió

- **La pantalla de modo offline se va.** Reducida a lo que se puede
  garantizar, «ya perdió la esencia: solo es una página informativa». La
  investigación lo explica: **ningún sistema es 100 % offline**. Seis PMS en
  sitio mantienen la operación interna sin internet; los de nube, nada; y
  ninguno cubre al huésped. Eso es lo que AuraStay quiere ofrecer, y no
  existe todavía.
- **El offline se rehará como solución nueva, con propósito, después de un
  análisis.** El usuario quiere ofrecer el modelo híbrido: el cliente que no
  quiere mensualidad pero sí el sistema. Nada de eso se empezó en esta
  sesión.
- **Dos ambientes, dev y UAT.** No hay QA: UAT es el preproductivo, aislado,
  en el mismo SQL Server pero con su propia base, **limpia**. Entre ambientes
  la única configuración que cambia es la base de datos.

### 69.2 Lo que se hizo

- **Retirada:** la carpeta `Features/Configuration/Offline` entera, su
  entrada del menú y su CSS.
  - El **padrón de reservas activas en CSV** se quedó: es el botón «Padrón
    (CSV)» de Reservas, con el mismo código (`ActiveBookingsExport`, en la
    slice de Bookings) y sus pruebas en `tests/.../Bookings`.
  - La **tarjeta de salud de los calendarios** no se reubicó: la pantalla
    iCal ya dice lo mismo (indicadores, aviso de fechas sin bloquear, error
    de cada feed). Habría sido duplicarla.
  - La hoja del día sigue donde estaba, en Reportes.
- **Ambiente UAT:**
  - `appsettings.UAT.json` solo con la cadena de conexión (`AuraStay_UAT`).
  - Perfiles `uat` (http://localhost:5162) y `uat-https` (7211).
  - Lo demás es lo de producción: iCal automático, sin SQL en el log (la
    regla pasó a `appsettings.json`; desarrollo sigue pidiéndolo) y página
    de error amigable.
  - **Aislamiento en el mismo navegador:** las cookies de localhost no
    distinguen el puerto, así que UAT lleva sufijo en la cookie de sesión
    (`AuraStay.Auth-UAT`), en el nombre de la app de Data Protection (que
    nombra también la cookie antifalsificación) y en la carpeta de claves
    (`App_Data/keys-UAT`). Lo decide el ambiente en `Program.cs`, no un
    ajuste. Desarrollo y producción no cambian: nadie pierde la sesión ni
    el PIN.
  - `UseStaticWebAssets()`: fuera de Development, `dotnet run` no servía
    `_framework/blazor.web.js` ni el CSS aislado (fallaban con
    `FileNotFoundException` y la página de error redirigía al login). En una
    app publicada no hace nada.
- **`--setup "<negocio>" <correo> <contraseña>`**
  (`Common/Persistence/Setup/InstallationSetup.cs`): lo contrario de
  `--seed`.
  - Migra y crea solo lo imprescindible: la propiedad con sus valores por
    omisión, los módulos, el rol Administrador protegido, su cuenta y el
    usuario de sistema.
  - El usuario de sistema lleva el id fijo de `SeedIds.SystemUser`, porque
    la importación iCal firma con él sus bloqueos.
  - La contraseña la fija `AuthService.SetPasswordAsync`, con la política de
    siempre.
  - Si la base ya tiene una propiedad, no toca nada.
  - Sirve igual para UAT que para una instalación real.
- **De paso:** `herramientaDeConsola` pasó a `consoleTool` en `Program.cs`
  (identificadores en inglés).

### 69.3 Comprobación

- **1483/1483 pruebas.** Eran 1494 al empezar la sesión:
  - salen 19 del mock de offline y 3 de la tarjeta de calendarios;
  - entran 11 de `--setup` (`InstallationSetupTests.cs`). Las de SQL usan
    una base nueva y vacía solo para ellas: base vacía → solo lo mínimo;
    segunda vez → no cambia nada. Las puras cubren el nombre corto y el
    rechazo de datos malos antes de tocar la base.
- 0 warnings. La comprobación de idioma no da resultados.
- **`AuraStay_UAT` creada de verdad con `--setup`:** 1 propiedad, 2 usuarios
  (el administrador con contraseña y el de sistema inactivo), 1 rol, 0
  unidades, 0 reservas y las 22 migraciones.
- **Navegador:** dev (5152) y UAT (5162) corriendo a la vez. El login de UAT
  carga con estilos y sin errores en la consola. Dev conservó su sesión
  después de abrir UAT, y Reservas muestra el botón del padrón.
- **No probado:** iniciar sesión en UAT desde el navegador (la contraseña
  está en `acceso-desarrollo.local.md` y no se leyó en la sesión) y la
  descarga del CSV.

### 69.4 Lo que queda

- **El análisis del nuevo offline** antes de escribir código: el modelo
  híbrido, la licencia sin mensualidad y qué cuesta mantener el relevo en la
  nube que necesitan las OTAs.
- Las rutas `/u/` y `/r/` de las placas simuladas de Dispositivos (68.4).

## 70. La marca del negocio: su logo y su color · backend

*5 de diciembre de 2026.*

### 70.1 Por qué

Apariencia se había planteado como las preferencias de la plantilla en cada
navegador. Lo que pide un negocio es otra cosa: **su logo y sus colores en el
sistema**, los mismos para todo su equipo. Es de la propiedad y vive en la
base. El modo claro u oscuro sigue siendo de cada equipo.

Encaja con la venta con licencia (apartado 69 y sección 13 del plan): un
cliente que compra el sistema quiere verlo como suyo.

### 70.2 Qué se hizo

- **Base** (migración `AddPropertyBranding`, aplicada en dev y en UAT):
  - `core.Properties.BrandColor char(7)`, nulo = el teal de AuraStay. Un
    check con intercalación binaria solo deja pasar `#RRGGBB` en mayúsculas.
  - `core.PropertyLogos`, con un logo por forma: `wide` (menú abierto y
    cabecera) y `square` (menú contraído). Imagen en `varbinary(max)`, como
    el PDF de la carta, porque en una instalación en el negocio la base es lo
    único que se respalda. Checks de tamaño (≤ 1 MB) y de tipo.
- **`Features/Configuration/Appearance/`**:
  - `BrandRules` (puro): normaliza el color, lo pasa al formato de
    `--primary-rgb`, mide el contraste WCAG contra blanco, sugiere un tono más
    oscuro que sí se lea y detecta PNG/JPEG/WebP por la firma.
  - `BrandingService`: lee la marca y guarda el color y los logos.
    - Pide el permiso de la ficha de Propiedad (*Unidades · editar*).
    - Deja cada cambio en la bitácora e invalida la caché.
    - Lee el archivo con tope en vez de fiarse del tamaño que declara el
      navegador.
  - `BrandingCache` (singleton, 5 minutos): lo que necesita cada página.
    - Si la base falla, devuelve la marca de AuraStay en lugar de romper la
      página.
  - `BrandingEndpoint`: `/branding/{propiedad}/logo/{wide|square}`.
    - Sin sesión, porque lo ven el huésped y la carta del QR.
    - Solo para propiedades activas.
    - Con `nosniff` y caché pública de un día; el `?v=` de la hora de subida
      evita que se quede el logo viejo.
- **`App.razor`** pinta el color del negocio en el `<html>` desde el
  servidor, así no hay parpadeo del teal.
- **`StateService.retrieveFromLocalStorage`** ya no restaura el primario que
  guardaba el panel de Vyzor: pisaba el del negocio y, vacío, lo borraba.

### 70.3 Decisiones

- **Un color poco legible se guarda igual.** Es la marca del negocio. La
  pantalla avisa y ofrece la sugerencia, pero no le impide al negocio usar su
  color.
- **SVG no.** Es texto y puede llevar código. Un PNG o WebP con fondo
  transparente cubre el caso.
- **Solo el primario.** Toda la plantilla deriva de `--primary-rgb`. El
  secundario coral queda como está hasta que alguien lo pida.

### 70.4 Comprobación

- **1508/1508 pruebas** (25 nuevas):
  - `BrandRulesTests`: formato, rechazo de todo lo que no sea hexadecimal
    (incluido un intento de colar CSS), contraste, sugerencia y firmas.
  - `BrandingSqlTests`, cada una con su propiedad desechable: guardar y
    volver al de AuraStay con bitácora; color malo rechazado y poco legible
    aceptado; sin permiso no cambia nada; subir, sustituir y quitar el logo;
    SVG, vacío y más de 1 MB rechazados; la ruta pública (propiedad dada de
    baja y forma desconocida → nada); la instantánea de la caché; y la caché
    que no puede leer devuelve la marca de AuraStay.
- 0 warnings. La comprobación de idioma no da resultados.
- La base de dev rechaza un color en minúsculas.
- Con la app en dev, la ruta del logo devuelve `image/png`, la caché y
  `nosniff`. Una forma sin logo y una forma inventada dan 404. El logo de
  prueba se borró después.
- **No probado en navegador:** el color pintado en una página con sesión. La
  pantalla todavía no existe; queda para cuando Codex la entregue.

### 70.5 Lo que queda

- **La pantalla, para Codex:** la tarea de `frontendhandoff.md` se reescribió
  para la marca del negocio. Incluye la pantalla, el logo en el menú y la
  cabecera, y quitar el `<Switcher />`.
- El login sigue con la marca de AuraStay: sin sesión no se sabe de qué
  propiedad es. En una instalación de una sola propiedad podría usar la suya;
  se decide con el análisis del modelo híbrido.

## 71. Centro de Marca V1 (Codex) y pendientes para el 6 de diciembre

*5 de diciembre de 2026, cierre del día.*

### 71.1 Lo que entregó Codex

- **`f6c9a74`, la primera conexión** sobre el backend del apartado 70:
  - la pantalla `/configuration/appearance` con `BrandLogoCard`;
  - el logo del negocio en `NavMenu` y `MainHeader`, con el SVG de AuraStay
    de respaldo;
  - marca en el portal del huésped y en la carta del QR;
  - el `<Switcher />` fuera de los dos layouts y la entrada «Apariencia» en
    el menú.
- **`d0f3ec2`, el Centro de Marca V1**, pedido por el usuario:
  - seis presets de color, y radio y tipografía acotados (sin CSS libre ni
    fuentes externas);
  - cuatro vistas previas por canal en `BrandChannelPreview`: panel,
    portal, login y ticket de 58/80 mm;
  - el kit de logos con arrastrar y soltar, muestra de favicon y versión
    monocromática;
  - puntos de contacto editables para login, portal y ticket.
- **Lo que de verdad se guarda en SQL sigue siendo solo el color y los dos
  logos.** Los ajustes nuevos viven en `BrandStudioDraft`, en memoria de la
  vista, como pidió el usuario: una recarga los reinicia, y
  `SaveTouchpoints()` solo confirma. La pantalla lo dice.
- **`113e49c`:** Codex documentó en `frontendhandoff.md` («Entrega para
  Claude · mañana, 6 de diciembre») el inventario exacto del borrador y lo
  que me toca.

### 71.2 Comprobación al recibirlo

- **1516/1516 pruebas** (8 nuevas de Codex en `AppearanceFrontendTests`),
  compilación sin warnings, comprobación de idioma sin resultados.
- Las tres entregas estaban solo en local; se suben con este apartado.

### 71.3 Pendientes para el 6 de diciembre

Antes de empezar, revisar `staydatabase.md`: el nombre comercial, la dirección
y el teléfono del ticket pueden estar ya en Propiedad.

1. **Persistir los ajustes del borrador**, por propiedad:
   - **Qué entra:** estilo (radio 2/8/14, tipografía `modern` · `editorial`
     · `geometric`), login (portada, titular 120, subtítulo 180, firma),
     portal (bienvenida 220, burbuja neutra, directorio), ticket (nombre 80,
     contacto 140, pie 240, logo) y monocromático (automático o PNG propio).
   - **Cómo, como el color y los logos:** con *Unidades · editar*, validación
     en el servidor, bitácora e invalidación de la caché.
   - **Portadas:** las preinstaladas por clave permitida; la propia en la
     base, como los logos. Nunca URL de datos ni rutas arbitrarias.
   - **Sin romper lo que ya hay:** ningún guardado parcial que borre el color
     o los logos.
   - **Acordar el contrato con Codex antes de que cambie los bindings.**
2. **El ancho del ticket (58/80 mm):** decidir si es de la propiedad, del
   equipo o de la impresora antes de guardarlo.
3. **Canales reales:**
   - portal: bienvenida, burbuja y directorio, sin tocar PIN, pedidos ni
     chat;
   - tickets: localizar los generadores reales de servicios, pagos y caja, y
     aplicar encabezado, pie, logo y ancho sin mover importes, folios ni
     datos fiscales.
4. **Login sin sesión:** sigue con AuraStay hasta decidir cómo se identifica
   la propiedad, por instalación o por dirección. Nunca con «la última
   propiedad vista» ni con la marca de una cambiando todos los logins.
5. **Monocromático:** hoy es un filtro CSS en la muestra. Si la impresión
   necesita un archivo real, definir cómo se genera y cómo se invalida al
   cambiar el logo.
6. **Radio, tipografía y favicon:** definir en qué canales se aplican. El
   favicon del navegador todavía no se personaliza.
7. **Ruta en castellano:** Codex añadió `/configuracion/apariencia` como
   alias. `CLAUDE.md` pide las rutas en inglés: hay que retirarlo o
   justificarlo con el usuario.
8. **Recorridos que nadie ha hecho:** UAT y una cuenta de solo lectura en la
   pantalla de Apariencia.

9. **El logo del negocio dentro del QR de las etiquetas impresas.**
   *Corregido en 71.5: no es un logo en el encabezado de la etiqueta.* Es el
   QR con el logo en el centro y el patrón alrededor.
   - **Objetos perdidos** (`Luggage/LostProperty/PropertyLabel.razor`) y
     **guardaequipaje** (`Luggage/Storage/TicketModal.razor`), las dos
     térmicas de 58/80 mm.
   - Comprobarlo impreso en 58 y 80 mm: sin recortes, con el folio legible y
     el QR escaneando con el logo puesto.
10. **La personalización de los QR:**
    - **Dónde se generan hoy:** la carta del restaurante (`MenuQr`, en
      `Restaurant/Menus/Services/PublicMenu.cs`, PNG con QRCoder), las placas
      de Dispositivos (`Devices/Registry/Services/HardwareService.cs`) y las
      etiquetas de objetos perdidos y guardaequipaje (punto 9).
    - **Qué se personaliza:** el color de los módulos con el del negocio, el
      logo en el centro y un marco con el nombre o una llamada a la acción.
    - **Lo que no se negocia: que escanee.**
      - Con logo encima, corrección de errores alta (nivel H, hasta 30 %) y un
        logo que no tape más de lo que esa corrección recupera.
      - Contraste mínimo entre módulos y fondo, módulos siempre más oscuros
        que el fondo y margen de silencio de cuatro módulos.
      - Un color de marca claro se oscurece, como en `ReadableShade`, o se
        vuelve al negro.
      - Probarlo con lectores reales (cámara de Android y de iPhone), en
        pantalla e impreso en térmica.
    - **Térmica:** sin color. Ahí el QR va en negro y, si lleva logo, en su
      versión monocromática.
    - **Una sola pieza:** una sola función que arme el QR con la marca para
      todos los canales, en lugar de una por pantalla.
    - **Ver con el usuario** si la personalización es por negocio (en
      Apariencia) o por canal, y si las placas NFC impresas entran.

**Offline no se retoma** en este encargo: se rehará después del análisis
del usuario.

### 71.4 Decisión del usuario: todo es personalizable

> «Todo debe de ser personalizado.» Lo que involucra backend lo hace Claude;
> lo que no, se delega a Codex en `frontendhandoff.md`.

Con eso quedan contestadas las preguntas abiertas de 71.3:

- **Todos los ajustes del Centro de Marca se guardan por negocio:** ninguno
  se queda en memoria de la vista.
- **El ancho del ticket es del negocio**, 80 mm por omisión. Si más adelante
  una impresora concreta necesita otro, se resuelve en Dispositivos.
- **Los QR se personalizan por negocio en Apariencia**, y aplican en todos
  los canales: carta, placas QR/NFC, objetos perdidos y guardaequipaje.

**Hallazgo al revisar los QR para repartirlos:**

- `Luggage/LostProperty/Models/PropertyQr.cs` es un QR real, pero hecho a mano
  en versión 1 con corrección L (7 %). No admite logo encima sin dejar de
  escanear.
- `Luggage/Storage/TicketModal.razor` **no dibuja un QR**: es un patrón
  aleatorio sembrado con el folio. Al escanearlo no se lee nada. Hay que
  sustituirlo.

**Reparto.**

| # | Pendiente | Quién | Por qué |
|---|---|---|---|
| 1 | Guardar todos los ajustes del borrador, portada y PNG monocromático incluidos | **Claude** | Columnas, tabla, migración, validación y permisos |
| 2 | Ancho del ticket por negocio | **Claude** | Es un dato más del punto 1 |
| 3 | Portal (bienvenida, burbuja, directorio) y tickets reales (encabezado, pie, logo, ancho) | **Claude**, luego **Codex** | Claude da los datos y localiza los generadores; Codex los pinta |
| 4 | Login con la marca del negocio sin sesión | **Claude** | Resolver de qué propiedad es antes de pintar |
| 5 | Monocromático como archivo real, si la impresión lo pide | **Claude** | Generar, guardar e invalidar. Si basta el filtro CSS al imprimir, no hay archivo |
| 6 | Radio, tipografía y favicon | **Claude**, luego **Codex** | Claude guarda los valores y los emite en `App.razor` (variables CSS y el `<link rel="icon">` con su ruta); Codex hace que los estilos los usen |
| 7 | Quitar el alias `/configuracion/apariencia` | **Codex** | Solo frontend |
| 8 | Recorrer Apariencia en UAT y con una cuenta de solo lectura | **Codex** | Recorrido de navegador |
| 9 | Logo del negocio dentro del QR de las etiquetas de objetos perdidos y guardaequipaje | **Claude**, luego **Codex** | Es el QR con logo del punto 10 (corregido en 71.5) |
| 10 | QR con la marca | **Claude**, luego **Codex** | Ver abajo |

**Lo del punto 10:**

- **Claude:**
  - Una sola pieza que arme el QR con la marca para todos los canales,
    sobre QRCoder, que ya está en el proyecto.
  - Corrección H si lleva logo, el color del negocio solo si contrasta (si
    no, se oscurece o vuelve al negro), logo al centro y zona de silencio de
    cuatro módulos.
  - Los ajustes del QR (color, logo, marco y texto), guardados por negocio.
  - Sustituir los cuatro generadores: `MenuQr`, las placas de
    `HardwareService`, `PropertyQr` y el patrón falso de `TicketModal`.
- **Codex:** el bloque «Códigos QR» del Centro de Marca, con vista previa, y
  el marco con el texto en cada etiqueta y en el modal de la carta.
- **Antes de darlo por bueno:** escanear con la cámara de Android y de
  iPhone, en pantalla e impreso en térmica.

### 71.5 Corrección: el logo va dentro del QR

> «Hay logos que en el centro trae en el centro y lo demás el patrón de QR.»

Lo que pidió el usuario en «los logotipos para las etiquetas» es **el QR con
el logo del negocio en el centro y el patrón alrededor**. No es un logo en el
encabezado de la etiqueta, como se había apuntado en 71.3 y 71.4 (ya
corregidos). La tarea de encabezado que se le había dado a Codex se retira.

**Cómo se arma el QR con logo** (es el punto 10, de Claude):

- **El logo del centro es el cuadrado** (`LogoVariant.Square`). Si no hay,
  el QR sale sin logo, nunca con el horizontal deformado.
- **Corrección H** (recupera hasta el 30 %). El logo ocupa como mucho
  **el 20 % del lado**, centrado, sobre una placa blanca con un módulo de
  margen para separarlo del patrón.
- **No se tapan los tres cuadros de las esquinas** (los de posición): con el
  logo al centro y ese tamaño no los alcanza en ninguna versión.
- **Versión mínima por contenido:** si la dirección es corta, QRCoder elige
  una versión pequeña. Con logo se fuerza una que deje módulos de sobra
  alrededor.
- **Térmica:** patrón negro y el logo en su versión monocromática.
- **Se comprueba por código, no solo a ojo:** cada QR generado con logo se
  vuelve a leer con un decodificador en las pruebas y tiene que dar la misma
  dirección. Eso pide un paquete nuevo solo en el proyecto de pruebas:
  **ZXing.Net, aprobado por el usuario el 5 de diciembre**. No entra en
  `AuraStay.Web`. Y antes de darlo por bueno, con la cámara de Android y de
  iPhone, en pantalla y en térmica.
- **Dónde aplica:** carta del restaurante, placas de Dispositivos y las
  etiquetas de objetos perdidos y guardaequipaje.

**Codex, después:** la vista previa del bloque «Códigos QR» en el Centro de
Marca y que las etiquetas, el modal de la carta y las placas muestren el QR
que genera el servidor.

---

## 72. El Centro de Marca se guarda, y una sola pieza de QR con la marca

*6 de diciembre de 2026.* A petición del usuario: «realiza tus tareas», los
pendientes de Claude del 71.4.

### 72.1 Lo que se encontró al empezar

- **`staydatabase.md` no tenía dirección ni teléfono del negocio.** Propiedad
  solo sabe el nombre y el WhatsApp de concierge. El contacto del ticket es un
  dato nuevo; el nombre comercial, vacío, toma el de la propiedad.
- **No eran cuatro generadores de QR, eran cinco.** Además de `MenuQr`,
  `HardwareQr` (placas y tags), `PropertyQr` (objetos perdidos) y el patrón de
  `TicketModal`, el ticket de servicios (`CareTicket`) usaba el codificador
  hecho a mano de `HardwareQr`, en versión 1 a 5 con corrección L.
- **Las placas `/u/` ya estaban corregidas** (las reasignaba la semilla a
  `/guest/{unidad}`). Las de la carta seguían en `/r/...`, una ruta que nunca
  existió.
- Codex había retirado el alias `/configuracion/apariencia` y recorrido
  Apariencia en UAT; esos cambios estaban sin commit en el árbol de trabajo y
  no se tocaron.

### 72.2 Los ajustes, en SQL

- **`core.PropertyBrandSettings`**, una fila por propiedad (migración
  `AddBrandStudio`, aplicada en dev y en UAT). Sin fila, los de AuraStay.
  - Estilo, login, portal, ticket (con el ancho, 58 u 80), monocromático y
    QR (color sí/no, logo sí/no, texto del marco).
  - Los CHECK repiten las listas cerradas: radio 2/8/14, tres tipografías,
    cuatro portadas y dos anchos.
- **`core.PropertyLogos` guarda ahora cuatro formas**: las dos de antes, el
  **monocromático** (solo PNG, ≤ 1 MB) y la **portada** (≤ 4 MB). Los CHECK de
  tamaño y tipo distinguen la forma. El nombre de la tabla se quedó.
- **`BrandingService`:**
  - `GetStudioAsync` y `SaveStudioAsync`: se guarda todo de una vez o nada, y
    nunca toca el color ni los logos.
  - `BrandDefaults.Validate` recorta, unifica los saltos de línea y rechaza
    caracteres de control.
  - La bitácora dice qué bloques cambiaron, sin copiar los textos.
  - **Subir la portada la elige; subir el monocromático apaga el
    automático**. Quitarlas devuelve la portada de AuraStay y el automático.
    Elegir `custom` o apagar el automático sin imagen subida se rechaza.
- **`BrandSnapshot`** lleva todo lo que necesita cada canal: ajustes, nombre
  del ticket, portada, favicon, logo de térmica y las variables CSS.

### 72.3 Radio, tipografía y favicon

- `App.razor` declara en el `<html>` `--brand-radius`, `--brand-font-heading`
  y `--brand-font-body`, con fuentes del sistema. **Solo se declaran:** usarlas
  en los estilos es de Codex.
- El favicon es el logo cuadrado del negocio, si lo subió.

### 72.4 El login sin sesión

- **Decisión:** la marca de la **única propiedad activa** de la instalación.
  Con dos o más, la de AuraStay. Nunca «la última vista».
- Es lo que pedía el 71.3 («por instalación») y cubre el caso del modelo
  híbrido: una instalación por negocio. Con varias propiedades en la misma
  instalación hará falta otra señal, como la dirección; hasta entonces,
  AuraStay.
- Se cachea 5 minutos, y si la base falla sale AuraStay.

### 72.5 Una sola pieza de QR: `BrandQr` y `BrandQrService`

- **El código lo genera QRCoder**; la pieza decide la corrección, la versión,
  el hueco del logo y el color, y dibuja SVG.
- **Con logo:**
  - corrección H y como mínimo versión 4;
  - el logo cuadrado como mucho en el 20 % del lado, sobre una placa blanca
    con un módulo de margen, centrada en la rejilla.
  - La placa tapa menos del 10 % del código y no alcanza los cuadros de las
    esquinas.
- **Sin logo:** corrección Q.
- **Color:** el del negocio solo en pantalla, si el negocio lo quiere, y
  oscurecido hasta **7:1** contra el blanco (más estricto que el 4.5 de la
  letra). En térmica y grabado, negro.
- **SVG y no PNG.** Se ve nítido en pantalla, en térmica y en imprenta, y el
  logo va dentro como `data:` sin una biblioteca de imágenes en el servidor.
  Por eso **la carta descarga ahora SVG** en lugar de PNG.
- **El monocromático, resuelto sin archivo generado (punto 5 del 71.4):**
  - en térmica y grabado, el logo cuadrado se pasa a una tinta con un filtro
    SVG (gris y umbral, transparencia incluida) dentro del mismo QR;
  - si el negocio subió su PNG monocromático, se usa ese.
  - Así no hay que generar ni invalidar un archivo al cambiar el logo.
- **Nunca el horizontal en el centro.** Sin cuadrado, el QR sale sin logo.
- **Los cinco generadores, sustituidos:**
  - la carta (`MenuQrModal`), en pantalla y a color;
  - placas y tags (`HardwareExportModal`), para grabado. El arte lleva arriba
    el nombre del negocio en lugar de «AuraStay»;
  - objetos perdidos (`PropertyLabel`), guardaequipaje (`TicketModal`) y
    servicios (`CareTicket`), en térmica, con el folio dentro.
  - `BrandQrCode.razor` los pinta con una línea.
- **Borrados:** `PropertyQr.cs`, el codificador de `HardwareQr`,
  `MenuQr.PngDataUri` y el patrón aleatorio de `TicketModal`, con el aviso de
  que no escaneaba.
- **De paso:** las tres placas de carta de la semilla apuntan a
  `/menu/{restaurante}`. «Beach Club» no es un restaurante de la semilla y pasó
  a Olivo. Las tres filas de dev se corrigieron igual; UAT no tiene placas.

### 72.6 Comprobación

- **1539/1539 pruebas.** Eran 1516: salen 7 de los codificadores hechos a
  mano y entran 30.
  - **`BrandQrTests` (16), con ZXing.Net solo en el proyecto de pruebas:** cada
    QR se rasteriza y se vuelve a leer, y tiene que dar lo mismo.
    - Con logo, el hueco se llena de **ruido**, lo peor que puede llevar un
      logo, y se sigue leyendo, con corrección H.
    - Se lee también en el teal de AuraStay y en un amarillo oscurecido.
    - Aparte se comprueba que el SVG dibuja exactamente los módulos de esa
      disposición, ni uno bajo la placa.
  - **`BrandingSqlTests` (13 nuevas):**
    - los ajustes, de ida y vuelta;
    - seis valores malos que no guardan nada;
    - que no tocan el color ni los logos;
    - portada y monocromático;
    - sin permiso;
    - lo que lleva la instantánea;
    - el login con una y con dos propiedades activas.
  - `HardwareMockTests`: las placas de muestra van a rutas que existen.
- 0 warnings. La comprobación de idioma no da resultados.
- **Contra la base de dev, sin sesión:** con una fila de ajustes de radio 14 y
  tipografía editorial, el `<html>` del login salió con
  `--brand-radius: 14px` y Georgia. La fila se borró después.
- **dev (5152) y UAT (5162):** UAT se detuvo para las pruebas y se volvió a
  levantar.
  - Después del resumen, los dos procesos terminaron solos, sin error en el
    log (los cerró algo de fuera, no una caída). Se dijo al usuario que
    corrían cuando ya no, y se corrigió.
  - Se levantaron de nuevo y los dos respondieron 200 en `/login`, pero
    volvieron a caer (exit 127, sin error en el log). Al cierre los dos
    están abajo: ver 72.9.
- **Un warning propio, visto en el log de UAT:** la consulta del login sin
  sesión usaba `Take(2)` sin `OrderBy`, y EF avisaba de un resultado
  impredecible. Ahora ordena por `Id`.
  - Recompilado sin warnings y las 21 de `BrandingSqlTests` en verde. La
    suite completa no se volvió a correr tras este cambio.
  - El warning ya no sale al arrancar.

### 72.7 Lo que no se comprobó

- **Escanear con la cámara de Android y de iPhone**, en pantalla e impreso en
  térmica de 58 y 80 mm. ZXing lo da por bueno, pero lo que se pidió es el
  lector real. Queda para cuando Codex conecte la pantalla.
- Ningún recorrido con sesión en el navegador: la pantalla todavía no llama a
  `SaveStudioAsync`.
- El filtro monocromático impreso en una térmica de verdad.

### 72.8 Lo que queda

- **Codex:** la lista numerada está en «Tareas de Codex · desde el 6 de
  diciembre» de `frontendhandoff.md` (10 tareas, en orden), seguida del
  contrato. En resumen:
  - conectar el Centro de Marca;
  - el bloque «Códigos QR», con el marco y su texto;
  - usar las variables CSS;
  - los canales: portal, login y tickets.
- **Sin commit todavía:** se espera la respuesta del usuario. En el árbol
  conviven estos cambios y los de Codex sin subir (alias retirado y su nota
  de recorrido en UAT).
- **La placa del lobby, `/guest/agenda`**, cae en la ruta del portal como si
  `agenda` fuera una unidad. Hace falta decidir a dónde lleva la agenda del
  resort para el huésped.
- El marcador de posición «/r/brasa-y-mar/carta» de `PlateEditor.razor`
  enseña la ruta vieja. Es texto de pantalla, de Codex.
- Los generadores de tickets que usarán encabezado, pie, logo y ancho:
  - `CareTicket` (servicios);
  - `CashCutTicketModal` (caja);
  - `TicketModal` (guardaequipaje);
  - `PropertyLabel` (objetos perdidos);
  - `PaymentDetailModal` (el recibo de un cobro, que se imprime desde el
    detalle; no es térmico de ancho fijo).

---

## 73. Codex conecta el Centro de Marca y sus canales · 6 de diciembre de 2026

Se completaron las tareas 1 a 9 de la entrega de Claude del apartado 72.
La tarea 10 tiene recorridos de navegador y pruebas automáticas aprobados;
la comprobación física con teléfonos e impresora sigue pendiente. Las
menciones anteriores a bindings pendientes o estado solo en memoria son
históricas. El cierre detallado está también en `frontendhandoff.md`.

### 73.1 Ajustes y archivos persistentes

- Apariencia carga con `GetStudioAsync()` y guarda estilo, puntos de
  contacto y QR con `SaveStudioAsync(...)`. Se mantiene el guardado separado
  de color y logos existente.
- `BrandStudioDraft` convierte todas las opciones del contrato. La portada
  conserva su clave permitida separada de la URL de vista previa. El nombre
  comercial vacío toma el nombre real de la propiedad; contacto y pie no
  añaden datos de ejemplo.
- Un rechazo del servidor conserva el borrador y muestra el error sin
  confirmar guardado. Se retiraron los avisos de persistencia en memoria.
- Portada propia y PNG monocromático usan las operaciones reales de subida
  y retirada. Después se relee el estudio, actualizando solo la selección de
  esa imagen para conservar los demás cambios sin guardar. La pantalla
  explica que las imágenes se guardan al subirlas. La portada propia guardada
  puede volver a elegirse después de probar una preinstalada.
- Conservados los permisos, bloqueo de operaciones simultáneas y validación
  de contraste. La ruta queda en `/configuration/appearance`; el alias en
  español se retiró y devuelve 404.

### 73.2 QR sencillos y canales con la marca

- Bloque «Códigos QR» con color del negocio, logo central y texto del marco
  hasta 40 caracteres. La muestra usa `BrandQr.Svg` sobre **QRCoder**, con
  el contenido explícito `AURASTAY-QR`, y refleja los ajustes sin guardar.
  Se reutiliza el generador compartido de Claude.
- `BrandQrFrame` coloca el texto fuera del patrón en la carta y los
  comprobantes con QR. El arte descargable de placas y tags también lleva
  el texto. No se reduce el QR para acomodarlo.
- Los estilos consumen radio y fuentes del negocio en panel, login, portal
  y carta pública. Los canales públicos toman las variables de la propiedad
  resuelta por su propia página.
- El portal toma bienvenida, burbuja neutra y visibilidad del directorio de
  `BrandSnapshot.Settings`; sin cambios en PIN, mensajes ni pedidos.
- Login toma portada, titular, subtítulo, firma, nombre y logo de la propiedad
  inequívoca de la instalación. Con resolución ambigua usa AuraStay. Se
  conservaron SSR estático, formularios POST y antiforgery.
- `BrandTicketHeader` y `BrandTicketFooter` son presentacionales: las páginas
  les pasan la marca. Nombre/contacto, logo térmico y pie aplicados a
  `CareTicket`, `CashCutTicketModal`, `TicketModal`, `PropertyLabel` y
  `PaymentDetailModal`. Los selectores arrancan con el ancho del negocio;
  el recibo de pagos usa ese ancho al imprimir. Importes, folios y datos
  fiscales no se modificaron.
- Corregido el placeholder viejo de `PlateEditor`. Los controles de marca
  y anchos emiten estados ARIA explícitos `true`/`false`; se corrigieron
  los atributos vacíos que Razor generaba al pasar booleanos directamente.

### 73.3 Comprobación realizada

- **1543/1543 pruebas aprobadas**, incluida la suite con SQL LocalDB; sin
  errores de compilación ni advertencias. Se añadieron cuatro pruebas de
  frontend para la conversión completa del borrador, el respaldo del nombre
  comercial, el PNG térmico elegido y el texto fuera del QR. Se amplió la
  prueba de vista previa para comprobar el estado ARIA.
- **Dev y UAT:** guardar, recargar y abrir otra sesión conservan los ajustes.
  El login anónimo de UAT muestra el titular guardado. Se restauraron los
  valores originales de ambos negocios al terminar.
- Revisado en navegador a 1440, 768, 390 y 320 px, también en modo oscuro,
  sin desbordamiento de página ni errores de consola/JavaScript.
- **Solo lectura:** recorrido autenticado con consulta de Unidades y sin
  edición; campos y guardados bloqueados, pestañas y muestra QR visibles.
  Se usó una cuenta en una base temporal aislada, eliminada al terminar;
  no se cambiaron cuentas ni perfiles de dev/UAT.
- **Archivos en la base aislada:** rechazo de PNG falso, subida y recarga
  de portada y monocromático, conservación del borrador durante la subida,
  rechazo de guardado sin PNG requerido y retirada de ambas imágenes con
  retorno a sus selecciones de respaldo.
- **Comprobantes en navegador:** marca y pie en objetos perdidos,
  guardaequipaje y pagos. Ambas etiquetas comprobadas a 58/80 mm, sin recorte
  interno y con QR de al menos 30 mm. Se inspeccionaron las capturas.
- Scripts y evidencia en `%TEMP%`: `aurastay-brand-persistence.cjs`,
  `aurastay-brand-browser-host/`, `aurastay-brand-reader.cjs`,
  `aurastay-brand-connected-*.png`, `aurastay-brand-reader-mobile.png` y
  `aurastay-brand-{lost,storage}-{58,80}.png`.

### 73.4 Pendientes y estado de entrega

- **Falta la prueba física:** escanear los QR reales con cámaras de Android
  y iPhone, en pantalla e impresos en térmica de 58 y 80 mm, incluido el
  logo monocromático. Las pruebas de ZXing pasan; no sustituyen esa prueba.
- El recorrido de comprobantes descrito arriba cubre objetos perdidos,
  guardaequipaje y pagos; no se afirma un recorrido específico de navegador
  de los tickets de caja y servicios en esta sesión.
- Offline y la decisión del destino de la placa `/guest/agenda` siguen
  fuera de este encargo.
- Sin commit ni push de esta integración. Se conservaron los cambios de
  backend de Claude y `debug.log` sigue sin seguimiento.
- Esta actualización de bitácora solo cambia documentación; no se repitieron
  pruebas después de escribirla. El resultado anterior corresponde a la
  última validación del código.

### 72.9 Al cierre del día

- **Las bitácoras quedaron al día:** este apartado, y en
  `frontendhandoff.md` la tabla «Lo que ya hizo Claude», las 10 tareas de
  Codex y el contrato del Centro de Marca y del QR.
- **Codex ya empezó con sus tareas, en los mismos ficheros:**
  - `BrandTicketHeader` y `BrandTicketFooter` en `CareTicket` y
    `PropertyLabel`.
  - `BrandQrFrame`, con el texto del marco, alrededor de `BrandQrCode` en esos
    dos y en `MenuQrModal`.
  - Un parámetro `Brand` (`BrandSnapshot`) en esos modales, y el ancho de 58 u
    80 mm que arranca en el `TicketWidthMm` guardado.
  - `HardwareQr.Svg(..., frameText)`: el texto del marco sobre el nombre del
    negocio en el arte de grabado, que pasa `HardwareExportModal`.
  - Lo leí por encima y no vi nada mal, pero **no lo compilé ni lo probé**.
    Tampoco abrí sus cambios en `TicketModal`, `DeviceRegistry`,
    `CashCutTicketModal` ni `PaymentDetailModal`. Son cambios de Codex: no se
    tocan ni se revierten.
- **dev (5152) y UAT (5162) quedaron abajo.** Los procesos que arranco en
  segundo plano desde esta sesión no sobreviven. Además, seguramente Codex los
  detuvo para compilar, porque la app levantada bloquea el `.dll`. No los volví
  a levantar para no romperle la compilación. El usuario los arranca cuando
  Codex termine:
  `dotnet run --project src/AuraStay.Web --launch-profile http` y `uat`.
- **Sin commit.** Mis cambios y los de Codex, a medio hacer, están mezclados en
  los mismos ficheros. La recomendación es esperar a que Codex termine, correr
  la suite completa (no se corrió después del `OrderBy` ni con lo de Codex) y
  subir todo junto a `develop`.

---

## 74. Azure DevOps, documentación ordenada y solo `<summary>` en el código · 6 de diciembre de 2026 (tarde)

### 74.1 Lo que se pidió

1. Revisar la bitácora y la carpeta `docs/` de Codex, y orientar el CI/CD en
   **Azure DevOps** (no GitHub).
2. Armar `azure-pipelines.yml`.
3. **En el código solo queda el `<summary>`.** Todo lo demás (`<remarks>`,
   `<param>`, `<returns>`, `//`, `@* *@`, `<!-- -->`) se pasa al `.md` que le
   corresponde: uno por módulo, uno por carpeta de `Common` y los de la
   aplicación.

### 74.2 Lo que se encontró en `docs/` de Codex

- No había ningún YAML. `environments.md` y `modules/README.md` hablaban de un
  «workflow de GitHub». Ahora remiten a Azure DevOps.
- `modules/README.md` decía que los comentarios técnicos seguían junto al
  código. Corregido a la regla nueva.
- Los enlaces estaban bien: ninguno roto.
- `Testcontainers.MsSql` está en el csproj de pruebas pero `SqlTestDatabase`
  no lo usa (solo LocalDB o `AURASTAY_TEST_SQL`). No se tocó; queda anotado.

### 74.3 `azure-pipelines.yml`

- **CI** en `windows-latest`: LocalDB de la imagen, restore, build Release,
  las 1543 pruebas con resultados publicados, `dotnet publish`, **bundle de
  migraciones** `efbundle.exe` (probado en local: se genera con EF 10.0.15),
  script SQL idempotente para revisar, y `version.txt`. Todo como el artefacto
  `aurastay`.
- **DeployUAT** solo con tag `v*`, en un agente propio (`AuraStay-SelfHosted`)
  y con el Environment `AuraStay-UAT` (aprobación y bloqueo exclusivo).
  Comprueba que la conexión apunte a `AuraStay_UAT`, respalda, pone
  `app_offline.htm`, migra con el bundle, copia con `robocopy` sin tocar
  `App_Data`, recicla el app pool y hace la prueba de humo.
- Nunca `--seed` ni `--setup`. Secretos en el variable group `AuraStay-UAT`.
- Qué crear en Azure DevOps y en IIS: [`docs/cicd-azure-devops.md`](docs/cicd-azure-devops.md).
- **Abierto:** IIS o servicio de Windows (el YAML asume IIS), si dev tendrá
  despliegue automático y el servidor definitivo de UAT.

### 74.4 Los comentarios salen del código

Una herramienta con Roslyn (fuera del repositorio, en el scratchpad de la
sesión) recorrió los 547 `.cs` y `.razor` de `src` y `tests`, sin contar
`Migrations`, `obj` ni `bin`:

- Conservó cada `<summary>` tal cual, línea por línea.
- Quitó `<remarks>`, `<param>`, `<returns>`, `<exception>`, los `//`, los
  `/* */`, los `@* *@` y los `<!-- -->` de 431 ficheros (unas 14 900 líneas).
- Convirtió cada texto a Markdown (`<c>` a código, `<para>` a párrafos,
  `<list>` a viñetas, `<see cref>` a código) y lo escribió en su documento,
  bajo el archivo y el **miembro** al que acompañaba. Si estaba dentro de un
  método, con la línea de código junto a la que estaba.
- Los separadores decorativos (`──── Catálogos ────`) no se pasaron.
- Los 22 comentarios en inglés de la plantilla Vyzor al final de línea
  (`// Force re-render`) se borraron sin pasarlos: no decían nada.

Resultado en `docs/`:

| Ruta | Contenido |
|---|---|
| `docs/README.md` | Índice general |
| `docs/modules/` | Lo funcional, de Codex (sin cambios salvo enlaces) |
| `docs/technical/README.md` | Índice y regla |
| `docs/technical/modules/<módulo>.md` | 26 módulos, mismo nombre que el funcional; secciones **Código** y **Pruebas** |
| `docs/technical/common/` | `domain`, `input`, `persistence`, `security`, `ui`, `validation` |
| `docs/technical/app/` | `program`, `components`, `services` |
| `docs/technical/testing.md` | `SqlTestDatabase` y soporte |
| `docs/cicd-azure-devops.md` | La guía del pipeline |

Cada documento funcional enlaza a sus notas técnicas, y al revés. La regla
quedó en `CLAUDE.md`, con su comprobación por `grep`.

### 74.5 Validación

- Compilación de la solución: **0 warnings, 0 errores**.
- **1543/1543 pruebas**, con salida en una carpeta aparte
  (`--artifacts-path`), porque UAT seguía levantado y bloquea el `.dll`.
- La comprobación de `CLAUDE.md` de comentarios no da resultados, y la de
  identificadores en castellano tampoco.
- **No se probó el pipeline en Azure DevOps**: falta crear el agente, el
  Environment y el variable group. El primer run de CI es la prueba real.

### 74.6 Versionado y orden del pipeline

El proyecto no tenía esquema de versión: solo los tags `v0.1.0` y `v0.1.1`,
puestos a mano. Ahora:

- **`Directory.Build.props`**: `VersionPrefix` 0.2.0, fuente única para
  todos los proyectos.
- **`global.json`**: SDK 10.0.100 con `latestFeature`, para que CI y las
  máquinas locales compilen igual (en local resuelve 10.0.403).
- **`CHANGELOG.md`**: Keep a Changelog con SemVer, con 0.1.0, 0.1.1 y 0.2.0
  sacadas de los mensajes de los tags.
- **`pipelines/scripts/Resolve-Version.ps1`**: calcula `X.Y.Z-dev.N`,
  `-main.N`, `-pr.P.N`, `-ci.<rama>.N`, `-rc.N` o `X.Y.Z`; renombra el run;
  rechaza un tag que no coincide con el props o una versión final sin su
  sección en el changelog. Probado en local con ocho referencias.
- La versión queda en el `.dll`: compilado en local con
  `-p:Version=0.2.0-dev.123`, `ProductVersion` sale
  `0.2.0-dev.123+abc1234`.
- **`pipelines/templates/deploy-iis.yml`**: el despliegue en una plantilla con
  parámetros, la misma para UAT y producción. Variables con el mismo nombre en
  cada variable group (`TargetConnection`, `AppPoolName`, `SitePath`,
  `BaseUrl`, `BackupPath`).
- Las etapas de despliegue se incluyen **en compilación** solo con un tag, así
  que una PR no pide el agente propio ni el variable group. Producción entra
  con tags finales y el parámetro `deployProduction`, que por ahora está en
  `false`.
- Flujo de ramas (`feature/* → develop → main → tag`), pasos para sacar una
  versión y políticas de rama recomendadas: en `docs/cicd-azure-devops.md`.
- Los dos YAML se validaron con `js-yaml`. Después, compilación con 0 warnings
  y **1543/1543 pruebas**.

### 74.7 De Azure DevOps a GitHub Actions

El primer run en Azure DevOps falló con *«No hosted parallelism has been
purchased or granted»*: las organizaciones nuevas no traen minutos gratis en
los agentes de Microsoft. Primero se adaptó el pipeline a un agente propio
(commit `60fee8a`). Después, el usuario decidió **usar GitHub Actions**, que es
donde ya está el repositorio (privado), y dejar Azure DevOps para cuando haya
equipo.

- **Se quitó** `azure-pipelines.yml` y `pipelines/templates`. El script pasó
  a `.github/scripts/Resolve-Version.ps1` y ahora escribe en `$GITHUB_OUTPUT`
  y en el resumen del run. Se escribe **sin BOM**: con BOM, GitHub leería la
  primera clave como `﻿version`. Probado en local: seis referencias, y el
  fichero de salida empieza por `v`.
- **`.github/workflows/ci-cd.yml`**: CI en `windows-latest` con LocalDB y
  caché de NuGet. Las PR solo compilan y prueban, para ahorrar minutos (los de
  Windows cuentan el doble). Los pushes suben además el artefacto
  `aurastay-<versión>`. Con un tag, se crea la **Release** de GitHub con las
  notas del CHANGELOG (en Linux) y se despliega si `DEPLOY_UAT` o
  `DEPLOY_PRODUCTION` están en `true`.
- **`.github/workflows/deploy-iis.yml`**: reusable workflow con los mismos
  siete pasos, en un runner propio con etiqueta `aurastay-uat` o
  `aurastay-prod`, y con concurrencia por ambiente.
- En un repositorio privado gratuito no hay Environments con revisores. La
  aprobación la sustituye un *tag ruleset* sobre `v*`.
- `docs/cicd-azure-devops.md` pasó a [`docs/cicd.md`](docs/cicd.md), con un
  apartado para migrar a Azure DevOps más adelante.
- Validación: los dos YAML se leen bien con `js-yaml` y se revisaron a mano.
  No se pudo pasar `actionlint`: no hubo permiso para descargar y ejecutar su
  binario. El primer run en GitHub es la prueba real.

### 74.8 Primer run en verde y la rama `uat`

- El primer run falló en una sola prueba: con `ContinuousIntegrationBuild`
  las rutas de los fuentes pasan a `/_/`, y `RowActionsTests` buscaba
  `src/AuraStay.Web` desde `CallerFilePath`. Ahora busca primero desde
  `AppContext.BaseDirectory` (commit `48f5e7d`). El run siguiente quedó en
  verde.
- **Flujo decidido por el usuario:** las PR van a `develop` y, cuando hay
  versión, se hace **cherry-pick** a la rama **`uat`**, que despliega UAT. Las
  PR a `develop` se fusionan con *Squash* para que cada una sea un solo commit
  fácil de pasar.
- **UAT pasa a ser un servicio de Windows en el PC** (`AuraStay-UAT`,
  `localhost:5162`, `C:\AuraStay\uat\app`, claves en `C:\AuraStay\uat\keys`).
  En el PC no hay IIS. Dev se queda como estaba: `dotnet run`, solo CI.
- `Program.cs`: `UseWindowsService` y raíz del contenido en
  `AppContext.BaseDirectory` cuando corre como servicio. Paquete
  `Microsoft.Extensions.Hosting.WindowsServices` 10.0.15.
- Se probó la app **publicada** fuera del árbol de fuentes, con la carpeta de
  trabajo en `System32` (como un servicio), ambiente UAT, base de dev y el
  iCal apagado para no tocar datos: `/login`, `blazor.web.js` y el CSS
  responden 200.
- `deploy-service.yml`: respaldo con el `SqlClient` de Windows (sin módulo
  `SqlServer`), parada, migraciones con el bundle, `robocopy`, alta del
  servicio con sus variables de entorno en el registro y reinicio automático
  si se cae, arranque y prueba de humo.
- `Initialize-UatHost.ps1`, como administrador y una sola vez: carpetas,
  copia de las claves de `App_Data/keys-UAT`, permiso de SQL Server
  (`NT Service\MSSQLSERVER`) sobre la carpeta de respaldos y `db_owner` de
  `AuraStay_UAT` para `NT AUTHORITY\SYSTEM`, que es la cuenta del runner y del
  servicio.
- Versión de la rama `uat`: `X.Y.Z-uat.N`. Producción sigue por tag final y
  por IIS, apagada.
- 1543/1543 pruebas, 0 warnings. Los tres YAML parsean bien.

### 74.9 UAT montado en el PC

Hecho desde una sesión de Claude Code como administrador:

- **`gh` 2.106.1** instalado con winget. El usuario inició sesión con un PAT
  *fine-grained*. Al principio le faltaba **Administration**, y Secrets y
  Variables estaban solo en lectura: el registro del runner y los secretos
  daban 403. Se corrigió editando el token. **Actions** sigue en lectura, así
  que lanzar el workflow a mano (`gh workflow run`) da 403; el despliegue se
  lanza con un push a `uat`.
- **`Initialize-UatHost.ps1`** ejecutado: carpetas en `C:\AuraStay`, permiso
  de `NT Service\MSSQLSERVER` sobre los respaldos y `db_owner` de
  `AuraStay_UAT` para `NT AUTHORITY\SYSTEM`. La clave de Data Protection de
  `C:\AuraStay\uat\keys` es la misma que la de `App_Data/keys-UAT` (mismo
  SHA-256), así que las sesiones de UAT siguen valiendo.
- **Runner** `aurastay-pc` v2.338.2 en `C:\actions-runner`, con el SHA-256
  comprobado contra el publicado. Corre como servicio
  `actions.runner.devjara-aura-stay.aurastay-pc`, con la cuenta `SYSTEM` y la
  etiqueta `aurastay-uat`. En GitHub aparece *online*.
- **Secret** `UAT_CONNECTION` y **variables** `UAT_SERVICE_NAME`,
  `UAT_INSTALL_PATH`, `UAT_URLS`, `UAT_BACKUP_PATH` y `DEPLOY_UAT=true`.
- Se detuvo el UAT de `dotnet run` (PID del `bin\Debug`, puerto 5162) para
  dejar el puerto al servicio.
- El primer despliegue sale de este mismo apartado: commit en `develop` y
  cherry-pick a `uat`.

### 74.10 Primer despliegue de UAT: 0.2.0-uat.8

- El primer intento (`0.2.0-uat.6`) falló al comprobar el destino: el PC
  tiene la política de ejecución *Restricted* y el runner no podía ejecutar
  sus scripts. Los pasos de PowerShell del runner propio pasan a
  `powershell -NoProfile -ExecutionPolicy Bypass -Command ". '{0}'"`, sin
  tocar la política de la máquina. Se comprobó en local que un `throw`
  devuelve 1. De paso, las acciones subieron a versiones con Node 24
  (checkout v7, setup-dotnet v6, cache v6, upload-artifact v7,
  download-artifact v8), comprobando antes que existen sus etiquetas mayores.
- El segundo intento (`0.2.0-uat.8`) falló en el respaldo: *«Palabra clave no
  admitida: '﻿server'»*. El secret se había creado con
  `… | gh secret set`, y Windows PowerShell 5.1 añade un BOM al pasar texto
  por tubería a un programa externo. Se volvió a crear con `--body`, sin
  tubería. El usuario relanzó el job desde la web, porque el token no tiene
  Actions en escritura.
- **Desplegado y verificado:** servicio `AuraStay-UAT` *Running* y
  automático; versión `0.2.0-uat.8+ef11320`; `/login`, `blazor.web.js` y
  `aurastay.css` en 200 en `localhost:5162`; respaldo previo de 6,4 MB; la
  misma clave de Data Protection; base en `20261206160807_AddBrandStudio`.
- **Rulesets activos:** `develop` y `main` piden PR y el check «Versionar,
  compilar y probar» (0 aprobaciones, porque trabaja una sola persona), y no
  se pueden borrar ni reescribir. `uat` no se puede borrar ni reescribir, y
  admite push directo de cherry-picks. Los tags `v*` no se pueden mover ni
  borrar. GitHub los aplica aunque el repositorio sea privado y gratuito.
- Este apartado ya entró por PR: el push directo a `develop` está bloqueado.

### 74.11 El día a día es `develop`, con dev desplegado

El usuario precisó el flujo: **a `uat` no pasa todo**. El trabajo diario va
a `develop`; cada merge se **despliega en dev**; ahí se prueban todos los
casos de uso; y solo lo que funciona y está probado pasa a `uat` con
cherry-pick. Eligió desplegar dev como servicio, igual que UAT.

- Servicio **`AuraStay-DEV`**: `localhost:5152`, base `AuraStay`, ambiente
  `Development`, en `C:\AuraStay\dev`. El perfil `http` de `dotnet run`
  pasa al **5153**, para depurar contra la misma base sin chocar con el
  servicio.
- Nuevo job `deploy-dev` en cada push a `develop`, con el mismo
  `deploy-service.yml` y su variable `DEPLOY_DEV`.
- `Initialize-UatHost.ps1` pasa a `Initialize-ServiceHost.ps1 -Target
  DEV|UAT`. Ejecutado para DEV: carpetas, claves copiadas de `App_Data/keys`,
  permiso de respaldo y `db_owner` de `AuraStay` para `SYSTEM`.
- El runner `aurastay-pc` tiene ahora también la etiqueta `aurastay-dev`. Se
  crearon el secret `DEV_CONNECTION` (con `--body`) y las variables `DEV_*` y
  `DEPLOY_DEV=true`.
- Los despliegues borran los respaldos más antiguos que los 10 últimos de
  cada base.
- Este cambio entra por PR. Al fusionarla, se hace el primer despliegue de
  dev.

- **Desplegado y verificado:** PR #2 (`a889903`) → run de `develop` →
  `AuraStay-DEV` *Running* y automático, versión `0.2.0-dev.13`, las tres
  rutas de humo en 200 en `localhost:5152`, respaldo previo de 23 MB.
  `AuraStay-UAT` siguió en `0.2.0-uat.8`: el cambio no se pasó a `uat`, como
  debe ser.

### 74.12 Guía del flujo para probarlo

Para la sesión de pruebas del 7 de diciembre:

- [`docs/dev-uat-workflow.md`](docs/dev-uat-workflow.md): el flujo paso a
  paso. Empezar una `feature/*`, la PR a `develop` con squash, probar en dev
  con una lista de comprobación, ver qué falta en `uat` con
  `git cherry -v origin/uat origin/develop`, elegir solo lo probado (y sus
  dependencias y migraciones en orden), el cherry-pick con `-x`, los
  conflictos, la variante con PR `release/*`, el hotfix (siempre nace en
  `develop`), cerrar una versión con tag, volver atrás y una chuleta.
- [`.github/pull_request_template.md`](.github/pull_request_template.md):
  cada PR trae «Qué probar en dev» y «Para pasar a UAT» (migración,
  dependencias, versión de dev donde se probó). Es la lista que luego decide
  qué se pasa con cherry-pick.
- Enlazada desde `docs/README.md` y `docs/cicd.md`.

### 74.13 Estado al cierre del 6 de diciembre

| | Rama | Servicio | URL | Versión |
|---|---|---|---|---|
| dev | `develop` | `AuraStay-DEV` | `localhost:5152` | `0.2.0-dev.13` |
| UAT | `uat` | `AuraStay-UAT` | `localhost:5162` | `0.2.0-uat.8` |
| depurar | — | `dotnet run --launch-profile http` | `localhost:5153` | — |

- Runner `aurastay-pc` (servicio, cuenta `SYSTEM`), con las etiquetas
  `aurastay-dev` y `aurastay-uat`.
- Rulesets: `develop` y `main` solo por PR con el check verde; `uat` sin
  borrar ni reescribir; tags `v*` inamovibles.
- En `develop` hay tres PR que no están en `uat` (#1, #2 y la de esta guía).
  Son documentación y el job de dev, y no cambian UAT. Pueden ir en el primer
  cherry-pick de prueba, que sirve justo para ensayar el flujo.
- `0.2.0` tiene su sección en el CHANGELOG pero **no tiene tag** todavía. Se
  etiqueta cuando UAT la acepte.

### 74.14 Pendiente para mañana

- **Probar los flujos** con la guía: una `feature/*` pequeña → PR → dev →
  probar → cherry-pick a `uat` → comprobar UAT. Un buen primer ensayo es pasar
  a `uat` las PR #1, #2 y la de la guía con `git cherry`.
- Ensayar un conflicto de cherry-pick y un `git revert` en `uat`, para
  conocerlos antes de que pasen de verdad.
- Dar **Actions** en escritura al token, para que Claude pueda relanzar runs
  sin ayuda (Pull requests ya funciona).
- Producción: IIS o servicio de Windows, cuando exista el servidor.
- Las notas técnicas son un traslado fiel, no una redacción nueva: algunas
  notas cortas de markup («Buscador», «Motivo») se pueden podar al repasar
  cada módulo.

## 75. Correcciones operativas de frontend y servicio · Codex · 7 de diciembre de 2026

### 75.1 Entrega para backend

Se realizaron las correcciones solicitadas sobre Reservaciones, Disponibilidad,
Bloqueos manuales y Reglas de tarifa. Hay cambios tanto de interfaz como de
servicio; deben conservarse al continuar el backend. No se añadieron migraciones.

- **Calendario de nueva reserva:** puntos de colores en las noches ocupadas,
  filtrados por unidad; incluye reservas pendientes, confirmadas y en casa.
  La salida libera la noche. Se carga ocupación independiente de los filtros.
- **Reservas canceladas:** quedan deshabilitados Registrar pago y WhatsApp;
  se cierra el formulario de pago si cambia a cancelada y se relee el estado
  antes de registrar desde la página. Los avisos de resultado duran 7 segundos.
- **Cancelación:** requiere motivo y confirmación explícita. El modal se comparte
  entre Reservaciones y Disponibilidad. `IBookingStore.TransitionAsync` conserva
  `CancellationToken` y añade `string? reason = null` al final; SQL guarda el
  motivo en `BookingStatusHistory.Reason`, ya existente. Mock aplica la misma regla.
- **Importe de pago:** `CurrencyInput` formatea `3500` como `$3,500.00` al terminar
  la edición. Rechaza negativos por teclado, pegado y arrastre sin convertirlos
  accidentalmente en importes positivos; valida decimales y agrupación.
- **Política de cobro final acordada:** confirmar no implica cobrar ni hacer
  check-in. Para entrar se exige liquidar el total de la reserva; un anticipo
  no basta. Para salir se exige liquidar también cargos o consumos posteriores.
  `BookingPaymentRules` se aplica en tabla, detalle, SQL y mock; SQL relee
  importes antes de transicionar para considerar cambios de otra sesión.
- **Cupón inválido:** impide crear la reserva y se valida al teclear.
  `CodeField.UpdateOnInput` es optativo y se activa en el campo del cupón.
- **Calendario de bloqueo:** puntos para reservas, bloqueos y retenciones web
  vigentes. `BlockCalendarAsync` carga ocupación sin filtros de la pantalla;
  no envía datos de huéspedes a JavaScript. Cambiar unidades recalcula conflictos,
  editar excluye el propio bloqueo y una noche libre entre reservas se permite.
  Consulta fallida o rango ocupado impiden guardar; se conserva la comprobación
  transaccional del servidor para cambios concurrentes.
- **Fechas pasadas:** `BookingDateRules` impide altas de reserva con llegada
  anterior a hoy o salida inválida en modal, servicio SQL y mock. `Today` se
  calcula al consultar. En Disponibilidad, cinta y calendario mensual ocultan
  tanto Crear reserva como Bloquear fechas en días pasados y protegen sus
  callbacks. Solo muestran «No se pueden crear reservas en fechas pasadas».
  La consulta histórica sigue habilitada. Esta restricción para iniciar bloqueos
  se aplicó a las acciones de Disponibilidad; no se cambió la política general
  de edición de bloqueos históricos.
- **Prioridad de tarifa:** de 1 a 10 en alta y edición, con mensaje de conversión
  en español: «La prioridad debe ser un número entero entre 1 y 10.».
  `RateRuleService` y mock rechazan fuera de rango al crear y editar.

### 75.2 Evidencia de validación

Compilaciones de los cambios sin errores ni advertencias. Ejecuciones por módulo
aprobadas: 69 de pagos/cancelación y relacionadas (incluidas 8 SQL), 19 de
cupones/cotización, 38 de calendario de bloqueos (16 SQL), 52 de fechas pasadas
y relacionadas (9 SQL), 11 tras extender la restricción a Bloquear fechas y,
al cierre, 100 de Reglas de tarifa. Los conjuntos se solapan: no se suman ni
sustituyen una ejecución completa de la suite.

Se comprobó en Chromium el control de importes negativos y el módulo de puntos
con Flatpickr real, incluidos cambio de mes y hueco libre. Las pruebas SQL usan
bases temporales. No se crearon reservas, pagos ni bloqueos en dev/UAT durante
estas verificaciones. No se publicó una nueva versión ni se reiniciaron servicios.

### 75.3 Cierre de cupones

El usuario confirmó que el servicio de cupones ya funciona y solicitó retirar
AMOR27 de los pendientes. Caso cerrado por su confirmación; la investigación
anterior se conserva como historial en `frontendhandoff.md`.

### 75.4 Pendientes para el 8 de diciembre

- Continuar las correcciones que indique el usuario, leyendo primero este
  apartado y el cierre de `frontendhandoff.md`; conservar los cambios sin commit.
- Ejecutar la suite completa antes de integrar y realizar el flujo PR → dev →
  UAT cuando se autorice. Los cambios de hoy permanecen locales y no tienen commit.
- Se conservan los pendientes del apartado 74 y de pruebas físicas; no se
  repitieron ni se dieron por resueltos durante esta sesión.

## 76. Revisión de las correcciones de Codex · Claude · 8 de diciembre de 2026

### 76.1 Lo que faltaba en la bitácora

El apartado 75 cubre el 7 de diciembre. Lo que Codex hizo el 8 solo estaba en
`frontendhandoff.md`; resumen:

- **Reglas de tarifa:** avisos de 7 segundos; Prioridad pasa a un selector
  de 1 a 10; mensaje en español para la tarifa por noche y `step="0.01"` en
  vez de `step="10"`, que provocaba avisos nativos del navegador.
- **Motor de precios:** «Selecciona una unidad…» queda oculto y deshabilitado;
  solo se aceptan unidades del catálogo.
- **Servicios premium:** avisos de 7 segundos.
- **Propiedad:** la tarjeta «Cómo queda» pasa a ser «Vista previa en vivo»
  (mini navegador, línea de 24 h, simulador de cobro con
  `PropertyPreviewQuote` sobre `BookingQuoteEngine`). Nuevo
  `TextField.UpdateOnInput`, que es optativo.
- Pendiente nuevo, pedido por el usuario: guardar y recuperar cotizaciones en
  Motor de precios.

### 76.2 Verificación

- Comprobaciones de `CLAUDE.md`: sin comentarios fuera de `<summary>` ni
  identificadores en castellano.
- Suite completa con la app de desarrollo levantada, compilando en una ruta de
  artefactos aparte (`dotnet test --artifacts-path <temporal>`): **1624/1624**,
  0 advertencias.
- No se tocó dev/UAT ni se reinició ningún servicio.

### 76.3 Observaciones abiertas

Por gravedad:

1. **Check-in imposible con total 0.** `BookingPaymentRules.TransitionError`
   exige `paid > 0` además de saldo cero. Los cupones admiten 100 % o un
   importe fijo igual o mayor que la estancia, así que una reserva gratuita
   nunca podría entrar. Debe bastar `total - paid <= 0.004m`. Añadir la prueba.
2. **Ocupación sin límite de fechas.** `Bookings.LoadCalendarBookingsAsync` y
   `AvailabilityService.BlockCalendarAsync` consultan de `DateOnly.MinValue` a
   `MaxValue`: todo el historial cada vez que se abre un modal. El calendario
   de alta ya tiene como mínimo hoy, así que basta con estancias cuya salida
   sea hoy o posterior. En bloqueos se pueden editar bloqueos pasados, así que
   ahí el límite sería el inicio del bloqueo editado.
3. **`NewBookingModal` llama a JS `sync` en cada render.** Con el cupón en
   `UpdateOnInput`, cada tecla vuelve a mandar la lista de ocupación por
   SignalR. Solo debería enviarse cuando cambien `CalendarBookings` o la
   unidad.
4. **Firma de `IBookingStore.TransitionAsync`.** `string? reason` va después
   de `CancellationToken` (CA1068). De las cinco llamadas, solo las dos de
   cancelación pasan el motivo, y lo hacen con `reason:`. Conviene ponerlo
   antes de `ct` ahora, mientras cuesta poco.
5. **Aviso temporal triplicado.** La propiedad `_banner` con `Debouncer`, el
   `_disposed` y el `Dispose` están copiados igual en Reservaciones, Reglas de
   tarifa y Servicios premium. Extraer un ayudante en `Common/Ui` antes de que
   llegue a un cuarto módulo.
6. **Menores:** `NewBookingModal.HasInvalidStay` usa `DateTime.Today` en vez
   de `PricingSource.Today`; a `BookingDateRules` le falta su `<summary>`.
   *(Retirada: también se señaló que el CSS de `.property-live` iba en líneas
   compactas. Era falso: `aurastay.css` ya tenía 888 reglas así.)*

### 76.4 Correcciones aplicadas

El usuario pidió corregir todo y abrir la PR a `develop`.

- **1.** La entrada solo exige que no quede saldo. Nuevos casos `(0, 0)` en
  `BookingPaymentRulesTests`.
- **2.** Alta: ocupación desde hoy. Bloqueos: `QuickBlockModal.LoadCalendar`
  pasa a `Func<DateOnly, …>` y consulta desde `_calendarMinDate`, la misma
  fecha mínima del calendario; `BlockCalendarAsync(since)` acota reservas,
  bloqueos y retenciones. `BlockCalendarTests` comprueba la fecha enviada.
- **3.** `NewBookingModal` recuerda en `_calendarSynced` lo que ya pintó, y
  `sync` devuelve si encontró el selector.
- **4.** `TransitionAsync(id, target, reason, ct)`.
- **5.** Nuevo `Common/Ui/TimedNotice<T>` con `TimedNoticeTests`; las tres
  páginas lo usan.
- **6.** `PricingSource.Today` en el modal de alta; `<summary>` en
  `BookingDateRules`.

Otros detalles de la revisión:

- **Reglas de tarifa con prioridad anterior a la escala 1–10:** el selector no
  podía mostrarlas y el servicio rechazaba guardarlas sin explicación.
  `RateRuleModal` las acota a 10 y avisa del valor anterior.
  `RateRulePriorityModalTests` cubre editar y duplicar.
- `AvailabilityCalendar`: los métodos nuevos estaban entre los `[Parameter]`;
  se movieron debajo.

Documentado en `docs/technical/common/ui.md`, `modules/bookings.md`,
`modules/manual-blocks.md` y `modules/rate-rules.md`.

### 76.5 Qué probar en dev

- Reserva con cupón del 100 %: tras confirmarla, el check-in queda habilitado.
- Nueva reserva: puntos en las noches ocupadas; teclear el cupón no los hace
  parpadear; cambiar de unidad los filtra.
- Bloqueo nuevo y edición de un bloqueo pasado: puntos y conflictos correctos.
- Reglas de tarifa: editar una regla con prioridad mayor que 10 (si existe en
  dev) muestra el aviso y guarda con 10.
- Avisos de 7 s en Reservaciones, Reglas de tarifa y Servicios premium.
- Cancelación con motivo desde Reservaciones y desde Disponibilidad.

## 77. CMS: módulo contratado, contenido en SQL Server e imágenes en Cloudinary · Claude · 8 de diciembre de 2026

Rama `feature/cms-design`. Primer paso del plan del CMS acordado con el
usuario (modelo en `staydatabase.md` §3; decisión: JSON dentro de SQL Server,
sin MongoDB ni archivos).

### 77.1 Qué cambia

- **El CMS solo existe para quien tiene su web con AuraStay.**
  `core.PropertyModules('cms')` ya existía y se sembraba desactivada, pero
  ningún código la leía. Ahora `ModuleAccessHandler` la exige en las políticas
  `module:cms:*`, además del permiso. Vale también para Admin; SuperAdmin pasa
  siempre.
- **Menú:** `MenuDataService.Restrict` quita el CMS si no está contratado y la
  entrada de SuperAdmin para los demás. Hasta hoy el menú no filtraba nada.
- **Pantalla nueva `/admin/modules`** («Módulos contratados», solo SuperAdmin):
  interruptor por propiedad, crea la fila si falta y deja el cambio en la
  bitácora.
- Código nuevo en `Common/Modules` (`LicensedModules`, `PropertyModuleCache`) y
  `Features/Admin/Modules`.

### 77.2 Efecto en dev y UAT

La semilla y las instalaciones dejan `cms` desactivado. Cuando esto llegue a
dev, el CMS dejará de verse para Admin hasta que SuperAdmin lo active en
`/admin/modules`. Es lo esperado, no un fallo.

### 77.3 Verificación

Tras el paso 1, **1661/1661**. Nuevas: `ContractedModulesTests`
(menú, mapeo, SuperAdmin) y `ContractedModulesSqlTests` (handler real contra
SQL Server, alta de fila, bitácora y rechazo fuera de SuperAdmin). No se
recorrió en navegador: la app de desarrollo estaba levantada por el usuario y
no se reinició.

### 77.4 Siguiente

Paso 2 del plan: la migración de `cms.Pages`, `cms.Blocks`,
`cms.BlockContents`, `cms.BlockReferences` y `cms.MediaAssets` con contenido
binario, que retira `cms.CmsSections`.

### 77.5 Limpieza pedida por el usuario: offline, datos demo y mocks sin uso

- **Offline fuera.** Se quitaron las menciones de la documentación vigente
  (`README.md`, `SPEC.md`, `docs/modules/README.md`, `bookings.md`,
  `reporting.md`, `guestcarechat.md`) y la clase `guest-offline-hint` del
  portal pasó a `guest-reconnect-hint` (era el aviso de reconexión del chat).
  La hoja de Operación diaria y el CSV de reservas activas siguen, sin llamarse
  «offline». Las bitácoras conservan sus menciones como historia.
  `offline-plan.local.md` (local, sin subir) se borró a petición del usuario.
- **CMS sin datos de demostración.** Decisión para los pasos 2 a 4: la base no
  siembra secciones ni imágenes de ejemplo; al conectar el CMS a EF se retiran
  `SectionMockService` y los SVG `cms-*.svg`. Las pruebas, con los pocos datos
  que cada una necesita.
- **Mocks retirados** por no tener ningún uso en la aplicación:
  `CashShiftMockService` (la pantalla usa `CashShiftService`/`CashShiftStore`)
  y `GuestCareMockService` con `GuestCareCatalog.LegacyBuildAsync`. Con ellos
  salen `CashShiftTests`, `GuestCareTests`, `Support/SeedMenuCatalog` y dos
  pruebas de `GuestCareChatTests`: probaban el mock, no el código real. Los
  demás `*MockService` siguen porque `DatabaseSeeder` los usa como fuente de
  la semilla.
- **Hueco cubierto:** rotar el PIN, su caducidad a la hora de salida, la
  revocación al hacer check-out y el bloqueo por intentos solo estaban probados
  contra el mock (el bloqueo, en ninguna parte). Ahora los prueba
  `GuestPortalPinSqlTests` contra SQL Server con el código real: 4 pruebas,
  una estancia cada una.

Suite: **1626/1626**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

### 77.6 Paso 2: migración `CmsContentModel`

Commit previo `7dc23e9` con el diseño, el paso 1 y la limpieza.

- **Tablas nuevas:** `cms.Pages`, `cms.Blocks`, `cms.BlockContents` (borrador y
  publicado en JSON, `SchemaVersion`, `RowVersion`) y `cms.BlockReferences`,
  según `staydatabase.md` §3.
- **`cms.MediaAssets` pasa a guardar la imagen:** sale `Url`/`MimeType`, entra
  `Content` (`varbinary`), `ContentType` (png, jpeg o webp, sin SVG), tamaño
  hasta 4 MB, ancho y alto.
- **Sale `cms.CmsSections`**, que nunca se escribió.
- Antes de generarla se comprobó que `AuraStay` y `AuraStay_UAT` tienen 0
  filas en `CmsSections` y `MediaAssets`, así que la migración no pierde nada ni
  choca con las restricciones nuevas.
- **Filtro por propiedad también en los hijos**, a través de su página. EF
  avisaba (10622) y, sin él, una consulta directa a `CmsBlockContents` vería
  otra propiedad.
- **Sin datos de ejemplo:** la semilla no crea páginas ni imágenes.
  `CmsContentModelSqlTests`, 5 pruebas con una página y un bloque cada una.
- La migración se generó con `--configuration Release` porque la app de dev
  tenía bloqueado `bin/Debug`. La pantalla del CMS sigue en memoria hasta el paso 4.

Suite: **1631/1631**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

**Siguiente (paso 3):** separar `SectionContent` en records por tipo de bloque
con versión; luego el paso 4 conecta el servicio a estas tablas y retira
`SectionMockService` y los SVG de ejemplo.

### 77.7 Paso 3: un record por tipo de bloque, con versión

- `Features/Cms/Blocks/`: cinco records V1 para los ocho tipos (`VisualBlockV1`
  para `hero` y `cta`, `TextBlockV1`, `CardsBlockV1` para las tres variantes de
  tarjetas, `FaqBlockV1`, `AnnouncementBlockV1`). Cada uno guarda solo sus
  campos, las imágenes por id de la biblioteca y ningún precio.
- `BlockTypes.All` (clave, record y versión) y `BlockCodec`, que escribe y lee
  el JSON con lectura estricta y rechaza versiones desconocidas.
- `SectionContentMapping` traduce entre el editor y los records: la pantalla
  del usuario no cambió.
- **Corrección del paso 2:** `cms.Blocks` no tenía dónde guardar el nombre del
  bloque que enseña el editor. Como la migración no estaba subida ni aplicada
  en dev ni UAT, se regeneró `CmsContentModel` con `Name nvarchar(80)`.
- `BlockCodecTests`: 10 casos, sin base, un contenido por forma.

Suite: **1641/1641**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

**Siguiente (paso 4):** servicio del CMS sobre EF con borrador y publicado,
`BlockReferences` al guardar y publicar, y retirada de `SectionMockService`
y de los SVG de ejemplo.

### 77.8 Paso 4: el CMS escribe en SQL Server

- **`CmsSectionService`** (*scoped*, un contexto por operación) sustituye a
  `SectionMockService`, con el mismo contrato para que la pantalla cambiara de
  fuente sin cambiar de modelo.
- **Borrador y publicado.** «Guardar como borrador» solo escribe `DraftJson`;
  publicar copia a `PublishedJson`. El interruptor *Visible* publica el
  borrador actual o retira el idioma sin borrarlo. En el editor, el interruptor
  «Publicada» (que no hacía nada) pasó a ser una etiqueta de estado.
- **Concurrencia.** El `RowVersion` viaja con el idioma; si otro guardó en
  medio, el segundo recibe un aviso en vez de pisarlo.
- **Imágenes** solo de `cms.MediaAssets` de la propiedad, servidas en
  `/cms/media/{id}` sin sesión. `BlockReferences` guarda las del borrador y las
  de lo publicado. La comprobación salió de `SectionRules` y pasó al servicio.
- **Sin datos de ejemplo:** salen `SectionMockService`, sus 13 pruebas y los
  cinco SVG `cms-*.svg`. La pantalla tiene estado vacío propio («Tu sitio aún no
  tiene secciones») y, sin propiedad en la sesión, un aviso y modo lectura.
- **JSON con tildes legibles:** el codificador por defecto escribía `\u00ED`.
- **Pruebas:** `CmsSectionServiceSqlTests` (6, contra SQL Server, limpian el
  contenido de la propiedad) y `SectionRulesTests` (las dos del mock que
  probaban reglas reales).
- No se recorrió en navegador: la app de dev sigue con el binario anterior.

Suite: **1636/1636**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

**Siguiente (paso 5):** subir, ver y borrar imágenes en la biblioteca, con
validación por firma, tamaño y dimensiones, y sin borrar las que usa un bloque.

### 77.9 Paso 5: biblioteca de imágenes

- **`CmsMediaService`**: subir, listar con su uso y borrar. El tipo sale de la
  firma del archivo y las medidas de la cabecera (`ImageHeader`, sin librería
  nueva). PNG, JPEG o WebP, hasta 4 MB y 8000 px por lado; SVG no.
- **Borrar solo lo que no se usa**, ni en borrador ni publicado
  (`cms.BlockReferences`); el aviso dice en qué secciones está.
- **`/modulos/cms/medios`** sube, muestra dónde se usa cada imagen y borra con
  confirmación. Sin propiedad o sin permiso, solo lectura.
- **Pruebas:** `CmsMediaServiceSqlTests` (4) e `ImageHeaderTests` (6).
- No se recorrió en navegador: la app de dev sigue con el binario anterior.

Suite: **1646/1646**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

**Siguiente:** PR de `feature/cms-design` a `develop`. Después del despliegue el
CMS empieza vacío y solo aparece en propiedades con el sitio web activado en
`/admin/modules`. Queda el sitio público que lea lo publicado.

### 77.10 Todas las imágenes a Cloudinary

Decisión del usuario, con la PR #5 ya abierta: «para todo el tema de las
imágenes vamos a utilizar Cloudinary». Se hizo dentro de la misma PR, con sus
tres respuestas: todo (CMS, marca y objetos perdidos), las fotos de objetos
perdidos **privadas** con enlace que caduca, y lo que ya existe se sube al migrar.

- **`Common/Images`**: `IImageStore` y `CloudinaryImageStore` (SDK
  `CloudinaryDotNet` 1.29.3). En la base solo queda `PublicId` y `Version`.
- **Migración `ImagesToCloudinary`:** quita `cms.MediaAssets.Content` (la tabla
  no se ha desplegado nunca) y deja opcionales `core.PropertyLogos.Content` y
  `ops.LostItemPhotos.Data`, con un CHECK que exige bytes o referencia.
- **`ImageBackfillService`** sube al arrancar los logos y fotos que siguen en
  la base y les borra los bytes. Mientras tanto, las rutas los sirven desde la
  base. Las columnas se borrarán en otra migración cuando estén vacías en todas partes.
- **Rutas estables:** `/cms/media/{id}` y `/branding/…` redirigen a Cloudinary;
  `/luggage/lost-property/photo/{objeto}` exige ver objetos perdidos y redirige
  a un enlace privado de diez minutos. Se usa `private` y no `authenticated`
  porque solo `private` caduca sin plan de pago.
- **El QR** descarga el logo de Cloudinary, porque lo mete dentro de la imagen.
- **Configuración:** `Cloudinary:Url` como secreto. En local, secretos de usuario
  (se añadió `UserSecretsId`); en dev y UAT, `DEV_CLOUDINARY_URL` y
  `UAT_CLOUDINARY_URL` en GitHub. Producción (IIS), a mano, como la conexión.
- **Fuera** `LostPropertyRules.EncodePhoto`, que ya no usaba nadie.
- **Pruebas** con `FakeImageStore`: `LostPropertyPhotoSqlTests` (2), y
  `BrandingSqlTests` y `CmsMediaServiceSqlTests` ampliadas.
- **Sin probar contra Cloudinary real:** no hay credenciales en esta máquina.

Suite: **1651/1651**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

### 77.11 Fuera el selector de imágenes mock de objetos perdidos

- Pedido del usuario: el editor de objetos perdidos ofrecía tres «imágenes
  mock» que ahora se subirían a Cloudinary con cada elección. Sale el selector
  y sus estilos `.lost-photo-choice`.
- Las tres ilustraciones siguen en `PropertyOptions.Photos` porque `--seed` las
  usa para sus hallazgos de ejemplo; `ImageBackfillService` las sube al arrancar.
- `frontendhandoff.md`: entrada nueva «CMS conectado e imágenes en Cloudinary»,
  con los cambios de contrato de la pantalla y las reglas para la próxima
  entrega (ninguna imagen guardada como `data:`, no construir URL de Cloudinary
  en la pantalla, los tres estados de `Photo`).

Suite: **1651/1651**, 0 advertencias. Las comprobaciones de `CLAUDE.md`, sin resultados.

### 77.12 Pendiente para el 9 de diciembre de 2026

*(Corregido el 9 de diciembre: este plan suponía la PR #5 abierta, pero se
fusionó la misma noche del 8. Lo que cambia está en el 77.13.)*

El plan era dejar la PR #5 abierta, **sin fusionar**, a la espera de las
credenciales de Cloudinary, que el usuario dará el 9 de diciembre. En orden:

1. **Credenciales.** Formato `cloudinary://<api_key>:<api_secret>@<cloud_name>`:
   - local: `dotnet user-secrets set "Cloudinary:Url" "…" --project src/AuraStay.Web`;
   - GitHub: secretos `DEV_CLOUDINARY_URL` y `UAT_CLOUDINARY_URL`;
   - producción (IIS): `Cloudinary__Url` y `Cloudinary__Folder` en el grupo de aplicaciones.
2. **Probar contra Cloudinary real**, con la app levantada sobre la rama:
   - biblioteca del CMS: subir, ver en el editor y en `/cms/media/{id}`, y
     borrar (y que desaparezca de Cloudinary);
   - marca: logos, monocromo y portada; el QR con el logo dentro;
   - objetos perdidos: foto nueva, cambiarla y quitarla; comprobar que el
     enlace privado deja de abrir pasados diez minutos;
   - `ImageBackfillService`: que suba los logos y fotos que ya había en las
     bases locales y deje `Content`/`Data` en `NULL`.
3. **Recorrido en navegador** de secciones (borrador, publicar, conflicto entre
   dos pestañas), biblioteca, Apariencia y objetos perdidos.
4. ~~**Fusionar la PR #5** (squash)~~ — ya fusionada (77.13). Queda activar el
   sitio web en `/admin/modules` para la propiedad que lo use.

Más adelante, fuera de esta PR:

- una migración que borre `core.PropertyLogos.Content` y
  `ops.LostItemPhotos.Data` cuando estén vacías en todos los ambientes;
- el sitio público que lee lo publicado.

### 77.13 Corrección del 9 de diciembre: la PR #5 ya está en dev

Al revisar la bitácora contra el repositorio:

- **La PR #5 se fusionó en `develop` el 8 a las 20:09** (`9798ad5`, squash),
  antes de las credenciales. El paso 4 del 77.12 se hizo primero; los pasos 1
  a 3 siguen pendientes.
- **Dev tiene la versión `0.2.0-dev.30` sin Cloudinary.** El despliegue
  (run `48210746976`) terminó bien, pero con `CLOUDINARY_URL` vacío: en GitHub
  solo existen `DEV_CONNECTION` y `UAT_CONNECTION`. `deploy-service.yml` solo
  avisa en ese caso, así que en dev:
  - subir imágenes al CMS, a la marca o a objetos perdidos falla;
  - `ImageBackfillService` no puede subir lo que ya había; las rutas siguen
    sirviendo esos logos y fotos desde la base, así que lo existente se ve;
  - la migración `ImagesToCloudinary` ya está aplicada en la base de dev;
  - el CMS ya no aparece para Admin hasta activarlo en `/admin/modules` (77.2).
- **Para arreglar dev:** crear `DEV_CLOUDINARY_URL` (y `UAT_CLOUDINARY_URL`) en
  GitHub y volver a desplegar `develop`. No hace falta código nuevo.
- **Prueba inestable:** el commit `e5281a7` relanzó el CI porque
  `DebouncerTests` falló por tiempos. Depende del reloj real; conviene hacerla
  determinista antes de que vuelva a frenar una PR, más ahora que
  `TimedNotice<T>` también usa `Debouncer`.
- `debug.log` (errores SSL de Chrome) se añade a `.gitignore`.
- La verificación contra Cloudinary real se hará en la rama
  `feature/cloudinary-verification`, sin PR ni despliegue hasta terminarla.

### 77.14 Verificación contra Cloudinary real · 9 de diciembre de 2026

Cuenta `devjara`, app local en `:5153` sobre la rama, carpeta `aurastay/local`.
Recorrido en Chrome como `gerencia` (Admin). Como en local no hay SuperAdmin,
el CMS se activó directamente en `core.PropertyModules`; `/admin/modules`
queda cubierto por `ContractedModulesSqlTests`, no por este recorrido.

**Configuración.** El primer arranque no encontró la URL: el secreto se guardó
con la clave `CLOUDINARY_URL=cloudinary://…` y luego con el `cloud_name` de
ejemplo. Corregido a `Cloudinary:Url`. Al diagnosticarlo, el API secret quedó
impreso en la conversación: **hay que regenerarlo** en Cloudinary y usar el
nuevo también en GitHub.

Lo que funcionó:

- **`ImageBackfillService`:** subió las 3 fotos de objetos perdidos que había
  en la base y dejó `Data` en `NULL`.
- **Biblioteca del CMS:** subir, ver en la biblioteca, en el editor y en
  `/cms/media/{id}` (302 a Cloudinary, sin sesión). Usada en una sección,
  Borrar queda deshabilitado y la tarjeta dice dónde se usa; quitada de la
  sección y publicada, se borra y Cloudinary responde 404.
- **Secciones:** borrador, publicar (exige texto y destino del botón y texto
  alternativo) y ocultar. **Conflicto entre dos pestañas:** la segunda en
  guardar recibe «Otra persona guardó esta sección mientras la editabas…» y no
  pisa la versión de la otra.
- **Marca:** logo horizontal y cuadrado se guardan como referencia;
  `/branding/{propiedad}/logo/wide` redirige a Cloudinary. El QR lleva el logo
  cuadrado incrustado. Restaurar borra la fila y la imagen de Cloudinary.
- **Objetos perdidos:** las fotos se ven en la lista; la ruta sin sesión manda
  al login; con sesión redirige a un enlace `type=private` con `expires_at` a
  600 s, y pasado ese tiempo Cloudinary responde 401. La URL pública del mismo
  `public_id` da 404. Cambiar la foto borra la vieja de Cloudinary; quitarla
  también.

Hallazgos:

1. **Cloudinary entrega las fotos privadas con `Cache-Control: public,
   max-age=2592000`.** El navegador que ya vio una foto puede conservarla 30
   días: una primera prueba de caducidad dio 200 justamente por eso. Detalle en
   `docs/technical/common/images.md`. Queda por decidir si basta o si la ruta
   debe servir los bytes con `private, no-store`.
2. Las 3 fotos de la semilla eran **SVG** y se subieron así, aunque las
   subidas nuevas no admiten SVG. Solo afecta a datos de ejemplo de `--seed`.
3. La portada de Inicio está protegida y no se puede borrar desde la pantalla;
   la sección de prueba se borró por SQL.

Estado de la base local tras la prueba: CMS vacío y **activado** para la
propiedad; logos restaurados a los de AuraStay; OP-0117 con una foto nueva de
prueba y OP-0113 sin foto.

**Siguiente:** regenerar el secret; crear `DEV_CLOUDINARY_URL` y
`UAT_CLOUDINARY_URL` en GitHub; volver a desplegar `develop` para que dev suba
imágenes; activar el sitio web en `/admin/modules` de dev.

---

## 78. Front de Penpot, la app sin semilla ni mocks y webhooks con la propiedad real · Claude · 9 de diciembre de 2026

### 78.1 Front

Llegaron cambios de front hechos con Codex: estados vacíos de Multimedia y
Secciones del CMS con las ilustraciones de Penpot, la apariencia de Penpot 05/06
en Nueva reserva y `CurrencyInput` con MXN, USD y EUR (`CurrencyFormatting`).
Antes del commit se quitaron dos líneas en blanco sueltas en `AuthEntities.cs`,
se pasaron al castellano los comentarios del CSS nuevo y se quitó una línea
vacía al final de `frontendhandoff.md`. `design-qa.md` no se sube: es un informe
de QA de Codex que dice «blocked» y apunta a rutas temporales.

### 78.2 Sin semilla ni mocks en la aplicación

Decisión del usuario: se prueba todo con datos reales, sin mocks y sin semilla.

- Se quitó `--seed` de `Program.cs`. Una base nueva, también la local, se
  prepara con `--setup` y se llena desde las pantallas.
- `DatabaseSeeder`, `RestaurantSeed`, `ServiceCatalogSeed` y los diez
  `*MockService` pasaron a `tests/AuraStay.Tests/Support/Fixtures/`. No se
  borraron porque los mocks delegan en las clases `*Rules` reales y sus pruebas
  cubren código de producción. Ahora solo los usan las pruebas, y
  `SqlTestDatabase` llena con ellos la base temporal.
- `SeedIds` se partió: la app conserva `SystemIds.SystemUser`, que crea
  `--setup` y firma los bloqueos de iCal. Los ids de Aura Cabañas, Recepción y
  Gerencia quedaron en las pruebas.
- También salieron de la app las fotos SVG falsas y las unidades fijas de Objetos
  perdidos (ahora `LostPropertySamples`, en las pruebas). `PropertyEditor` ya no
  trae unidades por defecto.
- Se borró código sin uso: `AppStateService`, que venía de la plantilla, y los
  records `CarePortalRequest` y `CareQuantity`.
- Las notas del seeder se movieron de `docs/technical/common/persistence.md` a
  `docs/technical/testing.md`. También se actualizaron README, `staydatabase.md`,
  `environments.md`, `cicd.md`, `program.md` y los documentos de cada módulo.

### 78.3 Bug: los webhooks llevaban la propiedad de prueba

Salió durante la limpieza. `NotificationDisplay.Payload` escribía siempre el id
fijo de Aura Cabañas en `propertyId`, también en los envíos reales a n8n. Ahora
recibe la propiedad que envía. Los ejemplos del catálogo usan `Guid.Empty`, y
`ForProperty` les pone la propiedad real cuando se mandan como prueba. Lo vigila
la prueba nueva `A_webhook_payload_carries_the_sending_property`.

### 78.4 Base local

La base local `AuraStay` todavía tiene los datos sembrados de antes. No se tocó.
Para probar desde cero hay que borrarla y prepararla con
`dotnet run --project src/AuraStay.Web --launch-profile http -- --setup "<negocio>" <correo> <contraseña>`.

### 78.5 CI: `DebouncerTests` deja de depender del reloj

El primer CI de la PR #6 falló en `A_burst_of_keystrokes_runs_once`, la prueba
inestable anotada en el 77.13. `Debouncer` recibe ahora un `TimeProvider` y
sus pruebas usan `FakeTimeProvider`. Se añadió `Nothing_runs_before_the_delay`.
El usuario creó en GitHub los secretos `DEV_CLOUDINARY_URL` y
`UAT_CLOUDINARY_URL`; rotará el API secret más adelante.

**Siguiente:** revisar y fusionar la PR #6 en `develop`, con lo que dev se
despliega ya con Cloudinary; probar en dev con datos reales.

### 78.6 Fusión y despliegue

La PR #6 se fusionó en `develop` (`8915ef3`). El primer despliegue en dev
(`0.2.0-dev.35`) falló en la prueba de humo: el servicio se caía al arrancar con
`Invalid CLOUDINARY_URL scheme`, porque el secreto no empezaba por
`cloudinary://`. Se volvieron a guardar `DEV_CLOUDINARY_URL` y
`UAT_CLOUDINARY_URL` con `gh secret set`, tomando el valor de los user-secrets
locales, y el usuario relanzó el paso fallido desde GitHub. El token de `gh` de
esta máquina no tiene permiso sobre Actions. Dev quedó arriba con Cloudinary.

**Pendiente:** con una URL de Cloudinary mal escrita, la app entera no arranca.
Sería mejor que arrancara y solo fallaran las imágenes.

---

## 79. Panel de inicio: backend para la pantalla de Codex · Claude · 9 de diciembre de 2026

El inicio (`/`) era un rótulo vacío. Reparto acordado con el usuario: Claude
hace el backend en `feature/dashboard-backend` y Codex hace la pantalla a partir
de `frontendhandoff.md` («Panel de inicio: backend listo para conectar»).

- `DashboardService.GetAsync()` devuelve en una lectura recepción hoy, los
  próximos 7 días, ingresos del mes, avisos, atención al huésped, equipaje,
  insumos y caja.
- Cada bloque llega `null` si el usuario no puede ver su módulo o la propiedad no
  lo contrató.
- Lo que ya tenía dueño se pide a su servicio (Reportes, campana, equipaje,
  insumos y caja) para no tener dos números distintos para lo mismo.
- Ocupación sobre unidades **activas**. Fuera de servicio: unidades en
  mantenimiento más las bloqueadas esta noche, sin contar los bloqueos liberados.
  Una salida de hoy no ocupa la noche.
- Un bloque que falla se registra y no tumba el panel.
- 6 pruebas contra SQL Server; suite completa **1676/1676**. Las pruebas se
  corrieron con `-o` a una carpeta temporal porque la app local estaba levantada
  y bloqueaba `bin`.
- Docs: `docs/modules/dashboard.md` y `docs/technical/modules/dashboard.md`.

**Siguiente:** Codex construye `Features/Dashboard/Dashboard.razor` en esta rama.
Después, una PR a `develop`.

---

## 80. Panel de inicio: tablas de la casa y bloques de dirección · Claude · 9 de diciembre de 2026

El usuario revisó la pantalla de Codex y la rechazó. Lo que vio: no respetaba
nuestras tablas ni tenía buscadores, el control operativo no le servía al dueño
y le faltaba información.

Lo que había:

- Un estilo propio (`dashboard-panel`, 731 líneas de CSS) en lugar de las
  tarjetas del tema.
- Una tabla de estancias sin buscador, filtro ni paginador.
- Una «Vista de ejemplo» con cifras inventadas que se abría por defecto en
  Development.

**Backend.** `DashboardService` añade cinco bloques con datos reales:

- **Dinero de hoy** (Pagos · ver): lo cobrado hoy, neto de devoluciones y por
  canal, contra ayer; el saldo por cobrar; los cobros pendientes y los fallidos.
- **Venta del día** (Reservaciones · ver): las reservas creadas hoy y su
  importe por canal; las cancelaciones de hoy, sacadas de `BookingStatusHistory`;
  las reservas pendientes que llegan esta semana; lo reservado a 30 días.
- **Restaurante hoy** (Restaurante · ver): las reservas de mesa, los comensales,
  sentados, por confirmar y «no llegó», y las próximas mesas.
- **Eventos y agenda** (Eventos · ver): las actividades de hoy, las solicitudes
  nuevas y en revisión, y los eventos privados confirmados a 30 días.
- **Metas del equipo** (Reportes · ver): sale de `StaffGoalService`, con su
  promedio ponderado y sus estados.

Personal en turno, reclamos y paquetes no tienen tabla, así que no se muestran.

**Pantalla.** Se rehízo con las piezas de siempre:

- `card custom-card` y la tira de KPI de Reservaciones.
- **Movimientos de hoy** con `AppTabs` (llegadas y salidas), `SearchField`,
  filtro por estado, `TablePager` y `RowActions`. «Ver reserva» abre
  `/hospitality/bookings?buscar=<código>`; ese parámetro es nuevo en
  `Bookings.razor`.
- **Qué atender hoy** incluye también cobros fallidos, reservas de la semana por
  confirmar, mesas por confirmar y solicitudes de evento.
- Secciones **Dirección**, **Restaurante y eventos** y **Control operativo**.
- El CSS aislado bajó a unas 30 líneas.

**Archivos retirados.** Salieron la vista de ejemplo, su CSS, sus pruebas,
`DashboardMetric` y `DashboardStays`. Hay copia de lo que hizo Codex en el
scratchpad de la sesión.

**Pruebas.** 4 pruebas SQL nuevas: cobros, venta, restaurante y eventos. Las de
render se reescribieron (16). Suite completa **1697/1697**. Se corrió con `-o`
porque la app local estaba levantada.

**Pendiente:** revisión en navegador con un perfil de dueño y otro de
recepción, en escritorio, 390 px y modo oscuro. Después, la PR a `develop`.

### 80.1 Segunda pasada visual

El usuario volvió a rechazar el panel: «diseño súper pobre», el control
operativo amontonado y Movimientos de hoy saltaba al cambiar entre llegadas y
salidas.

Se tomó el tablero 08 de Penpot como referencia visual y se rehízo la capa
visual con datos reales:

- **Un sistema propio pero pequeño en `Dashboard.razor.css`**, sobre las
  variables del tema para que valga en claro y oscuro:
  - tarjeta de sección (`DashboardSection`);
  - tira de KPI;
  - tarjeta de control con estado, valor, detalle en color y pie con enlace;
  - etiquetas y chips por tono;
  - rejillas con 24 px de separación.
- **Movimientos de hoy fijo**: control segmentado de ancho fijo,
  `table-layout: fixed` con `colgroup`, alto reservado para 5 filas y para el
  paginador. Con o sin filas, nada cambia de tamaño.
- **Orden**:
  1. indicadores;
  2. semana y qué atender hoy;
  3. movimientos y restaurante;
  4. metas del equipo;
  5. venta, dinero y eventos;
  6. control operativo en rejilla de tres (con caja e ingresos del mes, como
     en el tablero).
- **Errores que salieron en las pruebas y se corrigieron**:
  - Con un aviso crítico, la tarjeta de avisos ya no llevaba al centro de
    avisos.
  - «Qué atender hoy» no se podía volver a plegar.

**Pruebas:** 28 del panel; suite completa **1698/1698**.

**Pendiente:** verla en navegador con sesión iniciada. Claude no inicia sesión
con la contraseña del usuario; la copia corre en `localhost:5177`.

### 80.2 Tercera pasada: diseño con jerarquía

El usuario pidió entender primero el diseño, no añadir datos. Diagnóstico con
sus datos reales:

- todo blanco y del mismo peso;
- rojo en textos normales, porque el `secondary` del tema es terracota y se
  usaba como gris;
- ceros y vacíos en cajas enormes;
- la misma cifra repetida tres veces;
- una gráfica sin explicar.

**Rediseño:**

- banda de color con el mes;
- «Requiere atención» con fondos por gravedad;
- «Hoy en el hotel» con cifras de color;
- la semana con barras propias;
- una fila de negocio de cuatro tarjetas;
- una franja compacta de áreas.

Revisado en pantalla con la cuenta de gerencia de Development.

**Pruebas:** suite completa 1699/1699.

**Pendiente:**

- revisarlo en móvil, porque la ventana del navegador estaba maximizada;
- el dinero en riesgo (saldos vencidos frente a futuros) y lo vendido a
  30/60/90 días necesitan consultas nuevas.

### 80.3 Panel de metas del equipo

El usuario aprobó la tercera pasada («ahora sí, mira qué diferencia») y pidió
ver cómo van las metas de su gente, como dueño.

Se añadió un renglón propio, igual que «Hoy en el hotel»:

- cuatro cifras de avance;
- pestañas por estado;
- la tabla de cada meta: responsable, lleva contra objetivo o tope, avance,
  estado y días que faltan;
- al lado, «Por persona» con el promedio por área.

El servicio ya leía las metas: ahora también devuelve cada fila
(`DashboardGoal`).

**Pruebas:** 1701/1701.

### 80.4 Buscador en metas, mini gráficas y áreas segmentadas

- **Metas:** buscador y paginador siempre visibles.
- **Mini gráficas** junto a la cifra principal: cobrado y vendido de los
  últimos 7 días, y solicitudes de eventos de las últimas 6 semanas.
- **Estado de las áreas en contenedores** con su salud y su detalle:
  - insumos con categoría, ubicación y último registro;
  - equipaje con rack y tiempo en bodega;
  - objetos perdidos con quién los encontró;
  - restaurante, avisos y atención.

El insumo no tiene responsable en la base: se muestra quién lo movió por
última vez.

**Pruebas:** 1703/1703.

### 80.5 Estado de las áreas: diseño afinado

Las áreas se ordenan por gravedad. Cada contenedor tiene una cabecera con
fondo de color, cifra y pastillas de desglose. Los renglones llevan iconos de
estado, datos con iconos y el valor en una pastilla; en insumos, además, una
barra de existencia contra el mínimo. Todos los contenedores tienen la misma
altura y el pie dice «+N más».

### 80.6 Diez por lista, orden por estatus y la tarjeta Por persona / Por área

- Hoy en el hotel, Metas, Por persona y las áreas muestran 10 renglones,
  ordenados por estatus y luego por lo más reciente.
- En Hoy en el hotel, el buscador y el paginador quedan siempre visibles.
- **Por persona:** franjas con color de estado, una barra con marcas en 75 % y
  90 %, y su pastilla.
- **Por área:** fichas con un anillo de avance.

**Pruebas:** 1703/1703.

### 80.7 Estados vacíos y tarjetas de negocio

- **Estados vacíos:** icono con halo, título y explicación, más los indicadores
  del área en cero (por ejemplo, Sin leer 0 y Pedidos en curso 0; Comensales,
  Sentadas y No llegaron en 0).
- **Dinero, Venta y Eventos:** banda de color con la cifra principal, mini
  gráfica ancha con la etiqueta de cada barra, tres fichas de indicadores y
  listas con barras de participación.

**Pruebas:** 1703/1703.

### 80.8 Paleta pastel

Los colores del panel bajan a tonos pastel: un tono suave para fondos, barras
e iconos y uno más oscuro para los textos. Los iconos y los avatares pasan de
un fondo sólido a uno pastel, y la banda principal se aclara.

### 80.9 Banda de ingresos clara, globo en las gráficas y títulos

- **Banda de ingresos:** fondo pastel claro con texto oscuro y la gráfica del
  ingreso por día del mes. Seis fichas: ocupación con noches, ADR, RevPAR,
  venta directa con la comisión ahorrada, extras y mejor unidad. Debajo, el
  canal que más vende.
- **Mini gráficas:** globo propio con la fecha y el valor al pasar el ratón.
- **Títulos:** los de sección y de tarjeta se distinguen con acento, peso y
  línea divisoria.

**Pruebas:** 1703/1703.

### 80.10 Próximos 7 días: niveles por noche y globo con el detalle

- **Banda:** la ocupación de la semana, con noches libres y llegadas.
- **Barras por nivel:** menta lleno, azul a medias y durazno por vender, con el
  fin de semana marcado y hoy con un anillo.
- **Globo propio:** ocupadas, libres y llegadas de la noche.
- **Fichas:** noche más llena, noches libres con la más floja, y llegadas.

**Pruebas:** 1703/1703. Sin commit, a pedido.

**Pendiente:** el usuario revisa la pantalla antes de subir los cambios de la
sesión 80 a `feature/dashboard-backend`.

## 81. Panel de inicio: tarjetas por sección, atención, cartera y el panel en cero · Claude · 10 de diciembre de 2026

### 81.1 Análisis de la bitácora de la sesión 80

Se revisaron los apartados 77.12 a 80.10. Se agregan aquí la fila de la
sesión 80, que faltaba en la tabla, y la cabecera al día.

### 81.2 Cada sección, su tarjeta

El panel ya no va sobre un fondo blanco que lo une todo: el lienzo es gris
claro y cada sección es una tarjeta, con las fichas internas en un gris
todavía más suave. El contenedor blanco del estilo de página «flat»
(`.main-body-container`) se vuelve transparente **solo en el panel**, con
`:has(.dash)` en `app.css`. El resto de la aplicación queda como estaba.

### 81.3 «Requiere atención» por gravedad

Sin cambiar los colores, los asuntos se agrupan en tres niveles (Urgente,
Para hoy, Por revisar), con el resumen arriba y cada nivel en una sola fila
de 3 fichas. Si un nivel no cabe, la última ficha dice «+N asuntos más» y lo
despliega. Plegado es lo de inicio. Desde 1400 px, lo desplegado se desplaza
dentro de la tarjeta, que no crece más que la cartera.

### 81.4 Cartera por cobrar

La fila de atención se comparte con una tarjeta nueva: el saldo pendiente
repartido por la llegada de cada reserva (vencido, llegan hoy, en 1 a 7 días,
en 8 a 30 y más de 30), con barra apilada y lista. Sale de
`CollectionsAsync`, con los tramos en `DashboardService.Span()`.

### 81.5 El panel en cero

Lo que ve un cliente recién dado de alta. Los problemas se encontraron en
Chrome, pintando lo que el servicio devuelve a una propiedad nueva, sin
unidades y con 5. Las correcciones se comprobaron con pruebas, no en el
navegador: la sesión caducó al reiniciar la app.

- «Requiere atención» sin asuntos es una tarjeta del mismo alto que la
  cartera, sin el hueco de antes. Sin unidades pide «Empieza por tus
  unidades», y el aviso de arriba ya no se repite.
- «Hoy en el hotel» dice «Sin movimientos» en vez de «Todo hecho», y ofrece
  «Nueva reserva».
- «Próximos 7 días» no nombra una «noche más llena» al 0 %.
- Las gráficas de barras todas en cero llevan un rótulo («Aún sin ingresos
  este mes», «Sin cobros en los últimos 7 días», …).

El detalle está en `docs/technical/modules/dashboard.md`, en «El panel en
cero».

**Pruebas:** 1717/1717, 0 advertencias.

**Pendiente:**

- Revisar en dev, con sesión iniciada, el panel en cero.
- Rotar el secreto de Cloudinary. Lo hace el usuario en la consola de
  Cloudinary, y luego se actualizan `DEV_CLOUDINARY_URL` y el del servicio.
- A `uat` no se pasa nada: por indicación del usuario, solo `develop`.

## 82. Panel de inicio: vista Reservas y detalle de la unidad (fase 1) · Claude · 10 de diciembre de 2026

### 82.1 Diseño primero

Antes de tocar código se acordó con el usuario un lienzo con dos vistas por perfil, Restaurante y Reservas. Cada una tiene sus KPI y un detalle aparte para la mesa y para la cabaña. A petición suya, el detalle es una vista nueva y no un panel encima. La propuesta escrita está en `docs/technical/modules/dashboard-views-proposal.md`, con cinco fases. El usuario pidió llevarla por fases, no todo junto.

### 82.2 Fase 1

- El panel tiene ahora vistas. Reportes abre Dirección y puede cambiar a Reservas; Reservas sin Reportes abre directo en su vista. La elección viaja en `?vista=`.
- Vista Reservas:
  - las unidades como puertas en SVG, agrupadas por tipo (Estándar, Premium, Suite), con selector de siete días y una ficha lateral;
  - indicadores con anillo (ocupación esta noche, venta directa, reservas directas, extras del mes);
  - Accesos de hoy: portales, llegadas sin portal, pulseras listas y lectores NFC y QR;
  - debajo, los movimientos, la semana, las ventas y la cartera de siempre.
- El detalle de la unidad está en `/inicio/unidad/{id}`: el plano con los avatares, quién está (con los nombres por capturar), los pedidos a la habitación, el acceso y la estancia.
- Todo sale de lo que ya guarda la base, sin migraciones. El tipo de puerta se deduce del precio base promedio de cada categoría (ver `docs/technical/modules/dashboard.md`).

**Pruebas:** 1735/1735, 0 advertencias. Las nuevas están en `ReceptionViewTests` y `ReceptionBoardServiceSqlTests`.

**Pendiente:**

- Revisar en dev, con sesión iniciada, la vista Reservas y el detalle.
- Fase 2: la vista Restaurante. Fase 3: pulseras por huésped (migración). Fase 4: pedidos por asiento y cuenta de mesa (migración). Fase 5: el área Restaurante en las metas.
- Preguntas abiertas para el usuario: tipo de puerta a mano o por precio, cuenta dividida, propina y pulseras por persona.
- A `uat` no se pasa nada: solo `develop`.

## 83. Panel de inicio: vista Restaurante y detalle de la mesa (fase 2) · Claude · 10 de diciembre de 2026

### 83.1 Fase 1 en develop

El usuario aprobó el PR #8 y se fusionó a `develop`.

### 83.2 Fase 2

- **Vista Restaurante** (`?vista=restaurante`), para quien tiene el permiso de Restaurante:
  - Cubiertos de hoy, con barras por turno y seis cifras: reservadas, sentadas, por confirmar, no llegaron, hospedados y alergias;
  - Requiere atención: mesas por confirmar, alergias y el turno más lleno;
  - el salón por turno en SVG, con una ficha al lado y la lista del servicio;
  - indicadores con anillo y los próximos 7 días.
- **Detalle de la mesa** en `/inicio/mesa/{id}`: la mesa con los comensales alrededor, quién viene (con los nombres de la estancia si es huésped), dieta y alergias, la reserva y la comanda vacía con su explicación.
- Sin migraciones. Cada reserva de mesa es una mesa, porque la base no guarda mesas físicas. Las metas de partida viven en `FloorRules` hasta la fase 5.

**Pruebas:** 1747/1747, 0 advertencias. Las nuevas están en `RestaurantViewTests` y `RestaurantBoardServiceSqlTests`.

**Pendiente:**

- Revisar en dev, con sesión iniciada, las vistas Reservas y Restaurante.
- Fase 3: pulseras por huésped (migración). Fase 4: comanda por silla y cuenta de mesa (migración). Fase 5: área Restaurante en metas.
- A `uat` no se pasa nada: solo `develop`.

## 84. Panel de inicio: pulseras por huésped (fase 3) · Claude · 10 de diciembre de 2026

### 84.1 Fase 2 en develop

El usuario aprobó el PR #9. Se fusionó a `develop` cuando terminó el CI.

### 84.2 Fase 3

- **Tabla `ops.WristbandAssignments`** (migración `WristbandAssignments`): qué pulsera lleva cada persona de una estancia. Una pulsera no puede estar en dos estancias a la vez (índice único filtrado). Libre o puesta se deriva, igual que los tags de equipaje.
- **Llegada:** al registrar el Check-in, desde Reservas o Disponibilidad, sale el paso «Pulseras». El lector USB teclea el UID; también vale el código impreso. Se puede registrar la llegada aunque falten.
- **Salida:** se marcan las que regresaron. Las que no, se cierran igual y el tag queda extraviado.
- **Detalle de la reserva:** sección Pulseras para poner, ver y devolver.
- **Dispositivos:** una pulsera puesta sale «En uso», lleva a la reserva y no se libera desde ahí.
- **Panel, vista Reservas:**
  - «puestas/personas» bajo cada puerta;
  - «Pulseras libres» en Accesos;
  - el indicador «Pulseras puestas al llegar» (`wristbands_on_arrival`, meta 100 %, ya en `StaffGoalCatalog`);
  - la lectura desde el detalle de la unidad.
- Si la propiedad no tiene pulseras en el inventario, nada de esto aparece y la llegada no cambia.

**Decisión provisional:** una pulsera por persona, menores incluidos (pregunta abierta 4 de la propuesta). Si se decide «solo adultos», cambian `StayWristbands.Expected` y `DoorStay.WristbandsComplete`.

**Pruebas:** 1760/1760, 0 advertencias. Las nuevas están en `WristbandRulesTests` y `WristbandServiceSqlTests`.

**Pendiente:**

- Revisar en dev el paso de pulseras con un lector real.
- Guardaequipaje todavía deja poner en un folio una pulsera que lleva una estancia. Es anterior a esta fase.
- Fase 4: comanda por silla y cuenta de mesa (migración). Fase 5: área Restaurante en metas.
- A `uat` no se pasa nada: solo `develop`.

### 84.3 Pendientes para mañana (11 de diciembre de 2026)

1. **Revisar y fusionar el PR #10** a `develop` cuando el usuario lo apruebe. Antes, esperar el CI («Versionar, compilar y probar»).
2. **Probar en dev, con sesión iniciada:**
   - Dar de alta dos o tres pulseras en Dispositivos (tipo pulsera, con el UID leído).
   - Registrar una llegada desde Reservas y otra desde Disponibilidad, y poner pulseras con el lector y con el código impreso.
   - Revisar que la puerta del panel pase a «1/N» y que «Pulseras libres» baje.
   - Registrar una salida desmarcando una pulsera, y confirmar que sale extraviada en Dispositivos.
   - En Dispositivos, intentar liberar una pulsera puesta: el diálogo debe nombrar la reserva y llevar a ella.
   - Revisar a 390 px y en modo oscuro el panel de pulseras, el modal del paso y la sección del detalle de la reserva.
3. **Pregunta abierta 4:** confirmar con el usuario si los menores llevan pulsera o solo los adultos. Si es «solo adultos», cambian `StayWristbands.Expected` y `DoorStay.WristbandsComplete`, junto con sus pruebas.
4. **Guardaequipaje:** impedir que se ponga en un folio una pulsera que lleva una estancia (`LuggageService`). Es un hueco anterior a la fase 3.
5. **Fase 4:** comanda por silla y cuenta de mesa (migración), en una rama nueva desde `develop` una vez fusionado el #10.
   - **La base es la maqueta:** el tablero «Detalle de mesa» de [`docs/design/dashboard-views/`](docs/design/dashboard-views/README.md), que lista lo que toma la fase 4.
   - **Antes de la migración, preguntar al usuario:** la 2 (¿cuenta por silla o por mesa?) y la 3 (¿se registra la propina, y a quién se reparte?).
6. Nada a `uat`.

## 85. Análisis de la bitácora del 10, cuenta y propina para la fase 4, y Guardaequipaje con la pulsera de la estancia · Claude · 11 de diciembre de 2026

### 85.1 Análisis de la bitácora del 10

Se revisaron los apartados 81 a 84 contra git y GitHub. Lo que estaba mal:

- La cabecera se había quedado en el apartado 81: 1717 pruebas y la PR #7 pendiente. Corregida.
- A la tabla de sesiones le faltaban las filas 82, 83 y 84. Añadidas.
- Tres pendientes se habían caído al pasar de un apartado a otro: el escaneo físico Android/iPhone con la impresión térmica de 58/80 mm, la pregunta abierta 1 (tipo de puerta) y la rotación del secreto de Cloudinary. Los dos primeros vuelven al 85.5. **Cloudinary sale de la lista por indicación del usuario.**
- `design-qa.md`, el QA de Penpot del 9 de diciembre que quedó fuera de git, se archiva en `docs/design/qa/penpot-dashboard-2026-12-09.md`.

### 85.2 Cuenta de la mesa (pregunta 2)

El usuario respondió que una mesa se paga de cuatro formas: uno paga todo, cada quien lo suyo, por grupos, o en parte (de cinco, uno paga lo suyo y las otras cuatro sillas siguen pendientes). La cuenta deja de ser única por mesa: en la propuesta, `restaurant.TableChecks` pierde la `UNIQUE`, gana `Label`, y cada línea de la comanda lleva `TableCheckId`. Está en la §4.1 y la §7 de `docs/technical/modules/dashboard-views-proposal.md`.

### 85.3 Propina (pregunta 3)

Se registra en cada cuenta, separada en **terminal** (`TipCard`) y **efectivo** (`TipCash`), para que el corte de caja cuadre. Sigue abierto a quién se reparte.

### 85.4 Guardaequipaje y la pulsera de la estancia

El hueco del 84.3 punto 4. Al revisarlo, el campo «Pulsera NFC» del folio resultó ser la pulsera que el huésped lleva puesta (resorts de todo incluido). Prohibirla sin más habría impedido el uso para el que existe. Lo que hace ahora `LuggageService.CreateAsync()`:

- reconoce la pulsera por UID o código, con la misma llave que `WristbandService`;
- si la lleva una estancia, vincula el folio a esa reserva;
- si el folio trae el código de otra reserva, no lo guarda y dice cuál la lleva.

El porqué está en `docs/technical/modules/luggage-storage.md` y en `wristbands.md`.

**Pruebas:** 1761/1761, 0 advertencias. La nueva es `Luggage_links_a_worn_wristband_to_its_stay_and_refuses_another_booking`, en `WristbandServiceSqlTests`.

### 85.5 Pendientes

1. **Aprobar y fusionar la PR #10** a `develop`. Antes, `git pull` en `develop`: el local va dos commits por detrás.
2. **Probar en dev, con sesión iniciada**, la lista del 84.3 punto 2, más el panel en cero, la vista Reservas y la vista Restaurante, que no se han visto en el navegador. Añadir: dejar maletas leyendo la pulsera de un huésped en casa y comprobar que el folio queda vinculado a su reserva.
3. **Preguntas abiertas, respondidas por el usuario al cierre:**
   - 1: **las dos.** `DoorStyle` en `UnitCategories` para elegir la puerta a mano; si queda vacío, se deduce del precio, como hoy. Pendiente de hacer.
   - 3: la propina la reparte **el encargado**, y tiene **su propio apartado**. Entra en la fase 4.
   - 4: **los menores también** llevan pulsera. Es lo que ya hace la fase 3; deja de ser provisional.
4. **Fase 4:** comanda por silla y varias cuentas por mesa, en una rama nueva desde `develop`. Revisar `TableChecks` contra la maqueta `Mesa.dc.html`, que enseña una sola cuenta, y anotar el desvío.
5. **Escaneo físico** Android/iPhone e **impresión térmica** de 58/80 mm.
6. Nada a `uat`.

## 86. Fase 4: decisiones de cobro y maqueta de servicio, cuentas y propinas · Claude · 11 de diciembre de 2026

### 86.1 Respuestas del usuario

- **Pregunta 1, la puerta:** las dos. `DoorStyle` en `UnitCategories` para elegirla a mano y, si está vacío, por precio. Pendiente de hacer.
- **Pregunta 3, la propina:** la reparte el encargado, en su propio apartado.
- **Pregunta 4, las pulseras:** también los menores. La fase 3 ya lo hacía; deja de ser provisional.
- **La caja:** lo que se cobra en el restaurante entra en la caja abierta en recepción y en su corte X/Z. Como hoy todo cobro necesita una reserva, `core.Payments.BookingId` pasará a opcional y ganará `TableCheckId`.
- **La propina en el corte:** aparte. La de terminal se suma a lo esperado en terminal; la de efectivo sale de la caja como una salida «Reparto de propinas» cuando el encargado reparte.
- **Arranque:** maqueta primero.

El modelo completo está en la §4.1 de `docs/technical/modules/dashboard-views-proposal.md`.

### 86.2 Maqueta

Tres tableros nuevos en el lienzo de la maqueta base, fila «Fase 4 · comanda, cuentas y propinas». La copia está en `docs/design/dashboard-views/`:

- **Servicio** (`Servicio.dc.html`): la tableta del mesero.
- **Cuentas** (`Cuentas.dc.html`): las cuatro formas de pagar y la propina por cuenta.
- **Propinas** (`Propinas.dc.html`): lo que dejó cada cuenta y el reparto del encargado.

El detalle de mesa solo ganó el enlace «Dividir la cuenta o pagar por partes».

### 86.3 Pendientes

1. **Aprobación de la maqueta** de Servicio, Cuentas y Propinas por el usuario.
2. Después, la migración `RestaurantTableOrders`, los servicios y sus pruebas, en `feature/dashboard-table-orders`. La rama sale de `feature/dashboard-wristbands` porque su migración va después de `WristbandAssignments`; se rebasa sobre `develop` cuando se fusione el #10.
3. `DoorStyle` en `UnitCategories` (pregunta 1).
4. Siguen los del 85.5: fusionar el #10, probar en dev, escaneo físico e impresión térmica. Nada a `uat`.

## 87. Fase 4: migración `RestaurantTableOrders` · Claude · 11 de diciembre de 2026

### 87.1 Maqueta aprobada

El usuario aprobó los tableros Servicio, Cuentas y Propinas sin cambios.

### 87.2 La migración

- **Tablas nuevas en `restaurant`:**
  - `TableOrderLines`: la comanda por silla;
  - `TableChecks`: varias cuentas por mesa;
  - `ReservationDietFlags`: las alergias por silla;
  - `TipPayouts` y `TipPayoutShares`: el reparto del encargado, ligado a una salida de caja.
- **`core.Payments`:** `BookingId` pasa a opcional y entra `TableCheckId`. `CK_Payments_Owner` exige exactamente uno de los dos. Si un cobro del restaurante llevara también la reserva, `SyncPaidAmountAsync` lo sumaría al pago de la estancia.
- **`PaymentType.Tip`:** la propina va aparte del consumo. La caja la cuenta y el corte la ve. El panel de inicio y Reportes la dejan fuera, porque no es ingreso.
- **Desvíos de la propuesta**, que pide la maqueta:
  - el estado `pending` («Por mandar»);
  - `SentAtUtc`;
  - `Code` en la cuenta.

  Están en `docs/technical/modules/table-service.md`.
- **Documentación:** `staydatabase.md` al día (tablas, relaciones y enums).

**Pruebas:** 1765/1765, 0 advertencias. Las nuevas están en `TableOrderSchemaSqlTests`. Se ajustó `PaymentMovementTests` por el quinto concepto.

### 87.3 Pendientes

1. **Servicios sobre las tablas, con sus pruebas:**
   - comanda: sentar, sentar sin reserva, agregar, mandar a cocina y servir;
   - el choque de alergias (`DietClash`);
   - cuentas: las cuatro formas de pagar y el cobro con propina;
   - el reparto de propinas.
2. **Pantallas:** Servicio, Cuentas y Propinas contra la maqueta, y la comanda en el detalle de mesa del panel.
3. `DoorStyle` en `UnitCategories`. Siguen los del 85.5. Nada a `uat`.

## 88. Fase 4: servicios de la comanda, las cuentas y las propinas · Claude · 11 de diciembre de 2026

### 88.1 Lo que hay

Todo está en `Features/Restaurant/TableService/`.

- **`TableOrderStore`, la comanda:**
  - sentar una mesa reservada o a quien llega sin reserva;
  - las alergias por silla, donde la silla 0 es toda la mesa;
  - anotar, quitar lo no mandado, mandar a cocina y servir.

  Lo que choca con una alergia no se bloquea al pedirlo: se avisa. «Servir todo» lo deja en cocina, y servirlo uno por uno pide confirmar.
- **`TableCheckStore`, las cuentas:**
  - las cuatro formas de pagar: uno paga, cada quien, grupos y parcial;
  - volver a repartir rehace solo las cuentas abiertas;
  - lo que se pide después cae en la cuenta abierta de esa silla;
  - el cobro.

  Al folio sube los servicios y el total de la reserva, sin cobro de consumo; con terminal o en efectivo deja el cobro en la caja abierta. La propina va como cobro aparte, `Tip`. Sin caja abierta no se cobra en la mesa, y una cuenta se cobra cuando todo lo suyo está servido.
- **`TipPayoutStore`, las propinas:** las propinas del día por cuenta y el reparto del encargado. El reparto sale de la caja por `CashShiftStore.RegisterOutflowAsync`, así que respeta caja abierta y efectivo suficiente, y el mismo comando no reparte dos veces.
- **`TableServiceDesk`, los permisos del módulo Restaurante:**
  - ver la mesa pide **Ver**;
  - comandar y cobrar piden **Editar**;
  - repartir propinas pide **Crítico**.
- **Reglas puras:** `TableCheckRules` y `DietClash`.

**Pruebas:** 1780/1780, 0 advertencias. Las nuevas son `TableServiceSqlTests` (7) y `TableCheckRulesTests` (8).

### 88.2 Decisiones

- **La propina con terminal solo cuando se paga con terminal.** Al folio y en efectivo llega en efectivo, como ya sostiene la base.
- **El cargo al folio necesita la estancia «en casa».** Si ya salió, se cobra en la mesa.
- **La terminal entra al corte**, igual que en recepción: `DeskProviders` incluye `PosTerminal`.

### 88.3 Pendientes

1. **Las pantallas**, contra la maqueta aprobada: Servicio, Cuentas, Propinas, y la comanda en el detalle de mesa del panel.
2. `DoorStyle` en `UnitCategories`.
3. **Cuando se fusione la #10:** rebase de la rama sobre `develop`.

Siguen los del 85.5. Nada a `uat`.

## 89. Fase 4: pantallas Servicio, Cuentas y Propinas · Claude · 11 de diciembre de 2026

### 89.1 Lo que hay

Las tres pantallas están en el menú Restaurante, sobre la maqueta aprobada:

- **Servicio** (`/restaurant/service`):
  - los turnos del día;
  - las mesas, con lo que tienen por mandar o en cocina;
  - sentar, y sentar sin reserva;
  - cada silla con lo suyo y sus alergias;
  - la carta, que avisa del choque con una alergia;
  - mandar a cocina, servir e «Ir a la cuenta».
- **Cuentas** (`/restaurant/checks/{mesa}`):
  - consumo, pagado y pendiente;
  - las cuatro formas de pagar;
  - cada cuenta con su forma de pago, su propina en porcentaje, si la propina llega en terminal o en efectivo, y el cobro.
- **Propinas** (`/restaurant/tips`):
  - lo que dejó cada cuenta;
  - el reparto propuesto: en partes iguales, por cuentas cobradas o a mano;
  - el registro, que sale de la caja;
  - los repartos hechos.
- **El detalle de mesa del panel:** su tarjeta «Comanda» ya enseña lo pedido por silla y enlaza a Servicio y a la cuenta.

Los desvíos de la maqueta están en `docs/design/dashboard-views/README.md`.

**Pruebas:** 1782/1782, 0 advertencias. Las nuevas son el reparto propuesto al centavo y el detalle de mesa con comanda. En una copia local, las tres rutas responden y piden sesión, y la hoja de estilos se sirve. No se revisaron con sesión iniciada: Claude no usa la contraseña del usuario.

### 89.2 Decisiones

- **`DashboardTableDetail` recibe la comanda como parámetro.** No la pide a un servicio, para seguir pintándose sin base de datos en sus pruebas.
- **El reparto propuesto cuadra al centavo.** Los centavos que sobran van a quien más le tocaba.

### 89.3 Pendientes

1. **Probar en dev con sesión, después de desplegar la migración `RestaurantTableOrders`:**
   - sentar sin reserva;
   - pedir con alergia;
   - mandar a cocina y servir;
   - cobrar en las cuatro formas con caja abierta;
   - repartir propinas con un usuario con permiso crítico de Restaurante;
   - revisar el corte.
2. Dar el permiso crítico de Restaurante al perfil del encargado en Roles.
3. `DoorStyle` en `UnitCategories`.
4. Cuando se fusione la #10, rebase de la #11 sobre `develop`.

Siguen los del 85.5. Nada a `uat`.

## 90. Fase 4 en develop y relevo visual a Codex · Claude · 11 de diciembre de 2026

### 90.1 Lo que se hizo

- **Las pantallas en local:** el usuario las probó y daban `Invalid object name 'restaurant.TableChecks'`. A su base local le faltaban `WristbandAssignments` y `RestaurantTableOrders`. Se aplicaron con `dotnet ef database update` tras comprobar que solo agregan. Los datos demo siguen intactos: 177 reservas, 125 cobros, 4 restaurantes, 23 reservas de mesa y 44 platillos.
- **El relevo a Codex:** está en `frontendhandoff.md`, en «Fase 4 · Servicio, Cuentas y Propinas: mejoras visuales para Codex». Dice qué mejorar, qué no tocar y cómo probar.
- **Las fusiones:**
  - la PR #10 (pulseras) se fusionó en `develop` con squash;
  - la #11 se rebasó sobre `develop`, el CI pasó y también se fusionó con squash;
  - el pipeline de `develop` desplegó a dev la 0.2.0-dev.65, con las migraciones.
- **La rama de Codex:** `feature/table-service-visual`, que sale de `develop`.

### 90.2 Pendientes

1. **Codex:** las mejoras visuales de la fase 4, en `feature/table-service-visual`.
2. **Probar en dev con sesión** el recorrido del 89.3.
3. Dar el permiso crítico de Restaurante al encargado.
4. `DoorStyle` en `UnitCategories`.

Siguen los del 85.5. Nada a `uat`.

## 91. Cierre de la semana: Codex trabajando en la rama, sin commit · Claude · 12 de diciembre de 2026

### 91.1 Estado al cierre

- **`develop`** sigue en el squash de la PR #11, desplegado en dev como 0.2.0-dev.65. No se fusionó ni desplegó nada más.
- **`feature/table-service-visual`** tiene un solo commit, `12fdf2c` (la bitácora 90). Lo demás es trabajo de Codex **sin commit** en el árbol de trabajo. Por decisión del usuario, hoy no se sube nada: se retoma el lunes 14 de diciembre.
- **Lo que Codex lleva hecho.** Su propio registro está al principio y al final de `frontendhandoff.md`. Resumen:
  - **Reservas** (`/?vista=reservas`): cuadrícula de cuartos con puertas ilustradas, búsqueda, filtros, paginación 8/16/24 y ficha `DashboardRoomDetail`.
  - **Restaurante** (`/?vista=restaurante`): directorio de mesas con ficha `DashboardDiningDetail`, búsqueda, filtros y paginación. El resumen del día queda plegado.
  - **Detalle de mesa** (`/inicio/mesa/{id}`): mesa ilustrada; reserva, dieta y comanda en forma de ticket.
  - **Servicio**: pedido por silla y la carta al lado, en el nuevo `ServiceWorkspace`, con el selector de mesa compacto en `ServiceTableDirectory`.
  - **Propinas**: el nuevo `TipsWorkspace`, `AppDatePicker` en lugar del `input date` y estados vacíos.
  - **Imágenes y guías:** ilustraciones WebP en `wwwroot/assets/images/rooms/` y `restaurant/`, más la guía `docs/design/illustration-guide.md`.
  - **Pruebas e informe:** pruebas nuevas en `AppDatePickerTests`, `ServiceWorkspaceTests` y `TipsWorkspaceTests`, y su informe de revisión visual en `design-qa.md`.
- **Revisión rápida, sin ejecutar pruebas** (la app y Codex siguen trabajando):
  - El grep de comentarios y el de nombres de CLAUDE.md salen limpios.
  - Codex no tocó `Services/`, `Models/`, el dominio ni la infraestructura: solo Razor, CSS, pruebas, documentos e imágenes. Respeta lo que el relevo pedía no tocar.

### 91.2 Para el lunes

1. Preguntarle a Codex si terminó y leer su último cierre en `frontendhandoff.md`.
2. Detener la app y correr la **suite completa**. Lo último verde fue 1782/1782, antes de sus pruebas nuevas. Repetir los dos greps.
3. Revisar el diff con la regla de la paleta pastel y sin `title` nativo.
4. Decidir si `design-qa.md` entra al repositorio o se queda fuera, y comprobar el peso de las imágenes WebP (la más grande es `table-square.webp`, de unos 200 KB).
5. Hacer commit en `feature/table-service-visual`, abrir la PR a `develop` y, con el CI verde, fusionarla con squash y desplegar a dev.
6. Siguen los pendientes del 90.2: probar en dev con sesión el recorrido del 89.3, el permiso crítico de Restaurante para el encargado y `DoorStyle`. También siguen los del 85.5. Nada a `uat`.

## 92. Cierre de frontend para retomar el lunes 14 · Codex · 12 de diciembre de 2026

El trabajo solicitado a Codex quedó implementado y documentado, todavía **local y sin commit**, en `feature/table-service-visual`. No se abrió PR, fusionó ni desplegó. El cierre operativo completo está al final de `frontendhandoff.md`, en «Cierre de Codex para el lunes 14 de diciembre».

### 92.1 Últimas correcciones posteriores al resumen de Claude

- **Servicio:** aplicada la referencia exacta `exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`: directorio lateral con búsqueda/filtros/paginación, todas las sillas visibles en el centro y carta a la derecha. `ServiceTableDirectory` es el directorio, no el selector compacto. Sustituye la versión de sillas plegadas descrita en notas anteriores. Acciones por platillo en menú de puntos y resumen dentro de la comanda.
- **Propinas:** calendario operacional, únicamente `Desk.Today`, con límites mínimo y máximo y rechazo de otra fecha en el callback. Sin selección de otros meses o años; acción «Ver día del servicio». Mantener el calendario compartido y el margen inferior de 3rem de `.tips-history`.
- Se preservan todos los rediseños anteriores de Reservas, Restaurante y detalle de mesa, la homologación de botones y la guía de ilustraciones. Cuentas no se rediseñó en esta sesión.

### 92.2 Evidencia y siguiente sesión

- Compilación final correcta y **44/44 pruebas focalizadas** aprobadas; detalle de clases y navegador en `frontendhandoff.md` y `design-qa.md`. Persiste el aviso NU1902 existente de Identity 10.0.15. No se ejecutó la suite completa posterior a estos cambios; el dato anterior de 1782 no cubre este cierre.
- Navegador en claro/oscuro y hasta 320 px: sin errores de consola ni desbordamiento; pedido y alergias probados en memoria, sin escrituras de prueba SQL. Sin cambios de servicios, modelos, dominio ni infraestructura.
- El lunes: revisar el cierre y las notas posteriores de Claude, conservar el árbol local, recompilar en Visual Studio sobre 7201 y comprobar Servicio y Propinas con la fecha del día. El preview separado usa 5177; no asumir que el proceso siga activo. No iniciar otra app en 7201.
- Después corresponde la revisión completa de integración del apartado 91.2, incluida suite completa con la app detenida y convenciones. Commit, PR, fusión y despliegue siguen sin realizarse; esperar la siguiente instrucción del usuario. Se conservan los pendientes anteriores de Claude. Nada a UAT.


### Detalle de unidad · propuesta 1 · Codex · 14 de diciembre de 2026

Implementada la primera imagen elegida: puerta y estancia a la izquierda, huéspedes/accesos/pulseras a la derecha y pedidos debajo. CSS aislado, selector de unidades compacto y botones nativos. Sin cambios de servicios, modelos ni permisos. Compilación correcta y 53/53 pruebas de renderizado; Chrome en claro/oscuro y 320–1568 px sin desbordamiento ni errores. No se asignaron pulseras de prueba ni se ejecutó la suite SQL completa. Revisión en puerto 5181, binarios %TEMP%/aurastay-unit-detail-final; Visual Studio conserva 7201. Detalles en frontendhandoff.md y design-qa.md. Sin commit ni despliegue.

## 93. Integración del rediseño de Codex y rama nueva para perfiles · Claude · 14 de diciembre de 2026

### 93.1 Revisión de la entrega

- **Backend:** el rediseño de Codex (Reservas, Restaurante, Detalle de unidad, Detalle de mesa, Servicio y Propinas) no pide nada nuevo. Usa los servicios y modelos que ya había; Codex no tocó `Services/`, `Models/`, dominio ni infraestructura.
- **«Resumen del día e indicadores»** de la vista Restaurante abre desplegado por petición del usuario (atributo `open` del `<details>`).
- **Suite completa: 1818/1818**, compilada a una carpeta aparte (`dotnet test --artifacts-path …`) porque la app seguía levantada en Visual Studio. Esa vía evita el bloqueo del `.dll` sin detener la app.
- **Una prueba rota por el rediseño:** `Doors_show_worn_of_people_only_when_the_property_uses_wristbands`.
  - Su arnés no registraba `IJSRuntime`, y la vista de puertas ahora tiene buscador (`TextField`). Se añadió el `NoBrowserJs` que usan las demás pruebas de render.
  - La tarjeta de la puerta ya no muestra «2/3»; el conteo de pulseras vive en la ficha (`DashboardRoomDetail`, «2 de 3 puestas»). La regla es la misma: solo aparece si la propiedad usa pulseras. Se ajustó la aserción.
- **Greps de CLAUDE.md:** limpios. Las pantallas tocadas no usan `title` nativo.
- **`design-qa.md`** entra al repositorio: `frontendhandoff.md` lo cita como el informe de revisión visual de Codex.
- **Imágenes:** las mesas pesan 110–205 KB y las puertas 18–40 KB. Se aceptan así; reducirlas queda como mejora.

### 93.2 Entrega

PR de `feature/table-service-visual` a `develop`, squash con el CI en verde y despliegue a dev por el pipeline. Después, rama `feature/staff-profiles` desde `develop` para el armado de perfiles: qué ve y qué contenido tiene cada persona que trabaja en la propiedad. Siguiendo la regla de diseño primero, se arranca por la maqueta.

### 93.3 Pendientes

1. **Perfiles del personal:** acordar la maqueta antes de tocar datos o código.
2. Probar en dev con sesión el rediseño y el recorrido del 89.3.
3. Cuentas no tuvo rediseño visual.
4. Siguen los del 90.2 (permiso crítico de Restaurante para el encargado, `DoorStyle`) y los del 85.5. Nada a `uat`.

## 94. Despliegue a dev, prueba intermitente y equipo de prueba en local · Claude · 14 de diciembre de 2026

### 94.1 La PR #12 en dev

- Squash en `develop` (`4ce4c78`). En el pipeline de `develop` falló `TimedNoticeTests.A_new_notice_restarts_the_countdown`, que mide tiempos con el reloj real; el mismo código había pasado en la PR.
- El token de `gh` no puede relanzar Actions: lo relanzó el usuario desde GitHub. Pasó y se desplegó en dev como **0.2.0-dev.70**.
- **Arreglo:** `TimedNotice` recibe un `TimeProvider` (sobrecarga; las páginas no cambian) y sus pruebas usan `FakeTimeProvider`, igual que `DebouncerTests` desde el 9 de diciembre. Detalle en `docs/technical/common/ui.md`. Suite: 1818/1818.

### 94.2 Equipo de prueba en la base local

Para recorrer los flujos de cada puesto antes de diseñar los perfiles. Solo en la base **local**, por SQL en una transacción; no es semilla ni código del repositorio. Todas las cuentas comparten una contraseña de desarrollo, que se le dio al usuario en la conversación y no se escribe aquí. Correos `nombre.apellido@aura-cabanas.test`.

| Perfil de acceso | Personas | Permisos (ver · editar · crítico) | Área de metas |
|---|---|---|---|
| Recepción (ya existía) | Mariana López, Diego Ramírez, Sofía Hernández, Andrés Castillo | los que ya tenía | Recepción |
| Limpieza (ya existía) | Guadalupe Martínez, Rosa Elena Pérez, Juana Gómez, Leticia Torres, María José Reyes | los que ya tenía (Equipaje; Unidades solo ver) | Operación |
| **Cocina** (nuevo) | Fernando Aguilar, Brenda Salazar | Restaurante ver y editar | — |
| **Meseros** (nuevo) | Luis Navarro, Valeria Domínguez, Jorge Medina, Paola Rangel | Restaurante ver y editar; Reservas solo ver | — |
| **Gerencia** (nuevo) | Alejandro Fuentes | todo ver y editar; crítico en Reservas, Tarifas, Unidades, Pagos, Reportes, Eventos, Restaurante y Equipaje | Gerencia |

Los meseros los eligió Claude: cuatro, uno por cada restaurante de la base local. Cocina y Meseros quedan sin área de metas hasta que exista el área Restaurante (fase 5).

### 94.3 Pendientes

1. Entrar con una cuenta de cada puesto y anotar qué ve y qué le falta. Con eso se arma la maqueta de perfiles en `feature/staff-profiles`.
2. Siguen los del 93.3.

## 95. Correo por Resend, con dominio propio opcional por propiedad · Claude · 14 de diciembre de 2026

Rama `feature/email-resend`, que sale de `feature/staff-profiles` y lleva su commit del 94 (reloj falso en `TimedNotice` y la bitácora).

### 95.1 Decisiones

- **Proveedor: Resend**, por decisión del usuario. API HTTP sencilla, dominios por API (cada propiedad puede verificar el suyo), webhooks de entrega y un plan gratuito que alcanza para dev. Se descartaron:
  - SES, por la configuración pesada; conviene cuando haya mucho volumen;
  - Postmark, más caro y sin plan gratuito; es el cambio natural si Resend diera problemas de entrega;
  - el SMTP de Google u Office, por sus límites bajos y porque no avisa de rebotes;
  - SendGrid, que quitó el plan gratuito.
- **Dominio por propiedad, opcional.** Sin dominio propio, la propiedad firma con el de AuraStay (`"Aura Cabañas" <aura-cabanas@correo.aurastay.com>`), con *reply-to* a su correo. Con dominio propio, firma con él en cuanto Resend lo verifica; mientras tanto sigue con el de AuraStay.
- **Lo que llega a spam lo decide sobre todo el DNS** (SPF, DKIM, DMARC) y la reputación del dominio, no el proveedor. El dominio de AuraStay conviene que sea un subdominio solo para esto.
- **Bandeja de salida en SQL** (`notify.EmailMessages`) y un worker con reintentos: el correo no se pierde si Resend falla un rato, y queda constancia de cada uno.
- **El proveedor queda detrás de dos interfaces** (`IEmailTransport`, `IEmailDomainRegistry`). Cambiarlo es escribir una clase.

### 95.2 Lo que se hizo

- `Common/Email/`: opciones, reglas del remitente, cliente HTTP de Resend (correos y dominios), plantillas en castellano con el logo y el color de la propiedad, bandeja, worker y webhook firmado (`/api/webhooks/resend`, esquema Svix).
- Migración **`EmailDelivery`**: `notify.EmailMessages`, `notify.EmailSuppressions` y `notify.PropertyEmailSettings`. Solo crea tablas. Aplicada en la base local.
- **Correos que ya salen:**
  - **Invitación al personal:** la casilla viene marcada en el alta. Lleva un enlace de un solo uso para fijar la contraseña; la contraseña temporal se sigue enseñando.
  - **Recuperar contraseña** desde el login. Antes solo escribía en el log. Tiene un freno de 2 minutos por cuenta.
- **Página nueva `/account/set-password`**, anónima, con el estilo del login. Al terminar vuelve al login con «Contraseña lista».
- `PropertyEmailService`: nombre del remitente, respuesta, conectar, comprobar y quitar el dominio propio. **Solo backend**; la pantalla espera maqueta.
- Despliegue: `deploy-service.yml` y `ci-cd.yml` pasan la clave, el secreto del webhook, el dominio y la URL pública.
- Sin clave, los correos se escriben en el log y no salen. Con la URL pública en `localhost` se escribe también el cuerpo, para poder abrir el enlace en local.
- Pruebas nuevas en `tests/AuraStay.Tests/Email/`. **Suite: 1870/1870.** Greps de CLAUDE.md limpios.
- Documentación: `docs/technical/common/email.md` (nuevo), `authentication.md`, `users-and-roles.md`, `notifications.md`, `staydatabase.md` y `README.md`.

### 95.3 Lo que hace falta del usuario para que salga correo de verdad

**Queda pendiente por decisión del usuario.** La lista completa, paso a paso, está en [`docs/setup/email-resend-checklist.md`](docs/setup/email-resend-checklist.md). En resumen:

1. Crear la cuenta en Resend y elegir el dominio de AuraStay (por ejemplo `correo.aurastay.com`). Poner en su DNS los registros que da Resend, más un DMARC.
2. Crear el webhook a `https://<panel de dev>/api/webhooks/resend` y guardar su secreto.
3. En GitHub:
   - secretos `DEV_RESEND_API_KEY` y `DEV_RESEND_WEBHOOK_SECRET`;
   - variables `DEV_PUBLIC_URL` y `EMAIL_PLATFORM_DOMAIN`.

   Los de UAT, cuando toque.
4. En local, si se quiere probar el envío real: `dotnet user-secrets set "Email:ResendApiKey" …`.

### 95.4 Pendientes

1. **Maqueta y pantalla del remitente y del dominio propio**, probablemente junto al Centro de Marca.
2. **Correos de reserva al huésped** (confirmación, recordatorio), con su diseño.
3. **El canal correo de las notificaciones** sigue encolando filas `pending` para «rol: staff». Falta decidir quién las recibe y pasarlas por la bandeja nueva.
4. Una vista del historial de correos (enviados, rebotados) para la propiedad.
5. Siguen los del 94.3 (perfiles) y los del 93.3. Nada a `uat`.

## 96. Perfiles del personal y seguridad de cobros · Claude · 14 de diciembre de 2026

### 96.1 La maqueta

`feature/staff-profiles` se volvió a sacar de `develop` después de la PR #13. La maqueta está en claude.ai: [Perfiles del personal y seguridad de cobros](https://claude.ai/artifact/8rzBEVE6UGLx3sxHCz3KLa) (solo la abre el usuario). Tiene dos tableros:

- **Ficha de la persona:** lo que trae su perfil, las **excepciones personales** (dan o quitan un permiso a una sola persona, con motivo, quién la dio y vencimiento opcional), lo que registró y sus cortes.
- **Cobros: que el dinero cuadre:** cambio de turno con conteo a ciegas y PIN de quien recibe, reembolso con autorización de un supervisor, y la tabla de quién puede qué con el dinero.

### 96.2 Lo que decidió el usuario

- **Entre compañeros del mismo perfil no se ve la actividad del otro.** De ahí salen los KPI de cada persona; si todos ven lo de todos, no hay control individual. Cada quien ve «Mi actividad»; gerencia ve la de todos.
- **Las excepciones por persona** sirven para cualquier perfil, también los que se creen después.
- **Un descuadre sobre el tope es bandera roja**, y el tope es **configurable por hotel** (la maqueta usa $50).
- **Cajitas virtuales, opción A:** cada persona lleva su propia caja virtual, ligada a la caja física: recibe un fondo al abrir y al cerrar entrega todo en un **sobre ciego**. Sirve para cuadrar lo que cada quien reporta contra lo que hay de verdad. Dibujada en la maqueta (tableros «Mi caja» y «Cajas de gerencia») y **aprobada**.
- **Reembolso con dos PIN:** lo autoriza alguien de arriba con su PIN y lo confirma con el suyo quien está atendiendo. Añadido a la maqueta.
- **Mismas pantallas para todos los departamentos:** la base es la misma; lo que cambia por área son los KPI, y solo quien maneja dinero tiene cajita.
- **Todo se configura por persona en Usuarios y roles:** la cajita (su fondo) y las excepciones van en la ficha de cada quien; no hace falta otro módulo.

### 96.3 Hueco cerrado en Pagos

Con solo «ver» Pagos se podía registrar un cobro y reembolsar cualquier importe: la página pedía ver y `PaymentService` no revisaba nada.

- `RegisterAsync` pide **editar** Pagos y `RefundAsync` el permiso **crítico**. La regla es `PaymentService.Denied`, estática y probada en `PaymentPermissionTests`.
- La página esconde «Registrar pago» y «Devolver» a quien no puede.
- **Efecto:** Recepción (editar, sin crítico) ya no reembolsa sola; lo hace gerencia hasta que exista la autorización con PIN de la maqueta.
- Suite: **1875/1875**. Detalle en `docs/technical/modules/payments.md`.

### 96.4 Excepciones por persona (commit `062d612`)

- Tabla `auth.UserAccessExceptions` (migración `UserAccessExceptions`): una fila por persona y módulo, con motivo, quién la dio y vencimiento opcional.
- `AccessGrantCache` las aplica encima del perfil (`AccessExceptions.Apply`): sin «ver» quitan el módulo, con «ver» reemplazan el nivel; las vencidas no cuentan.
- `StaffAccessService.SaveExceptionAsync` pide el permiso crítico de Usuarios, no deja dártela a ti ni al administrador, y nadie da más de lo que tiene (`StaffAccessRules.CannotGrant`). Queda en la auditoría.
- Falta la pantalla: la ficha de la persona en Usuarios y roles.

### 96.5 Cajitas por persona

- Migración `CashBoxesPerPerson`: `UX_CashShifts_OneOpen` pasa a ser único por persona, `ops.CashCuts` gana la bandera roja (tope congelado y `IsFlagged`) y la revisión de gerencia, tabla nueva `ops.PropertyCashSettings` (tope de descuadre 50, salida sin autorización 500, fondo por defecto) y `auth.Users.CashFloat`.
- Cada cobro, reembolso, salida y corte va a la cajita de **quien lo hace**. Efectivo sin cajita abierta se rechaza en todos lados: Pagos, llegada con cobro, pedidos de servicio, cuentas de mesa y reparto de propinas. Se cierra así el segundo hueco de Pagos.
- Solo el dueño cuenta su cajita. Las pasarelas ya no entran en ninguna.
- Gerencia tiene `DayAsync` (cajas del día, sin esperado mientras siguen abiertas), `ReviewAsync` y `SaveRulesAsync`, con el permiso crítico de Pagos.
- Suite: **1909/1909**. Detalle en `docs/technical/modules/payments.md` y `staydatabase.md`.
- **Aviso para la base de dev:** el turno compartido abierto se queda como cajita de quien lo abrió. Los demás tienen que abrir la suya antes de cobrar en efectivo.

### 96.6 Reembolso con dos PIN

- Pedir un reembolso ya no pide el permiso crítico: pide **editar** Pagos, el PIN de quien lo pide y que lo autorice **otra persona** con el permiso crítico y su PIN. Ni el administrador se autoriza a sí mismo.
- Migración `RefundApproval`: `core.Payments.ApprovedByUserId`. El detalle del movimiento enseña «Autorizó».
- El modal de reembolso trae el selector de quién autoriza (solo quien puede y tiene PIN) y los dos PIN, que no se guardan.
- `AccessGrantCache.ForUserAsync(id)` lee los permisos de alguien que no es la sesión.
- Suite: **1917/1917**. Detalle en `docs/technical/modules/payments.md`.
- **Para probarlo en local** hacen falta dos cuentas con PIN; el PIN se asigna en Usuarios y roles.

### 96.7 Pantallas: ficha de acceso, «Mi actividad» y Cajas de hoy

El usuario pidió las pantallas con una condición: «no somos RH». La maqueta
se rehízo con ese criterio y el usuario la aprobó («adelante»).

- **Ficha de acceso** (`/configuration/users-and-roles/{id}`). Se abre desde el nombre o desde «Ver ficha» y tiene:
  - el perfil y las excepciones, con el antes y el después de cada módulo;
  - cuatro números de dinero;
  - su caja: el fondo, propio o del hotel, si tiene PIN y sus últimos cortes con bandera y revisión;
  - lo que registró hoy;
  - un recuadro que dice que no es un expediente.
- **«Agregar excepción»:** el diálogo pide módulo, nivel, motivo y un vencimiento opcional.
- **«Mi actividad»** (`/my-activity`): la misma ficha, la de uno mismo y sin botones, en el menú del usuario.
- **Fondo propio por persona:** lo fija quien tiene el crítico de Pagos y queda en la bitácora.
- **Pagos:** «Mi caja y cortes» para quien cobra. «Cajas de hoy» es para quien tiene el crítico de Pagos e incluye:
  - las cajas del día y sus KPI;
  - la revisión de banderas con nota;
  - las reglas del hotel.
- **Fuera por ser de RH:** los horarios de turno y la fila «sin abrir».
- **En la base local el fondo por defecto del hotel es $0.** Se cambia en Cajas de hoy › Reglas.

Pruebas nuevas: `StaffCardRulesTests` y `StaffCardSqlTests`. Suite: **1936/1936**.

### 96.8 Pendientes

1. Salida de efectivo sobre el límite del hotel con autorización.
2. Conteo a ciegas: quien cuenta no ve lo esperado hasta cerrar.
3. El tercer hueco de Pagos: fechar un cobro en otro día pide permiso crítico o autorización.
4. Bloquear el PIN tras varios intentos fallidos.
5. KPI por persona fuera de la ficha (comparativos del equipo), si se piden.
6. El menú de usuario de la cabecera sigue con textos de plantilla salvo «Mi actividad».
7. Siguen los del 95.4 y el 94.3.

### 96.9 Cierre del día y pendientes para mañana (15 de diciembre de 2026)

> Estado histórico al cerrar el 14 de diciembre. Los controles de caja y el menú se resolvieron después en los apartados 97–98; consultar el 99 para los pendientes vigentes.

**Lo que se hizo al final del día:**

- El usuario revisó en local la ficha de acceso, «Mi actividad» y Cajas de hoy, y le gustaron.
- **Encargo a Codex en `frontendhandoff.md`:** un aviso arriba y la sección «Ficha de acceso y Cajas de hoy: mejoras visuales para Codex» al final. Pide:
  - mejorar el frontend de esas pantallas, solo la parte visual, siguiendo la maqueta aprobada;
  - respetar el criterio «no somos RH»;
  - no tocar el contrato con el servidor;
  - proponer al usuario el menú del usuario de la cabecera.
- Se quitó un `title` nativo de `CashBoxesToday.razor`.
- **PR #14** a `develop`: CI en verde, fusionada con squash (`601508f`) y desplegada en dev como **0.2.0-dev.76**, con las migraciones `CashBoxesPerPerson` y `RefundApproval`. No se probaron las pantallas en dev, solo en local.
- La copia local está en `develop` actualizado. La app local (`https://localhost:7201`) corre con ese mismo código.
- Esta bitácora se dejó **sin commit ni push**, por indicación del usuario.

**Pendientes para mañana, en este orden:**

1. **Probar en dev (0.2.0-dev.76)** con el usuario:
   - la ficha de acceso, «Mi actividad», el diálogo de excepción y Cajas de hoy;
   - el reembolso con dos PIN de punta a punta.
   - En dev, comprobar el fondo por defecto del hotel: en local está en $0.
2. **Asignar PIN a quien deba pedir o autorizar reembolsos:** sin PIN no se puede, y la ficha avisa «Sin PIN».
3. **Salida de efectivo por encima del tope del hotel:** pide autorización. `OutflowLimit` ya existe en `PropertyCashSettings` y en el formulario de reglas, pero todavía no se aplica.
4. **Conteo a ciegas:** quien cierra su caja no ve el esperado hasta guardar el corte. Avisarle a Codex, porque cambia «Mi caja y cortes».
5. **El tercer hueco de Pagos:** fechar un cobro en otro día pide el permiso crítico o una autorización.
6. **Bloquear el PIN tras varios intentos fallidos:** hoy cada fallo solo deja un aviso en el log.
7. **Seguir la entrega de Codex:** cuando la entregue, revisarla contra el contrato y las convenciones (comentarios, identificadores, `title` nativo, paleta), correr la suite completa y decidir con el usuario el commit y la PR.
8. **Si se piden:** KPI del equipo comparados entre personas, fuera de la ficha.
9. **Siguen pendientes:** el 95.4 y el 94.3, y lo de Resend en `docs/setup/email-resend-checklist.md`, que depende del usuario.

## 97. Pendientes repartidos y controles de caja · Claude · 15 de diciembre de 2026

### 97.1 El reparto

El usuario pidió partir los pendientes en backend y frontend:

- **Frontend:** a Codex, en `frontendhandoff.md` («Pendientes de frontend para Codex»), con el contrato de cada punto.
- **Backend:** Claude, en la rama `feature/cash-controls`, sacada de `develop`.

### 97.2 Lo que decidió el usuario

- **Bloqueo del PIN:** al quinto fallo seguido. Lo desbloquea otra persona con el permiso crítico de Usuarios, o asignándole un PIN nuevo.
- **Salida de efectivo por encima del tope:** la autoriza siempre otra persona con dos PIN, como el reembolso. Ni gerencia se autoriza a sí misma.

### 97.3 Lo que se hizo (estado local de aquel momento)

> Actualización: estos cambios y los avisos del 97.6 ya están integrados en `develop` mediante la PR #15 (`88ef66f`). Los commits individuales se conservan aquí como referencia histórica.

1. **Conteo a ciegas** (`45d9514`):
   - la caja abierta llega al navegador sin cobros, reembolsos ni esperados de banco (`CashShiftRow.Blind()`), y el panel de inicio tampoco enseña el esperado;
   - el borrador ya no precarga los bancos y las observaciones dejan de ser obligatorias;
   - el motivo de una diferencia se deja después con `ExplainAsync`: solo el dueño, una vez, antes de la revisión;
   - la salida rechazada ya no dice cuánto hay en caja;
   - pantallas en su mínimo y se quitó el `title` nativo de «Mis cortes».
2. **Autorización con dos PIN compartida** (`de7cf43`, migración `PinLockoutAndOutflowApproval`):
   - `TwoPinVerifier` sirve al reembolso, a la salida por encima del tope y al cobro con fecha de otro día;
   - bloqueo del PIN con `UnlockPinAsync`;
   - la salida autorizada guarda quién la autorizó en `ops.CashOutflows.ApprovedByUserId`. El reparto de propinas no pasa por el tope;
   - un cobro de otro día pasa con el crítico de Pagos o con dos PIN; una fecha futura no pasa nunca.
3. **`DoorStyle` en `UnitCategories`** (`1a7d735`, migración `CategoryDoorStyle`): la puerta elegida a mano manda y, vacía, se deduce del precio. `UnitService.SetDoorStyleAsync` la guarda. No hay pantalla, porque tampoco existe editor de categorías.

Suite: **1957/1957**. Las pruebas corrieron con `--artifacts-path` en una carpeta temporal, porque la app local estaba levantada y bloqueaba `bin/`. La migración se generó llamando a `ef.dll` sobre ese ensamblado. `dotnet ef` a secas cargaba el `.dll` viejo de `bin/` y generaba una migración vacía.

### 97.4 Mientras Codex no haga las pantallas (situación histórica, superada)

> Las limitaciones de pantalla descritas abajo se resolvieron en la entrega local del apartado 98. No son pendientes actuales de implementación; falta su validación real en dev.

- **Salida por encima del tope:** se rechaza con el mensaje de autorización, porque el modal todavía no la pide. Con el tope por defecto de $500, una salida mayor no se puede registrar desde la pantalla.
- **Cobro de otro día:** quien no tiene el crítico de Pagos (Recepción) no puede registrarlo; el servidor le pide la autorización.
- **Conteo a ciegas:** ya funciona en las pantallas mínimas.

### 97.5 Pendientes de aquel momento

> Lista histórica: la PR #15 ya está integrada y el frontend principal está implementado en local. La lista vigente está en el apartado 99.

1. **Probar en dev** lo del 96.9, más esto, cuando se suba. Las dos migraciones nuevas se aplican solas.
2. **PR de `feature/cash-controls` a `develop`:** cuando el usuario lo diga. Conviene que vaya junto con las pantallas de Codex de los puntos 2 y 3, o justo antes, para que la salida grande y el cobro de otro día no se queden sin camino en dev.
3. **Backend que espera decisiones del usuario:**
   - ~~el canal correo de las notificaciones para «rol: staff»~~: **hecho** (97.6);
   - correos de reserva al huésped e historial de correos: primero la maqueta;
   - el permiso crítico de Restaurante para el encargado es un ajuste de perfil en Usuarios y roles: lo hace el usuario en la pantalla.
4. **Frontend de Codex:** la lista de `frontendhandoff.md`.
5. **Siguen** el 95.4 (Resend), el 94.3 y el 85.5 (escaneo e impresión térmica).

### 97.6 Avisos por correo según el tema y por perfil

**El problema.** Cada aviso con el correo encendido dejaba una fila `pending` dirigida a «rol: staff». Eso no es una dirección, así que el correo nunca salía.

**La decisión del usuario:** según el tema y por perfil. El correo le llega a quien, por su perfil, ve el módulo del aviso: «Pago recibido» a quien ve Pagos, «Reserva confirmada» a quien ve Reservas, el error de iCal a quien ve iCal. El administrador lo recibe todo.

**Cómo quedó:**

- `StaffAlertMailer` busca a quién le toca y deja un correo por persona en la bandeja de Resend.
- En el registro queda una fila por persona, con su dirección.
- Si nadie con correo ve ese tema, queda una fila fallida que lo dice.
- «Probar» manda el correo solo a quien prueba.

Hoy solo disparan avisos de verdad iCal y Atención al huésped. Los demás eventos usarán este reparto en cuanto su módulo los emita. Detalle en `docs/technical/modules/notifications.md`. Suite: **1970/1970**.

## 98. Frontend de perfiles y controles de caja · Codex · 15 de diciembre de 2026

Rama `feature/staff-cash-frontend` creada desde `develop`, commit `88ef66f`, a petición del usuario. La modificación previa de esta bitácora se conserva.

- Ficha y Mi actividad: cabecera suave, cuatro indicadores pastel con iconos Tabler, chips de acceso efectivo, permisos adaptables a móvil y actividad vacía con icono. Se conserva «Esta ficha no es un expediente» y no se incorporan datos de RH.
- Excepción: radios segmentados con navegación nativa por teclado, comparación anunciada y aviso de nivel idéntico al perfil.
- PIN bloqueado y desbloqueo de otra persona desde la ficha, usando el servicio existente. Las acciones exigen permiso en la ficha y callback; Mi actividad sigue sin botones de edición.
- `CashApprovalFields`: selector y dos PIN compartidos por reembolso, salida sobre el tope y cobro de otro día. La comparación de la salida es estricta; igualar el tope no pide aprobación. Los PIN se borran después del intento, incluso si falla.
- Resultado del corte: contado, esperado y diferencia; explicación posterior mediante `ExplainAsync`. El conteo a ciegas se conserva.
- Cajas de hoy: indicadores pastel, tabla convertida en fichas en móvil y corrección del desbordamiento de 41 px que causaban fecha y tope a 320 px.
- Menú de usuario: nombre, correo e iniciales reales; enlaces a Mi actividad y al cierre de sesión existente.

Validación: **1989/1989** en la suite completa, incluyendo **19 pruebas nuevas de frontend**. Se ejecuta con artefactos temporales y acceso a las bases aisladas de prueba; la primera ejecución restringida no pudo acceder a LocalDB y se repitió con autorización. Chromium revisa las pantallas reales sin guardar excepciones, fondos, reglas ni movimientos. Evidencia en `%TEMP%/aurastay-staff-cash-qa`; revisión en `http://localhost:5183`, separada del 7201.

Límite del contrato anotado para Claude: `CashCutRow` no expone bandera, tope congelado ni revisión; la vista no puede identificar una bandera del corte ni esconder preventivamente la explicación de uno revisado. El servidor sí aplica esa regla. `CashShiftRow` tampoco indica el origen histórico del fondo. Cuentas, editor de categorías/puertas y propuestas de correo quedan para el siguiente alcance visual. Sin commit, PR ni despliegue.

## 99. Estado vigente y pendientes verificados · Codex · 15 de diciembre de 2026

Actualización solicitada por el usuario para evitar que el historial se interprete como trabajo pendiente. Revisados la bitácora, el relevo, el modelo relacional y el código actual; no se encontró una nota nueva de Claude posterior a su apartado 97. No se cambió código ni se ejecutaron pruebas en esta revisión documental.

### 99.1 Terminado

- **Backend integrado en `develop` (`88ef66f`, PR #15):** conteo a ciegas, tope de salidas con autorización, cobro de otro día con permiso crítico o dos PIN, bloqueo y desbloqueo del PIN, `DoorStyle` y reparto de avisos por correo según perfil.
- **Frontend implementado en local (apartado 98):** ficha, Mi actividad, excepción, cajas, menú real de sesión, autorización para salidas/cobros, desbloqueo del PIN y explicación posterior del corte. No queda pendiente conectar los formularios principales de los puntos 1 a 4 del relevo; sí quedan los datos adicionales y las validaciones de abajo.
- **Pruebas:** última suite completa registrada, 1989/1989; ver el apartado 98 y `design-qa.md` para alcance y límites. Una prueba automatizada aprobada no sustituye el recorrido real con dos cuentas en dev.

### 99.2 Pendientes para cerrar perfiles y caja

1. **Revisión e integración del frontend:** revisar la entrega local con el usuario y decidir commit, PR y despliegue a dev. No están autorizados por esta actualización documental.
2. **Validación real en dev:** ficha, actividad, excepción y cajas; reembolso, salida superior al tope y cobro de otro día con dos cuentas y PIN. Asignar PIN a quienes deban operar y comprobar el fondo configurado del hotel; el $0 local no se cambia automáticamente. Comprobar también los avisos de bloqueo/desbloqueo.
3. **Contrato para Claude — detalle de corte:** exponer en `CashCutRow` la bandera, el tope congelado y la revisión. Ya existen en SQL; no hace falta inventar otro módulo. Esto permite mostrar la bandera exacta y ocultar preventivamente la explicación de un corte revisado. Hoy el servidor sí rechaza esa explicación.
4. **Contrato para Claude — fondo:** definir y exponer el origen histórico del fondo en `CashShiftRow` si se quiere mostrar «personal» o «del hotel» en una caja ya abierta. La configuración actual no demuestra cuál se utilizó al abrirla.

### 99.3 Otros pendientes de frontend y operación

- **Cuentas:** rediseño visual todavía pendiente.
- **Categorías y puertas:** proponer dónde editar Estándar, Premium, Suite o «según precio»; el backend y la columna `DoorStyle` ya existen, falta la pantalla.
- **Correo:** maqueta y pantalla del remitente/dominio propio; diseños de confirmación y recordatorio al huésped e historial de envíos. Los contratos de los dos últimos siguen pendientes de Claude, según el relevo.
- **Resend:** la lista de configuración externa sigue sin completar en `docs/setup/email-resend-checklist.md`; su estado real no se verificó en la cuenta del proveedor ni en GitHub durante esta revisión.
- **Opcional:** mostrar en Notificaciones qué perfiles reciben cada aviso. Comparativos de KPI del equipo solo si se piden.
- **Operación y hardware:** permiso crítico de Restaurante para el encargado mediante Usuarios y roles; recorrido de servicio del 89.3; escaneo físico e impresión térmica de 58/80 mm del 85.5. Siguen sin constancia nueva de validación.

Se corrigieron las referencias actuales que decían que `OutflowLimit` no se aplicaba y se señalaron como históricas las instrucciones de formularios aún desconectados. Sin commit, push ni despliegue.

## 100. Rutas de las vistas de Operación · Codex · 15 de diciembre de 2026

El usuario detectó que Pagos, sincronización iCal y KPI y Reportes aparecían bajo Operación pero sus enlaces apuntaban a Hospitality.

- Rutas principales: `/operation/payments`, `/operation/ical-sync` y `/operation/reporting`.
- Actualizados menú lateral, accesos del dashboard y destinos del catálogo de notificaciones. Cada página mantiene su política de acceso.
- Conservados los alias `/hospitality/payments`, `/hospitality/ical-sync`, `/hospitality/reporting`, `/operacion/pagos` y `/operacion/reportes` para que sigan abriendo los enlaces anteriores. Las carpetas del código permanecen en `Features/Hospitality`; no determinan la URL pública.
- Actualizados README, referencias funcionales y notas técnicas de las tres vistas. Las URL de entregas anteriores de esta bitácora corresponden al momento de esas entregas.
- Compilación correcta y **103/103 pruebas relacionadas** aprobadas: dashboard, autorización de rutas, permisos, destinos de notificaciones, avisos de Atención al huésped e interfaz iCal. La última suite completa registrada sigue siendo la de 1989/1989 del apartado 98; no se repitió por este cambio de enlaces.

Chromium autenticado comprobó los tres enlaces del menú, la apertura de cada ruta `/operation` y sus tres alias `/hospitality`, sin errores de página. Evidencia en `%TEMP%/aurastay-staff-cash-qa/operation-routes-results.json` y `operation-*.png`.

Artefactos de esta compilación: `%TEMP%/aurastay-operation-routes`; revisión en el puerto 5183. Sin movimientos de prueba, commit, PR ni despliegue.

## 101. Modal y tarjetas de Reglas de tarifa · Codex · 15 de diciembre de 2026

El usuario pidió mejorar «Nueva regla» y las tarjetas de indicadores para que tuvieran más identidad sin romper el estilo del panel.

- **Modal:** cabecera con acento teal y tres bloques: regla y unidades, vigencia y días, y precio y condiciones. Unidades como opciones seleccionables con su categoría y tarifa base; lista con altura acotada.
- **Resumen:** nombre, precio exacto con centavos, fechas inclusivas, noches cubiertas, unidades, prioridad y estancia mínima. Lateral en escritorio y debajo en móvil. No es una simulación de precios: presenta el mismo borrador del formulario.
- **Uso:** cuerpo desplazable con cabecera y acciones visibles; botones `.btn` nativos, calendario existente y días con nombre accesible y `aria-pressed`. Se conserva la unidad bloqueada al editar y la selección nueva al duplicar.
- **Tarjetas:** superficies pastel del tema, jerarquía de cifras y pies propios; próxima temporada con unidad y fecha, cobertura con medidor basado en el dato real. Sin imágenes ni datos ficticios.
- **Detalles corregidos:** precio del resumen sin redondear centavos, foco de teclado que vence el restablecimiento del tema y cabecera adaptada a 320 px. Los días ya no usan `title` nativo.

El bloque `@code` de `RateRuleModal.razor` es idéntico al original: no cambian contratos, validaciones, selección de fechas, consultas de traslapes ni guardado. Sin cambios en servicios ni modelos del módulo.

Validación: **116/116 pruebas existentes** de reglas y simulador aprobadas. Compilación final con 0 errores y 0 advertencias. Chromium verifica selección individual y total, atajos de días, importe $1,700.50, mínimo, diez prioridades, activación, rango del 18 al 20 de diciembre, aviso de traslape, edición y duplicado; el intento de duplicado sin unidades solo comprueba la validación y no guarda. Modal y documento sin desbordamiento a 1568/1280/1024/768/390/320; acciones dentro del viewport y oscuro inspeccionado.

Revisión en `http://localhost:5183/hospitality/rate-rules`; compilación `%TEMP%/aurastay-rate-rule-design`. Evidencia en `%TEMP%/aurastay-staff-cash-qa/rate-rules/`, informe en `design-qa.md`. Sin reglas de prueba guardadas, suite SQL completa nueva, commit, PR ni despliegue.

## 102. Pastel sólido, espacio del modal y botones homologados · Codex · 15 de diciembre de 2026

Petición del usuario: quitar degradados, suavizar los colores de Rate Rules, dar aire a la información de «Temporada Alta Invierno» y extender el tamaño de sus botones al resto de vistas.

- Tarjetas con fondos pastel sólidos vinculados al tema, sin `linear-gradient`.
- Modal de hasta 1200 px con resumen lateral de 340 px; mayor separación en secciones, nombre, precio y datos. El resumen pasa debajo antes de estrechar el formulario, manteniendo las acciones visibles.
- Tamaño centralizado en `aurastay.css` para los `.btn` del panel: 13 px de texto, padding de 8 × 22 px y altura mínima de 37.5 px. Iconos y flechas divididas cuadrados de la misma altura. Se conserva el radio de marca y los controles específicos de calendario, pestañas y cierre.
- `RowActions` y cabeceras con breadcrumb permiten varias líneas. Se corrigió además el ancho mínimo de la cifra KPI de Pagos, que sobresalía a 320 px.

Validación: **128/128 pruebas existentes** de reglas, simulador y acciones compartidas. Compilación final: 0 errores y 0 advertencias. El `@code` del modal sigue idéntico al original. Chromium recorre alta, edición, duplicado, campos, calendario, traslapes, foco y oscuro; página y modal sin desbordamiento a 320/390/768/1024/1280/1568 px. No se guarda ninguna regla de prueba.

El tamaño calculado de los botones se comprobó en 11 vistas: Reglas de tarifa, Pagos, iCal, Reportes, Reservas, Unidades, Usuarios y perfiles, Servicio de restaurante, Catálogo de servicios, Secciones CMS y Medios CMS. Las 22 comprobaciones móviles de esas vistas a 320/390 px terminan sin desbordamiento del documento ni acciones fuera de pantalla. Sin errores de página. Las tablas conservan su desplazamiento interno.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/buttons-results.json`, `buttons-mobile-results.json`, capturas `buttons-*.png`, `rate-rules/rates-edit-spacious.png` y `rate-rules/rates-after-results.json`. Vista actual en `http://localhost:5183/hospitality/rate-rules`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin suite SQL completa nueva, commit, push, PR ni despliegue.

## 103. Tipografía de «Tu regla, de un vistazo» · Codex · 15 de diciembre de 2026

El usuario pidió aumentar los textos pequeños de la tarjeta y homologar sus tamaños. El CSS aislado del modal define `--rr-summary-text` en 14 px para encabezado, estado, etiquetas, valores, fechas, unidades, prioridad, ayuda vacía y nota; nombre de regla en 18 px y precio en 28 px. La escala se conserva en móvil. El encabezado usa escritura normal sin espaciado entre letras; el peso y el color mantienen la jerarquía.

Compilación: 0 errores y 0 advertencias. Chromium verifica la escala calculada y el ajuste de tarjeta/documento en 12 casos: alta, edición y duplicado a 320/390/1024/1568 px. Comprueba además que la nota completa sea accesible al desplazar el cuerpo y quede por encima del pie. Capturas de «Temporada Alta Invierno» inspeccionadas en escritorio, móvil y oscuro; sin errores de página ni datos guardados. Cambio exclusivo de CSS, sin repetir pruebas de negocio.

Evidencia en `%TEMP%/aurastay-staff-cash-qa/rate-rules/summary-type-results.json`, `summary-*.png`. Vista actual en `http://localhost:5183/hospitality/rate-rules`; artefactos `%TEMP%/aurastay-rate-rule-design`. Bitácora, handoff y notas técnicas actualizados. Sin commit ni despliegue.

## 104. Distintivos de los resultados del resumen · Codex · 15 de diciembre de 2026

Por petición del usuario, los valores de vigencia, noches cubiertas, unidades y prioridad se destacan con fondo pastel sólido y borde de acento azul, violeta, teal de marca y ámbar respectivamente. Conservan etiquetas, iconos y texto de 14 px. El color distingue tipos de dato y no añade estados de negocio. Se elimina la posición fija del resumen al desplazar para que su mayor altura no oculte la nota final; las acciones permanecen visibles.

Compilación final con 0 errores y 0 advertencias. Chromium repite 12 casos de alta, edición y duplicado a 320/390/1024/1568 px: cuatro fondos distintos sin degradados, escala 14/18/28 px conservada, sin desbordamiento ni errores de página y nota final accesible por encima del pie. Inspección visual en claro, oscuro y móvil. El `@code` del modal sigue idéntico al original; no se guardan datos de prueba ni se repite la suite de negocio.

Evidencia actualizada en `%TEMP%/aurastay-staff-cash-qa/rate-rules/summary-type-results.json`, `summary-*.png` y `summary-note-*.png`. Vista en `http://localhost:5183/hospitality/rate-rules`. Sin commit ni despliegue.

### Ajuste final de armonía y legibilidad

Tras la observación del usuario sobre UI/UX, la paleta anterior queda sustituida por una familia derivada del teal de marca. Matices discretos azul, neutro y cálido, fondos al 6 % y bordes atenuados; se retiran el violeta y el ámbar saturados. Todos los resultados usan el mismo color de texto del tema. Se conservan tamaño, etiquetas e iconos para que el reconocimiento no dependa del color.

Compilación final sin errores ni advertencias. Se repiten los 12 casos de alta/edición/duplicado a cuatro anchos y una comprobación oscura adicional, sin desbordamiento ni errores de página. Las 52 mediciones de contraste entre texto de resultado y su fondo superan 10.7:1 en los temas locales revisados. Esto verifica esos resultados y esos temas, no constituye una auditoría de accesibilidad de toda la aplicación. Evidencia actualizada en los mismos archivos. Sin datos guardados ni nueva suite de negocio.

**Complemento solicitado:** «Estancia mínima» incorpora el mismo distintivo de resultado, con teal suave derivado de marca, fondo al 6 %, borde atenuado y texto de 14 px. Los cinco datos del resumen comparten el tratamiento. Compilación correcta, 12 casos responsivos y comprobación oscura repetidos: cinco resultados presentes, sin degradados ni desbordamiento, contraste superior a 4.5:1 y nota final accesible; sin errores de página. El `@code` del modal permanece idéntico. Capturas y `summary-type-results.json` actualizados, sin datos guardados ni despliegue.

## 105. Formato monetario de tarifa por noche · Codex · 15 de diciembre de 2026

El usuario reportó que escribir `2500` no aplicaba formato. `rr-rate` ahora usa `CurrencyInput` compartido en lugar de `InputNumber`: al salir del campo muestra `$2,500.00`, con agrupación de miles y dos decimales. Se elimina el prefijo `$` externo. El modelo sigue recibiendo el mismo decimal, el resumen conserva centavos y el rango 1–500,000 permanece en las anotaciones del borrador. No cambia el `@code` del modal ni el servicio de guardado.

Compilación correcta y **148/148 pruebas existentes** de moneda, reglas y simulador aprobadas. Chromium comprueba doce ediciones de importe entre alta, edición y duplicado: entero, centavos, mismo valor repetido y texto ya formateado. Verifica que 0 y 500001 incumplan el rango, tres decimales provoquen error sin sustituir el modelo por un importe distinto y que corregir recupere el estado válido. Campo y resumen coinciden; 320/1568 px sin desbordamiento ni símbolo duplicado y sin errores de página. No se guardan reglas de prueba.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/rate-rules/currency-results.json` y `currency-*.png`. Vista en `http://localhost:5183/hospitality/rate-rules`; artefactos `%TEMP%/aurastay-rate-rule-design`. Notas técnicas, handoff e informe visual actualizados. Sin suite completa nueva, commit ni despliegue.

## 106. Validación preventiva y tarjetas del Motor de precios · Codex · 15 de diciembre de 2026

El usuario pidió deshabilitar crear regla con tarifa 0, cuidar las demás validaciones y mejorar las tarjetas del Motor con el estilo de Reglas de tarifa.

- `CanSubmit` combina el estado de guardado, las anotaciones e `IValidatableObject` del borrador, los errores de parseo del `EditContext` y la validez de la tarifa provisional. El mismo control protege el botón y `SubmitAsync`. Nombre, unidades, días, fechas, tarifa, mínimo y prioridad deben ser válidos.
- `CurrencyInput.InputValueChanged` es un callback opcional que usa el parser compartido para informar de lo escrito sin cambiar el decimal ni formatear antes del cambio confirmado. Bloquea de inmediato con 0, vacío, texto, tres decimales y exceso de 500,000. Corregir permite continuar cuando todo el borrador es válido. El pie indica que hay campos por completar o corregir.
- Los cuatro KPI del Motor adoptan superficies pastel sólidas de la familia teal, bordes e iconos suaves, jerarquía del valor y descripciones de 14 px; cuatro/dos/una columna según el ancho. Sus parámetros y cálculos no cambian. Los controles de huéspedes usan `btn-icon` para caber con la medida compartida.

La validación preventiva requiere cambiar el código de presentación del modal: ya no aplica la comprobación histórica de `@code` idéntico. Se conservan modelo, contrato, rango monetario, callback de traslapes y servicios de guardado/simulación. No cambian endpoints ni tablas.

**159/159 pruebas aprobadas**, incluidas 11 nuevas sobre los límites de tarifa, nombre, días, mínimos, fechas invertidas/extensas y duplicado sin unidades. Chromium comprueba los cinco importes inválidos antes de salir del campo, el bloqueo tras confirmar y la recuperación; revisa también nombre, unidades, días y mínimo. Motor a 320/390/768/1024/1280/1568 px y oscuro sin desbordamiento ni errores de página. Cambio de unidad y adultos mantiene los valores de los parámetros mostrados en los KPI. No se guardan reglas de prueba.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/rate-validation-pricing-results.json`, `rate-rules/zero-disabled.png`, `pricing-{width}.png` y `pricing-dark.png`. Vistas actuales en `http://localhost:5183/hospitality/rate-rules` y `/hospitality/pricing`; artefactos `%TEMP%/aurastay-rate-rule-design`. Bitácora, handoff e informes actualizados. Sin suite completa nueva, commit, PR ni despliegue.

## 107. Paleta única y con propósito para las tarjetas de tarifas · Codex · 15 de diciembre de 2026

El usuario pidió uniformidad, pastel y un propósito para el color, sin paletas distintas por indicador. Las ocho tarjetas de Reglas de tarifa y Motor de precios ahora comparten exactamente los mismos tokens de superficie, borde e icono en `aurastay.css`. Fondo sólido con marca al 6 %, borde suave y un único acento. Se eliminan las asignaciones de verde, azul, ámbar o mezclas por tipo de KPI. La marca agrupa el área de tarifas; títulos, iconos y contenido distinguen los indicadores. Los colores de estado se reservan para avisos con significado.

Compilación final: 0 errores y 0 advertencias. Chromium compara los colores calculados de fondo, borde e icono de las ocho tarjetas en ambos módulos y verifica que coincidan dentro de cada tema, sin degradados. Ocho comprobaciones de pantalla: dos módulos, claro/oscuro y 320/1568 px, sin desbordamiento ni errores de página. Capturas finales claras y oscuras inspeccionadas. Cambio de CSS; las 159 pruebas del apartado 106 permanecen como validación anterior, sin repetirlas por esta paleta. Sin cambios de validación, datos ni servicios.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/tariff-uniform-results.json` y `uniform-{rate-rules,pricing}-{light,dark}-{width}.png`. Vistas en puerto 5183, artefactos `%TEMP%/aurastay-rate-rule-design`. Criterio vigente registrado en handoff y notas técnicas compartidas. Sin commit ni despliegue.

## 108. Iconos con color, tarjetas de Cupones y parámetros del motor · Codex · 15 de diciembre de 2026

El usuario aprobó la uniformidad y pidió devolver color solo a los iconos, mejorar las tarjetas de Cupones y rediseñar el modal de Parámetros del motor.

- Doce tarjetas de Reglas, Motor y Cupones con los mismos fondos pastel sólidos, bordes y superficies de icono. `.tariff-kpi` y `.tariff-icon` aplican tinta de marca, verde, azul o cálida contenida, mezclada con el color de lectura. En Cupones, el icono de seguimiento es neutro sin riesgo y cálido cuando `AtRisk` lo indica.
- Cupones usa la estructura de tarjetas del Motor: contexto, título y descripción de 14 px, cifra destacada y pie separado por una línea. Cuatro/dos/una columna según ancho; se conservan todos los cálculos y captions originales.
- Parámetros del motor pasa a un diálogo de hasta 760 px. Cabecera descriptiva, aviso de efecto temporal, impuesto y anticipo en bloques, sufijos de porcentaje, ayuda del saldo restante y sección de moneda. Cuerpo desplazable y pie visible; Restablecer recupera la configuración de la propiedad y Listo cierra. Nombres y descripciones accesibles y foco visible.

Los manejadores, pasos y límites de parámetros, el alcance temporal y los cálculos de cotización permanecen iguales. No se alteran campañas, lógica de canje, endpoints ni modelos.

**148/148 pruebas relacionadas aprobadas** de cupones, reglas y precios; compilación correcta. Chromium verifica los iconos de los tres módulos, uniformidad de fondos y las vistas de Cupones y modal a seis anchos 320–1568 px. Prueba cambios a impuesto 10 %, anticipo 25 % y USD, saldo restante del 75 %, ajuste existente de valores superiores a los máximos y recuperación exacta de los parámetros originales con Restablecer. Modal y Cupones revisados en claro/oscuro y móvil, sin desbordamiento ni errores de página. Sin campañas ni cambios de configuración persistidos.

Evidencia en `%TEMP%/aurastay-staff-cash-qa/coupons-settings-results.json`, `coupons-final-*.png`, `settings-*.png`. Capturas de escritorio finales de Cupones tomadas con viewport normal para evitar un cambio temporal de encuadre del tema durante la captura completa. Vistas en `http://localhost:5183/hospitality/promo-codes` y `/hospitality/pricing`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin suite completa nueva, commit, PR ni despliegue.

## 109. Tarjetas de Servicios premium · Codex · 15 de diciembre de 2026

El usuario pidió extender el mismo diseño a Servicios premium. Sus cuatro indicadores usan los tokens compartidos de fondo pastel sólido, borde suave y superficie de icono. La tinta del icono conserva el color contenido de la familia de tarifas. Títulos y descripciones de 14 px, cifras destacadas y pie separado; el nombre del servicio más vendido usa 18 px y varias líneas en lugar de truncarse. Rejilla de cuatro/dos/una columna.

No cambian cálculos, precios, ventas ni estados vacíos. **57/57 pruebas relacionadas** de servicios premium y simulador aprobadas; compilación correcta. Chromium comprueba doce casos de claro/oscuro a 320/390/768/1024/1280/1568 px: cuatro tarjetas, fondo igual al de Cupones, ausencia de degradados, varios colores de icono, texto de 14 px y mismos valores antes/después. Sin desbordamiento ni errores de página. Inspeccionadas capturas de escritorio claro y móvil oscuro; sin datos guardados.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/addons-cards-results.json` y `addons-{light,dark}-{width}.png`. Vista en `http://localhost:5183/hospitality/addons`; artefactos `%TEMP%/aurastay-rate-rule-design`. Bitácora, handoff e informes actualizados. Sin suite completa nueva, commit ni despliegue.

## 110. Modal de servicio premium · Codex · 15 de diciembre de 2026

El usuario pidió mejorar «Nuevo servicio premium». El modal ahora alcanza 1040 px y agrupa información, precio/cobro y disponibilidad; añade vista previa lateral que pasa debajo en móvil. Usa la misma base pastel, texto de lectura de 14 px, nombre de 18 px y precio de 28 px. El cuerpo se desplaza y las acciones siguen visibles. Se conservan nombre parecido, duplicado sin ventas y ejemplo de tres noches/dos huéspedes.

Precio con `CurrencyInput` y formato con centavos. **0 es válido como cortesía**. Se sustituye el recorte/redondeo silencioso por errores que requieren corrección y bloqueo preventivo de crear/guardar. `CanSubmit` combina borrador, tipo válido, mensajes del contexto y precio provisional; protege también `SubmitAsync`. Nombre hasta 150 y descripción hasta 500, acorde a los campos. Cabecera, cancelar y campos deshabilitados durante el guardado. No cambian contrato, servicios ni cálculos de los tres tipos de cobro.

**97/97 pruebas aprobadas**, incluidas ocho nuevas de límites, cortesía, nombre obligatorio, formato exacto y tipo inválido. Chromium comprueba entero/centavos, tres tipos y sus totales, descripción, activación, entradas vacías/no numéricas/tres decimales/exceso del máximo, recuperación, cortesía, nombre parecido, edición y duplicado. Modal y documento sin desbordamiento a 320/390/768/1024/1280/1568 px, pie visible y nota accesible. Inspeccionados escritorio claro, precio/resumen móvil y oscuro. Sin errores de página ni servicios de prueba guardados.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/addon-modal-results.json`, `addon-modal-*.png`, `addon-price-*.png`, `addon-preview-*.png` y `addon-edit.png`. Vista en `http://localhost:5183/hospitality/addons`; artefactos `%TEMP%/aurastay-rate-rule-design`. Bitácora, handoff y notas técnicas actualizados. Sin suite completa nueva, commit, PR ni despliegue.

## 111. Tarjetas de Reservas · Codex · 15 de diciembre de 2026

El usuario pidió el mismo tratamiento para las tarjetas de Reservas. Sus cuatro indicadores usan los tokens pastel compartidos, bordes suaves e iconos con color contenido. Títulos y descripciones de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna. El icono de saldo usa azul de cobranza en lugar de rojo de error. Se mantienen los cuatro cálculos, la moneda y los captions con `RangeLabel`, incluida la distinción de check-ins de hoy.

Compilación: 0 errores y 0 advertencias. Chromium compara las cifras con la captura anterior y recorre doce casos de claro/oscuro a 320/390/768/1024/1280/1568 px: cuatro tarjetas, fondo uniforme sin degradados, tintas de icono distintas y textos de 14 px. Sin desbordamiento ni errores de página. Se comprueba el periodo «Este mes» y se inspeccionan escritorio claro y móvil oscuro. Cambio de presentación, sin repetir pruebas de negocio ni guardar reservas de prueba.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-cards-before.json`, `booking-cards-results.json` y `booking-cards-{light,dark}-{width}.png`. Vista en `http://localhost:5183/hospitality/bookings`; artefactos `%TEMP%/aurastay-rate-rule-design`. Bitácora, handoff y notas técnicas actualizados. Sin commit, PR ni despliegue.

## 112. Nueva reserva: cotización y distribución · Codex · 15 de diciembre de 2026

**Ajuste posterior del apartado 05, Pago:** opciones de pago en dos columnas cuando el espacio interior alcanza 380 px; anticipo y método alineados en otra fila de dos columnas. En espacios menores se apilan. La adaptación depende del ancho real de la sección mediante consultas de contenedor. Compilación sin errores ni advertencias; Chromium vuelve a comprobar cotización, anticipo y preset, doce tamaños/temas y la alineación de Pago a 320/390/768/1568 px. Capturas `new-booking-payment-{width}.png` inspeccionadas; sin reservas guardadas. Ajuste visual, sin repetir la suite de negocio.

Se corrigió el selector de unidad: al abrir sin preset, el navegador mostraba la primera opción aunque el borrador tenía `null`, dejando la cotización vacía. Ahora se inicializa con cadena vacía para mostrar «Selecciona una unidad» y la primera elección dispara el cálculo. Se conservan los presets de Disponibilidad y el motor de precios existente. El resumen indica qué falta y anuncia las actualizaciones; el botón también protege errores de lectura de tarifas.

Modal hasta 1280 px, con secciones independientes de estancia, huésped, acompañantes, extras y pago. Unidad/ocupación separadas de los horarios; etiquetas visibles y lectura de 14 px, total de 20 px. En escritorio el resumen y pago quedan a la derecha; debajo de 1100 px el resumen aparece inmediatamente después de la estancia. Cuerpo desplazable y acciones visibles, superficies uniformes y sin degradados.

Compilación con 0 errores y 0 advertencias; **45/45 pruebas** de cotización, cupones, pagos y horarios. Chromium verifica selección inicial vacía, primera unidad, rango incompleto/completo, tres noches con regla aplicable, cambio de unidad, extras, cupón inválido y recuperación, anticipo y apertura con preset. Doce combinaciones de claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamientos ni errores de página. Capturas de escritorio, móvil y final del formulario inspeccionadas. No se guardaron reservas.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/new-booking-{width}-{theme}.png`, `new-booking-bottom.png`; comando local `node %TEMP%/aurastay-staff-cash-qa.cjs booking-new`. Vista en `http://localhost:5183/hospitality/bookings`, artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

## 113. Nueva reserva: reducir el recorrido vertical · Codex · 15 de diciembre de 2026

El usuario aclaró que el problema era el exceso de scroll al crear una reserva. Se conservó el ancho máximo de 1280 px y se equilibraron las columnas: estancia/huésped/acompañantes a la izquierda; resumen/extras/pago a la derecha. Nombre/correo y teléfono/origen comparten filas. Horarios pactados, cupón, notas, acompañantes y extras usan desplegables nativos inicialmente cerrados. Los horarios de la casa siguen visibles en el encabezado; cupón y notas muestran su estado, los extras conservan el número seleccionado. Un cupón inválido muestra «Revisa el código» incluso cerrado. Texto de lectura de 14 px y tamaños de acciones conservados. No se agregó un asistente por pasos ni se alteró la lógica de cotización.

Compilación con 0 errores y 0 advertencias. Chromium compara la misma reserva con unidad seleccionada y anticipo abierto: a 1568×1004, scroll de 764 a **0 px**; a 1568×900, de 868 a **0 px**; a 1568×768, de 1000 a **128 px** (87.2 % menos). Contenido del formulario de 1571 a 699 px. Medición con opcionales cerrados; desplegarlos o mostrar errores puede requerir desplazamiento. En móvil permanece el scroll necesario de una sola columna. Se comprueban extras y recálculo, acompañantes, horario pactado, cupón inválido y recuperación, aviso con cupón cerrado, notas mediante teclado y conservación del estado. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página. Capturas de escritorio y móvil oscuro inspeccionadas; sin reservas guardadas. Cambio de presentación: no se repitió la suite de negocio; las 45/45 pruebas del apartado 112 son una verificación anterior.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-scroll-before.json`, `booking-compact-results.json`, `booking-compact-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-compact`. Vista local en `http://localhost:5183/hospitality/bookings`. Sin commit, PR ni despliegue.

## 114. Nueva reserva: ocupar el espacio debajo de Pago · Codex · 15 de diciembre de 2026

La captura con Pago pendiente confirmó el hueco señalado por el usuario: 178.25 px de diferencia entre los finales de las columnas al abrir y 118.25 px con unidad seleccionada. Se movió Acompañantes de la columna izquierda a la derecha, directamente debajo de Pago, conservando su contenido y estado desplegable. Las diferencias quedan en 15.31 y 44.69 px, respectivamente, sin scroll en ambos casos a 1568×900. El cambio ocupa el espacio señalado y acorta la columna izquierda; no se agregaron campos ni se alteraron cálculos. En móvil se conserva el orden visual anterior.

Compilación con 0 errores y 0 advertencias. Chromium verifica la posición de Acompañantes debajo de Pago, captura sin unidad y con unidad, alta de un acompañante y conservación al activar anticipo. Doce combinaciones de claro/oscuro y 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página. Capturas inicial y de anticipo inspeccionadas; sin reservas guardadas. Al abrir secciones adicionales y el anticipo puede ser necesario desplazarse. No se repitieron pruebas de negocio para este cambio de ubicación.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-gap-before.json`, `booking-gap-results.json`, `booking-gap-{before,after}-initial.png` y `booking-gap-final-*.png`. Comando: `node %TEMP%/aurastay-staff-cash-qa.cjs booking-gap`. Vista en `http://localhost:5183/hospitality/bookings`; sin commit ni despliegue.

## 115. Nueva reserva: secciones abiertas por defecto · Codex · 15 de diciembre de 2026

A petición del usuario, Horarios, Cupón, Notas, Extras y Acompañantes abren desplegados al iniciar Nueva reserva. Conservan la posibilidad de cerrarlos manualmente sin perder el borrador. Acompañantes sigue debajo de Pago en escritorio, respetando la distribución aprobada. Cupón y notas comparten fila en escritorio aun abiertos; se apilan en móvil. Se conserva la tipografía, los controles y el cálculo. Esta preferencia sustituye los opcionales inicialmente cerrados del apartado 113; las mediciones anteriores de cero scroll no representan el formulario con todo abierto.

Compilación con 0 errores y 0 advertencias. Chromium verifica los cinco desplegables abiertos, campos visibles, recálculo de extras, conservación de notas tras cerrar/abrir y activar anticipo, reapertura del modal con secciones abiertas y Acompañantes debajo de Pago. Doce tamaños/temas a 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página; sin reservas guardadas. No se repitieron pruebas de negocio para este ajuste de presentación. Capturas `%TEMP%/aurastay-staff-cash-qa/booking-open-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-open`. Vista en 5183; sin commit ni despliegue.

## 116. Nueva reserva: orden final, horarios y altura · Codex · 15 de diciembre de 2026

**Ajuste posterior de altura:** tras dos ajustes solicitados por el usuario, escritorio queda 64 px más bajo que la entrega inicial: `calc(100% - 5.5rem)` con margen de 44 px arriba/abajo y `min-height: 0`, evitando que el mínimo de Bootstrap anule el ajuste. El último paso reduce otros 24 px. Conserva ancho, orden y secciones abiertas. En móvil permanece el margen de 8 px. Este ajuste sustituye el margen de 12 px descrito en la entrega inicial de abajo.

Por solicitud del usuario, Acompañantes (03) vuelve debajo de Datos del huésped en la columna izquierda. La derecha queda Extras → Pago → Resumen de la reserva, con el resumen al final. En tablet/móvil se respeta Estancia → Huésped → Acompañantes → Extras → Pago → Resumen. Las cinco secciones desplegables siguen abiertas por defecto. El encabezado «Horarios de la estancia» muestra Entrada/Salida con etiquetas y formato de 12 horas: 3:00 p. m. y 12:00 p. m.; refleja también horarios pactados. El modal conserva ancho y aumenta su altura útil, con margen de 12 px arriba/abajo en escritorio y 8 px en móvil; cuerpo desplazable y pie visible.

Compilación con 0 errores y 0 advertencias. Chromium comprueba cinco secciones abiertas, orden de ambas columnas y secuencia móvil, formato inicial y cambio a 4:30 p. m., recálculo con extras, anticipo y acompañante. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamientos ni errores de página; modal/pie dentro de pantalla. Capturas superior e inferior de escritorio inspeccionadas. Sin reservas guardadas ni repetición de pruebas de negocio para este ajuste visual. Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-order-results.json` y `booking-order-{top,bottom}-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-order`. Vista local en 5183; sin commit ni despliegue.

## 117. Bloqueos manuales: tarjetas y Nuevo bloqueo · Codex · 15 de diciembre de 2026

El usuario pidió homologar las tarjetas y «Nuevo bloqueo». Las cuatro tarjetas de Bloqueos manuales adoptan los mismos tokens pastel sólidos, borde, superficie de icono y jerarquía de Reservas/Servicios premium. Títulos y captions de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna. Solo la tinta del icono tiene color contenido: seguimiento cálido, planificación azul e inventario de marca; bloqueo no se presenta como error rojo. Se conservan cifras, captions y mes.

`QuickBlockModal`, compartido por Bloqueos manuales y Disponibilidad, pasa de 500 a un máximo de 980 px. Distribuye unidades/periodo a la izquierda y motivo/notas más canales a la derecha; en móvil se apila con pie visible. Seis motivos como opciones de selección con foco de teclado y estado visual claro, alcance de una/varias unidades, lista de unidades con altura limitada, notas opcionales y texto de 14 px. Botones con altura compartida de 37.5 px. El texto de iCal aclara que los canales reflejan el bloqueo cuando sincronizan. Cabecera y Cancelar deshabilitados y cuerpo inerte al guardar. La edición mantiene unidad fija y oculta el alcance. No se cambió el bloque `@code`: se verificó igualdad exacta con la copia anterior; contratos, reglas, consultas y envío permanecen iguales.

Compilación con 0 errores y 0 advertencias; **34/34 pruebas** de modelos, filtros, reglas y calendario de bloqueos aprobadas, incluidas disponibilidad fallida y conflicto de noches. Chromium compara KPI antes/después (0, 1, 13, 0); verifica fondo uniforme sin degradados, iconos, letra de 14 px y cuatro/dos/una columnas. Modal probado con seis motivos, notas, exportación activada/desactivada, alcance múltiple, ninguna unidad, recuperación, fechas ocupadas, rango incompleto/completo y edición. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px para tarjetas y doce para modal: sin desbordamientos, acciones dentro de pantalla y sin errores de página. Capturas de escritorio claro y móvil oscuro inspeccionadas. No se guardaron, liberaron ni modificaron bloqueos; no se ejecutó la suite SQL ni la suite completa.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/blocks-before.json`, `blocks-results.json`, `blocks-cards-*.png`, `block-modal-*.png`, `block-edit.png`. Comando `node %TEMP%/aurastay-staff-cash-qa.cjs blocks-final`. Vista en `http://localhost:5183/hospitality/manual-blocks`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

## 118. Inventario: tarjetas y modal de Unidades · Codex · 15 de diciembre de 2026

El usuario pidió mejorar Unidades en Inventario. Los cuatro KPI adoptan el fondo pastel sólido compartido, borde e iconos con tinta contenida. Lectura de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna; los pies comienzan a la misma altura. El KPI sin unidades fuera de servicio conserva icono neutro. Se reemplaza el icono inexistente `ti-users-group` por `ti-users`. La vista Tarjetas también se renueva: portada de 190 px, estado, categoría, nombre de 18 px sin truncar, identificador, capacidad/área, precio de 26 px, fotos/amenidades y acciones homologadas. Rejilla de tres/dos/una columna, sin bajar la opacidad de toda una ficha por estado. Portada de respaldo, precio, contadores, estados y callbacks conservados.

`UnitModal` hasta 1040 px, con cuerpo desplazable y pie visible. Datos generales se divide en Ficha de la unidad y Tarifa/capacidad, conservando todos los campos y sus manejadores. Galería con fotos de 180 px, portada, orden, eliminación y descripción alternativa; controles que se acomodan en móvil. Amenidades como opciones pastel con `aria-pressed` explícito, foco de teclado y estado seleccionado. Crear una amenidad sigue siendo una acción que se guarda al momento, y su aviso permanece visible. Las tres pestañas quedan completas en móvil; no hace falta desplazarlas horizontalmente. Campos y ayudas de 14 px, títulos de 15/18 px y acciones de 37.5 px. Cuerpo inerte, pestañas y cierre deshabilitados al guardar o crear una amenidad. No se cambiaron los bloques `@code` de `UnitModal` y `UnitCards`: comprobados contra copias previas. Contratos, servicios, normalizaciones de números e identificador y reglas de publicación permanecen iguales.

Compilación con 0 errores y 0 advertencias; **81/81 pruebas** de Unidades aprobadas. Chromium conserva los KPI anteriores: 8/8, 0, 29 huéspedes y $3,144. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px para tarjetas; 36 combinaciones para las tres pestañas. Comprueba tipografía, fondos uniformes sin degradados, iconos existentes, falta de desbordamiento, botones dentro de pantalla y pestañas completamente visibles. Verifica identificador automático/manual, precio y ocupación, estado de mantenimiento, alta de fotos en borrador, cambio de portada, orden, eliminación con respaldo de portada, texto alternativo, amenidades por clic/teclado y conservación al cambiar pestañas. Edición e inicio directo en Galería desde una ficha comprobados. Capturas de escritorio y móvil oscuro inspeccionadas. Sin errores de página; no se guardaron unidades ni se crearon amenidades. No se repitió la suite completa ni pruebas SQL.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/units-before.json`, `units-results.json`, `units-cards-*.png` y `unit-modal-*.png`. Comando `node %TEMP%/aurastay-staff-cash-qa.cjs units-final`. Vista en `http://localhost:5183/hospitality/units`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.


## 119. Fichas de la vista Tarjetas de Unidades · 15 de diciembre de 2026

La vista Tarjetas de Unidades sustituye la portada de 190 px por una miniatura de 72 × 72 px junto a categoría, nombre e identificador. Las fichas muestran descripción (hasta dos líneas), estado, fotos, capacidad total y desglose de adultos/menores, superficie y tres amenidades con contador de las restantes. Conservan la tarifa monetaria, los estados, los iconos del catálogo y las acciones Editar/Galería. Fondo pastel uniforme, nombres de 18 px, lectura de 14 px y botones de 37.5 px. No se modificaron los cuatro KPI ni el modal en este ajuste. Sin cambios en servicios, datos o contratos; el bloque @code de UnitCards permanece igual.

Compilación: 0 errores y 0 advertencias. Chromium: doce combinaciones de 320/390/768/1024/1280/1568 px en claro/oscuro, sin desbordamientos; ocho fichas y KPI originales conservados. Capacidad, amenidades y moneda comprobadas; Editar abre la unidad correcta y Galería conserva sus tres fotos. Altura de las fichas de escritorio: 500 px a 1568 × 1004, frente a unos 520 px anteriores, con más información visible. Capturas de escritorio y móvil inspeccionadas. Sin errores de página ni unidades guardadas. Las 81/81 pruebas del apartado 118 son la verificación anterior; no se repitieron por este cambio de presentación. Evidencia: %TEMP%/aurastay-staff-cash-qa/unit-cards-rich-results.json y unit-cards-rich-*.png; comando node %TEMP%/aurastay-staff-cash-qa.cjs unit-cards-rich. Vista local en http://localhost:5183/hospitality/units; sin commit ni despliegue.


## 120. Fondo de fichas y avisos de Unidades · 15 de diciembre de 2026

Las fichas de la vista Tarjetas de Unidades usan un fondo arena muy suave: mezcla de #bfa777 al 10 % con --custom-white, adaptable a claro/oscuro. Conserva distribución, tamaños e iconos; los cuatro KPI no cambian. Units conecta todos sus avisos Banner al TimedNotice compartido de 7 segundos. Un aviso nuevo reinicia el plazo, el cierre manual sigue funcionando y Dispose cancela el temporizador al salir. No cambian las operaciones de persistencia.

Verificación: compilación de Web y pruebas correcta; 4/4 TimedNoticeTests (caducidad, reinicio, cierre manual y descarte al salir). Chromium en doce combinaciones de ancho/tema, sin desbordamientos ni errores de página, con capturas claras/oscuras inspeccionadas. No se guardaron unidades para provocar avisos en SQL: la temporización se comprobó mediante las pruebas del componente compartido y la conexión de la página se revisó en código. El catálogo cambió externamente a siete amenidades en la primera ficha; el verificador ahora compara el contador restante con el total actual. Evidencia: %TEMP%/aurastay-staff-cash-qa/unit-cards-rich-results.json y unit-cards-rich-*.png. Vista local en http://localhost:5183/hospitality/units; sin commit ni despliegue.


## 121. Insumos y almacén: tarjetas y modales · 15 de diciembre de 2026

Insumos y almacén adopta cuatro KPI con la superficie pastel compartida, iconos con tinta contenida, cifras de 1.85 rem y títulos/pies de 14 px. Los pies arrancan alineados y la rejilla pasa de cuatro a dos y una columna. Se conserva cada cálculo y caption. El resumen de compras también usa la base pastel; las barras de gasto comparten un tono de marca y las categorías del catálogo se presentan de manera uniforme. Los estados reales de stock y variación siguen comunicándose con su color.

Nuevo/Editar insumo se organiza en Ficha, Almacén/existencias y Costo/proveedor. Registrar movimiento pasa de 500 a un máximo de 1040 px y separa Insumo/cantidad/resultado de Referencia/costos/notas; selector de tipo con selección pastel. Conteo y hoja de impresión llegan hasta 1280 px, filtros y resúmenes con lectura de 14 px y resumen de una columna en móvil. Pie visible, cuerpo desplazable y tabla de conteo sin un segundo scroll vertical interno. En móvil la tabla conserva desplazamiento horizontal; la acción larga de confirmar puede crecer para leerse completa. Hoja con tabla desplazable solo en pantalla y diseño de impresión conservado. Los modales quedan dentro de supply-page para limitar los estilos mediante Supplies.razor.css y ::deep, sin alterar HardwareDialog ni otras vistas. Alta/edición y movimiento reciben Busy, deshabilitan su fieldset y cancelación mientras se guardan. Los cinco bloques @code de la página y sus cuatro modales se verificaron sin cambios.

Compilación final: 0 errores y 0 advertencias. 69/69 pruebas de SupplyTests, SupplyRulesTests, SupplyPurchaseTests y SupplyCountTests; filtro FullyQualifiedName~AuraStay.Tests.Hospitality.Supply&FullyQualifiedName!~SqlTests. No se ejecutaron pruebas SQL ni la suite completa. Chromium: doce combinaciones de KPI y 96 de modales a 320/390/768/1024/1280/1568 px, claro/oscuro; sin desbordamientos del cuerpo ni errores de página, con acciones dentro de pantalla. Se verifican edición del primer insumo, unidad de medida bloqueada por historial, fracciones, total de compra $20.00, cortesía a cero y readonly, bloqueo de salida negativa, ajuste a cero con motivo, modo ciego sin saldos y sin Igualar al sistema, pestaña de historial y hoja con doce filas. Emulación de impresión conserva la tabla visible sin overflow horizontal de pantalla. KPI sin cambios: $13,816.00, $832.00, 5 y 3. Capturas de escritorio y móvil inspeccionadas. No se guardaron insumos, compras, movimientos ni conteos. Evidencia: %TEMP%/aurastay-staff-cash-qa/supplies-results.json, supplies-*.png y supply-*.png; script %TEMP%/aurastay-supplies-qa.cjs. Vista http://localhost:5183/hospitality/supplies; sin commit, PR ni despliegue.


## 122. Pagos: tarjetas, corte por método y registro en recepción · 15 de diciembre de 2026

Pagos y cortes homologa sus cuatro KPI con la superficie pastel compartida, iconos con tinta contenida, títulos/pies de 14 px y cifras destacadas sin truncar el reparto pasarela/recepción. Se mantiene el color de seguimiento únicamente en los iconos y estados reales. Se corrige el caption del cuarto KPI: si hay reembolsos y no hay fallidos/pendientes, describe los reembolsos en lugar de decir que no existen. No cambian sus importes ni cálculos.

Corte por método de pago usa cinco tarjetas seleccionables con fondo arena tenue, icono, importe neto de 24 px y cantidad de movimientos. Borde, indicador y texto Filtrado comunican la selección; se puede quitar con clic o teclado. Conserva aria-pressed, las cinco opciones, sus totales independientes del filtro de método y el callback original. Las fichas son botones nativos sin la clase de acción compacta btn para dejar espacio a su contenido. Rejilla de cinco/tres/dos/una columna. Registrar pago en recepción llega hasta 1040 px, con Reserva y saldo a la izquierda y Datos del pago a la derecha; total/pagado y saldo destacado, textos de 14 px, pie visible y botones de 37.5 px en los anchos comprobados. Liquidar saldo evita repetir el importe en su etiqueta y lo conserva en el título. Se corrigen dos nombres de icono que no existen en la fuente instalada. Reserva deshabilitada mientras se guarda. Los bloques @code de RegisterPaymentModal y PaymentMethodStrip se comprobaron intactos; selección, importe numérico, normalización, fechas, dos PIN y contrato no cambian. No se modificaron los otros paneles de caja en esta entrega.

Compilación final sin errores ni advertencias. 126/126 pruebas de AuraStay.Tests.Payments, excluyendo SqlTests; incluyen dos casos nuevos de PaymentKpiRenderingTests para distinguir reembolsos de un periodo sin reembolsos, y las pruebas existentes de autorización por fecha. Chromium en doce combinaciones de tarjetas/corte y doce de modal: 320/390/768/1024/1280/1568 px y claro/oscuro. Sin desbordamientos ni errores de página; footer visible, iconos existentes y botones homologados. Se comprueban filtro de efectivo y retirada con teclado, conservación de totales del corte, validación de reserva vacía, total/pagado/saldo, Liquidar saldo, límite de importe al saldo, transferencia/anticipo/referencia, cambio de reserva y reinicio del borrador al reabrir. KPI originales conservados: $74,593; $1,034,060; 8% Pasarela · 92% Recepción; $390. Cortes originales: $3,389; $2,684; $22,039; $10,835; $35,646. Capturas de escritorio y móvil inspeccionadas. No se registraron pagos ni se ejecutaron pruebas SQL o la suite completa. Evidencia: %TEMP%/aurastay-staff-cash-qa/payments-design-before.json, payments-design-results.json, payments-cards-*.png y register-payment-*.png; script %TEMP%/aurastay-payments-design-qa.cjs. Vista http://localhost:5183/operation/payments, sin commit, PR ni despliegue.


## 123. Mi caja y cortes: panel, arqueo y detalle · 15 de diciembre de 2026

Mi caja y cortes presenta el fondo de apertura, las salidas y el resumen del turno como fichas con iconos contenidos, lectura de 14 px y cifras de 26 px. Superficies arena/pastel uniformes, encabezados e historial con bordes y espacios homologados. La caja cerrada conserva la acción de apertura y el historial vacío explica dónde aparecerán los cortes. Se corrige el singular de registro. El modo ciego mantiene ocultos cobros, reembolsos y efectivo esperado en la caja activa.

CashDialog envuelve HardwareDialog para compartir exclusivamente entre apertura/salida, corte X/Z, detalle y ticket una superficie pastel, encabezado de 18 px, cuerpo desplazable, pie visible y dimensiones adaptables. Operación y ticket hasta 760 px; arqueo y detalle hasta 1160 px. El contenido de apertura/salida se separa en explicación y datos, con importe destacado y autorización existente. Arqueo con resumen de contado/conteo ciego, billetes y monedas de 14 px, iconos uniformes, subtotales destacados y responsables/fondo-entrega en dos grupos. En móvil las pestañas quedan completas, sin desplazamiento horizontal; las tablas conservan su desplazamiento cuando lo necesitan. Ver detalle destaca contado/esperado/diferencia y mantiene las cuatro pestañas de responsables, efectivo, bancos y salidas. Explicar diferencias abre expandido cuando está permitido; pestañas deshabilitadas mientras guarda. Ticket conserva el contenido, ambos anchos y CSS de impresión: los nuevos estilos se limitan a pantalla. Los cinco bloques @code de los componentes existentes se verificaron sin cambios; no se modificaron servicios ni reglas de autorización, corte o identidad.

Compilación final con 0 errores y 0 advertencias; 126/126 pruebas de Pagos excluyendo SqlTests, incluidas apertura, salida, autorización con dos PIN y ocultación de importes en caja ciega. Chromium: doce combinaciones de panel y 144 de modales, a 320/390/768/1024/1280/1568 px y claro/oscuro. Sin desbordamientos del cuerpo, pestañas fuera del contenedor ni errores de página; acciones visibles. Se verifica salida superior al tope bloqueada en el estado actual sin otra persona con PIN, dos billetes de $1,000 que suman $2,000, Intro para pasar a la siguiente denominación, captura de banco/POS, fondo de $500 y retiro previsto de $1,500, conservación al cambiar pestañas, receptor opcional en X y requerido en Z, cuatro pestañas de detalle, apertura del ticket desde detalle y anchos reales de impresión de 58/80 mm mediante emulación. No se pulsó la confirmación de X/Z ni se abrieron cajas, registraron salidas o guardaron explicaciones. Se comprobó que el texto y las cifras del panel quedan iguales al cancelar. La apertura se cubrió por pruebas de renderizado; no se abrió una caja real para probarla en navegador. No se ejecutaron pruebas SQL ni la suite completa. Evidencia: %TEMP%/aurastay-staff-cash-qa/cash-design-results.json y cash-*.png; script %TEMP%/aurastay-cash-design-qa.cjs. Vista http://localhost:5183/operation/payments, pestaña Mi caja y cortes; sin commit, PR ni despliegue.


## 124. Cajas de hoy: diseño y calendario compartido · 15 de diciembre de 2026

Cajas de hoy integra AppDatePicker, el selector compartido usado en disponibilidad y propinas. Sustituye input type=date, muestra el calendario en español y mantiene disableMobile=true: también con agente de iPhone abre el calendario de AuraStay. Max conserva el límite hasta hoy y el campo de año permanece de solo lectura. Botón Hoy para volver a la fecha actual; fecha consultada y tope visibles en una franja contextual. Las fechas futuras se atenúan solo en este panel mediante un selector global limitado a body:has(.cash-boxes-today). No se modificó el componente compartido.

Cuatro KPI con superficie pastel uniforme e iconos con color contenido, títulos/pies de 14 px y cifras de 1.85 rem. Rejilla de cuatro/dos/una columna. El estado sin banderas usa icono neutro. Las cajas abiertas incluyen fecha y hora de apertura en el caption. Tabla por persona con encabezado, cantidad de cajas, estado vacío y fichas apiladas en móvil; reglas con ayudas para cada importe y campos alineados. La nota del listado explica que el servicio incluye todas las cajas abiertas aunque se iniciaran en otra fecha, conservando el importe esperado oculto hasta cerrar. No se alteraron consultas, datos ni cálculos.

ChangeDayAsync recibe DateOnly desde AppDatePicker, ignora el mismo día, futuras y solicitudes durante una consulta/operación pendiente. La carga temporal deshabilita el calendario, Hoy y los formularios y muestra Consultando cajas. Conserva la retirada de la revisión al cambiar de fecha. Reglas y revisión deshabilitan sus fieldsets y la selección de revisión mientras están ocupadas. El selector compartido sincroniza el día visible con Day después de cada render; el valor no depende de analizar una fecha con formato local. No se guardan reglas ni revisiones por cambiar de día.

Compilación sin errores ni advertencias. 132/132 pruebas: 126 de Pagos sin SqlTests y seis AppDatePickerTests sobre límites, fecha inválida y estado deshabilitado. Chromium: 24 combinaciones de hoy/fecha anterior a 320/390/768/1024/1280/1568 px y claro/oscuro, sin desbordamientos ni errores de página. Se conserva el resumen 1/0/$0.00/0, los importes/reglas y la fila de caja abierta del 03/12/2026, cuyo esperado sigue como al cerrar. Selección del día 3 desde el calendario y regreso mediante Hoy comprobados; no quedan inputs type=date. Calendario con locale español, año de solo lectura, max 15/12/2026 y futuras deshabilitadas/atenuadas. Emulación móvil de iPhone con touch y viewport 390×844 confirma isMobile=false en Flatpickr, ausencia de input flatpickr-mobile y popup dentro del ancho. Capturas de escritorio/móvil inspeccionadas. No se guardaron reglas, revisiones ni operaciones de caja. Los estados de revisión y listado vacío no tenían registros representativos en esta sesión de navegador. Evidencia: %TEMP%/aurastay-staff-cash-qa/cash-boxes-before.json, cash-boxes-results.json y cash-boxes-*.png; script %TEMP%/aurastay-boxes-design-qa.cjs. Vista http://localhost:5183/operation/payments, pestaña Cajas de hoy; sin commit, PR ni despliegue.

## 125. Relevo para Claude: frontend realizado y estado actual · Codex · 15 de diciembre de 2026

Claude: este es el resumen vigente para retomar el trabajo. La base local continúa en `develop` `88ef66f` (PR #15); el trabajo está en `feature/staff-cash-frontend`. Las entregas 100–124 amplían el frontend del apartado 98. Todo sigue local, pendiente de revisión e integración.

### Entregas realizadas

| Área | Resultado vigente | Detalle |
| --- | --- | --- |
| Navegación de Operación | Pagos, sincronización iCal y reportes apuntan a `/operation/payments`, `/operation/ical-sync` y `/operation/reporting`; menú, accesos y notificaciones actualizados. Se conservan alias anteriores. | 100 |
| Reglas, Motor de precios y Cupones | Tarjetas y modales homologados con superficies pastel sólidas, iconos con propósito, textos legibles y botones uniformes. Vista previa de regla con estancia mínima y demás resultados distinguibles. Tarifa por noche con formato de moneda y bloqueo de creación con cero o importe inválido. | 101–108 |
| Servicios premium | Tarjetas y modal reorganizados, importes y validación visibles. Cero sigue permitido como cortesía, a diferencia de la tarifa por noche. | 109–110 |
| Reservas | Tarjetas homologadas y cotización corregida al elegir unidad: antes podía verse una unidad seleccionada sin selección en el modelo. Modal compacto con todas las secciones abiertas. Orden final: Estancia, Huésped y Acompañantes a la izquierda; Extras, Pago y Resumen al final a la derecha. Horarios legibles y altura ajustada. | 111–116 |
| Bloqueos | Tarjetas y modal de nuevo bloqueo homologados, selección de una o varias unidades y distribución adaptable. | 117 |
| Unidades | Tarjetas superiores, modal y fichas individuales rediseñados. Fichas finales con miniatura, descripción, capacidad, superficie y amenidades. Fondo arena suave y avisos de siete segundos, reiniciables y con cierre manual. | 118–120 |
| Insumos y almacén | Tarjetas, resumen de compras, tabla y modales de insumo, movimiento, conteo e impresión con lectura y acciones uniformes, pies visibles y distribución móvil. | 121 |
| Pagos y corte por método | Tarjetas homologadas, texto de reembolsos corregido y corte por método adaptable con selección por teclado. Registrar pago reorganizado con reserva/saldo y datos del cobro. | 122 |
| Mi caja y cortes | Panel, historial y modales de operación, arqueo X/Z, detalle y ticket homologados. Nuevo `CashDialog` compartido para estos modales; conteo ciego y autorizaciones conservados. | 123 |
| Cajas de hoy | Tarjetas, tabla y estados homologados. Calendario compartido `AppDatePicker`, también en móvil, con límite de hoy y botón Hoy. Controles protegidos durante la carga al cambiar fecha. | 124 |

Las decisiones finales sustituyen las iteraciones anteriores: paleta uniforme pastel sin degradados; iconos con significado; nueva reserva abierta y resumen al final; fichas de unidades con miniatura. No recuperar propuestas intermedias de secciones colapsadas o portadas grandes.

### Validación registrada y límites

La última validación de código es la del apartado 124: compilación con cero errores y cero advertencias; **132/132 pruebas** de Pagos sin `SqlTests` más `AppDatePickerTests`; Chromium en 24 combinaciones de fecha, ancho y tema, además de calendario con emulación móvil. Se comprobó que no aparece el calendario nativo ni se permiten fechas futuras. Los apartados anteriores conservan sus verificaciones específicas; estos recuentos no equivalen a una nueva ejecución de toda la suite. El resultado completo de 1989/1989 del apartado 98 es histórico.

En los recorridos recientes de Insumos y Pagos/Cajas no se guardaron operaciones de negocio. Quedan por validar operaciones reales con dos cuentas/PIN, apertura en navegador e impresión térmica física; el ticket de 58/80 mm se revisó por emulación. Los estados de revisión y tabla vacía de Cajas de hoy no tuvieron datos representativos en la vista local. Las pruebas de renderizado complementan esos límites, sin sustituir la validación real.

Última vista local utilizada: `http://localhost:5183/operation/payments`. Evidencias en `%TEMP%/aurastay-staff-cash-qa/`, incluidos `cash-boxes-results.json`, `cash-design-results.json`, `payments-design-results.json` y `supplies-results.json`. Los scripts temporales no forman parte de las pruebas versionadas. Escenarios y capturas detallados en `design-qa.md` y cada entrega. Esta actualización de bitácora no ejecutó otra compilación ni pruebas.

### Pendientes para Claude

La lista vigente sigue en el **apartado 99**. Se verificaron `staydatabase.md` y los modelos actuales antes de reiterar estos puntos de contrato:

1. **`CashCutRow`:** exponer `IsFlagged`, el `DiscrepancyLimit` congelado y los datos de revisión (`ReviewedByUserId`, `ReviewedByName`, `ReviewedAtUtc`, `ReviewNote`). `ops.CashCuts` ya los conserva; el contrato de frontend todavía no los entrega. Permitirá mostrar la señal exacta y retirar preventivamente la explicación después de revisar. Actualmente el servidor ya rechaza explicaciones sobre cortes revisados.
2. **`CashShiftRow`:** si se requiere distinguir el origen personal/hotel del fondo de apertura, entregar su origen histórico. El importe `OpeningFloat` y la configuración actual no acreditan cuál se usó al abrir el turno.

No cambié esos contratos en estas mejoras. En Cajas de hoy se conserva el comportamiento de `CashShiftStore.DayAsync`: incluye todas las cajas abiertas aunque comenzaran en otra fecha. La vista lo explica y mantiene oculto el esperado cuando corresponde.

Para la revisión real de dev, conservar la coordinación del apartado 99: cuentas con PIN, autorizaciones, excepciones y correos; verificar el fondo configurado sin modificar automáticamente un valor de cero. Los demás pendientes de Cuentas, puertas por categoría, correo y hardware continúan donde ya están documentados; esta entrega no los da por resueltos.

### Integración del trabajo local

Revisar `git status` completo, incluidos archivos nuevos. Hay componentes y estilos sin seguimiento que forman parte de la entrega, entre ellos `CashDialog.razor` y su CSS, los CSS de Pagos/Cajas, Insumos, Unidades, Tarifas y Premium, y `PaymentKpiRenderingTests.cs`. El apartado 98 también tiene componentes y pruebas nuevos que deben conservarse. Incluirlos al preparar la integración.

`AppDbContext.cs` contiene cambios locales ajenos a estas mejoras visuales: no atribuirlos a esta entrega ni descartarlos. Conservar los demás cambios previos y de otros autores. Documentación de apoyo: `frontendhandoff.md`, `design-qa.md` y módulos técnicos correspondientes. No se creó commit, push, PR ni despliegue; sigue pendiente la revisión e integración con el usuario.

> **Actualización:** integrado por Claude en la PR #16 (`2202703`, 15 de diciembre de 2026). El cambio de `AppDbContext.cs` eran espacios al final de una línea y se devolvió.

## 125. Datos del corte para Codex y revisión de async y seguridad · Claude · 15 de diciembre de 2026

Rama `feature/cash-cut-review-data`, desde `develop` (`2202703`).

### 125.1 Los dos datos que pidió Codex

- **El corte dice si quedó marcado y si ya lo revisaron.** `CashCutRow` gana `IsFlagged`, el tope congelado (`DiscrepancyLimit`), quién revisó (`ReviewedBy`), su nota y `CanExplain`. La base ya lo guardaba; faltaba sacarlo a la vista. «Explicar la diferencia» ya no aparece en un corte revisado.
- **De dónde salió el fondo.** Columna nueva `ops.CashShifts.FloatSource`, con los valores `personal`, `hotel` o `manual`. Se decide al abrir, comparando el importe con el fondo propio y con el del hotel. Las cajas de antes quedan en `null`, sin adivinar. Migración `CashShiftFloatSource`.

### 125.2 Revisión de async/await: qué se encontró y qué se arregló

1. **Bug real, arreglado: el portal del huésped sacaba al huésped.** El temporizador de 15 s, los avisos del chat y «Enviar» usaban a la vez el mismo contexto de EF del circuito. Si chocaban, EF lanzaba `InvalidOperationException`, el portal la tomaba como sesión caducada y cerraba con «Tu sesión expiró» (o enseñaba el mensaje técnico de EF). Ahora hay un solo turno con la base (`_dbGate`).
2. **El mismo bug en Atención al huésped (recepción), arreglado igual.** El temporizador de 30 s y los avisos del chat no respetaban una acción en curso.
3. **Servicios en segundo plano, endurecidos.** La cola de correo, iCal y el archivado del chat dejaban escapar cualquier `OperationCanceledException`, también un tiempo agotado de HTTP. En .NET eso detiene toda la aplicación. Hoy el código de dentro ya atrapa esos casos, pero ahora el guarda solo deja pasar el apagado.
4. **Pendiente, sin arreglar: el mismo choque en el resto de pantallas.** `AppDbContext` vive mientras dura el circuito, y casi todos los servicios lo comparten. Dos acciones muy seguidas pueden chocar, como cambiar un filtro de Reservas y abrir una reserva antes de que termine la carga. Las consultas tardan milisegundos, así que es raro. El arreglo de raíz es usar `IDbContextFactory` en cada operación, como ya hacen el panel, la campana y Restaurante, y toca casi todos los servicios. Queda para una rama propia.
5. **Menores, anotados:**
   - el menú de la plantilla (`NavMenu`, `MainHeader`, `MainLayout`) usa `async void`, y un error ahí tumba el circuito;
   - `StateService` arranca con `Task.Run` en el constructor;
   - `Debouncer` descarta en silencio un error de la acción.

### 125.3 Revisión de seguridad

Lo revisado, sin hallazgos graves:

- **SQL:** no hay SQL armado a mano.
- **HTML sin escapar** (`MarkupString`): solo en SVG propios (menú y QR), nunca con texto del usuario.
- **Cookie de sesión:** `HttpOnly`, `Secure` y `SameSite=Lax`, más HSTS, HTTPS y antiforgery.
- **Endpoints públicos:**
  - el webhook de Resend verifica la firma en tiempo constante;
  - el iCal exportado exige su token;
  - las fotos de objetos perdidos piden permiso.
- **PIN del portal:** límite por conexión y bloqueo por estancia.
- **Login:** límite de intentos; las redirecciones solo van a rutas locales (`LocalUrl`).
- **Separación entre hoteles:** las consultas con `IgnoreQueryFilters` que se muestrearon filtran por propiedad.

A vigilar:

- **Arreglado:** el webhook de Resend leía el cuerpo entero antes de comprobar el tamaño cuando no llegaba `Content-Length`. Ahora se acota a 256 KB antes de leer y responde 413 si se pasa.
- El límite de intentos del PIN y del login va por IP. Detrás de un proxy sin `UseForwardedHeaders` todos los huéspedes compartirían una IP. Hay que comprobarlo en el hosting de dev.

### 125.4 Pruebas

Suite completa: **2016/2016**. Las comprobaciones de CLAUDE.md salen limpias.

## 126. Una operación, un contexto: regla y migración del chat, los pedidos y los avisos · Claude · 15 de diciembre de 2026

Rama `feature/db-context-per-operation`, que sale de `feature/cash-cut-review-data` (PR #17): la #17 se fusiona antes.

### 126.1 Qué se decidió

Lo pendiente del 125.2 punto 4 se resuelve de raíz y por módulos. La regla queda escrita en `CLAUDE.md` («Async y la base de datos: una operación, un contexto») con su comprobación por grep: cada método de un servicio abre su contexto con `IDbContextFactory<AppDbContext>`. Nada de `async void`, `.Wait()`, `.GetAwaiter().GetResult()` ni `.Result` sobre una tarea sin terminar. Los `BackgroundService` atrapan con `when (!stoppingToken.IsCancellationRequested)`.

Las excepciones del grep están contadas:

- la plantilla del menú (`NavMenu`, `MainHeader`, `MainLayout`, `Switcher` y `StateService`);
- los comandos de consola de `Program.cs`, que corren antes de levantar el servidor.

El `.Result` de `PrincipalAccessor` es seguro porque solo se lee con `IsCompletedSuccessfully`.

### 126.2 Qué se migró

- **Chat:** `SqlChatMessageStore`, `GuestCareChatService`, `GuestPortalService` y `GuestCareAlertService`.
- **Pedidos:** `GuestOrderStore`. Cada operación abre su contexto y se lo pasa a sus ayudantes, así que el cargo al folio sigue siendo una sola unidad.
- **Avisos:** en `NotificationCenterService`, la emisión (`PublishAsync`, `GetRulesAsync(propertyId)`) usa la fábrica y `DeliverAsync` recibe el contexto. Las pantallas de configuración del centro siguen con el del circuito.
- **Correo:** `StaffAlertMailer` y `EmailOutbox`. La bandeja ya solo guarda su propio correo.
- **Pruebas:** `SqlContextFactory` es la fábrica de las pruebas de SQL, con interceptores opcionales.

Los `_dbGate` de `GuestPortal` y `GuestCare` se quedan como defensa extra.

### 126.3 Pendiente

- Migrar el resto de módulos cuando se toquen: Reservas, Pagos y caja, Huéspedes, Inventario, Configuración y las pantallas del centro de notificaciones. El estado está en `docs/technical/common/persistence.md`.
- Reescribir los `async void` del menú de la plantilla cuando se toque el menú.
- Comprobar `UseForwardedHeaders` en el hosting de dev (125.3).

### 126.4 Pruebas

Suite completa: **2016/2016**.

## 127. Pendientes del 126: el resto de módulos, la plantilla, el Debouncer y la IP detrás del proxy · Claude · 15 de diciembre de 2026

Misma rama (`feature/db-context-per-operation`, PR #18).

### 127.1 Un contexto por operación en todos los módulos

- **Con fábrica:** todos los servicios que usa una pantalla. Son Reservas, Pagos y caja, Unidades, Tarifas, Cupones, Extras, Reportes, Insumos y conteos, Equipaje y objetos perdidos, Eventos, Dispositivos, iCal, el padrón de reservas, el correo de la propiedad, la tarjeta del personal y el resto del centro de notificaciones.
- **Se quedan con el contexto del circuito, a propósito:** `StaffAccessService` y `PasswordLinkService`. Usan `UserManager`, que va atado a ese contexto.
- **Antes de cambiar cada servicio se comprobó:**
  - que ninguno guarda entidades entre llamadas;
  - que ninguno comparte cambios sin guardar con otro servicio;
  - que los métodos públicos que se llaman entre sí devuelven modelos y no entidades.
- **Reportes:** sobraba el semáforo de `ReportingService`. Lo que hacía de paso, que el último filtro fuera el último en pintarse, lo cuida ahora `Reports.razor` numerando sus cargas.

### 127.2 Sin `async void`

- **La plantilla:** `NavMenu`, `MainHeader`, `MainLayout`, `Switcher` y `StateService` ya no tienen ninguno.
  - Los de clic pasan a `async Task`.
  - Los suscritos a eventos delegan en `SafeAsync`, que registra el error en lugar de tumbar el circuito.
  - `NavMenu` se desuscribe al cerrarse.
- **`StateService`:** su carga inicial ya no va en `Task.Run`, así que corre en el circuito que lo creó.
- **La comprobación de `CLAUDE.md`:** solo exceptúa `Program.cs`.

### 127.3 `Debouncer.OnError`

El error de la acción se perdía en una tarea descartada. Ahora va a `OnError`, y `TextField` lo entrega a Blazor con `DispatchExceptionAsync`.

### 127.4 La IP detrás del proxy

Dev y UAT escuchan solo en `localhost` (`DEV_URLS`), así que todas las peticiones llegaban desde `127.0.0.1`. Los límites de intentos del login y del PIN trataban a todos como una sola persona. Se añade `UseForwardedHeaders` (`XForwardedFor`, `XForwardedProto`), que solo se fía de loopback.

**Falta comprobarlo en el servidor de dev:** que el proxy mande `X-Forwarded-For`.

### 127.5 Pruebas

- Suite completa: **2017/2017**.
- Prueba nueva: `An_error_in_the_action_reaches_the_error_handler`.
- Las tres comprobaciones de `CLAUDE.md` salen limpias.
- El menú no se probó en el navegador.

## 128. La carga vieja ya no pisa a la nueva, y un error se queda en su sección · Claude · 15 de diciembre de 2026

Rama `feature/ui-resilience`, que sale de `feature/db-context-per-operation` (PR #18). La #17 y la #18 se fusionan antes.

### 128.1 `LatestLoad`

Con un contexto por operación, dos cargas de la misma pantalla ya no chocan con un error: corren las dos, y la vieja podía terminar después y pintar un filtro anterior.

- `Common/Ui/LatestLoad` numera las cargas y solo deja asignar a la última. El error de una carga que ya nadie espera se descarta.
- Lo usan Reservas, Disponibilidad, Cupones, Bloqueos, Tarifas, Reportes, Equipaje y Reservas de mesa.
- Reportes deja su contador propio y usa la pieza común.
- Unidades y Extras no lo necesitan: filtran en memoria.
- Agenda, Leads, iCal, Pagos y Menús filtran en memoria sin volver a la base.
- La regla queda en `CLAUDE.md`.

### 128.2 `SectionErrorBoundary`

- **Qué hace:** `@Body` del panel va dentro de un límite de errores. Un error sin atrapar en una página ya no tumba la pestaña. Se queda en la sección con «Esta sección tuvo un problema» y «Reintentar», y el menú y la cabecera siguen funcionando.
- **Diseño:** el aviso copia el de «No tienes acceso a esta sección». El detalle de la excepción solo se ve con el entorno `Development`.
- **Al navegar** el aviso se limpia.
- **Pendiente:** el portal del huésped. Necesita un diseño propio, porque sus estilos son CSS acotado a `GuestPortal`.

### 128.3 Pruebas

- Suite completa: **2024/2024**.
- Pruebas nuevas:
  - `LatestLoadTests`: la carga vieja no pisa, solo la última informa su error, y el ticket caduca;
  - `SectionErrorBoundaryTests`: aviso y log, el detalle solo en `Development`, y una página sana se pinta intacta.
- No se probó en el navegador.

## 129. La regla se vigila sola: pruebas de arquitectura y de concurrencia, y una suscripción muerta del menú · Claude · 16 de diciembre de 2026

Rama `feature/db-context-guards`, que sale de `feature/ui-resilience` (PR #19). Antes se fusionan #17, #18 y #19.

### 129.1 Regla automática

`DbContextPerOperationTests` falla si un servicio recibe `AppDbContext` en el constructor o un componente lo inyecta.

- Las excepciones están contadas, con su motivo: `StaffAccessService`, `PasswordLinkService`, `EmailDispatcher` y `EmailEventHandler`.
- Otra prueba falla si una excepción ya no hace falta.
- Corre en CI con la suite, sin depender del grep.

### 129.2 Concurrencia por módulo

`SameServiceConcurrencySqlTests` lanza lecturas a la vez sobre una misma instancia de Reservas, Caja, Cupones, Extras, Tarifas, Equipaje y Dispositivos.

Se comprobó que atrapan una vuelta atrás: con un único contexto compartido, las cinco fallan con «A second operation was started on this context instance».

### 129.3 Menú

- Se quita la segunda suscripción a `LocationChanged`. Comparaba la URL absoluta con rutas relativas y nunca encontraba nada.
- `checkHoriMenu` ya no espera 500 ms fijos: espera dos cuadros de pintado (`interop.nextFrame`).
- Abrir un submenú ya no hace seis llamadas al navegador: hace una (`interop.menuState`).
- `Switcher` no está montado en ninguna página, así que no había nada que probar.

### 129.4 Aviso de error del portal del huésped

`GuestErrorBoundary` rodea `@Body` en `GuestLayout`, así que cubre el portal y la carta pública.

- Dice «Algo no cargó bien» y ofrece «Volver a intentar», con la paleta del portal.
- Avisa al huésped de que su estancia y sus pedidos no se ven afectados.
- Se hizo sin maqueta previa porque el usuario pidió cerrar todos los pendientes. Sigue el diseño del aviso del panel, ya aprobado, con los colores del portal.

### 129.5 Avisos de EF al arrancar y al recorrer el panel

- **Orden antes de `Take`:** `ImageBackfillService` (logos y fotos) y `GuestPortalService.ResolveAsync`.
- **`AsSplitQuery`** en las tres consultas de `UnitService` que cargan fotos y amenidades juntas.
- Tras recorrer las 40 pantallas del panel y el portal, el log queda sin errores y sin avisos de EF.

### 129.6 El proxy de dev

**No hay proxy.** `AuraStay-DEV` y `AuraStay-UAT` escuchan solo en `localhost`, y en la máquina no corre nada que los publique. La IP `127.0.0.1` es la real y no hay nada que comprobar. Se corrigió `program.md`, que daba por hecho un proxy.

### 129.7 Datos locales

Dos secretos de webhook de n8n en la base local se cifraron con otras claves y no se pueden leer. El código ya lo trata: avisa y no envía. Se arregla generando otro secreto desde Configuración › Notificaciones; no es un cambio de código.

### 129.8 Pruebas

- **Suite completa: 2033/2033.** Hay nueve pruebas nuevas, entre ellas la del aviso del portal.
- Las comprobaciones de `CLAUDE.md` salen limpias.
- **En el navegador:** el aviso del panel y el del portal, los filtros rápidos de Reservas, Reportes y Disponibilidad, el menú, el tema, la caja y las 40 pantallas del panel. Sin errores en la consola ni en el log.

### 129.9 Cierre de la sesión

**Fusionado a develop**, con squash y en orden, rebasando cada rama sobre develop después de la fusión anterior:

| PR | Qué | Commit en develop |
|---|---|---|
| #17 | Datos del corte para Codex y revisión de async y seguridad | `d7f63a7` |
| #18 | Una operación, un contexto en todos los módulos, sin `async void` y la IP detrás del proxy | `6dbf747` |
| #19 | `LatestLoad` en las pantallas con filtros y `SectionErrorBoundary` | `2579a8d` |
| #20 | Pruebas de arquitectura y de concurrencia, aviso del portal, menú y log de EF limpio | `9e45a4f` |

- **Desplegado a dev** como `0.2.0-dev.104`, con el CI en verde. UAT no se tocó.
- **Base local:** se aplicó la migración `CashShiftFloatSource`. No queda ninguna pendiente.

**Una lección del rebase en cadena:** después de rebasar y forzar una rama, la siguiente se rebasa con `--onto origin/develop <commit viejo de la anterior>`, no con la rama remota ya reescrita. Con la rama reescrita, Git intenta volver a aplicar los commits viejos. Se abortó sin subir nada y se repitió con el commit original (`a44fdb5` para #19 y `683f106` para #20).

**Para la próxima sesión:**

- **Los dos secretos de webhook de n8n en la base local**, «Producción · WhatsApp Concierge & Limpieza» y «Respaldo · Alertas Críticas». El usuario decidió dejarlos de momento. Cuando se generen de nuevo, hay que poner el secreto nuevo en n8n.
- **El aviso del portal del huésped** se hizo sin maqueta previa. Si el usuario quiere otro diseño, se ajusta en `GuestErrorBoundary.razor.css`.
- **Fuera de eso, no quedan pendientes de esta línea de trabajo.**

## 130. Consulta de cajas del mes y datos de revisión del corte · Codex · 16 de diciembre de 2026

Por indicación del usuario, primero se limita «Consultar día» de Cajas de hoy al mes actual: primer día del mes hasta hoy. `CashBoxesToday` pasa `Min` y `Max` al calendario compartido y rechaza fechas anteriores o futuras antes de invocar `OnDayChanged`. Al regresar a la pestaña tras cambiar de mes, `Payments.LoadBoxDayAsync` sustituye la fecha retenida fuera de rango por hoy. No cambia la consulta histórica del servidor.

Después se completa el pendiente de presentación de los contratos de caja: `CashCutReview` muestra en detalle e historial la bandera persistente, el tope congelado del corte y la persona, fecha y nota de revisión. La bandera permanece al revisarse; no se deduce con el tope actual. La caja activa y el detalle muestran el origen del fondo cuando `FloatSourceLabel` existe. Los históricos nulos se conservan y no se altera `Cut.CanExplain`, la captura a ciegas, servicios ni permisos.

**Validación:** 151/151 pruebas de Pagos sin SQL y `AppDatePickerTests`, incluidos siete casos nuevos de calendario, revisión e históricos. Compilación correcta; solo avisos preexistentes NU1902/NU1903 de Identity, sin nueva advertencia de código. Chromium verifica ocho combinaciones (320/390/768/1568 px, claro/oscuro): límites 2026-12-01–2026-12-16, bloqueo de navegación a meses anteriores, selección del primer día y vuelta a Hoy. Sin errores de página ni operaciones de negocio guardadas. Capturas móvil claro y escritorio oscuro inspeccionadas. La cuenta local no tiene cortes representativos para la revisión: esos estados se comprueban mediante renderizado, sin introducir datos en SQL. No se realizaron operaciones reales de dos PIN ni impresión física.

Vista local: `http://localhost:5183/operation/payments`; artefactos en `%TEMP%/aurastay-cash-month-review`, evidencia en `%TEMP%/aurastay-cash-month-evidence`. Rama `develop`; cambios locales sin commit, PR ni despliegue. Permanecen en otro alcance Cuentas, categorías/puertas, propuestas de correo y mejora opcional de Notificaciones.

## 131. Pendientes visuales: Cuentas, puertas, remitente y propuestas de correo · Codex · 16 de diciembre de 2026

El usuario pidió continuar con los pendientes restantes después de la entrega 130.

- **Cuentas:** se conserva la estructura aprobada de `Cuentas.dc.html` y todo el bloque `@code`. CSS aislado con superficies del tema, texto de 14 px, resumen de importes, grupos A/B/C con color y letra, recibo de cuenta pagada con icono y controles nativos. Adaptación a escritorio/tableta/móvil y bloqueo de controles durante la operación. No se agregan monto libre ni operaciones nuevas de cobro.
- **Puertas por categoría:** sección plegable en Unidades, después de los filtros, con Según precio/Estándar/Premium/Suite. Vista previa con `DashboardArt.Door`, sin deducir un estilo cuando el contrato trae `null`. Guarda explícitamente con `UnitService.SetDoorStyleAsync`; el servicio conserva la validación del permiso. Consulta sin botones de guardar y edición bajo `module:units:edit`.
- **Remitente y dominio:** panel en Centro de Marca, con acceso desde su cabecera. `PropertyEmailPanel` y `PropertyEmailEditor` conectan los métodos existentes de `PropertyEmailService`: guardar remitente, conectar/comprobar/quitar dominio. Nombre, respuesta y dirección local; remitente efectivo, estado de verificación, fecha y registros DNS completos. Guardas por permiso, entrada válida y operación en curso; retirada con confirmación. Sin proveedor configurado se prepara el remitente, pero no se conecta ni comprueba un dominio.
- **Notificaciones:** la columna Correo explica el módulo que determina los destinatarios con `StaffEmailRules`. Se retiran los textos obsoletos «sin emisor» y se aclara que la prueba se dirige a la cuenta que la ejecuta. No cambia el reparto ni se disparan avisos para probar.
- **Propuestas de correo:** `docs/design/email/email-preview.html` reúne confirmación, recordatorio e historial con navegación por teclado, claro/oscuro, búsqueda y filtro locales. Son datos de ejemplo fuera del producto; no se encolan correos. Los contratos de reserva e historial todavía faltan y se dejan concretados para Claude en `docs/design/email/README.md`. La activación real de Resend/DNS continúa en la lista del usuario.

**Validación:** compilación correcta; 527/527 pruebas de Restaurante, Unidades, Correo, Notificaciones, permisos, Pagos y calendario, excluyendo `SqlTests`. Incluye 14 casos nuevos de `FrontendSettingsTests`: permisos, ocupación, entradas inválidas, proveedor sin configurar, confirmación de retirada y conservación de puertas automáticas. Solo avisos de dependencias NU1902/NU1903 preexistentes; sin nuevas advertencias de código. La revisión de Cuentas con grupos/cuentas cobradas y de DNS pendiente usa un host temporal en memoria; no hay mesas representativas en el turno local. No se guardan unidades, puertas, configuración de correo ni cobros para probar. Tampoco se conectan dominios, se envían correos o se prueban dispositivos físicos.

Vista real: `http://localhost:5183/hospitality/units` y `/configuration/appearance#property-email`. Compilación en `%TEMP%/aurastay-pending-frontend`, host aislado en `%TEMP%/aurastay-pending-preview` y evidencias en `%TEMP%/aurastay-pending-frontend-qa`. El host no es una ruta del producto. Rama `develop`; cambios locales sin commit, PR ni despliegue. Documentación técnica, desvíos y relevo actualizados.

**Cierre de navegador:** 58 comprobaciones aprobadas: 40 combinaciones de puertas/remitente/Cuentas/DNS y 18 de las propuestas de correo, más validaciones y controles de consulta. `verified.json` registra cero errores de página y `saved: false`. Capturas completas de los componentes complementan las de página. Durante la revisión se corrigieron el ancho del avatar de silla y el espacio de controles de puerta a 320 px; compilación de Web posterior correcta. En otras sesiones del recorrido se observaron errores de AppState al establecer sesión tras comenzar la respuesta y avisos de servicios descartados al navegar/reiniciar: quedan descritos en `design-qa.md` para backend, con causa sin investigar. No se declara limpio todo el log del servidor.

## 132. Sincronización iCal: tarjetas y modal Conectar calendario · Codex · 16 de diciembre de 2026

Por petición del usuario, los cuatro indicadores adoptan el mismo patrón de las vistas anteriores: base pastel uniforme con los tokens compartidos, iconos con color contenido, títulos/captions de 14 px y cifras destacadas. Rejilla de cuatro/dos/una columna. La salud conserva el número de errores y el tono de alerta cuando procede del contrato, sin colorear la superficie completa de la tarjeta. Se mantienen cobertura, bloqueos y tiempo relativo.

`IcalFeedModal` se amplía hasta 1040 px y se organiza en dos grupos: unidad/plataforma y enlace/sincronización. El enlace tiene toda la línea y Probar enlace una acción independiente. Cabecera y secciones con iconos, texto de 14 px, foco visible y botones nativos. En móvil se apilan las secciones, el cuerpo se desplaza y el pie queda visible. El mismo diseño cubre Editar calendario. La barra superior de la página puede envolver sus acciones en móvil.

Los bloques `@code` de `IcalKpiRow`, `IcalFeedModal` e `IcalSync` se compararon contra HEAD y son idénticos. No se cambian los servicios, contratos, reglas de URL, pruebas del enlace, guardado ni permisos. Las protecciones durante comprobación y guardado siguen cubiertas por los casos existentes.

**Validación:** 13/13 pruebas existentes de iCal sin SQL. Compilación final de Web correcta; NU1902 preexistente de Identity y NU1902/NU1903 preexistentes en el proyecto de pruebas. Chromium comprueba 36 combinaciones: tarjetas, alta y edición a 320/390/768/1024/1280/1568 px en claro/oscuro. Sin desbordamientos en los componentes; pie del modal dentro de una altura de 844 px y lectura de 14 px. Selección de unidad/plataforma, captura de URL, habilitación del botón y cancelación comprobadas sin guardar. Se conservan los datos locales (5 conexiones activas, 5/8 unidades, 0 OK, 5 errores, 0 bloqueos). Los fallos previos de las conexiones no se reintentan. Sin errores de página; capturas de antes/después y resultados en `%TEMP%/aurastay-ical-design-qa`. No se pulsa Probar enlace ni se sincroniza o guarda un calendario.

Vista local: `http://localhost:5183/operation/ical-sync`, compilación `%TEMP%/aurastay-ical-design`. CSS aislado nuevo para tarjetas y modal; documentación técnica y `design-qa.md` actualizados. Cambios locales en `develop`, sin commit, PR ni despliegue.

## 133. KPI y Reportes: tarjetas e importes siempre visibles · Codex · 16 de diciembre de 2026

Por petición del usuario se homologan los cuatro KPI y las cuatro tarjetas del resumen financiero con las vistas anteriores: superficie pastel compartida, iconos contenidos, textos de 14 px y cifras destacadas completas. Los KPI mantienen las variaciones y alertas originales, con distribución de cuatro/dos/una columna. La barra superior envuelve sus acciones en móvil.

«Ver importes por semana» deja de ser plegable: ahora es una sección permanentemente visible con encabezado «Importes por semana». El periodo conserva la agrupación existente por día, semana o mes y su tratamiento sin datos. Los bloques `@code` de `Reports`, `ReportKpiRow` y `FinanceTab` son idénticos a HEAD; no se alteran cálculos, consultas, permisos, exportaciones ni contratos.

**Validación:** compilación correcta y 64/64 pruebas de Reporting sin SQL. Avisos NU1902/NU1903 preexistentes de dependencias. Chromium comprueba 36 combinaciones de KPI, tarjetas financieras y desglose a 320/390/768/1024/1280/1568 px en claro/oscuro, sin desbordamientos en los componentes. Cambio a periodo de 90 días y regreso al mes actual, más vuelta desde Ocupación a Finanzas: importes visibles sin `details/summary`. Valores de KPI conservados respecto de la captura previa: $229,622, 55.5 %, $3,147 y 39.1 %. Sin errores de página ni operaciones guardadas. Capturas de escritorio claro, móvil oscuro, resumen e importes abiertas e inspeccionadas.

Vista local: `http://localhost:5183/operation/reporting`; compilación `%TEMP%/aurastay-report-cards` y evidencia `%TEMP%/aurastay-report-cards-qa`. Notas técnicas, QA y relevo actualizados. Cambios locales en `develop`, sin commit, PR ni despliegue.

## 134. Atención al huésped: tarjetas y modales · Codex · 16 de diciembre de 2026

El usuario solicita continuar con Servicios / Atención al huésped. Los cuatro KPI adoptan la superficie pastel compartida, iconos contenidos, texto de 14 px y cifras completas, con distribución de cuatro/dos/una columna. Los mensajes pendientes conservan su señal de advertencia. El tablero de pedidos adopta la misma superficie en sus columnas y mejora la lectura de tarjetas e importes; mantiene las etiquetas de estado.

Los modales de registro, PINs, entrega, detalle, anulación, PIN recién generado y ticket comparten cabecera pastel, cuerpo desplazable y acciones visibles. El registro se amplía hasta 1040 px, con estancia/canal y dos secciones de catálogo y detalle/cobro, apiladas en móvil. La entrega destaca el pedido y su total. La lista de PINs muestra vigencia y acciones bajo cada estancia en móvil. El ticket conserva su sección, tipografía y anchos térmicos; no se imprime para probar.

Solo se modifica presentación. Los bloques `@code` de `GuestCare`, `CareOrderEditor` y `CareDeliveryConfirmation` son idénticos a HEAD. No cambia el componente compartido `HardwareDialog`, los servicios, permisos, emisión de PINs, cobros ni transiciones. Compilación final de Web correcta y 108/108 pruebas de Servicios sin SQL; avisos NU1902/NU1903 preexistentes de dependencias. El host temporal tiene un aviso NU1900 del origen de vulnerabilidades no disponible; compila correctamente.

**Navegador:** 120 combinaciones correctas a 320/390/768/1024/1280/1568 px en claro/oscuro: 48 de KPI/registro/PINs/tablero reales y 72 de entrega/detalle/anulación/PIN emitido/ticket/tablero poblado en memoria. Sin desbordamientos en componentes; pie visible a 844 px. Selección/retirada de asistencia, autorización y método de entrega, motivos obligatorios y ancho térmico de 58 mm comprobados sin confirmar operaciones. Cero errores de página en las dos ejecuciones finales. Capturas de escritorio/móvil y ambos temas inspeccionadas; datos reales de KPI conservados.

Vista local: `http://localhost:5183/services/guest-care`; compilación `%TEMP%/aurastay-guest-care-design`. Evidencia en `%TEMP%/aurastay-guest-care-design-qa`; host temporal `%TEMP%/aurastay-guest-care-preview`, fuera del producto y sin base de datos. Los estados financieros usan ejemplos en memoria porque no hay pedidos en la cuenta local. No se guardan pedidos, entregas, cobros, cancelaciones, anulaciones ni PINs. Notas técnicas y relevo actualizados. Cambios locales en `develop`, sin commit, PR ni despliegue.

## 135. Catálogo de servicios: tarjetas, contenido y modal · Codex · 16 de diciembre de 2026

El usuario pide mejorar las tarjetas, su contenido y el modal. Los tres indicadores y las cabeceras de categoría adoptan la superficie pastel compartida, iconos contenidos y lectura de 14 px, sin degradados. Las tarjetas de servicio muestran el nombre de 16 px, descripción completa con saltos de línea, precio de 26 px y área responsable con etiqueta e icono. Se conservan estado disponible/en pausa, borde discontinuo, switch, búsquedas, paginación y acciones de edición/eliminación.

El modal de alta/edición se amplía hasta 1040 px con Información del servicio y Precio y atención. Ayudas para la descripción visible al huésped, precio cero y disponibilidad; los dos grupos se apilan en móvil y el pie queda visible con cuerpo desplazable. Se conservan todos los `@bind`, atributos de validación, `inert` y bloqueo durante guardado. Los bloques `@code` de `ServiceCatalog` y `ServiceCategoryCard` son idénticos a HEAD; no cambia ningún servicio, contrato, precio ni permiso.

**Pruebas:** 108/108 casos existentes de Servicios sin SQL. Compilación de Web correcta; avisos NU1902/NU1903 preexistentes de dependencias. Chromium completa 72 combinaciones de indicadores, tres categorías, alta y edición a 320/390/768/1024/1280/1568 px en claro/oscuro, sin desbordamientos en componentes y pie dentro de 844 px. Borrador de alta con todos sus campos, cancelación, edición con datos originales, búsqueda vacía/limpieza y tamaño de página comprobados. Después de recargar se conservan nombres, precios e indicadores: 9 activos, 4 con cargo, 5 sin cargo. Cero errores de página en la ejecución final. Capturas de tarjetas y modales en escritorio/móvil y ambos temas inspeccionadas. Evidencia y límites en `design-qa.md`.

Vista local: `http://localhost:5183/services/catalog`; compilación `%TEMP%/aurastay-catalog-design`, evidencia `%TEMP%/aurastay-catalog-design-qa`. No se guardan, activan/desactivan ni eliminan servicios para probar. Notas técnicas y relevo actualizados. Cambios locales en `develop`, sin commit, PR ni despliegue.

## 136. Catálogo: compactar tarjetas por categoría · Codex · 16 de diciembre de 2026

El usuario señala exceso de espacio en las tarjetas de la entrega 135. Se reducen márgenes y padding de cabecera, barra de búsqueda, rejilla y tarjetas. Se elimina la etiqueta repetida «Para el huésped»; el precio pasa a 24 px con su aclaración en línea y el área se presenta como «Atiende: área». Se conservan texto de 14 px, descripción completa, estados y controles. No se usan alturas fijas ni recortes. El bloque `@code` de categoría es idéntico a HEAD y los modales conservan la presentación anterior.

**Validación:** compilación correcta, con NU1902 preexistente. Chromium completa 36 combinaciones de Spa/Asistencia/Mantenimiento a 320/390/768/1024/1280/1568 px en claro/oscuro, sin desbordamientos ni errores de página. Las siete tarjetas visibles miden 285 px de alto a 1568 px. Nombres, precios e indicadores coinciden con la captura previa; no se guardan operaciones. Capturas de escritorio claro y móvil oscuro inspeccionadas. No se repite la suite de negocio para este ajuste visual; la entrega anterior registra 108/108 pruebas.

Vista `http://localhost:5183/services/catalog`; compilación `%TEMP%/aurastay-catalog-design`, evidencia `%TEMP%/aurastay-catalog-design-qa/compact-results.json` y `compact-*`. QA, notas técnicas y relevo actualizados. Cambios locales en `develop`, sin commit, PR ni despliegue.

## 137. Estilo visual vigente del panel: referencia para frontend y backend · Codex · 16 de diciembre de 2026

El usuario solicita corregir el foco verde grueso, igualar el color de las tarjetas a la vista Tarjetas de Unidades y registrar aquí el diseño que se está aplicando. Este apartado prevalece sobre los colores y focos de las iteraciones anteriores cuando difieran.

- **Referencia de campos: Reservas / Nueva reserva.** Usar los estilos compartidos de `.form-control`, `.form-select` y `.form-check-input`. El input enfocado conserva su borde de 1 px y sombra suave del tema; no añadir otro `outline` verde a inputs, selects o textarea. El defecto era un contorno local sólido de 3 px con separación de 3 px superpuesto al foco normal. Se retira de los modales de Catálogo, Atención al huésped e iCal. Los botones conservan su foco visible por teclado.
- **Referencia de tarjetas de contenido: Unidades / Tarjetas (`.uc-card`).** Fondo arena tenue `color-mix(in srgb, #bfa777 10%, var(--custom-white))`, que adapta el mismo tono a claro y oscuro. Se aplica a tarjetas de servicio y cabeceras de categoría del catálogo. Borde con `--tariff-card-border`, radios de .75–.85 rem y sin degradados o sombras decorativas. Los indicadores mantienen `--tariff-card-surface`, como los KPI de Unidades; el color de estado se expresa con etiqueta e icono.
- **Lectura y densidad.** Texto y ayudas de 14 px, nombres de servicio de 16 px y precios de 24 px. Descripciones completas, márgenes breves y tarjetas compactas, sin alturas fijas para ocultar contenido. Iconos contenidos y con color moderado mediante `--tariff-card-icon`. Las cifras conservan su formato y precisión del contrato.
- **Acciones y modales.** Botones nativos del panel, sin variar sus dimensiones por módulo. Modales de servicio hasta 1040 px cuando el formulario lo necesita, secciones claras, cuerpo desplazable y pie visible. Columnas apiladas en móvil; controles y mensajes legibles en claro/oscuro. Mantener validaciones, permisos, estados ocupados, confirmaciones y contratos existentes.

El ajuste actual modifica únicamente CSS y documentación; conserva la densidad de la entrega 136. No cambia cálculos, servicios, datos, permisos ni callbacks. Las reglas de este apartado son la referencia concreta que debe seguir el relevo de backend al ampliar o conectar estas pantallas.

**Validación:** compilación correcta con NU1902 preexistente. Chromium compara los estilos computados contra las referencias reales: 22 comprobaciones correctas, sin errores de página ni datos guardados. Nombre, precio, área y descripción del catálogo coinciden con el foco de Nueva reserva en 390/1568 px y claro/oscuro; también las notas de Atención al huésped y la URL de iCal en ambos temas. Outline de campos de 0 px, borde de 1 px y sombra compartida, sin contorno adicional. El fondo de las siete tarjetas visibles coincide exactamente con `.uc-card` de Unidades en ambos temas. Capturas de foco en escritorio claro/móvil oscuro y tarjetas arena inspeccionadas. No se repite la suite de negocio para este ajuste exclusivo de CSS.

Vista `http://localhost:5183/services/catalog`; compilación `%TEMP%/aurastay-catalog-design`, evidencia `%TEMP%/aurastay-input-style-qa/before.json`, `results.json` y capturas `focus-*`/`cards-*`. Notas técnicas y relevo actualizados. Cambios locales en `develop`, sin commit, PR ni despliegue.

**Aviso para Claude / backend · cierre de Codex:** actualicé [frontendhandoff.md](frontendhandoff.md#cierre-de-sesión-de-frontend--codex--16-de-diciembre-de-2026) con el cierre consolidado de las entregas 130–137: cambios terminados, validaciones, estado local y pendientes de contratos de correo. Leer ese cierre antes de retomar la integración. Para ampliar estas pantallas, conservar el criterio visual de este apartado 137: foco nativo de Reservas, tarjetas arena como Unidades y densidad compacta del catálogo. El trabajo sigue local en `develop`, sin commit, PR ni despliegue; preservar los cambios existentes. Este aviso solo actualiza documentación.

## 138. Catálogo de servicios: color por categoría · Claude · 16 de diciembre de 2026

Al usuario no le gustó la combinación de la entrega 137 en «Servicios por categoría»: todo en arena y los iconos en verde. Las tres categorías se veían iguales y el color no decía nada. Antes de tocar el código se hizo una maqueta con dos opciones ([Catálogo de servicios · color por categoría](https://claude.ai/artifact/RYC8WtQE2iqdc1onhsi8CM), solo la abre el usuario). Eligió la **A**.

- **Cada color dice una sola cosa.** El tono de la categoría la identifica: lila en Spa, agua en Asistencia y durazno en Mantenimiento. Son los pastel aprobados del panel de inicio. Va en la cabecera, el icono, el contador, el botón «Agregar servicio» y el punto de «Atiende».
- **Las tarjetas son blancas** para que se lea el contenido. El nombre y el estado van en la misma fila, y se quita el icono repetido de cada tarjeta.
- **El verde solo dice «Disponible».** «En pausa» va en gris, con el borde punteado y el fondo apagado.
- **Precio** en 22 px y en negro; «Sin cargo» va en gris para no competir.
- **Tema oscuro:** tintas más claras con los mismos tonos.

Para este componente, esto sustituye el arena del apartado 137; lo demás del 137 sigue vigente (el foco de los campos y la densidad). Cambian el CSS aislado y el marcado de presentación de `ServiceCategoryCard`; el bloque `@code` queda igual. El detalle está en `docs/technical/modules/service-catalog.md`.

**Comprobación:** compila sin errores (`-t:Compile`, porque la instancia de Visual Studio tiene el `.exe` tomado). La copia de revisión en `http://localhost:5183` sirve el CSS nuevo, también el del tema oscuro. **No se vio en el navegador**, porque la extensión de Chrome no estaba conectada. Tampoco se corrieron las pruebas de Servicios, porque necesitan detener la app. Cambios locales en `develop`, sin commit.

## 139. Tarjetas iniciales: el tono que ya traían ahora se ve · Claude · 16 de diciembre de 2026

El usuario pidió revisar el estilo de las tarjetas iniciales de Reservas, Tarifas, Insumos, Pagos, Sincronización iCal y KPI y Reportes. El problema era el mismo que en el catálogo (138): cada tarjeta ya trae su tono con significado en `data-tone` (`bg-success`, `bg-warning`, `bg-danger`, `bg-info`, `bg-light`…), pero el CSS lo ignoraba. Todas se pintaban con el mismo fondo teal, y solo cambiaba un poco el icono.

- **Solo estilo, en un solo sitio.** El bloque `.page .tariff-kpi[data-tone]` de `wwwroot/assets/css/aurastay.css` convierte el tono en `--kpi-tone` y `--kpi-ink`, con la paleta pastel aprobada del panel de inicio. Redefine en cada tarjeta las variables que el CSS aislado de cada pantalla ya usaba (`--tariff-card-surface`, `--tariff-card-border`, `--tariff-card-icon`, `--kpi-color`, `--pe-accent`), así que no se tocó ningún `.razor` ni `.razor.css`.
- **Qué cambia:** el fondo, el borde y la línea del pie toman el pastel de su tono. El icono y la etiqueta de arriba («Recepción», «Cobranza»…) toman su tinta. La cifra sigue en el color del texto. `bg-light` es gris neutro y `bg-secondary`, lila. En oscuro, las tintas son más claras.
- **Alcance:** lo hereda toda tarjeta con `tariff-kpi` y `data-tone`. Además de las pedidas, también Unidades, Motor de precios, Cupones, Extras, Bloqueos y Cajas de hoy. Atención al huésped manda el tono sin el prefijo `bg-` y queda en teal, como estaba; el Catálogo no usa `data-tone`.

**Comprobación:** no se vio en el navegador. Es CSS estático: Visual Studio lo sirve al recargar, sin compilar. Cambios locales en `develop`, sin commit.

## 140. Tarjetas de indicadores: un solo componente para todo el panel · Claude · 16 de diciembre de 2026

El usuario pidió una propuesta de diseño general para las tarjetas iniciales: que fueran armoniosas, dieran buena impresión y se leyeran bien. Antes de escribir código se hizo una maqueta ([Tarjetas KPI](https://claude.ai/artifact/M6Mu9Qh942ts4e8yqGYyyF), solo la abre el usuario) y se revisó hasta la v3. Lo que pidió en cada vuelta:

- más aire entre las piezas;
- información útil donde sobraba espacio en blanco;
- tarjetas separadas, nunca pegadas.

Aprobó la v3.

- **Un componente:** `Common/Ui/Kpis/` (`KpiGrid`, `KpiCard`, `KpiModels`). Lo usan las quince filas del panel:
  - Reservas, Reglas de tarifa, Motor de precios, Unidades, Cupones, Extras y Bloqueos;
  - Insumos, Pagos y Cajas de hoy;
  - iCal y KPI y Reportes;
  - Atención al huésped y Catálogo.
- **Lo viejo, fuera:**
  - las `.razor.css` de cada fila de indicadores;
  - las reglas `*-kpi` dentro de Insumos, Atención al huésped, Catálogo y Cajas;
  - el bloque de la entrega 139 en `aurastay.css` y las reglas globales `.service-catalog-kpi`.
  - La 139 queda sustituida.
- **La regla de color:** cada color dice una sola cosa.
  - La tarjeta es blanca, y el tono va en la ficha del icono y en las barras.
  - Solo se tiñe cuando hay algo que resolver (`Attention`).
  - Un cero o un «sin datos» se pinta en gris.
- **Detalle con datos que ya existían, sin backend nuevo:**
  - **Pagos:** cobrado y devuelto, el reparto entre en línea y recepción, y los fallidos y pendientes.
  - **Reportes:** la variación contra el periodo anterior, la ocupación con la meta del 75 %, el RevPAR, y la venta por la web frente a otros canales.
  - **iCal:** la cobertura de unidades, el reparto OK/error y los calendarios por plataforma (la fila recibe ahora `Feeds`).
  - **Insumos:** el gasto en efectivo frente a banco, y el stock bajo frente al agotado.
  - **Atención al huésped:** las unidades con mensajes sin leer, los pedidos recibidos frente a los que están en proceso, y el ticket promedio.
  - **Catálogo:** el precio promedio y el rango, y las cortesías por categoría.
  - **Cajas:** quién tiene la caja abierta, y los faltantes frente a los sobrantes.
  - **Reglas de tarifa, Unidades y Motor de precios:** barras de cobertura y reparto.
- **Se conservan** los textos que comprueba `PaymentKpiRenderingTests`.
- **Reservas sigue con sus cuatro cifras.** El detalle que le falta necesita backend: el desglose de reservas, el saldo por semana y las noches bloqueadas por iCal en los próximos 30 días.

**Comprobación:**

- Compila sin errores con `-t:Compile`.
- Los greps de comentarios, de identificadores en castellano y de `async void` salen limpios.
- **Pasa la suite completa: 2054 pruebas.** Se compiló en una carpeta aparte (`--artifacts-path`) para no chocar con la app levantada en Visual Studio. Sirve para no detenerla.
- Hay una prueba nueva, `KpiCardRenderingTests`, para la separación de signos, la atención, el modo neutral y el recorte de la barra. Pasa.
- **No se vio en el navegador.**
- Cambios locales en `develop`, sin commit.

## 141. Backend del detalle de las tarjetas: Reservas e iCal · Claude · 16 de diciembre de 2026

Con el diseño (140) terminado, el usuario pidió seguir con el backend. Faltaba el dato para dos tarjetas que en la maqueta v3 tenían detalle.

- **Reservas, `BookingKpis.From`.** Es el único cálculo de la tira, y lo comparten el servicio y el doble de pruebas. Agrega:
  - las llegadas de hoy que ya entraron, frente a las que faltan;
  - el reparto de las activas en por llegar, en casa y por confirmar;
  - las pendientes sin anticipo, frente a las que tienen pago parcial;
  - el saldo de los huéspedes en casa, el de los que llegan en 7 días y el de más adelante.
- **Reservas, la base.** `CalculateKpisAsync` cuenta las llegadas de hoy por estado con un solo `GroupBy`, en vez del `CountAsync` de antes. Lo demás sale de la lista que la pantalla ya cargó.
- **iCal, `IcalSyncService.KpisAsync`.** Agrega las noches que las OTAs bloquean en los próximos 30 días y las unidades afectadas. Los bloqueos se recortan a la ventana con el fin exclusivo de toda la base (`IcalKpis.NightsWithin`).
- **Contratos.** Los campos nuevos son propiedades `init`. Los constructores posicionales no cambian, así que ningún uso existente se rompe.
- **Lo que no se hizo y por qué:**
  - la serie diaria de Pagos, para una minigráfica: la v3 no la usa;
  - «el más pedido» del catálogo: el catálogo no guarda pedidos, y se mostró el precio promedio;
  - una meta del tiempo de respuesta: no existe ninguna acordada, y no se inventa.
- **Pruebas nuevas:**
  - `BookingKpisTests`, que comprueba que el desglose cuadra con la cifra grande;
  - `IcalKpisTests`, con la ventana de 30 días;
  - una prueba de SQL en cada módulo, que mide contra la base compartida comparando, sin esperar cifras fijas.
- **Documentación:** `docs/technical/modules/bookings.md` e `ical-sync.md`.

**Comprobación:**

- Pasa la suite completa: 2072 pruebas, en una carpeta aparte para no detener la app de Visual Studio.
- Compila sin errores con `-t:Compile`.
- Los greps de comentarios y de identificadores en castellano salen limpios.
- **No se vio en el navegador.**
- Cambios locales en `develop`, sin commit.

## 142. Tarjetas v3 en Eventos, Restaurante, Equipaje y Configuración · Claude · 16 de diciembre de 2026

El usuario revisó las tarjetas de la 140 y pidió seguir con Eventos, Restaurante, Equipaje y la sección Configuración.

- **Con `KpiGrid` y `KpiCard` ahora están:**
  - Agenda del resort y Solicitudes de eventos;
  - Restaurantes y menús, y Reservas de mesa;
  - Guardaequipaje y Objetos perdidos;
  - Notificaciones, Dispositivos y Usuarios y roles.
- **Fuera de alcance:** Servicio, Propinas, Apariencia y Módulos contratados no tienen fila de indicadores.
- **Detalle con datos que la pantalla ya tenía, sin backend:**
  - **Agenda:** la próxima actividad del día, el día más cargado de la semana, la barra de publicadas y el reparto entre cupo y acceso libre. Recibe `Activities` y `Today`.
  - **Solicitudes:** lo que lleva esperando la más antigua (en rojo si pasa de 24 h), en revisión con o sin responsable, el próximo evento con sus invitados y la próxima boda. Recibe `Inquiries` y `Today`.
  - **Menús:** platillos disponibles frente a agotados.
  - **Mesas:** confirmadas frente a las que faltan por confirmar.
  - **Guardaequipaje:** la barra de tags en uso, y las piezas frágiles frente a los folios con más de 24 h.
  - **Objetos perdidos:** por vencer frente a vencidos, y la barra de recuperación.
  - **Notificaciones:** reglas y webhooks con barra, y entregas frente a fallos.
  - **Dispositivos:** periféricos en línea, y tags en uso frente a disponibles.
  - **Usuarios:** activos con barra, roles protegidos frente a personalizados, y quién entró hoy.
- **Revisado en el navegador.** La copia aparte en `localhost:5183` corrió con el usuario de gerencia de prueba. Salieron tres arreglos:
  - **Iconos:** tres iconos no existen en la fuente que se carga. Se cambiaron por `ti-users`, `ti-chef-hat` y `ti-file-text`.
  - **«Agotados»** se veía verde. La tarjeta pasa a ámbar cuando hay platillos agotados.
  - **Entregas** decía «100% de éxito» sin ningún envío. Ahora dice que no hubo envíos.
- **Queda pendiente.** `ti-users-group`, `ti-tools-kitchen-3`, `ti-file-type-pdf` y `ti-calendar-week` siguen rotos en otros 11 archivos (modales de Menús y Mesas, Motor de precios, panel). Ya estaba así antes de este cambio. Queda apuntado en `docs/technical/common/ui.md`.

**Comprobación:**

- Compila sin errores.
- Los greps salen limpios.
- Pasa la suite completa: 2072 pruebas.
- Cambios locales en `develop`, sin commit.

## 143. Iconos vacíos y propuesta para Servicio del restaurante · Claude · 16 de diciembre de 2026

**Pedido:** «atiende esos iconos pendientes y hazme una propuesta de diseño de la página de servicio restaurante, no me gusta cómo está diseñada actualmente».

- **Iconos.** Se buscó en `.razor` y `.cs` toda clase `ti-` que no exista en `assets/css/icons.css`. Salieron ocho, que ahora usan un icono que sí existe. La tabla de cambios está en `docs/technical/common/ui.md`, sección de iconos.
  - Panel (Comensales, Semana de sala), Motor de precios, los modales de Menús y de Mesas, la carta pública y Propiedades.
  - `StayUnit.AmenityIcons`: «Vista al mar» pasa a `ti-eye` y «Escritorio» a `ti-table`. `StayUnitTests` espera el icono nuevo.
  - «ti-idioma» y «ti-propiedad» eran falsos positivos: texto de `Login.razor`, no clases.
- **Propuesta de Servicio.** Es solo una maqueta: no se ha tocado el código hasta que el usuario elija. Está en claude.ai, «Servicio del restaurante · propuesta», con dos opciones y los datos del sembrado de pruebas:
  - **A · Comanda al centro.** Tres columnas: mesas del turno, comanda y carta.
    - Arriba, una franja con el pulso del turno: mesas sentadas, por mandar, en cocina y alertas de alergia.
    - Cada mesa de la lista dice lo que tiene pendiente.
    - La comanda agrupa los platillos por estado (por mandar, en cocina, servido) y las sillas van en pestañas.
    - La carta dice para qué silla se pide y avisa de su alergia.
  - **B · Mesas arriba, sillas en columnas.** Las mesas del turno son fichas en una fila, y cada silla tiene su propia columna con sus alergias y platillos. La carta va en fichas de dos columnas, con la opción de ocultar lo que choca.
  - Ambas usan lo que ya existe: estados de línea, alergias por silla y de mesa, choques, mandar a cocina, servir lo de cocina e ir a la cuenta. Lo único que haría falta calcular aparte es el pulso del turno de la opción A, que sale de las mesas ya cargadas.

**Comprobación:**

- Compila sin errores.
- Pasa la suite completa: 2072 pruebas.
- Cambios locales en `develop`, sin commit.

### 143.1 Recomendación: la opción A, con dos piezas de la B

El usuario pidió una recomendación. Claude recomienda **A · Comanda al centro**:

- **La lista de mesas no se esconde.** En pleno turno el mesero salta de mesa en mesa. En A la lista está siempre a la izquierda, con lo pendiente de cada una. En B las fichas de arriba caben bien hasta seis mesas; con un turno de quince o veinte se vuelven una segunda fila o un carrusel.
- **Agrupar por estado sigue el trabajo real.** «Por mandar», «En cocina» y «Servido» responden a qué mando y qué sirvo. Es justo lo que hacen los dos botones del pie, «Mandar a cocina» y «Servir lo de cocina».
- **Los grupos grandes caben.** Una columna por silla (B) funciona con dos o cuatro personas. Con una mesa de doce, o con las 40 sillas que ya se probaron (sección «Servicio · propuesta 2» de `design-qa.md`), no cabe. Las pestañas de A sí aguantan.
- **El pulso del turno** sale de las mesas ya cargadas, sin consulta nueva. Es lo primero que mira el encargado.

**De la B se toman dos piezas:**

- la casilla «Ocultar lo que choca con sus alergias» en la carta;
- el botón «+ Alergia» directo en cada silla, en lugar de esconderlo en un `details`.

**Falta:** que el usuario lo apruebe. La URL de la maqueta está en `frontendhandoff.md`, en la entrega de Claude del 16 de diciembre.

### 143.2 Cierre de la sesión

**Fusionado a develop** con squash, en orden:

| PR | Qué | Commit en develop |
|---|---|---|
| #21 | Cierre de la bitácora del 16 de diciembre (129.9) | `a9d70c3` |
| #22 | Tarjetas de indicadores v3, backend del detalle, iconos vacíos, entrega visual de Codex (130 a 137) y bitácora 138 a 143 | `31c4b85` |

- **El choque previsto en la bitácora** se resolvió al rebasar #22 sobre develop: primero la 129.9, después la 130. El CI pasó de nuevo antes de fusionar.
- **Desplegado a dev** como `0.2.0-dev.111`, con el CI en verde. UAT no se tocó.
- **`frontendhandoff.md`** sigue sin subir, a propósito. Su entrega de Claude del 16 de diciembre describe el patrón de tarjetas v3 y las maquetas pendientes.
- **Rama nueva para la próxima sesión:** `feature/restaurant-service-redesign`, desde `31c4b85`.

**Para la próxima sesión:**

- **Servicio del restaurante.** El usuario revisa la maqueta (https://claude.ai/artifact/SBDAyYW7JQG7CqbvqXvbWS). Claude recomendó la A con dos piezas de la B (143.1). Hasta que la apruebe no se escribe código.
- **Agenda del resort:** el tablero de la semana y el modal siguen esperando aprobación (https://claude.ai/artifact/5EpbguJGa1hobwCoQWUWCa).
- **Backend en espera:**
  - los datos de los correos al huésped: confirmación, recordatorio e historial de enviados y rebotados;
  - los errores de AppState y de servicios ya cerrados;
  - la nota de `staydatabase.md`.

## 144. Agenda del resort: modal de actividad · Codex · 17 de diciembre de 2026

El usuario pide mejorar el modal «Nueva actividad». Se amplía a 960 px y se ordena en cuatro secciones: actividad, fecha y horario, participantes y publicación. En escritorio los ajustes quedan a la derecha; en móvil todo se apila. Cabecera y acciones permanecen visibles mientras se desplaza el cuerpo.

- Campos y ayudas legibles con los estilos nativos del panel, bordes discretos y variables compartidas para claro y oscuro.
- Nombre obligatorio y campos opcionales identificados; explicación del texto público, el cupo deshabilitado y la diferencia entre publicar y guardar un borrador.
- Repetición con botones de 44 px, nombre completo para lectores de pantalla y estado seleccionado explícito mediante `aria-pressed="true"`/`"false"`. El día de origen sigue incluido y deshabilitado.
- Se comparte la mejora con «Editar actividad», donde no aparece la repetición. El bloque `@code` es idéntico a HEAD: mismos parámetros, callbacks, valores iniciales y borrador enviado.
- Alcance limitado al modal; la propuesta del tablero semanal no se implementa en esta entrega.

Validación y evidencia: compilación aislada en `%TEMP%/aurastay-activity-modal-checks`; 29/29 pruebas de `AgendaTests`. Los avisos NU1902/NU1903 corresponden a dependencias existentes. Revisión local del componente real con datos en memoria en `http://localhost:5184`, sin consultar ni escribir actividades del hotel. Evidencia visual en `%TEMP%/aurastay-activity-modal-qa`. Cambios locales, sin commit, PR ni despliegue.

**Revisión visual final:** diez combinaciones de 320/390/768/1024/1440 px y claro/oscuro, sin desbordamientos y con el pie visible. Chromium comprueba cupo, borrador/publicación, repetición y envío del formulario a un callback en memoria; además mensaje de error, cancelación, edición y reinicio al crear. Sin errores de página. Capturas de escritorio claro, móvil oscuro y estados del formulario inspeccionadas; resultados en %TEMP%/aurastay-activity-modal-qa/results.json. La prueba no escribe en SQL.

## 145. Solicitudes privadas: modal de solicitud · Codex · 17 de diciembre de 2026

El usuario pide mejorar el modal de Solicitudes privadas después del de Agenda. `InquiryModal.razor` adopta la misma línea visual, con ancho máximo de 1040 px y cuatro secciones: evento, contacto y requerimientos, seguimiento y reserva de fecha. El cuerpo se desplaza y mantiene cabecera y acciones visibles. En móvil se apilan campos y secciones.

- Campos obligatorios identificados según el servidor: título, nombre del cliente y correo. Teléfono y notas siguen siendo opcionales. Controles y botones nativos, ayudas de 14 px y tema claro/oscuro.
- Coordinador y estado agrupados, con el estado que se guardará en el pie de escritorio.
- Ayuda del bloqueo: la fecha de boda se reserva al confirmar; las habitaciones se gestionan aparte. El aviso de coincidencia sigue visible al principio del cuerpo. El umbral de grupo sigue siendo estrictamente mayor que 20.
- Se conserva idéntico el bloque `@code`: parámetros, callbacks, borrador, valores iniciales, búsqueda de coincidencias y guardado. Se aplica a Nueva solicitud y Editar solicitud.

**Validación:** compilación aislada correcta, 47/47 pruebas de `LeadTests` y diez combinaciones de 320/390/768/1024/1440 px en claro/oscuro sin desbordamientos y con el pie visible. Chromium comprueba calendario, grupo 20/21, cambios de tipo y bloqueo, aviso de boda, coordinador, estado, envío del borrador a un callback en memoria, error, cancelación, precarga de edición y reinicio. Sin errores de página ni escrituras SQL. Dependencias con los avisos NU1902/NU1903 existentes.

Vista local del componente real con datos en memoria: `http://localhost:5185`. Evidencia `%TEMP%/aurastay-inquiry-modal-qa/results.json` y capturas; compilación en `%TEMP%/aurastay-activity-modal-checks`. Documentación técnica y relevo actualizados. Se preservan los cambios previos de la sesión. Sin commit, PR ni despliegue.

## 146. Restaurantes y menús: modal de restaurante · Codex · 17 de diciembre de 2026

El usuario aprueba el modal de Solicitudes y pide mejorar «Nuevo restaurante». `VenueModal.razor` y su CSS aislado adoptan la misma línea: hasta 1040 px, cabecera, pestañas y acciones visibles con cuerpo desplazable. Datos generales se organiza en restaurante, servicio/capacidad, estado y carta PDF; las secciones se apilan en móvil.

- Se conservan `TextField` y su saneamiento para nombre y cocina; el nombre se identifica como obligatorio y la cocina como opcional. Capacidad, vestimenta, estado y PDF mantienen sus contratos. El PDF sigue cargándose desde la carta, después de guardar.
- Horarios recibe bloques claros por turno: servicio, días y horas. Botones de días de 44 px con nombres completos y `aria-pressed` explícito; sin `title` nativo. Se mantienen Todos los días, agregar/quitar y los avisos de cierre inválido o días vacíos.
- Se preservan las dos pestañas con `AppTabs` y navegación por teclado, el contador de turnos y la apertura directa en Horarios. En móvil las etiquetas de pestaña pueden partirse.
- El bloque `@code` es idéntico a HEAD: capacidad inicial de 30, activo y cena todos los días, persistencia de campos entre pestañas y salto al horario al recibir un error. El mismo modal sirve para crear y editar. Botón principal «Crear restaurante» o «Guardar cambios», con estado de guardado visible.

**Validación:** compilación aislada correcta y 17/17 pruebas existentes entre `MenuRulesTests` y `RestaurantReadOnlyRenderingTests`. Chromium completa veinte combinaciones (dos pestañas, cinco anchos de 320 a 1440 px, claro/oscuro), sin desbordamientos y con el pie visible. Comprueba flechas en pestañas, estado, capacidad, vestimenta, saneamiento, días, horarios inválidos, salto automático a Horarios, turnos múltiples, estado vacío, edición con PDF, apertura directa en horarios y reinicio del alta. Sin errores de página. Los avisos NU1902/NU1903 corresponden a dependencias existentes.

Vista local del componente real con validación y callback en memoria: `http://localhost:5186`. Evidencia `%TEMP%/aurastay-venue-modal-qa/results.json` y capturas inspeccionadas de escritorio claro y horarios en móvil oscuro; compilación `%TEMP%/aurastay-activity-modal-checks`. Sin consultas o escrituras de prueba SQL. Documentación y relevo actualizados; cambios previos preservados. Sin commit, PR ni despliegue.

### 146.1 Días de atención: iniciales centradas

El usuario pide centrar las iniciales. La regla global `.page .btn` imponía padding de 8 × 22 px y altura mínima con `!important`, desplazando las letras pese al grid local. Se configuran las variables compartidas del botón solo en `.venue-editor-days .btn`, sin padding, con 44 × 44 px y alineación flex en ambos ejes.

Compilación correcta con NU1902 existente. Chromium mide 28 iniciales en 320/1440 px y claro/oscuro, con estados seleccionado y no seleccionado: desplazamiento horizontal máximo 0.008 px y vertical 0.25 px, sin desbordamientos ni errores. Captura móvil oscura inspeccionada. Evidencia `%TEMP%/aurastay-venue-modal-qa/centered-days-results.json` y `centered-days-*`. Ajuste exclusivo de CSS; no se repiten pruebas de negocio. Vista local 5186 actualizada.

## 147. Reservas de mesa: modal de reserva · Codex · 17 de diciembre de 2026

El usuario aprueba el modal de Restaurante y pide mejorar «Nueva reserva de mesa». `TableBookingModal.razor` y su CSS aislado adoptan la misma línea: hasta 1100 px, cuerpo desplazable y acciones visibles. Se organiza en restaurante/horario, contacto del comensal, mesa/estado/cupo y dietas/alergias; se apila en móvil.

- Horarios con hora y lugares restantes, selección accesible explícita y cupo resumido junto a los comensales. Los horarios llenos conservan el bloqueo. Se corrige su contraste en oscuro con fondo neutro y borde punteado.
- Contador con botones de 44 × 44 px e iconos centrados, usando las variables del sistema global de botones. Etiquetas y ayudas de 14 px; botones nativos y colores compartidos.
- Se conserva vínculo con estancia, precarga de contacto, edición sin modificar el alojamiento y conservación del contacto al apagar el vínculo. Campos saneados y fecha nativa originales.
- Dietas con chips accesibles y texto libre; siguen los avisos de falta de cupo y grupos de más de 12. El bloque `@code` es idéntico a HEAD: parámetros, callbacks, validación, horarios, estados y borrador conservados. Sirve para crear y editar.

**Validación:** compilación aislada correcta y 79/79 pruebas entre `TableBookingTests` y `RestaurantReadOnlyRenderingTests`. Chromium recorre diez combinaciones de 320/390/768/1024/1440 px y claro/oscuro, sin desbordamientos y con el pie visible. Comprueba cupo, horarios llenos, cambio de estado para liberar cupo, contador, aviso de grupo, estancias vacías y precargadas, corrección/contacto conservado, restaurante/fecha, día cerrado, dietas/notas, envío del borrador, error, edición y reinicio. Sin errores de página ni SQL de prueba. Capturas de escritorio claro, móvil oscuro y edición inspeccionadas; el horario lleno se recaptura tras corregir el contraste.

Vista local con componente real y callbacks en memoria `http://localhost:5187`; evidencia `%TEMP%/aurastay-table-booking-modal-qa/results.json` y capturas. Compilación `%TEMP%/aurastay-activity-modal-checks`, con avisos existentes NU1902/NU1903 de dependencias. Documentación técnica y relevo actualizados. Se preservan los cambios previos; sin commit, PR ni despliegue.

## 148. Reservas de mesa: calendario del panel y horarios operativos · Codex · 17 de diciembre de 2026

El usuario señala que la fecha todavía usaba el calendario nativo y que los horarios daban poca información. Pide ambos detalles con sus validaciones.

- **Calendario del panel:** `AppDatePicker` sustituye al input date. Formato español, entrada y año protegidos, popup adaptable y días deshabilitados atenuados. Se aplica como criterio inicial hoy en adelante para altas; al editar una reserva histórica se mantiene como mínimo su fecha original. Se preguntó por la captura retroactiva y, sin respuesta durante el trabajo, se continuó con ese criterio comunicado al usuario. `Store.Today` se comparte con el modal. `TableBookingRules.ValidateDate` también se aplica en `SaveAsync`, tomando la fecha original de la fila persistida. Sin máximo arbitrario, columnas ni migración.
- **Operación:** comensales junto a la fecha, antes de horarios, también en móvil. Horarios agrupados por desayuno/comida/cena, ordenados por hora, con contador de opciones que admiten al grupo. Cada opción indica hora, lugares restantes y si cabe la mesa o cuántos lugares faltan. Los insuficientes no seleccionados se deshabilitan; si crece el grupo, la hora elegida se conserva para corregirla y se bloquea el guardado.
- **Consulta segura para operar:** estado de carga que bloquea controles/guardado y oculta el cupo anterior. Ante fallo, mensaje y Reintentar horarios. `LatestLoad` entrega cupo y estancias juntos solo para la última consulta y mientras el modal sigue abierto; cerrar invalida la carga. Una respuesta antigua no pinta sobre la nueva.
- **Validaciones:** fecha, restaurante activo, horario existente, comensales, cupo, nombre y vínculo vigente con estancia antes del callback. Tras rechazo del servidor se vuelve a consultar el cupo conservando el mensaje. Los fallos liberan el estado ocupado. Cancelada y No-show siguen permitiendo liberar cupo; se conserva la comprobación serializable del servidor. No se añade una regla de prohibir correcciones de horarios ya pasados.

**Validación:** compilación correcta y 112/112 entre `TableBookingModalTests`, `TableBookingTests`, `AppDatePickerTests`, `LatestLoadTests` y `RestaurantReadOnlyRenderingTests`; 23 casos nuevos de reglas/componentes. Cubren fechas de alta e históricas, cupo por grupo/estado, falta de horario, petición pendiente/fallida, reintento, rechazo con actualización y estancia no vigente. No se ejecuta la suite SQL; la llamada a validación del guardado se revisa en código.

Chromium completa diez combinaciones de 320/390/768/1024/1440 px y claro/oscuro, sin desbordamientos ni errores de página, con pie visible. Comprueba calendario compartido sin input date nativo, popup opaco sobre el modal y dentro de 320 px, año de solo lectura, pasado deshabilitado, cambio de fecha, cupo/estados, estancias/contacto, notas, edición, reinicio y fallo/reintento. La primera captura inmediata del calendario temporal coincidía con su animación; se corrige el orden de CSS del host para igualar al producto y se recaptura, comprobando opacidad y elemento bajo el cursor. Capturas finales de escritorio y calendario móvil oscuro inspeccionadas.

Vista local actualizada `http://localhost:5187`; evidencia `%TEMP%/aurastay-table-booking-modal-qa/validated-results.json` y `shared-calendar-320.png`. Compilación `%TEMP%/aurastay-activity-modal-checks`, con NU1902/NU1903 existentes. Host con datos en memoria; sin consultas/escrituras de prueba SQL. Documentación y relevo actualizados; cambios previos preservados. Sin commit, PR ni despliegue.

## 149. Equipaje: modal de nuevo resguardo · Codex · 17 de diciembre de 2026

El usuario pide mejorar Nuevo resguardo siguiendo la línea visual aprobada durante la sesión.

- `LuggageModal.razor` y nuevo CSS aislado: modal de hasta 1100 px, cabecera con icono, subtítulo y secciones de huésped, captura y piezas. Ubicación, momento y pulsera en una columna lateral; disposición apilada en móvil. Cuerpo desplazable y acciones siempre visibles.
- Captura con estado del lector, alternativa manual, simulación existente, tipo, descripción y marca de frágil. Contador de piezas, lista adaptable y estado vacío que también explica la entrada manual. Etiquetas y ayudas de 14 px, secciones rotuladas y errores de captura anunciados.
- Se conserva idéntico el bloque `@code` respecto a HEAD: callbacks, borrador, tags, vinculación, valores iniciales y validaciones existentes. Sin cambios de servicio, contrato, permisos ni persistencia.

**Validación:** compilación correcta y 46/46 `LuggageStorageTests`. Chromium revisa 320/390/768/1024/1440 px en claro y oscuro, sin desbordamiento y con pie visible. Recorrido de reserva y precarga, alta manual/Enter, frágil, tag duplicado, simulación, eliminación, guardado vinculado y externo, lector pausado y reinicio. Comprobación adicional en 320 px con cinco piezas, pool agotado y nombre obligatorio. Capturas de escritorio, móvil oscuro y lista móvil inspeccionadas. Callbacks en memoria, sin SQL ni lector físico.

Vista local `http://localhost:5188`; evidencia `%TEMP%/aurastay-luggage-modal-qa/results.json` y capturas. Compilación aislada `%TEMP%/aurastay-activity-modal-checks`, con avisos NU1902/NU1903 existentes. Notas técnicas y relevo actualizados. Se preservan cambios anteriores; sin commit, PR ni despliegue.

## 150. Objetos perdidos: Registrar objeto, calendario y hora · Codex · 17 de diciembre de 2026

El usuario aprueba Nuevo resguardo y pide mejorar Registrar objeto, sustituyendo fecha/hora nativas por controles del panel con validaciones.

- `PropertyEditor.razor` y nuevo CSS aislado: hasta 1100 px, cabecera con icono y explicación, secciones de identificación/fotografía, hallazgo y reserva/contacto; ubicación/plazo/fecha límite en lateral. Adaptación móvil, cuerpo desplazable y acciones visibles en pie externo al formulario, asociado mediante `form`.
- `AppDatePicker` sustituye `datetime-local`, con máximo hoy, fecha localizada y popup del panel. Hora y minutos separados en selectores de 24 horas (00–23 / 00–59), sin selector nativo de hora. Acción Ahora a precisión de minuto. Cambiar una parte conserva las otras; editar conserva minutos como 15:37. El plazo y su fecha límite se actualizan con la fecha/hora del hallazgo.
- `LostPropertyRules.ValidateFoundAt` comparte comprobación entre formulario y Normalize, que ya ejecutaba el servicio al guardar. Rechaza fecha vacía y futuro; conserva la tolerancia previa de un minuto entre relojes y admite días anteriores. No cambia conversión local/UTC, esquema ni contrato HTTP. Se atenúan días deshabilitados solo en el calendario de este editor.
- Validación/saneamiento antes de callback mediante Normalize; no se permite enviar mientras se prepara la foto o se guarda. Bloqueo de doble envío y liberación al rechazar. Se conservan foto opcional (5 MB y formatos), alto valor/caja fuerte, contacto y estancias recientes.
- La revisión Chromium descubre que el select booleano anterior de tipo de lugar no cambiaba a áreas comunes. Se sustituye por valores explícitos unit/common y manejador validado; cambiar lugar limpia el contacto/reserva como antes. Cubierto con prueba nueva y recorrido real.
- `PropertyDialog` admite Header y CssClass opcionales para este diseño. Otros diálogos conservan sus valores predeterminados, cierre animado y Escape.

**Validación:** compilación correcta y 30/30 pruebas entre `PropertyEditorTests`, `LostPropertyRulesTests`, `LostPropertyTests` y `AppDatePickerTests` (10 casos nuevos del editor/reglas). Comprueban calendario sin input nativo, fechas vacías/futuras, tolerancia, preservación de fecha/hora/minutos, valores inválidos, validación previa, doble envío/rechazo/reintento y cambio de lugar/contacto.

Chromium recorre 320/390/768/1024/1440 px en claro y oscuro sin desbordamientos y con pie visible. Comprueba popup opaco dentro de 320 px, futuro deshabilitado y año protegido, Ahora, edición a minuto exacto, plazo/fecha límite, caja fuerte, vínculo/contacto, área común, fotografía inválida/válida/eliminación y reintento tras rechazo. Capturas de escritorio, calendario móvil oscuro y fecha/hora inspeccionadas. Callbacks en memoria; sin SQL ni escrituras de fotos reales. La primera ejecución detecta el fallo del selector de lugar; tras corregir se repite completa con éxito.

Vista local `http://localhost:5190`; evidencia `%TEMP%/aurastay-property-modal-qa/results.json` y capturas. Compilación aislada `%TEMP%/aurastay-activity-modal-checks`; avisos NU1902/NU1903 existentes. Notas técnicas y relevo actualizados. Trabajo previo preservado; sin commit, PR ni despliegue.

## 151. Dispositivos: modal de nuevo periférico · Codex · 17 de diciembre de 2026

El usuario pide mejorar Nuevo dispositivo en el módulo de Dispositivos, siguiendo los modales aprobados.

- `PeripheralEditor.razor` y nuevo CSS aislado: hasta 1040 px, cabecera con icono según tipo y subtítulo; secciones de identificación, conexión y prueba. Estación y equipo activo en lateral. Móvil apilado, cuerpo desplazable y pie visible; Guardar asociado al EditForm mediante `form`.
- Etiquetas y ayudas de 14 px, obligatoriedad/opcionalidad, ejemplos de nombre/modelo y mensajes según USB, red o navegador. IP/puerto en rejilla que se apila en móvil; guía de puertos/red local que ya exige la prueba. Para impresora USB, la ayuda indica impresión local en lugar de lectura por teclado.
- Prueba separada de la captura, con indicación de que no guarda y resultado anunciado. La confirmación manual de falta de respuesta aparece solo para USB/navegador: la prueba de red es automática y el servicio ya ignoraba ese indicador. No se modifican validaciones, combinaciones permitidas ni servicios.
- Bloque `@code` idéntico a HEAD: mismo borrador, callbacks, invalidación de prueba, errores y guardado. `HardwareDialog` añade Header/CssClass opcionales; el resto conserva presentación predeterminada, Busy, animación y Escape.

**Validación:** compilación correcta y 32/32 `HardwareRulesTests` / `HardwareMockTests`. Chromium recorre 30 combinaciones de 320/390/768/1024/1440 px, claro/oscuro y USB/red/navegador, sin desbordamientos y con pie visible. Comprueba campos condicionales, validación de prueba sin nombre, éxito/falta de respuesta local, invalidación por cambios, IP inválida/pública y puerto de prueba no admitido, guardado del borrador, estación/activo, edición, Escape, reinicio y rechazo conservando datos. Capturas de escritorio, móvil y red inspeccionadas. La primera aserción de estado contó también el output del host temporal; se limita al aviso de conexión y se repite con éxito, sin cambio del producto.

Vista local `http://localhost:5191`; evidencia `%TEMP%/aurastay-peripheral-modal-qa/results.json` y capturas. Datos/callbacks de prueba en memoria, sin SQL ni conexión a hardware real. Compilación aislada `%TEMP%/aurastay-activity-modal-checks`, con NU1902/NU1903 existentes. Notas técnicas y relevo actualizados; trabajo anterior preservado. Sin commit, PR ni despliegue.

## 152. Usuarios y roles: Nuevo rol e Invitar usuario · Codex · 17 de diciembre de 2026

El usuario pide, como últimos modales de esta ronda, mejorar Nuevo rol e Invitar usuario.

- `RoleEditor.razor`: cabecera con icono, sección de nombre/descripción, punto de partida de permisos y lateral de color/vista previa. Hasta 960 px. La base seleccionada muestra los módulos con lectura habilitada; empezar en blanco explica que no concede permisos. Se mantiene la copia de permisos guardados mediante BaseRoleId, sin introducir una matriz nueva dentro del modal. Conserva edición y duplicado.
- `MemberEditor.razor`: hasta 1040 px, contacto, PIN opcional y entrega del acceso; lateral de rol/módulos y estado de la cuenta. Resumen dinámico de descripción, módulos y cantidad; caso de rol sin módulos. Invitación por correo con vencimiento de 24 h y aviso de contraseña temporal visible una vez; texto distinto si no se envía correo. Botón de mostrar PIN de 44 px centrado, generación y ocultación conservadas. Protección de cuenta propia/único administrador explicada en texto, manteniendo controles bloqueados.
- `AccessDialog.razor` añade Header/CssClass opcionales. Nuevo CSS aislado compartido, limitado a access-editor: secciones, ayudas de 14 px, adaptación móvil, cuerpo desplazable y pie visible asociado al EditForm mediante form. Otros consumidores conservan título y estilos predeterminados, Escape y animación. Etiquetas de módulos con texto del tema para mejorar contraste en oscuro y fondo distintivo del rol.
- Los bloques `@code` de ambos editores son idénticos a HEAD: mismos parámetros, callbacks, borradores, opciones, valores iniciales, errores y generación de PIN. No cambian servicio, permisos efectivos, invitaciones, credenciales ni validación.

**Validación:** compilación correcta y 57/57 `StaffAccessTests`, `StaffAccessRulesTests` y `AccessExceptionTests`. Chromium revisa veinte combinaciones de 320/390/768/1024/1440 px, claro/oscuro y ambos modales, sin desbordamientos y con pie visible. Recorre base/color y resumen, duplicado, edición conservando permisos, reinicio y rechazo; nombre/correo/teléfono, módulos, rol vacío, PIN/generación/ocultación/tamaño del botón, invitación con/sin correo, activo, protección, edición y rechazo. Una espera inicial del host buscaba texto acentuado dentro de JSON escapado: se corrige la aserción temporal y se repite con éxito. Tras el ajuste CSS de contraste se recaptura y verifica texto de etiquetas y disposición en 320/1440 oscuro. Capturas finales inspeccionadas.

Vista local `http://localhost:5192`, con ambos botones; evidencia `%TEMP%/aurastay-access-modals-qa/results.json` y capturas. Callbacks en memoria, sin SQL, cuentas reales ni envío de correos. Compilación aislada `%TEMP%/aurastay-activity-modal-checks`, con avisos NU1902/NU1903 existentes. Documentación técnica y relevo actualizados. Se preserva el resto de la sesión; sin commit, PR ni despliegue.

## 153. Cierre de sesión: ronda de modales y relevo · Codex · 17 de diciembre de 2026

A petición del usuario, se consolida la bitácora al finalizar las mejoras de esta sesión. Los detalles, decisiones y evidencias están en las entradas 144–152, incluida la corrección de centrado de días en 146.1.

### Entregas terminadas

| Módulo | Modal / ajuste | Referencia |
| --- | --- | --- |
| Agenda del resort | Nueva actividad | 144 |
| Solicitudes privadas | Nueva solicitud | 145 |
| Restaurantes y menús | Nuevo restaurante y centrado de iniciales de días | 146 / 146.1 |
| Reservas de mesa | Nueva reserva, calendario del panel, horarios con cupo y validaciones | 147 / 148 |
| Equipaje | Nuevo resguardo | 149 |
| Objetos perdidos | Registrar objeto, calendario y hora del hallazgo | 150 |
| Dispositivos | Nuevo dispositivo | 151 |
| Usuarios y roles | Nuevo rol e Invitar usuario | 152 |

Se unifica la presentación con cabeceras claras, secciones, ayudas legibles, adaptación móvil, temas claro/oscuro y acciones visibles durante el desplazamiento. Se conservan los botones del sistema; los controles que requieren tamaño propio usan sus variables, como días y mostrar PIN.

Los cambios de comportamiento se concentran en reservas de mesa y hallazgos: calendario compartido, reglas de fecha/hora, control de cupo/cargas/reintentos, protección frente a consultas anteriores y corrección del selector de áreas comunes. Las altas de mesas parten de hoy y las reservas históricas conservan su edición; los hallazgos admiten fechas anteriores y rechazan futuro con la tolerancia previa de un minuto. Los demás rediseños conservan sus bloques de lógica y callbacks, según sus entradas.

### Verificación y evidencia

Compilaciones aisladas correctas y pruebas específicas por módulo. Últimas ejecuciones relevantes: reservas/calendario/cargas 112/112; equipaje 46/46; hallazgos/calendario 30/30; dispositivos 32/32; usuarios/roles/excepciones 57/57. Agenda, solicitudes y restaurantes tienen sus verificaciones en 144–146. Estos conteos corresponden a ejecuciones filtradas, con algunas suites compartidas; no representan una ejecución completa ni un total único de toda la aplicación.

Chromium revisó anchos de 320 a 1440 px y ambos temas, con recorridos de captura, validación, edición, errores y reinicio según cada modal. Capturas inspeccionadas y sin desbordamientos en las combinaciones registradas. Evidencia temporal y vistas de componentes reales con callbacks en memoria documentadas por entrega; último host en http://localhost:5192 para los dos modales de acceso. Las vistas temporales requieren que sus procesos sigan activos.

No se ejecutaron pruebas SQL ni se enviaron invitaciones, crearon cuentas reales o probaron dispositivos físicos. Se mantienen los avisos de dependencias NU1902/NU1903 registrados durante las compilaciones.

### Estado para continuar

Documentación de los ocho módulos y `frontendhandoff.md` actualizados. Los cambios y los archivos nuevos de CSS/pruebas permanecen locales en la rama `feature/restaurant-service-redesign`, sin commit, PR ni despliegue. Se preservó el trabajo anterior del repositorio. No queda trabajo solicitado de esta ronda de modales; la siguiente sesión debe consultar este cierre y las entradas específicas antes de modificar o publicar estos cambios. Publicación y pruebas contra servicios reales quedan fuera de lo solicitado.

## 154. Maquetas aprobadas: Servicio del restaurante y Agenda del resort · Claude · 22 de diciembre de 2026

El usuario revisa las dos maquetas que esperaban desde la 143 y elige:

- **Servicio del restaurante** (`/restaurant/service`): la **opción A · Comanda al centro** de https://claude.ai/artifact/SBDAyYW7JQG7CqbvqXvbWS. Tres columnas (mesas del turno, comanda, carta), franja con el pulso del turno, comanda agrupada por estado y sillas en pestañas. Claude había recomendado sumar dos piezas de la B: «Ocultar lo que choca con sus alergias» y «+ Alergia» en cada silla (143.1).
- **Agenda del resort** (`/events/agenda`): el tablero **«Semana: indicadores y tarjetas»** de https://claude.ai/artifact/5EpbguJGa1hobwCoQWUWCa. El modal de esa misma maqueta ya no aplica: Codex lo rediseñó en la 144.

Con esto ambas pantallas pasan a poder escribirse. Antes de tocar código queda por decidir dónde van los modales de la 144 a 152, que siguen sin commit en `feature/restaurant-service-redesign`.

## 155. Servicio del restaurante: la opción A, construida · Claude · 22 de diciembre de 2026

**Pedido:** el usuario elige la A con las dos piezas de la B, y que los modales vayan a su propia rama.

**Los modales primero.** Corrió la suite completa (2105 pruebas en verde), los cambios de la 144 a la 154 pasaron a `feature/modal-redesign` con su commit y se abrió el PR #23 a develop. `frontendhandoff.md` sigue fuera, como hasta ahora. Para no chocar en la bitácora, `feature/restaurant-service-redesign` se adelantó hasta esa rama: este trabajo va encima del PR #23.

**Lo que cambió en `/restaurant/service`:**

- **Pulso del turno:** cuatro cifras arriba (sentadas, por mandar, en cocina, alergias), con `ShiftPulse.From` sobre las mesas ya cargadas.
- **Mesas del turno:** filas sin ilustración que dicen hora, estado, personas, origen con la cabaña y lo pendiente en fichas. Filtros Todas / Sentadas / Por llegar.
- **Comanda al centro:** pestañas «Toda la mesa» y una por silla; platillos agrupados en por mandar, en cocina y servido, cada uno con su silla y su acción a la vista. Lo de cocina dice cuánto lleva esperando.
- **De la B:** «+ Alergia» en la fila de la silla elegida y la casilla «Ocultar lo que choca con sus alergias», encendida de entrada, con el número de platillos ocultos.
- **Carta:** ficha «Pidiendo: Silla N», búsqueda y filtros de dieta.
- **Backend:** `TablesAsync` ahora cuenta lo servido, los choques sin servir y la hora del platillo más antiguo en cocina, y trae la cabaña. `TableServiceDesk.UtcNow` da la hora.

**Desvíos de la maqueta**, con su porqué en `docs/technical/modules/table-service.md`: no hay filtro «No llegaron» porque esas mesas no llegan a la lista; no se dice «sentada a las…» porque la reserva no guarda esa hora; se usa el nombre del huésped en vez de «Mesa 7».

**Comprobación:**

- Compila. 34/34 entre `ServiceWorkspaceTests` (10), `ServiceTableDirectoryTests` (4), `ShiftPulseTests` (3, nuevo), `TableServiceSqlTests` (con las comprobaciones nuevas del resumen) y `RestaurantReadOnlyRenderingTests`.
- Los greps de `CLAUDE.md` salen limpios.
- Primero se intentó una segunda instancia en el puerto 5199 para no detener la del usuario, y se paró enseguida al notar que también corría el envío de correos; no alcanzó a enviar nada. Los servicios en segundo plano (correo, iCal, imágenes, chat) no tienen interruptor, así que dos instancias contra la misma base no son seguras.

### 155.1 Revisión en el navegador

El usuario detuvo su app y Claude la levantó en el 5153 con el código nuevo. Hoy no había mesas en ningún restaurante, y al ver el estado vacío el usuario dijo que no se parecía a la propuesta. Dos cosas sí eran distintas aun sin datos, y se corrigieron:

- **Los turnos** pasan a un control segmentado gris (`.service-turn`), como en la maqueta, en lugar de los botones verdes del tema.
- **Sin mesa elegida** se conservan las tres columnas: el aviso en el centro y una columna «Carta» que dice cuántos platillos tiene el restaurante.

Con permiso del usuario se sentó en Brasa & Mar una mesa sin reserva, «Prueba de servicio», para 3 personas: silla 2 con alergia a mariscos, un Rib eye (S1), verduras y un aguachile de camarón (S2) mandados a cocina, y una margarita (S3) por mandar. **Esa mesa y su comanda quedaron en la base local**; no se cobró nada.

Con datos, la pantalla coincide con la opción A: pulso con la alerta bordeada, fichas en la lista, pestañas con conteo y alergia, grupos por estado con el aviso del aguachile y el pie con los tres botones. «+ Alergia» y «Ocultar lo que choca» (4 platillos ocultos) funcionaron. El tema oscuro se lee bien.

### 155.2 Ajustes que pidió el usuario

**Pedido:** revisar bien las media queries; los filtros Todas / Sentadas / Por llegar se veían muy ovalados; el foco de «Buscar mesa o huésped» era más marcado que en los demás formularios; y «Sentar sin reserva» dejaba el texto negro después del clic.

- **Filtros** (lista de mesas y dieta de la carta): esquinas de 8 px en lugar de píldora, 36 px de alto, y el número en su propia ficha. El elegido lleva borde y texto verdes, y negritas.
- **Buscadores:** se quitó el contorno de 3 px que se les había puesto al enfocar. Ahora tienen el foco nativo de `form-control`, como el resto del panel. El contorno se queda solo en botones y enlaces.
- **Botones de contorno:** al enfocarse, el tema les ponía fondo verde y la regla de Servicio mantenía el texto oscuro con `!important`. Ahora, enfocado sin pasar el ratón, el botón conserva su contorno; con el ratón encima, al pulsarlo o con `aria-expanded="true"`, se rellena de verde con texto blanco. Aplica a la página y al área de trabajo, incluido «Quitar».
- **Media queries**, revisadas en marcos de 320, 390, 768, 1024 y 1280 px dentro de Chrome (la ventana no se dejaba achicar):
  - el pulso se queda en cuatro columnas hasta 760 px de contenido, baja a dos y debajo de 520 px a una, compacta;
  - debajo de 480 px las pestañas de sillas van en un renglón con desplazamiento horizontal en lugar de una por renglón;
  - el selector compacto dice «Mesa del turno», y el origen es «Externa» / «Hospedada», como en la lista.

### 155.3 Un turno vacío dice las cosas una vez

**Pedido:** con el turno vacío, «No hay mesas en este turno» se repetía en la lista, junto a «Sin mesas para este filtro», y otra vez en el centro.

- **Lista:** sin mesas en el turno no muestra buscador, filtros ni contador, solo la línea «Aquí aparecen las reservas del turno y las mesas que se sienten sin reserva». Si hay mesas pero el filtro no encuentra ninguna, dice «No encontramos una mesa con estos filtros» con «Limpiar filtros», y el contador se esconde.
- **Centro:** el aviso principal, con icono en ficha verde pastel. Sin turno elegido dice «Todavía no hay mesas hoy»; con turno, «No hay mesas en el turno de las HH:mm» y cuántas mesas hay en otros turnos. Ofrece «Ver todo el día», si hay mesas en otros turnos, y «Sentar sin reserva», si el perfil puede editar.
- Prueba nueva en `ServiceTableDirectoryTests`: 35/35 entre las suites de Servicio.

- Sin commit.

## 156. Propinas: reparto en una vista (22 de diciembre de 2026)

**Pedido:** hacer la propuesta de la vista de Propinas. Se armó la maqueta [Propinas · propuesta](https://claude.ai/artifact/GyDd4awzzFFDhEFg8oXeKF) con dos caminos (A, reparto en una vista; B, cierre en tres pasos) y el día sin propinas. **El usuario eligió la A.**

- **Por qué la A:** el encargado reparte una vez por turno; con todo en una vista revisa y registra sin pasos de más.
- **Pulso** de cuatro tarjetas, como Servicio, en lugar del bloque grande de saldo.
- **Día vacío:** un solo aviso con «Ir a Servicio» en lugar de tres estados vacíos con ilustración y animación.
- **Reparto:** control segmentado de método con su explicación; cada persona con cuentas, propina que dejaron, barra de su parte y monto; pie con la ficha de saldo (cuadra, queda o se pasa) y «Registrar reparto · $X».
- **Repartos registrados** a la derecha, en tarjetas con su salida de caja; **la tabla de cuentas** a todo el ancho debajo.
- Se quitó `ChangeDay`, que solo usaba el estado vacío de las cuentas.
- **Comprobado:** 297 pruebas de Propinas y Servicio en verde, con una nueva de la barra y la ficha de saldo; greps de CLAUDE.md limpios. En Chrome se vio el día vacío. En la revisión, los iconos del pulso salían diminutos, porque la regla del texto de la tarjeta también alcanzaba a la ficha del icono, y se corrigió. Para ver el reparto con datos se cargaron en la base local, a pedido del usuario, nueve cuentas cerradas hoy con propina ($880 de terminal y $380 de efectivo; los ids empiezan con `DE000000`), en siete reservas falsas con fecha de ayer para que no salgan en Servicio. Se revisaron los tres métodos y los anchos de 360 y 768 px; a 360 px los métodos se partían en dos renglones y se dejaron en uno.

- Sin commit.

### 156.1 Tarjetas homologadas y espacio al final

**Pedido:** la tabla de cuentas quedaba pegada al borde de la tarjeta que envuelve la página, y las tarjetas de arriba debían ser las mismas que en las demás pantallas. Revisar también Servicio.

- Propinas y Servicio usan ya `KpiCard` y `KpiGrid` (tarjetas v3) en lugar de tarjetas propias; se borraron sus estilos `tips-pulse` y `service-pulse`. La alerta de alergia de Servicio usa el aviso «Revisar» del componente.
- Propinas deja 1.5 rem al final del área de trabajo. Servicio ya tenía su espacio al final.
- Una prueba de Propinas buscaba «$1,200» pegado; la tarjeta pinta el signo aparte y ahora se comprueba la cifra. 323 pruebas de Propinas, Servicio y tarjetas en verde.
- Revisado en Chrome con las cuentas de prueba: Propinas completa hasta «Totales» y Servicio con la mesa de prueba.

### 156.2 Validaciones del reparto de propinas

**Pedido:** agregar validaciones a Propinas.

- **Servidor:** solo se reparte el día de hoy; cada persona tiene que ser usuario activo de la misma propiedad (antes se aceptaba un usuario de otra propiedad o dado de baja); nadie entra con cero.
- **Pantalla:** los montos a mano se validan uno por uno (no es número, negativo, más de dos decimales, pasa del saldo) con el campo en rojo y su aviso, en lugar de volverse cero en silencio. Antes de pulsar se avisa si no hay caja abierta (con enlace a Pagos) o si no alcanza el efectivo; quien está elegido sin monto se anuncia; el pie cuenta solo a quien recibe.
- **Confirmación** antes de registrar, porque la salida de caja no se deshace.
- **Pruebas:** reglas (`Payout` con cero o fracción, `ManualTip` en ocho casos), pantalla (monto marcado, caja cerrada o corta, efectivo suficiente, persona sin monto) y SQL (usuario ajeno y día que no es hoy). 348 entre Propinas, Servicio, tarjetas, reglas y contexto por operación, y 52 de Propinas tras el último ajuste.
- **Comprobado en Chrome** con las cuentas de prueba: el aviso de efectivo insuficiente con la caja real de la sesión, el campo en rojo con 10.555, el aviso de persona sin monto, y la confirmación abierta y cerrada con «Volver». No se registró ningún reparto.

## 157. Agenda del resort: semana con tarjetas (22 de diciembre de 2026)

**Pedido:** la última vista que faltaba, con el artboard aprobado «Semana: indicadores y tarjetas» de la maqueta [Agenda del resort](https://claude.ai/artifact/5EpbguJGa1hobwCoQWUWCa).

- Los indicadores ya eran `KpiCard` v3; no se tocaron.
- **Cuadrante semanal reescrito** (`AgendaWeekBoard` y su `.razor.css` nuevo): barra con navegación, rango, contador y leyenda Publicada / Borrador; hoy resaltado; días pasados atenuados; «+» de icono por día; tarjetas con hora, punto de estado, lugar y ficha de plazas o «Acceso libre»; borradores con borde punteado; «Sin actividades» en el día vacío. Se quitaron los `title` nativos y van en `aria-label`.
- **Vista inicial:** la semanal, con Tabla a un clic. Si la semana de hoy está vacía, se abre la de la actividad más cercana. En la base local todas las actividades son anteriores a hoy, así que abre en la del 30 de noviembre.
- **Pruebas:** dos nuevas en `AgendaWeekBoardTests`; 132 entre Agenda, Eventos y Propinas. Greps de CLAUDE.md limpios. Revisado en Chrome.

- Sin commit.

- **Datos de prueba de Propinas borrados** el 22 de diciembre: 9 cuentas y 7 reservas `DE000000…`; no hubo repartos. Para borrar en `restaurant.TableChecks` con `sqlcmd` hay que pasar `-I`: sin `QUOTED_IDENTIFIER`, SQL Server no puede usar los índices filtrados de las llaves foráneas y falla con el error 8624 («could not produce a query plan»).
- Commit `5db9e96` y PR #24 a develop, encima del PR #23.

**Para la próxima:** fusionar el PR #23 y después el #24.

## 158. Errores de AppState y maqueta de los toasts · Claude · 22 de diciembre de 2026

**Rama:** `feature/toast-notifications`, desde develop con los PR #23 (`e08245e`) y #24 (`9facc9c`) ya fusionados. Para fusionar el #24 hubo que traer develop a la rama: el squash del #23 dejó un conflicto en esta bitácora, y se conservaron las entradas de los dos lados.

### 158.1 Revisión del back

- Suite completa y CI en verde. Se recorrió la app con el log completo (Inicio, Servicio, Propinas, Agenda, Notificaciones y cambio de tema) sin errores.
- **Los secretos de los dos webhooks de n8n** no se pueden descifrar en la máquina local: se cifraron con una clave de Data Protection que ya no está. Es un dato local; la pantalla lo avisa y basta con generar el secreto otra vez.
- **Siguen esperando** los correos al huésped (confirmación, recordatorio, historial), que dependen de la cuenta de Resend.
- El aviso de «servicios descartados» que anotó Codex no apareció; sin verlo no se diagnostica.

### 158.2 Errores de AppState

`SessionService` (de la plantilla) escribía en la sesión aunque la respuesta ya hubiera empezado: con el renderizado en streaming o desde el circuito, eso lanzaba «The session cannot be established after the response has started», y `StateService` lo registraba como «Error initializing AppState». Ahora solo escribe con `Response.HasStarted` en falso, toma la sesión de `ISessionFeature` y lee sin lanzar si falta o está dañada. Tres pruebas nuevas en `SessionServiceTests`; suite 2135/2135. Detalle en `docs/technical/app/services.md`.

### 158.3 Maqueta de los toasts

[Toasts y avisos en vivo](https://claude.ai/artifact/XtTE8wWfAEYEE9nBuWFmZ2), para que el usuario elija:

- **A · Una pila abajo a la derecha:** llegadas, confirmaciones y errores juntos, lo más nuevo arriba; a partir del tercero, «+N más en la campana».
- **B · Llegadas bajo la campana, confirmaciones abajo:** las llegadas se agrupan en un panel «Acaban de llegar» debajo de la campana, y «guardado» o «falló» salen abajo al centro.
- **Móvil y estados:** las dos opciones en el teléfono y en modo oscuro.

Hoy la campana (`HeaderAlerts`) ya suena con los mensajes y pedidos del huésped (`IChatBroadcaster`), pero no enseña nada en pantalla, y cada módulo tiene su propio aviso de guardado (CMS, por ejemplo). Los toasts juntan las dos cosas.

- Sin commit.

### 158.4 Toasts: la opción B, construida

El usuario eligió la **B**.

- **Avisos breves** (`Common/Ui/Toasts`): `ToastService` con ámbito y `ToastHost` en `MainLayout`, abajo al centro. Un éxito dura 4 s; un error se queda hasta cerrarlo. Caben 3, y los errores no los saca un éxito. El tiempo se detiene con el ratón o el foco encima. Quedan por debajo de los modales.
- **Panel «Acaban de llegar»** bajo la campana (`HeaderAlerts` y el nuevo `ArrivalTracker`): lo que entra mientras la pestaña está abierta, venga del chat o del refresco de 60 s, que ahora también suena si trae algo nuevo. Botón según el aviso (Revisar, Ver pedido, Responder, Abrir), cierre con ✕, «Ver en la campana» y «Y N más en la campana». No se va solo.
- **Ya los usan** la Agenda del resort y CMS · Secciones, que dejaron su franja o aviso propio. Se borró `.cms-toast` de `aurastay.css`. Los demás módulos siguen con su `alert` o `TimedNotice`.
- **Pruebas:** `ToastServiceTests` y `ArrivalTrackerTests`, seis nuevas; suite 2141/2141. La prueba de las carpetas con `_Imports.razor` detectó que faltaba el de `Toasts`: sin él, los `@onclick` habrían salido como atributos sueltos.
- **En Chrome:** el aviso de la Agenda al publicar (sale y se va a los 4 s; la actividad quedó como estaba), el panel con dos avisos de prueba insertados en la base local, «Ver en la campana» y el modo oscuro. La primera vez el panel no salió y no se encontró la causa; en las dos pruebas siguientes, ya con un circuito nuevo, salió bien. El ancho de móvil no se pudo ver porque Chrome no deja achicar la ventana. Los avisos de prueba (`DE000000…`) se borraron.

- Sin commit.

### 158.5 Cierre de la sesión: se sigue mañana

**El usuario pidió no hacer commit todavía.** Todo queda sin commit en `feature/toast-notifications` (sale de develop con #23 y #24). Suite 2141/2141 al cerrar.

**Lo que hay sin commit en la rama:**

- Arreglo de AppState: `SessionService` y `SessionServiceTests` (158.2).
- Toasts, opción B: `Common/Ui/Toasts/` (`ToastService`, `ToastHost` y su CSS, `_Imports.razor`), `ArrivalTracker`, `HeaderAlerts` (razor, cs y su `.razor.css` nuevo), `openBell` en `alert-chime.js`, registro en `Program.cs` y `ToastHost` en `MainLayout` (158.4).
- Agenda y CMS · Secciones pasados a `ToastService`; `.cms-toast` borrado de `aurastay.css`.
- Pruebas nuevas: `ToastServiceTests`, `ArrivalTrackerTests`.
- Documentación: `docs/technical/app/services.md`, `app/components.md`, `common/ui.md`, `modules/cms.md`, `modules/event-agenda.md`, y esta bitácora.
- `frontendhandoff.md` sigue modificado y fuera de los commits, como siempre.

**Para mañana, en este orden:**

1. **Revisar el panel «Acaban de llegar» en móvil.** Hoy no se pudo: Chrome no dejó achicar la ventana. Para provocar un aviso sin el portal, insertar una fila en `notify.Notifications` con canal `in_app`, evento `guestcare.message_received` e id `DE000000-…`, esperar el refresco de 60 s y borrarla al terminar. Con `sqlcmd` hay que pasar `-I`.
2. **Averiguar por qué la primera vez el panel no salió** (la campana marcó 2 y el panel quedó vacío). Después, con un circuito nuevo, salió bien dos veces. Sospecha sin confirmar: el circuito de esa pestaña ya había leído los avisos antes de que se insertaran.
3. **Pasar los demás módulos a `ToastService`**: los que tienen su propio `alert` o `TimedNotice` (Login, Reservas, Equipaje, Propinas, Atención al huésped, Contratados, Medios, Complementos, entre otros). Login no tiene `MainLayout`: revisar antes si le toca.
4. **Commit y PR a develop** cuando el usuario lo diga.

**Siguen esperando:** los correos al huésped (cuenta de Resend) y generar de nuevo los secretos de los dos webhooks de n8n en la máquina local.

## 159. Panel de llegadas, campana en el teléfono y toasts en todos los módulos · Claude · 23 de diciembre de 2026

**Rama:** `feature/toast-notifications`. Se siguió la lista de 158.5 en orden.

### 159.1 El panel que salía vacío

La sospecha de 158.5 no cuadraba: según la sesión de ayer, la página se abrió casi un minuto antes de insertar los avisos. Al repetir esas mismas condiciones, el panel salió bien. El síntoma exacto (campana en 2, panel vacío) sí se reproduce **recargando la página justo después de que llegue un aviso**: cada circuito nuevo hacía su primera lectura y daba todo por visto. No se pudo probar que ayer hubiera una reconexión, pero es la única vía encontrada.

`ArrivalTracker` ahora deja pasar en la primera lectura lo que está sin leer y tiene menos de 2 minutos. Comprobado en Chrome y con una prueba nueva.

### 159.2 Móvil: la campana no existía

Por debajo de 576 px el tema ocultaba la campana entera, y con ella el panel: en un teléfono solo se oía el sonido. `HeaderAlerts.razor.css` la vuelve a enseñar y ajusta su menú al ancho. Se revisó a 390 y 320 px, claro y oscuro, con una copia de la página ya pintada dentro de un marco (la app no deja incrustarse, y así debe seguir). Después se comprobó en vivo con la extensión Responsive Viewer, que el usuario activa con su icono y deja ver la app real en varios anchos (393, 430, 480 y 526 px): el panel sale solo, «Ver en la campana» abre el menú y ahí se vio que un toast tapaba «Cancelar» y «Guardar» de un modal. Falta el toque en un teléfono de verdad.

### 159.3 Todos los módulos usan `ToastService`

- Se fueron las franjas y avisos propios de 29 pantallas, `TimedNotice` con sus cuatro pruebas y cuatro clases `*-toast` de `aurastay.css`.
- **Verde o rojo:** verde si la acción se hizo, aunque apague o cancele; rojo si falló o pide atención. Los avisos ámbar y azules ya no existen.
- **Siguen en su sitio:** los errores de formulario, los mensajes dentro de una ventana y Login, que no tiene `MainLayout`.
- **`ToastHost` pasa por encima de los modales** (`z-index` 1090): si no, «PIN copiado» no se leería. En el teléfono sube a 6 rem del borde si hay un modal abierto, para no tapar su pie.
- Un éxito largo dura más, hasta 10 s. Al cerrar el último aviso la pausa se quita sola; antes podía dejar los siguientes en pantalla para siempre.
- Las pantallas cargan sin errores en el log. En vivo solo se probó el aviso de Guardaequipaje (pausar y reanudar el lector). No se abrieron Módulos contratados (el usuario de la prueba no tiene acceso) ni la ficha de una persona. Suite 2140/2140.

Los avisos de prueba `DE000000…` se borraron de la base local.

**Siguen esperando:** los correos al huésped (cuenta de Resend), los secretos de los dos webhooks de n8n en la máquina local y ver la campana en un teléfono real.

## 160. Acciones en tres puntos en tableta y teléfono, y dashboard en modo oscuro · Claude · 23 de diciembre de 2026

**Rama:** `feature/toast-notifications`. Petición del usuario antes de subir el arreglo del toast sobre los modales.

- **Acciones de fila:** `RowActions` las reúne en los tres puntos por debajo de 1200 px, y hasta 1400 px en pantallas táctiles, aunque sea una sola. En escritorio siguen como botones hasta tres.
- **Pasaron al componente** las que estaban escritas a mano: Secciones y Medios del CMS, tablero de solicitudes, tarjetas de restaurantes y de unidades, agenda de mesas, Cajas de hoy, día de Disponibilidad y bandeja de avisos.
- **Se quedan a la vista** los botones de cabecera («Nueva reserva»), los de formularios y ventanas, el «Sí / No» de confirmar y los de la comanda en Servicio, que son el trabajo del mesero.
- **Dashboard oscuro:** los textos tenían colores fijos pensados para fondo claro; en la vista Dirección 526 de 674 no llegaban al contraste mínimo. Ahora son variables con valor oscuro y la banda de ingresos tiene fondo oscuro. El modo claro no cambia.
- Suite 2144/2144. Los anchos se midieron con una copia estática de cada pantalla; falta tocar los menús en una tableta real.

## 161. Vistas sin contenido homologadas · Claude · 23 de diciembre de 2026

**Rama:** `feature/empty-states`, creada sobre `feature/toast-notifications` (PR #25). Maqueta aprobada por el usuario: https://claude.ai/artifact/9zSPMv12YZE4rQpREGdvPQ

- **Un componente, `EmptyState`,** sustituye los vacíos que cada pantalla tenía a su manera. Dice por qué está vacío y qué hacer: crear el primero, limpiar filtros, ver otras fechas, o nada si es buena noticia.
- **18 ilustraciones SVG:** las 16 de la maqueta y dos del CMS (medios y secciones), pedidas después, con versión oscura. Salen siempre que de verdad no hay nada: primera vez, día o periodo vacío y todo al día. El icono queda para filtros, «elige algo» y sin acceso.
- **Ya no se confunden los casos:** antes «no hay nada con estos filtros» salía también en un catálogo nuevo. Unidades, servicios premium, cupones, tarifas, reservas, pagos y restaurantes distinguen además «los que tienes están inactivos» o «hay en otras fechas», con un botón para verlos.
- **Sexta situación, «Aviso»** (gris), que no estaba en la maqueta: para «elige una mesa», «tu caja está cerrada» o «sin acceso».
- **Se quedaron como estaban:** el portal del huésped y la carta pública (diseño propio), «Sin actividades» en cada día de la agenda semanal y las notas de una línea dentro de fichas y horarios.
- **«No se pudo cargar»** existe en el componente, pero ninguna pantalla lo usa todavía: las que fallan muestran el aviso general.
- **Segundo barrido:** se pasaron también la campana de avisos, el tablero de pedidos, Propinas, las pulseras de la estancia, las puertas por categoría y las salidas del corte de caja. También las fichas de cuarto y de mesa del dashboard y los extras de una reserva nueva; `booking-extras-empty.svg`, `cms-media-empty.svg` y `cms-sections-empty.svg` quedan sin uso.
- **El «+» de la ilustración** solo sale junto a un botón que crea algo.
- **Comprobado:** 2160 pruebas. En Chrome, las 18 ilustraciones en claro y oscuro, y sin desbordes a 328 px. Los de «primera vez» no se vieron en su pantalla porque la base local tiene datos.
- **Siguiente:** skeletons para las cargas.

## 162. Skeletons en las cargas · Claude · 23 de diciembre de 2026

**Rama:** `feature/skeleton-loading`, creada sobre `feature/empty-states` (PR #26). Maqueta aprobada por el usuario con el movimiento A, la onda: https://claude.ai/artifact/88Wi9Yhm2Meov4wghw2xTR

- **Un componente, `Skeleton`,** con los `placeholder` del template, sustituye los spinners de página y los «Cargando…» sueltos. Tiene formas de tabla, tarjetas, lista, ficha, formulario, gráficas, calendario, mes, tablero, recuadros y líneas; el dashboard tiene la suya.
- **Los indicadores ya no enseñan un cero falso** mientras cargan: se ven icono y nombre, y la cifra en gris.
- **Ocho pantallas no tenían estado de carga** y podían enseñar un vacío o un cero antes de saberlo: Insumos, Objetos perdidos, Notificaciones, Usuarios y roles, Dispositivos, Atención al huésped, Motor de precios y la ficha de una persona.
- **También mentían al cargar:** Disponibilidad y Reportes ponían «enero 0001». Ahora dicen «Consultando fechas…».
- **Propinas** separa «cargando» de «no se pudo cargar», y es la primera pantalla que usa `EmptyKind.LoadFailed`.
- **Se quedan con su giro** los botones al guardar o subir, y el portal del huésped, que tiene diseño propio.
- **Comprobado:** 2176 pruebas. En Chrome se capturó la carga de 30 pantallas en escritorio, y 18 a ancho de teléfono con copias estáticas, sin desbordes. En local casi todas cargan en menos de 150 ms, así que el gris apenas se ve; el dashboard tarda cerca de 1 s.
- **Sin ver en vivo:** Módulos contratados, la ficha de una persona, la cuenta de una mesa, las pulseras, los cargos de una reserva y un teléfono real.
- **Altura:** donde el contenido es largo (dashboard, Reportes, Notificaciones) la página sigue creciendo al llegar los datos.

## 163. Logotipo nuevo: Techo · Claude · 23 de diciembre de 2026

**Rama:** `feature/new-logo`, creada sobre `feature/skeleton-loading` (PR #27). Al usuario no le gustaba el anterior y eligió B entre tres direcciones: https://claude.ai/artifact/9SLrU38aV8He5GdQPCYEh8

- **La «A» es un techo y el sol va en el lugar de su barra.** Cambian los cinco SVG de `brand-logos`; las rutas son las mismas. Las pantallas de inicio, cierre de sesión y contraseña llevan el símbolo en vez de una luna genérica.
- **Letras en trazos:** Space Grotesk 600, la del panel. La fuente se descargó con permiso del usuario y no está en el repositorio.
- **Comprobado en Chrome:** menú abierto y plegado, en claro y oscuro, y Centro de Marca con su versión en blanco y negro, y el inicio de sesión.
- **Sin comprobar:** el icono en una pestaña con el navegador en oscuro.
- Los negocios con logo propio siguen viendo el suyo.

## 164. Menú según los permisos: la cinta · Claude · 23 de diciembre de 2026

**Rama:** `feature/role-based-menu`, creada sobre `feature/new-logo` (PR #28). Maqueta aprobada por el usuario: https://claude.ai/artifact/SXDDWtx6BEz61CedG4cBwm

- **Cada quien ve solo lo que su perfil permite consultar.** Antes el menú lo enseñaba todo y solo la página negaba el paso. Qué ve cada perfil lo decide el dueño en Usuarios y roles; el cambio se ve al recargar.
- **Pocas opciones en un menú lateral dejaban una tira en blanco,** y por eso el usuario rechazó la primera propuesta. Hasta 20 pantallas, el menú es una cinta estilo Office que llena el ancho; con más de 12 lleva pestañas. Dueño y gerencia siguen con el menú lateral.
- **Más aire en la cinta.** El usuario la probó con Recepción y la vio muy pegada. Se probó con cada grupo en su tarjeta y no gustó: no parecía Office y la sección activa quedaba separada de sus opciones. Quedó la opción A de la página «Estilo Office» de la maqueta: una sola cinta con la pestaña activa unida a ella y los nombres de grupo abajo.
- **La cinta contraída llena el ancho** con icono y nombre corto. Antes dejaba los iconos a la izquierda y el resto en blanco.
- **Servicio (Restaurante) usa toda la pantalla.** Tenía un tope de 1600 px centrado. La lista de mesas y la carta crecen con el monitor, y la carta pasa a dos columnas cuando caben.
- **«Requiere atención» llena el ancho.** Cada nivel reservaba tres casillas aunque tuviera un asunto; en Housekeeping quedaban vacíos dos tercios de la tarjeta.
- **En el teléfono y la tableta vertical,** una barra abajo con las pantallas de uso diario y «Más».
- **Apariencia tiene permiso propio.** Colgaba del de Inventario. La migración `SplitAppearancePermission` copia el nivel que cada perfil y cada excepción tenían, así que nadie pierde acceso.
- **El perfil Limpieza se llama Housekeeping.** El nombre anterior se prestaba a malentendidos. Ve Unidades, lleva Insumos y Objetos perdidos; ya no ve Propiedad, Guardaequipaje ni Apariencia.
- **Un permiso por pantalla en Inventario y Equipaje.** El de Unidades abría también Propiedad e Insumos. Claves nuevas: `properties`, `supplies` y `lost-property`. La migración `SplitInventoryAndLuggagePermissions` conserva lo que tenían los demás perfiles; se probó de ida, vuelta e ida en una copia de la base.
- **La campana sale para todos los perfiles,** cada quien con lo de sus pantallas, y leer un aviso ya no lo marca leído para los demás.
- **Housekeeping recibe tres avisos:** lo que le toca de un pedido (del huésped o de recepción), un insumo que se agota o cae al mínimo, y un objeto perdido registrado.
- **Una mesa reservada ya avisa al equipo del restaurante.** El evento existía y nadie lo disparaba. Siguen sin disparar su aviso las reservas de alojamiento, los pagos, los eventos privados, la unidad lista y el equipaje; y no hay aviso de comanda nueva para Cocina.
- **Ocho perfiles de partida** (`RoleTemplates`). UAT solo tenía Administrador; los recibe con la migración `NotificationReadsAndBaseRoles`, que no toca una propiedad con perfiles propios.
- **«Solo ver» ya impide guardar** en Reservas, Tarifas, Cupones, Servicios premium, iCal, Eventos, Dispositivos, Equipaje, Objetos perdidos, Notificaciones y correo de la propiedad (`EditGuard`). Antes, quien veía también podía guardar. Los botones siguen a la vista y responden con un aviso.
- **Pendiente de decidir:** no existe el estado «por limpiar» de una unidad (solo Activa, Mantenimiento e Inactiva), así que Housekeeping no puede marcarla como lista.
- **Orden al desplegar:** la versión anterior falla en Usuarios y roles si encuentra un permiso que no conoce. No aplicar la migración a una base que siga usando una versión vieja. Desde esta versión un permiso desconocido se ignora.
- **Comprobado:** 2267 pruebas. En Chrome, Meseros no puede crear una reserva ni Recepción apagar una tarifa. La campana de Housekeeping, con un pedido y un insumo agotado reales en una copia de la base. En Chrome, con perfiles de Housekeeping, Cocina, Recepción y Gerencia en una base aparte ya borrada; Cocina también en oscuro. Teléfono y tableta, con copias estáticas a 390, 800 y 1024 px.
- **Sin comprobar:** un teléfono o tableta reales, y la entrega de avisos por correo o n8n. Las tres migraciones de esta sección ya están en la base local, con respaldo previo.
- **Segunda etapa:** datos en vivo y contadores de pendientes en la cinta. Por ahora cada tarjeta lleva una descripción fija.

## 165. Cierre del día: todo en develop · Claude · 23 de diciembre de 2026

**Qué se entregó hoy**

| Entrega | Apartado |
|---|---|
| Panel «Acaban de llegar», campana en el teléfono y toasts en todos los módulos | 159 |
| Acciones en tres puntos en tableta y teléfono, y dashboard legible en modo oscuro | 160 |
| Vistas sin contenido con ilustraciones propias | 161 |
| Skeletons en las cargas | 162 |
| Logotipo Techo, y el buscador general en español | 163 |
| Menú por permisos, Housekeeping, campana por perfil, ocho perfiles de partida y «solo ver» exigido al guardar | 164 |

**Integración**

- Las cinco ramas iban encadenadas, así que el PR #29 ya contenía a las demás. Se integró con squash (`d10e2de`) y se cerraron los PR #25 a #28 sin fusionar.
- La ejecución de develop terminó en verde y dev quedó en `0.2.0-dev.135`; `/login` responde 200. Las pantallas de dev no se recorrieron.
- La copia local está en `develop`, al día con GitHub.

**Base local**

- Tiene aplicadas las tres migraciones del apartado 164. Los roles y permisos quedaron igual que antes de la última.
- Hay dos respaldos en la carpeta `Backup` de SQL Server: `AuraStay_antes_permisos_20261223.bak` y `AuraStay_antes_campana_20261223.bak`.
- Siguen activos cinco usuarios de prueba, `prueba.cocina`, `prueba.limpieza` (Housekeeping), `prueba.meseros`, `prueba.recepcion` y `prueba.gerencia`. Hay que desactivarlos al terminar las pruebas.

**Lo que sigue, propuesto y sin empezar**

1. Avisos de comanda nueva para Cocina y de equipaje para Bell Desk, en una rama nueva desde develop.
2. Los demás avisos que no se disparan: reservas de alojamiento, pagos, eventos privados y unidad lista.

**Por decidir**

- Si se ocultan los botones de editar a quien solo puede ver. Hoy siguen a la vista y responden con un aviso.
- Si registrar un pago desde una reserva debe pedir el permiso de Pagos. Hoy basta con editar Reservas, y eso alcanza a Hostess y Bell Desk.
- Si Recepción debe seguir editando Propiedad y Apariencia, que conserva del permiso anterior.
- Si una mesa necesita un responsable. Hoy el aviso llega a todos los que tienen permiso de Restaurante.
- El estado «por limpiar / limpia» de una unidad.

**Sin comprobar**

- En pantalla: el aviso de mesa reservada, el de objeto perdido y el de un pedido hecho desde el portal.
- En un teléfono o una tableta reales: la campana, los menús de tres puntos y la barra inferior.
- La entrega de avisos por correo y n8n. Los correos al huésped esperan la cuenta de Resend, y faltan por generar de nuevo los secretos de los dos webhooks en la máquina local.

## 166. Menú homologado, «Mi actividad», ficha por actividad e Inicio · Claude · 25 de diciembre de 2026

Rama `feature/activity-ribbon-staff-card`. Sin commit ni PR hasta que el usuario termine de verificar.

**Hecho**

| Qué | Cómo quedó |
|---|---|
| Menú (cinta) | El mismo para todos los perfiles, también el dueño. Empieza plegado, empuja la página en vez de taparla y recuerda si quedó abierto al navegar |
| «Requiere atención» del Inicio | El desplazamiento ya no se queda atrapado cuando hay varios avisos |
| «Mi actividad» | Página nueva: indicadores según el rol, línea de lo registrado (hoy o 7 días), metas y propinas propias, y aviso de corte por explicar |
| Gerencia en «Mi actividad» | Sin caja, cobros ni reservas creadas: ve autorizaciones, cortes revisados y registros |
| Aviso de PIN | Dice a quién acudir según quién lo lee |
| Ficha de cada persona («Ver ficha») | Una sola hoja: la línea de tiempo de un día, con el badge del módulo en cada registro y nuestro calendario para consultar otros días, y los badges de lo que registra, lo que consulta y a lo que no tiene acceso. Sin filtros por tipo, totales, caja, fondo ni PIN (salvo si está bloqueado) |
| Calendario de la ficha | Solo ofrece días desde que se creó la cuenta de la persona hasta hoy; el servidor aplica el mismo límite |
| Módulos que usa cada negocio | Columna «En tu negocio» en «Roles y matriz de permisos», sin pantalla ni migración nuevas. Lo que no se usa desaparece del menú, del Inicio y de las fichas, sin borrar datos ni permisos |
| Datos inventados en las pantallas | Fuera los que quedaban. «Nuevo resguardo» ofrece las reservas reales de hoy (antes, tres nombres escritos en el código) y rechaza una que no exista. Se quitaron los botones «Simular…» de Equipaje y Objetos perdidos, el «Lista · Papel OK» y la prueba de corte que no enviaba nada |
| Sin `Mock` | Borrados los nueve servicios `Mock` que quedaban en las pruebas. Los datos de la base de pruebas están en ficheros `*Seed` y las pruebas usan los servicios reales contra SQL Server, deshaciendo lo que escriben |
| Vistas sin contenido | Fondo blanco (o el de la tarjeta en oscuro). Solo el Inicio conserva los tintes, salvo «Requiere atención» y «Próximos 7 días» de Restaurante |
| Encabezado del Inicio | Una tarjeta con título, vistas y botones; igual en las tres vistas y en los detalles de unidad y mesa |
| Pedidos en el detalle de la unidad | Encabezado fijo, ilustración centrada y «Atención al huésped» como botón centrado |

**Decisiones**

- La ficha no sabe de puestos. Cada lugar de 3 o 4 cabañas se administra a su manera, y eso no se adivina: manda lo que permite el rol y lo que quedó registrado. Vale para cualquier negocio: ninguna pantalla debe dar por hecho que todos llevan caja, restaurante o almacén.
- El Administrador nace una sola vez, al instalar, y crea los demás roles. La cuenta `gerencia@aura-cabanas.test` de la base local tiene ese rol.
- Es gerencia quien tiene en su perfil el permiso crítico de Pagos, o acceso total. No se mira el nombre del rol.
- No se crean bases nuevas ni se borran los datos de la base local: lo que hay se queda.

**Maqueta aprobada y programada**

- La ficha como línea de tiempo: https://claude.ai/artifact/JFvcY5U4B51ajnHzYi7xHz

**Pendiente**

1. **Categorías fijas en el código.** Son listas cerradas (enumerados) que nadie puede cambiar desde la aplicación: platillos (`DishCategory`), servicios (`ServiceCategory`), insumos (`StockCategory`) y objetos perdidos (`LostItemCategory`). Las de unidades ya son una tabla (`core.UnitCategories`). Falta que el usuario diga cuáles quiere administrar.
2. PIN: textos de «Editar usuario», que solo un Administrador maneje el PIN de quien autoriza dinero, y que cambiar un PIN bloqueado pida el permiso de desbloquear. Propuesto, sin aprobar.
3. Autorizar con dos PIN deja parada la operación donde trabaja una sola persona. Propuesto como ajuste de la propiedad.
4. El fondo propio de una persona se quedó sin pantalla al quitar la caja de la ficha. Quien ya tenga uno lo conserva. Falta decidir si se elimina.
5. En Cabaña Coral, una estancia sin llegada registrada sale como «Ocupada».
6. **Paquetes con avisos de seguridad.** Al compilar, NuGet avisa de `Microsoft.Extensions.Identity.Core` 10.0.15 (uno alto y uno moderado) y de `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15 (moderado). Falta actualizarlos.
7. **Llegada antes de tiempo.** La aplicación deja registrar la llegada de una reserva futura: `AUR-2026-0166` (13 de febrero de 2027) está en casa desde el 7 de diciembre. Falta decidir la regla.
8. **Dispositivos «Conectado».** La etiqueta guarda el resultado de la última prueba, aunque sea de hace 24 días. Falta decidir cómo decirlo.
9. **Datos raros de la base local, sin tocar.** Siete reservas siguen «en casa» con la salida ya pasada, y `AUR-2026-0010` (Cabaña Marea, 25 de noviembre a 8 de diciembre) se cruza con `AUR-2026-0011` y `AUR-2026-0167`. No se sabe de dónde viene el cruce; hay que mirarlo por si el alta o el cambio de fechas lo permitió.

**Comprobado**

- 2288 pruebas correctas, y sin resultados los tres grep de `CLAUDE.md`.
- Diseño en capturas con datos de muestra: claro, oscuro y teléfono.
- Recorrido en Chrome con la versión nueva (25 de diciembre, 23:40): más de 30 pantallas cargadas con la base local, sin errores ni imágenes rotas. En 28 se midió el ancho a 1366 px y ninguna se desborda.

**Sin comprobar**

- Los tres arreglos salidos del recorrido (fecha del Inicio, nota de «Mi actividad» y días apagados del calendario) no se han visto en la aplicación: falta reiniciarla.
- El recorrido fue solo de lectura y con la cuenta de Administrador: no se guardó nada ni se entró con otros roles.

**Para continuar**

1. Reiniciar la aplicación, recargar con Ctrl+F5 y ver los tres arreglos del recorrido.
2. El usuario decide dos reglas:
   - Llegada antes de su fecha (pendiente 7). Propuesta: bloquearla hasta el día de llegada.
   - Etiqueta de los dispositivos (pendiente 8). Propuesta: «Última prueba correcta: hace 24 días» en lugar de «Conectado».
3. Averiguar el cruce de reservas de Cabaña Marea (pendiente 9).
4. Entrar con otros roles (Recepción, Cocina, Housekeeping, Meseros) y guardar datos de verdad: un resguardo, un registro que salga en la ficha y un módulo marcado como «no se usa».
5. Actualizar los paquetes de Identity (pendiente 6) y repetir la suite.
6. El usuario dice qué categorías quiere administrar (pendiente 1).
7. Commit y PR a `develop` solo cuando el usuario lo pida. Dejar fuera `frontendhandoff.md`.

## 167. Paquetes de Identity, cruce de Cabaña Marea y pruebas sin orden · Claude · 26 de diciembre de 2026

**Hecho**

- **Paquetes (pendiente 6 del 166).** Identity y EF Core pasan de 10.0.15 a 10.0.16. `dotnet list package --vulnerable --include-transitive` ya no encuentra ninguno.
- **Cruce de Cabaña Marea (pendiente 9).** No era un fallo de la aplicación. En una prueba del portal, el 1 de diciembre, se alargó a mano en la base la salida de `AUR-2026-0010`, del 27 de noviembre al 8 de diciembre, y no se devolvió. Ya está otra vez en el 27 de noviembre.
- **Pruebas que dependían del orden.** Las de caja, pedidos y PIN dejaban estancias de hoy en la base compartida, y según el orden fallaban hasta tres de Disponibilidad y Equipaje. Ahora las cancelan al terminar. Detalle en `docs/technical/testing.md`, `TestStays`.
- **Fallo al azar en la CI.** La siembra de pagos cortaba un GUID v7 a 16 caracteres, casi todos la hora, y dos pagos del mismo milisegundo podían repetir identificador. Ahora usa el GUID completo.
- **Los tres arreglos del recorrido, vistos en Chrome** con la cuenta de Administrador: fecha del Inicio, nota de «Mi actividad» y calendario de la ficha. En el calendario faltaban los días bloqueados de otro mes, que la plantilla pintaba más oscuros; corregido en `aurastay.css`.

**Entorno**

- La actualización de Visual Studio del 25 de diciembre quitó el SDK de .NET 10 de esta máquina, y `global.json` lo exige. Ya está instalado el 10.0.405.

**Por revisar**

- El alta de una reserva comprueba que la unidad esté libre y después guarda. No se ha comprobado qué pasa si dos personas reservan la misma unidad a la vez.

**Para continuar**

1. Decidir la llegada antes de su fecha (pendiente 7 del 166) y la etiqueta de los dispositivos (pendiente 8).
2. Entrar con Recepción, Cocina, Housekeeping y Meseros, y guardar datos de verdad.
3. Decir qué categorías se quieren administrar (pendiente 1 del 166).

## 168. Cinco correcciones del recorrido por perfiles · Claude · 26 de diciembre de 2026

El 26 de diciembre se recorrieron las pantallas con Recepción, Housekeeping, Cocina y Meseros, ya con el PR #30 en `develop` y en dev. Salieron cinco cosas, y el usuario pidió corregirlas.

**Hecho**

- **Equipaje con autor.** El folio guarda quién lo recibe y quién lo entrega, y sale en «Mi actividad» y en la ficha. Migración `LuggageTicketAuthors`: dos columnas opcionales en `ops.LuggageTickets`. Los folios anteriores se quedan sin autor.
- **Reservas para quien solo las ve.** Sin «Nueva reserva», cambios de estado ni registro de pagos, en Reservas, en el detalle que abre Disponibilidad y en el Inicio. El servicio lo sigue exigiendo.
- **Textos.** «Sábado 26 de diciembre» en los cuartos del Inicio; «1 pieza», «1 bulto recibido» y «su tag volvió al pool» en Equipaje.
- **Check-in desde el día de llegada.** Antes de su fecha, el botón sale apagado con el motivo y el servicio lo rechaza.
- **Dispositivos.** «Última prueba correcta: hace 24 días» en lugar de «Conectado». El indicador de arriba decía lo mismo («en línea, ahora») y se cambió también.

El porqué de cada una está en `docs/technical/modules/`: `luggage-storage.md`, `bookings.md`, `dashboard.md`, `devices.md` y `users-and-roles.md`.

**Base local**

- Migración aplicada a `AuraStay`, con respaldo previo comprobado: `AuraStay_antes_equipaje_20261226.bak`, en la carpeta `Backup` de SQL Server.
- `AUR-2026-0166` llega en febrero de 2027 y figura en casa desde el 7 de diciembre. La regla nueva no corrige lo ya guardado.

**Para continuar**

1. Integrar el PR en `develop` cuando el usuario lo diga. El despliegue en dev aplica la migración.
2. Decidir qué hacer con `AUR-2026-0166`.
3. Decir qué categorías se quieren administrar (pendiente 1 del 166).
4. Comprobar si dos personas pueden reservar la misma unidad a la vez (apartado 167).
5. Desactivar las cuentas `prueba.*` al terminar las pruebas.

## 169. Categorías y subcategorías para los cinco catálogos · Claude · 26 de diciembre de 2026

El usuario pidió empezar por la configuración de categorías y subcategorías «e integrarlo bien», y aprobó la maqueta el mismo día.

**Hecho**

- **Configuración › Categorías** (`/configuration/categories`): crear, renombrar, ordenar, elegir color y añadir subcategorías en Unidades, Platillos, Servicios, Insumos y Objetos perdidos.
- **Integrado en todas partes.** Formularios, filtros, reportes, panel de inicio, carta pública, pedidos y portal del huésped usan los mismos nombres, colores y orden. Las listas fijas del código ya no existen.
- **Quitar una en uso** pide antes a dónde pasan sus artículos. Los movimientos y pedidos guardados conservan el nombre que tenían.
- **Permisos por módulo.** Cada perfil ve los catálogos de sus módulos; quien solo consulta no ve controles para cambiar.
- Migración `CatalogCategories`, escrita a mano para no perder datos. Detalle en `docs/technical/modules/categories.md`.

**Comprobado**

- Migración, vuelta atrás y script sobre una copia de `AuraStay`: mismos artículos por categoría antes y después. La copia ya se borró.
- En Chrome, contra la copia, con Recepción y Gerencia: escritorio, ancho de teléfono, tema oscuro, carta pública y portal.
- Suite: 2324 correctas.

**Base local: la migración no está aplicada a `AuraStay`**

El servicio `AuraStay-DEV` usa esa misma base. Migrarla antes de desplegar el código lo dejaría sin funcionar, así que la aplica el despliegue al integrar en `develop`. Respaldo previo comprobado: `AuraStay_antes_categorias_20261226.bak`.

**Sustituido por el apartado 172: `AuraStay_Local` ya no existe.** El desarrollo usó ese día su propia base, `AuraStay_Local`. Al abrir la rama contra `AuraStay` salía «No se pudieron cargar las categorías». `AuraStay_Local` es una copia de `AuraStay` de este día, ya migrada, y la app local apunta a ella con un secreto de usuario (`ConnectionStrings:AuraStay`), que DEV y UAT no leen. Lo que se guarda en local ya no aparece en DEV. Para volver a la base compartida: `dotnet user-secrets remove "ConnectionStrings:AuraStay" --project src/AuraStay.Web`.

**Encontrado y sin corregir (es anterior)**

- **El portal puede rechazar un PIN correcto.** Si en una unidad quedó una estancia vencida sin registrar su salida, `GuestPortalService.SignInAsync` puede tomar esa en lugar de la vigente. Pasa en Suite Amanecer con `AUR-2026-0112` y `AUR-2026-0166`.
- **El script idempotente completo** falla en una migración antigua de etiquetas de equipaje (`IsActive`) si se pasa sobre una base ya migrada. El despliegue usa el bundle y no le afecta.

**Para continuar**

1. PR a `develop` cuando el usuario lo diga.
2. Corregir el acceso al portal cuando hay una estancia vencida sin salida.
3. Decidir qué hacer con `AUR-2026-0166` y con `AUR-2026-0112`, en casa desde noviembre.
4. Comprobar si dos personas pueden reservar la misma unidad a la vez (apartado 167).
5. Desactivar las cuentas `prueba.*` al terminar las pruebas.

## 170. Un solo aviso cuando algo no carga — 26 de diciembre de 2026

Pedido al ver «No se pudieron cargar las categorías»: mejorar esa vista y usarla en todo. Maqueta aprobada: https://claude.ai/artifact/4kaxPDHUVMw3KMF4XzH6PQ.

- **`LoadError`:** dibujo propio, qué no cargó, «Reintentar», «Ir al inicio» y un código que también queda en el log. Si falla otra vez, cambia el texto.
- **Dónde:** el límite de errores de todas las páginas del panel, el portal del huésped, la carta pública y `/Error` (estaba en inglés). Con aviso propio: Inicio, Categorías, Mi actividad, ficha del personal, Apariencia y su correo, Reservas (cargos y tarifas), Disponibilidad, Bloqueos, Cajas de hoy, motor de precios, Metas, Servicio, Cuenta, Propinas, reservas de mesa, catálogo de servicios y la campana.
- **Avisos falsos corregidos:** al fallar, Bloqueos decía «Todo está a la venta», Servicio «Aún no hay restaurantes», el catálogo «Aún no hay categorías» y la campana «Sin avisos».
- **«Volver a conectar» del portal** llevaba al inicio del panel; ahora vuelve al portal.
- **Sin hacer:** «Llamar a recepción», que estaba en la maqueta. No hay dónde guardar un teléfono de la propiedad.

**Comprobado** en Chrome con fallos reales sobre una copia temporal, ya borrada: páginas, Inicio con datos y sin ellos, Metas, cargos de una reserva, campana, carta pública, tema oscuro y recuperación al reintentar.

## 171. Revisión del manejo de excepciones · Claude · 26 de diciembre de 2026

Se revisaron las 273 capturas de error de la aplicación. Los cuatro trabajos en segundo plano ya cumplían la regla.

- **Mensajes técnicos en pantalla:** ante un corte de SQL Server, más de 50 acciones podían enseñar el texto en inglés de EF o cerrar la ventana. Ahora usan `Log.ReportAction`: el motivo si es nuestro, o un código que está en el log.
- **Errores que no se registraban:** cobros, cortes, altas y cancelaciones de reserva, metas, insumos, Apariencia y Atención al huésped avisaban sin dejar rastro. Ahora quedan en el log.
- **Nota privada del personal:** si no cargaba, salía vacía y al guardar se borraba la anterior. Ahora se bloquea hasta poder leerla.
- **Portal del huésped:** un corte de la base cerraba la sesión con «Tu sesión expiró». Ahora conserva la conversación.
- **Reservas de mesa simultáneas:** daban un error técnico por interbloqueo. La prueba nueva falla con el código anterior. El arreglo quedó corto y se completó en el apartado 172.
- **Cotizador:** callaba si no podía comprobar la disponibilidad. Ahora lo dice.
- **Culpas falsas:** nombre repetido, pulsera ocupada, cuenta con registros y reglas de tarifa solo se dicen cuando ese es el motivo.

**Sin comprobar en el navegador:** los avisos nuevos están cubiertos por pruebas.

## 172. Base solo con el Administrador · Claude · 26 de diciembre de 2026

Pedido: que la base de desarrollo parta solo del Administrador, sin gerente, sin copia local y sin respaldo nuevo.

- **PR #32 y #33 integrados** en `develop` y desplegados en DEV (`0.2.0-dev.152`). La migración `CatalogCategories` ya está en `AuraStay`.
- **Cuentas:** se borraron 22 de `AuraStay`. Quedan el Administrador (`gerencia@aura-cabanas.test`) y Sistema, inactiva.
- **Rol Gerencia:** borrado de la base y de `RoleTemplates`, así que una instalación nueva tampoco lo crea. Quien lo necesite lo crea en Usuarios y roles. «Gerencia» sigue como área de Metas del personal, que no da permisos.
- **Datos:** siguen las 177 reservas y los 125 pagos. Perdieron el autor 34 reservas y 81 pagos, y el responsable 3 eventos. Se borraron 3 metas y 1 nota de esas cuentas.
- **Reservas de mesa, completado:** el CI de la PR #34 volvió a dar un interbloqueo, esta vez al leer los lugares ocupados. Ahora se reserva por turnos (`DbLocks`), sin interbloqueos.
- **Una sola base:** se eliminó `AuraStay_Local` y su secreto de usuario; la app local y DEV comparten `AuraStay`.

**Para continuar**

1. Correos de reserva: confirmación, recordatorio (falta decidir la antelación) e historial.
2. Portal: PIN correcto rechazado si quedó una estancia vencida sin salida.
3. Comprobar si dos personas pueden reservar la misma unidad a la vez.
4. Teléfono de la propiedad, para ofrecer «Llamar a recepción».
5. Caja con dos PIN en DEV; antes hay que crear cuentas.

**En espera:** etiquetas en Android y iPhone e impresora de 58 y 80 mm. El equipo aún no se compra.

Las reservas `AUR-…` de la base son datos de ejemplo: no hay nada que decidir sobre `AUR-2026-0166` ni `AUR-2026-0112`, aunque el apartado 169 lo pidiera.

## 173. Sin dobles cobros ni dobles reservas · Claude · 26 de diciembre de 2026

Pedido: revisar la idempotencia de pagos y reservas y las transacciones.

- **Reservas y bloqueos:** comprobaban las noches y luego guardaban, así que una reserva y un bloqueo podían quedarse con las mismas. Ahora pasan por turnos. Las altas simultáneas tampoco fallan ya por pedir el mismo folio.
- **Reintentos:** cada alta, cobro y reembolso lleva su identificador. Repetirlo tras un corte devuelve lo ya guardado; si solo faltó el anticipo, solo se cobra el anticipo.
- **Cobros y reembolsos:** el movimiento y el saldo se guardan juntos. El detalle de la reserva ya no deja cobrar más que el saldo.
- **Reembolso completo:** restaba dos veces y dejaba el pagado en negativo. Corregido en el código, y `AUR-2026-0164` puesta en $0 en `AuraStay`; no queda ninguna reserva con pagado negativo.
- **Caja:** un cobro en efectivo ya no entra en una caja que se cierra en ese momento.
- **Restaurante:** cuentas y propinas también van por turnos.
- **Portal del huésped:** una estancia vencida sin salida ya no impide entrar con el PIN correcto.

**Comprobado:** 6 de las 8 pruebas iniciales fallaban con el código anterior. Sin migración. **Sin comprobar en el navegador.**

**Para continuar**

1. **Nomenclatura de reservas por negocio:** `AUR` está fijo en `BookingMapping.CodePrefix`; falta que cada cliente ponga la suya. Lleva pantalla (maqueta primero) y migración. En la misma migración, impedir en la base importes negativos.
2. Correos de reserva: confirmación, recordatorio (falta decidir la antelación) e historial.
3. Teléfono de la propiedad, para ofrecer «Llamar a recepción».
4. Caja con dos PIN en DEV; antes hay que crear cuentas.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 174. Nomenclatura de reservas por negocio · Claude · 26 de diciembre de 2026

Pedido: que cada negocio ponga las letras de sus códigos de reserva, sin una vista nueva. Maqueta aprobada el mismo día.

- **Dónde:** Propiedad › Identidad, bloque «Código de reserva»: letras (2 a 5), «Generar» y numeración con año o sin año. La vista previa enseña el siguiente código.
- **Reservas existentes:** conservan su código. `AuraStay` sigue con `AUR` y con año hasta que se cambie.
- **Letras ocupadas:** no se admiten las que ya usa el sistema (`EQ`, `OP`, `SRV`, `CHK`, `CNT`, `TAG`).
- **Buscadores:** Inicio, Equipaje, Alertas y Reservas de mesa muestran las letras del negocio. Los ejemplos del catálogo de notificaciones siguen con `AUR`.
- **Instalación nueva:** `--setup` saca las letras del nombre.
- **Importes negativos:** la base ya no los admite en reservas ni en pagos. La migración `BookingCodeFormatAndAmountChecks` recalcula antes los pagados que hubiera en negativo.

**Migración aplicada a mano en `AuraStay`** el mismo día: la app local ya corría el código nuevo y fallaba con «Invalid column name 'BookingCodeLetters'». Siguen las 177 reservas.

**Comprobado en el navegador** con una base temporal, ya borrada: letras reservadas, cambio, guardado y buscador de Equipaje. La lista de reservas anteriores se vio con datos puestos a mano. No se revisó en el teléfono.

**Para continuar**

1. Correos de reserva: confirmación, recordatorio (falta decidir la antelación) e historial.
2. Teléfono de la propiedad, para ofrecer «Llamar a recepción».
3. Caja con dos PIN en DEV; antes hay que crear cuentas.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 175. Estado de las áreas como Dinero, Venta y Eventos · Claude · 26 de diciembre de 2026

Pedido: que ese bloque del panel se vea como Dinero de hoy, Venta y Eventos, sin degradados. Maqueta aprobada (versión A, un color por área).

- **Tarjetas:** cifra con barra por partes, tres datos y 3 renglones con «Y N más en…». El estado va en la etiqueta y decide el orden.
- **Cabecera:** cuenta las áreas por estado.
- **Sin pendientes:** siguen las ilustraciones de cada área.
- **Dinero, Venta, Eventos, Semana y Por cobrar:** su recuadro también queda en color liso.

**Comprobado en el navegador** con datos de `AuraStay`: claro, oscuro y ancho de teléfono.

## 176. Clientes con su propia web, y «Hospitality» pasa a «Hospedaje» · Claude · 26 de diciembre de 2026

Pedido: si el cliente ya tiene su web, apagar lo del sitio sin quitarlo. Maqueta aprobada con un límite: **solo se apaga el CMS**; lo demás queda igual.

- **Propiedad › Sitio web:** «La hace AuraStay» o «Tengo mi propia web», con su dirección opcional. No borra contenido y se puede volver atrás.
- **Contrato:** SuperAdmin sigue activando el sitio en Módulos contratados. Si el negocio usa su web, la lista lo dice.
- **Aviso:** las reservas de una web ajena no llegan solas; se registran a mano o por iCal.
- **Menú:** la sección, las rutas de cada pantalla y la matriz de permisos dicen «Hospedaje». Las direcciones `/hospitality/…` no cambian.
- **Migración** `PropertyWebsiteUrl`: añade una columna. Ya aplicada en `AuraStay`.

**Comprobado en el navegador** en escritorio y ancho de teléfono, sin guardar. Guardar, apagar el CMS y volver atrás se comprobó con pruebas contra SQL.

**Pendiente si un cliente pide que AuraStay le haga la web conectada al sistema:** falta el sitio público que lea lo publicado en el CMS y reserve contra la disponibilidad real.

**Para continuar**

1. Sitio público conectado: páginas del CMS, disponibilidad, precios y reserva.
2. Correos de reserva: confirmación, recordatorio (falta decidir la antelación) e historial.
3. Teléfono de la propiedad, para ofrecer «Llamar a recepción».
4. Caja con dos PIN en DEV; antes hay que crear cuentas.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 177. Categorías: alta sencilla · Claude · 26 de diciembre de 2026

Pedido: mejorar la vista de Categorías. Se propusieron tarjetas y una versión ilustrada; el usuario la prefirió **sin ilustraciones, porque es un alta**.

- **Agregar:** un campo arriba; se escribe el nombre, Enter y queda en la lista. El color se pone solo.
- **Editar y quitar:** en la misma fila, sin panel lateral.
- **Los cinco módulos a la vez**, en columnas a todo el ancho, porque una lista centrada desaprovechaba la página. Cada una dice qué se crea ahí. En el teléfono se elige una.
- **Ordenar** con su botón; buscador solo con más de ocho categorías.
- Reglas, permisos y datos no cambian. Sin migración.

- **Corregido de paso:** Enter en «Nueva subcategoría» guardaba y cerraba la edición; ahora solo la agrega.

**Comprobado en el navegador** con datos de `AuraStay`: agregar, nombre repetido, editar, salir con cambios, quitar, claro, oscuro y ancho de teléfono. La categoría de prueba se quitó. No se probó mover una categoría ni pasar artículos a otra desde la pantalla; eso lo cubren las pruebas.

Los dibujos quedaron guardados en la maqueta, por si se usan en una vista de consulta.

## 178. Apariencia: solo lo que se personaliza · Claude · 26 de diciembre de 2026

Pedido: que la pantalla tenga solo lo que de verdad es del negocio. Maqueta aprobada en dos vueltas.

- **Cuatro columnas** a todo el ancho, cada una con su vista previa en vivo: Tu marca, Inicio de sesión, Portal del huésped, y Tickets, QR y carta. **Un solo «Guardar cambios».**
- **Nuevo:** Wi-Fi, mensajes rápidos y teléfonos útiles del portal, la foto también en el portal y la frase de la carta.
- **Sale de la pantalla y queda igual para todos:** bordes, tipografía, logo a una tinta, opciones del QR, logo en el ticket, burbuja del chat y firma.
- **Correo del alojamiento** pasa a Configuración › Avisos. Editarlo pide ahora el permiso de Notificaciones, no el de Apariencia.
- **La clave del Wi-Fi** se ve solo después del PIN y no queda en la bitácora.

**Corregido de paso:**

- El portal enseñaba extensiones inventadas (0, 102, 105) y mandaba marcar «Ext. 0». Ahora salen de lo que ponga el negocio; sin teléfonos, no aparece nada.
- Dentro del portal, el encabezado era verde fijo; ahora usa el color del negocio.

**Migración** `AppearanceEssentials`: quita nueve columnas y agrega cinco. Se probó subir y bajar en una base temporal. **No está aplicada en `AuraStay`**, porque DEV la usa: se aplica al desplegar. Hasta entonces, la app local de esta rama no puede leer la marca en esa base.

**Comprobado en el navegador** con una base temporal, ya borrada: 2560, 1366 y ancho de teléfono, claro y oscuro; guardar, descartar, elegir imágenes, y el portal antes y después del PIN. No se subió ninguna imagen a Cloudinary ni se abrió la carta pública; eso lo cubren las pruebas o queda por ver en DEV.

## 179. Correos al huésped en cuatro idiomas · Claude · 26 de diciembre de 2026

Pedido: las plantillas de correo en español, inglés, francés y alemán. Maqueta aprobada en dos vueltas.

- **Dónde:** Configuración › Avisos, pestaña «Correos al huésped», con vista previa de computadora y teléfono.
- **Cinco correos:** reserva confirmada, pago recibido, llegada (3 días antes; se puede cambiar a 1, 2 o 7), cancelación y agradecimiento, que empieza apagado.
- **Mensaje propio** opcional por correo y por idioma. El resto ya viene traducido.
- **Idioma:** se elige en Nueva reserva; si no, manda el del alojamiento.
- **Historial de correos**, en otra pestaña: qué se envió, a quién y si llegó, con buscador y filtros. Sin Resend activado, los correos dicen «Sin enviar».
- **Cambiar el idioma** de una reserva ya creada, desde su detalle.
- **Cómo salen:** un trabajo revisa la base cada minuto. Reservas y Pagos no cambian, y un correo no puede salir dos veces.
- **Migración** `GuestEmails`: dos columnas y una tabla. Ya aplicada en `AuraStay` con el despliegue del PR #41 (0.2.0-dev.182).

**Comprobado en el navegador** con una base temporal: 2560, 1366 y ancho de teléfono; claro y oscuro en 2560; cambiar de idioma, escribir un mensaje, guardar, pedir la prueba y ver el idioma en Nueva reserva; en el historial, filtrar, pasar de página y abrir la reserva; y cambiar el idioma de una reserva. No se envió ningún correo de verdad.

**Pendiente**

1. Activar Resend y verificar el dominio. Antes, quitar de DEV las reservas de ejemplo: tienen fechas futuras y avisarían al llegar su día.
2. Que alguien que hable francés y alemán revise los textos.

## 180. Cierre del día: todo en develop · Claude · 26 de diciembre de 2026

**Qué se entregó hoy** (PR #30 a #42, todos en `develop` y desplegados en DEV)

| Entrega | PR | Apartado |
|---|---|---|
| «Mi actividad», ficha por actividad, menú homologado y paquetes de Identity | #30 | 166 y 167 |
| Cinco correcciones del recorrido por perfiles | #31 | 168 |
| Categorías por negocio y un solo aviso cuando algo no carga | #32 | 169 y 170 |
| Excepciones con motivo claro, y base solo con el Administrador | #33 y #34 | 171 y 172 |
| Sin dobles cobros ni dobles reservas | #35 | 173 |
| Nomenclatura de reservas por negocio | #36 | 174 |
| Estado de las áreas del panel | #37 | 175 |
| Clientes con su propia web, y «Hospedaje» | #38 | 176 |
| Categorías: alta sencilla | #39 | 177 |
| Apariencia: solo lo que se personaliza | #40 | 178 |
| Correos al huésped en cuatro idiomas, con historial | #41 y #42 | 179 |

**Cómo queda**

- `develop` está en `9092b7b` y DEV en 0.2.0-dev.184, con la base en la migración `GuestEmails`. No hay PR abiertos. UAT y producción no se tocaron.
- Última suite completa: 2465 pruebas correctas, antes del PR #41. El #42 solo cambió documentos.

**Actualización de Codex al cerrar la sesión:** el diseño nuevo de los correos al huésped quedó aplicado y comprobado en la copia de trabajo, sobre `develop`, sin commit. Detalle en el apartado 181 y `frontendhandoff.md`. Antes de subirlo sigue faltando la suite completa; esta entrega ejecutó 34 pruebas de plantillas y 73 comprobaciones de navegador.

**Para continuar**

1. Subir el diseño de Codex: rama propia, suite completa y PR a `develop`.
2. Activar Resend y verificar el dominio. Antes, quitar de DEV las reservas de ejemplo.
3. Que alguien que hable francés y alemán revise los textos de los correos.
4. Sitio público conectado al CMS.
5. Caja con dos PIN en DEV; antes hay que crear cuentas.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 181. Correos al huésped: diseño aprobado y cierre de frontend · Codex · 26 de diciembre de 2026

Pedido del usuario: revisar `frontendhandoff` como contexto, sin retomar sus pendientes históricos, y mejorar los correos y sus vistas previas de `/configuration/notifications`, conservando la distribución. Se pidió propuesta visible antes de tocar la aplicación.

**Diseño acordado**

- Se creó la maqueta HTML independiente `docs/design/email/guest-emails-proposal.html`, con los cinco correos, cuatro idiomas, mensaje editable y temas claro/oscuro.
- La primera propuesta cambió las fuentes y el usuario la rechazó. La revisión conserva las fuentes actuales: la interfaz hereda la del panel y el correo usa `Inter, 'Segoe UI', Helvetica, Arial, sans-serif`. Esa revisión fue aprobada.
- Después se generó con `imagegen` un placeholder horizontal neutro: paisaje abstracto en tonos suaves, sin texto ni marcas. Sustituyó las fotografías del demo y fue aprobado antes de aplicar el diseño.

**Aplicado al producto**

- `GuestEmailsPanel.razor` y su CSS: misma distribución y adaptación por ancho; marcos de computadora/teléfono más discretos, asunto y remitente, indicación de datos de ejemplo, contador del mensaje y ayudas de marca. Se conservan idiomas, opciones de llegada, permisos, guardar, descartar y prueba.
- El marco de computadora muestra el correo completo. El teléfono mantiene altura fija y desplazamiento interno. El módulo JavaScript permite ambos modos y libera los observadores al cerrar el panel.
- `GuestEmailTemplate.cs`: cabecera con logo o inicial del alojamiento, mejores espacios y contraste, fechas destacadas, mensaje propio en arena con borde lateral, botón y pie más claros. Conserva fuentes, traducciones, contenido condicional, HTML escapado, tablas de presentación y estilos inline; añade ajuste para hasta 360 px.
- `GuestEmailStore.cs`: conserva la portada propia seleccionada en Apariencia y usa `wwwroot/assets/images/aurastay/email-placeholder.png` como respaldo. La ruta pasa por el resolutor existente: relativa para el panel y absoluta para el envío.
- Sin cambios de migraciones, eventos, deduplicación, programación de envíos, contratos HTTP ni datos del alojamiento. Notas técnicas y README de correo actualizados; maqueta y placeholder conservados en `docs/design/email`.

**Validación realizada durante la implementación**

- Recompilación aislada correcta. Los dos avisos CS8604 de `SlotAgenda.razor` ya existían y no se modificaron en esta entrega.
- **34/34 `GuestEmailTemplateTests`**, con textos, idiomas, importes, escape, contacto opcional y pasos del portal.
- **73 comprobaciones Chromium** sobre el componente real, con datos en memoria: cinco correos, cuatro idiomas, claro/oscuro, anchos 320, 390, 768, 1024, 1440 y 1920 px; además mensaje largo escapado, cambios y descarte, antelación de llegada, pasos opcionales y desplazamiento del teléfono. Sin errores de página ni desbordamientos en la comprobación final. Capturas de escritorio, oscuro y móvil inspeccionadas.
- Sin envíos reales, escrituras de datos del alojamiento, suite SQL ni comprobación en Outlook/Gmail reales. Las cifras de pruebas y navegador son verificaciones distintas, no una suite completa.

**Estado y cómo retomar**

- Rama local comprobada al registrar este cierre: `develop`, HEAD `9092b7b`. El diseño sigue sin commit, PR ni despliegue; se conserva el resto de la copia de trabajo.
- Compilación: `%TEMP%/aurastay-guest-email-implementation`. Host temporal del componente: `%TEMP%/aurastay-guest-email-preview`, en `http://localhost:5194`. No se reinició ni sustituyó Visual Studio en 7201. Los hosts temporales solo sirven mientras sus procesos sigan activos.
- Evidencias: `%TEMP%/aurastay-guest-email-implementation-qa/results.json` y capturas en esa carpeta. Script: `%TEMP%/aurastay-guest-email-implementation-qa.cjs`.
- No queda trabajo de diseño solicitado en esta sesión. Para integrarlo siguen pendientes la rama propia, suite completa y PR indicados en el apartado 180. La activación de Resend/DNS, revisión nativa de francés/alemán y los demás pendientes de producto siguen separados de esta entrega.
- Este cierre actualiza documentación a petición del usuario; no vuelve a ejecutar las pruebas ni implica un despliegue.

## 182. Correos listos para integrar y pie sin el tema · Claude · 27 de diciembre de 2026

Pedido: reducir la imagen de los correos, pasar la suite, abrir el PR y quitar del pie la mención al tema.

- **Imagen de respaldo:** pasa de PNG de 1,7 MB a `email-placeholder.jpg`, de 19 KB y 1120 × 336, el doble del tamaño al que se muestra. La maqueta aprobada lleva la misma y baja de 2,4 MB a 67 KB.
- **Pie del panel:** queda «Copyright © (año) AuraStay.», sin «Tema Vyzor por Spruko».
- **Suite completa:** 2465 pruebas correctas con el diseño del apartado 181. Los tres grep de `CLAUDE.md`, sin resultados.
- **Sin comprobar en el navegador:** el pie y la imagen nueva.

**Para continuar**

1. Integrar el PR cuando el usuario lo diga.
2. Activar Resend y verificar el dominio. Antes, quitar de DEV las reservas de ejemplo.
3. Que alguien que hable francés y alemán revise los textos de los correos.
4. Sitio público conectado al CMS.
5. Caja con dos PIN en DEV; antes hay que crear cuentas.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 183. Cabañas del demo: propuesta aprobada aplicada a Reservas · Codex · 27 de diciembre de 2026

El usuario pidió analizar los acuerdos previos antes de proponer cinco cabañas para `/?vista=reservas`. Se revisaron el relevo del 11 de diciembre, la guía de ilustraciones, las capturas anteriores y el componente existente. Se presentó una sola maqueta final y el usuario autorizó aplicarla. Referencia en `docs/design/cabins/approved-proposal.png`.

- Cinco ilustraciones nuevas e independientes: madera, pérgola, piedra, porche con dos sillas y enredadera. WebP de 720 × 540 con alfa; 476.256 bytes en total. Originales conservados fuera de los assets publicados.
- `DashboardDoors` y CSS: tarjetas arena, ilustración arriba, tres columnas en escritorio, dos en móvil/tableta estrecha y ficha desplegable bajo la pareja seleccionada. Herramientas compactas, categorías reales cuando hay varias y paginación 8/16/24 para más de ocho unidades.
- `DashboardRoomDetail` y CSS: misma ilustración de la tarjeta, título y fecha claros; conserva estancia, saldo, portal, pulseras, permisos, enlaces exactos y bloqueo de nueva reserva en mantenimiento/bloqueo. No enlaza al detalle de hoy desde una fecha futura.
- Las variantes se asignan por ID durante la vida del componente y no cambian al buscar/filtrar/paginar/cambiar de día. No se añade una configuración persistida de ilustración por unidad. El detalle completo de unidad conserva su diseño anterior.
- No se crean, eliminan ni renombran datos para copiar la maqueta. La aplicación revisada tenía ocho alojamientos; los ejemplos de cinco y diecinueve solo están en memoria en el host de revisión.

**Validación final:** compilación aislada y 59/59 pruebas `ReceptionViewTests`/`DashboardRenderingTests`. Doce combinaciones Chromium (320–1584 px, claro/oscuro), cinco imágenes cargadas y trece recorridos de interacción: búsqueda, vacío, limpiar, estados, días, estabilidad de ilustración, ficha/plegado móvil, permisos, páginas, tamaño, catálogo vacío y foco por teclado. Sin errores de página detectados ni desbordamientos. Comparaciones conjunta y enfocada con la referencia, más oscuro/móvil inspeccionados. Se conserva un refinamiento P3 de escala de imagen respecto a la maqueta; sin P0/P1/P2 pendientes en el alcance. Informe `docs/design/cabins/validation.md`.

**Límites:** sin SQL, suite completa, datos de negocio guardados ni hardware. Avisos CS8604 existentes; auditoría NuGet inicialmente inaccesible, sin cambios de dependencias. Host real de componentes en memoria `http://localhost:5195`; compilación `%TEMP%/aurastay-cabins-build`, evidencias/scripts `%TEMP%/aurastay-cabins-qa`. La instancia de Visual Studio de 7201 no se detuvo ni sustituyó; al terminar esa dirección rechazó la conexión. Recompilar e iniciar desde Visual Studio para recoger el nuevo código.

Documentación técnica, guía de ilustraciones y `frontendhandoff.md` actualizados. No se activan envíos ni se retoman los pendientes históricos.

**Integración · Claude · 27 de diciembre de 2026:** rama `feature/cabins-dashboard` con PR a `develop`. Suite completa con estos cambios: 2465 pruebas correctas; los tres grep de `CLAUDE.md`, sin resultados. El bloque dice «cabañas» en todos los negocios, porque el texto es fijo.

**Correcciones al integrar · Claude · 27 de diciembre de 2026:**

- **Detalle de la unidad:** «Ver cabaña» abría una pantalla que aún enseñaba la puerta. Ahora sale la misma cabaña del directorio.
- **Dibujo estable:** `CabinArt` lo reparte por identificador, no por el orden de la lista. Añadir una unidad no cambia los demás.
- **Textos:** «Bloqueada» y «seleccionada», que estaban en masculino.
- **Suite completa con las correcciones:** 2469 pruebas correctas.

## 184. Un contenedor por cliente: archivos listos · Claude · 27 de diciembre de 2026

Pedido: preparar Docker para que cada cliente tenga el suyo, con los recursos muy ajustados. Se probará en otra máquina, no en el equipo de desarrollo.

- **`deploy/docker/`:** la imagen, lo compartido (`platform.yml`), el cliente (`client.yml`, el mismo para todos) y `aurastay.sh`, que crea, actualiza, respalda, detiene y enciende.
- **Aplicación:** comando `--migrate` y ruta `/health`. Nada más cambia.
- **Documentos:** guía de uso en `docs/docker.md` y uno nuevo, `aurastayinfrastructure.md`, para las decisiones técnicas.

**Comprobado:** la imagen se construye (165 MB); los `yml` y el proxy son válidos; un respaldo fallido no borra los anteriores, con SQL simulado; 2469 pruebas correctas y los tres grep sin resultados.

**Sin comprobar:** el conjunto levantado, el alta de un cliente y el consumo real.

**Para continuar**

1. Lo de servidores y Docker, en `aurastayinfrastructure.md`, apartado 8.
2. Activar Resend y verificar el dominio. Antes, quitar de DEV las reservas de ejemplo.
3. Que alguien que hable francés y alemán revise los textos de los correos.
4. Sitio público conectado al CMS, con reserva directa.
5. Caja con dos PIN en DEV; antes hay que crear cuentas.
6. Pantalla principal de Reservas de mesa: la hace Codex.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 185. Eventos de reservas y cobros, y conexión con n8n · Claude · 27 de diciembre de 2026

Pedido: preparar la base de los flujos de n8n, que irán antes que la página de reserva.

- **Lo que estaba mal:** los eventos de reservas y cobros aparecían en Notificaciones, pero nada los emitía. Ahora salen, vengan de donde vengan, en menos de un minuto.
- **Reintentos:** un webhook que falla vuelve a salir solo, hasta 6 intentos en un día.
- **Consultas de n8n:** el resumen del día y las noches libres, solo lectura y con clave.
- **Correo al equipo:** para estos eventos viene apagado. Quien ya lo había encendido lo conserva.
- **Migración nueva:** `PublishedEvents`.

**Sin emisor todavía:** evento privado solicitado y confirmado, equipaje, resguardo por vencer y unidad lista.

**Para continuar**

1. Instalar en Hetzner y crear el primer flujo: «Tu negocio en un mensaje».
2. Noches vacías: precio mínimo, aprobación del dueño y consentimiento del huésped.
3. Precio según el mercado: probar con 5 a 8 competidores de una zona.
4. Lo demás sigue en el apartado 184.

### Seguridad y flujos creados · 27 de diciembre de 2026

- **Límite de peticiones** por conexión: 600 por minuto en páginas y 120 en `/api`. No existía.
- **Siete flujos creados en n8n, sin publicar y con el envío apagado:** Avisos, Tu negocio en un mensaje, Noches vacías, Precio según el mercado, Eventos y ferias, Vuelve directo, y Eventos privados y fiestas. Probados solo con datos inventados.
- **Propuesto:** flujos comunes y una entrada pequeña por cliente, con su secreto. AuraStay enviaría también el resumen y las noches libres, sin que n8n lo consulte.
- **Pendiente en n8n:** descartar repetidos por la firma y no por `X-AuraStay-Delivery`, que no va firmado.
- **Pantallas en maqueta:** Oportunidades y mejora de Solicitudes de eventos.

## 186. Solicitudes de eventos con dinero y unidades · Claude · 27 de diciembre de 2026

Maqueta aprobada por el usuario. Es la primera de dos pantallas; la otra es Oportunidades.

- **Pantalla nueva:** lista por estado y ficha con unidades del grupo, dinero, pendientes y reglas. Sustituye a la tabla, el tablero y la ventana de detalle.
- **Tipos nuevos:** XV años, cumpleaños, reunión de amigos y otro.
- **Confirmar aparta** las unidades elegidas, todas o ninguna.
- **Anticipos y pagos** entran en la caja de quien cobra.
- **Avisos a n8n:** solicitud recibida y evento confirmado, que no se emitían.
- **Migración nueva:** `PrivateEventPlan`.

**Probado en el navegador** con una base temporal: elegir, cobrar, confirmar, reglas y edición. Suite completa: 2512 pruebas correctas. **Sin probar:** celular.

**Pendiente:** devolver dinero de un evento, y decidir si el total lleva impuestos.

**Para continuar**

1. Oportunidades: noches vacías, precio mínimo y máximo, mercado y ferias.
2. Emitir lo que esperan los flujos: resumen del día, noches vacías y eventos por vencer.
3. Conectar «Avisos» en n8n.
4. Lo demás sigue en los apartados 184 y 185.

## 187. Oportunidades y devoluciones de eventos · Claude · 27 de diciembre de 2026

- **Solicitudes de eventos** integrada en `develop` (PR #47).
- **Devoluciones de eventos:** se aprovecha lo de las reservas: misma ventana, motivo, dos PIN y caja.
- **Oportunidades:** noches vacías, ferias, festivos y precios de la zona. El dueño ajusta, aprueba o descarta, y aprobar crea la regla de tarifa.
- **Migración nueva:** `PriceOpportunities`.

**Probado en el navegador** con una base temporal. La devolución con dos PIN, solo con pruebas automáticas. Suite completa: 2533 pruebas correctas. **Sin probar:** celular.

**Para continuar**

1. Emitir lo que esperan los flujos: resumen del día, noches vacías, ferias y eventos por vencer.
2. Conectar «Avisos» en n8n.
3. Leer los precios de la competencia sin teclearlos: faltan la zona y de 5 a 8 competidores.
4. Decidir si el total de un evento lleva impuestos.
5. Lo demás sigue en los apartados 184 y 185.

## 188. Precios de la competencia automáticos e impuestos en eventos · Claude · 27 de diciembre de 2026

- **Oportunidades y devoluciones de eventos** integradas en `develop` (PR #48).
- **Precios de la zona:** el dueño busca al competidor por su nombre y el precio se lee solo cada 3 días, con SerpApi. Sin clave, todo sigue a mano.
- **Impuestos en eventos:** cada evento lleva un porcentaje que se suma. Empieza en 0, que significa que los precios ya los incluyen. Queda abierto a propósito.
- **Corregido:** al pedir una devolución mayor que lo que quedaba, la ventana la recortaba y devolvía otra cifra. Ahora avisa y no envía nada. Vale para reservas y eventos.
- **Migración nueva:** `AutomaticMarketPricesAndEventTaxes`.

**Probado en el navegador** con una base temporal: devolución completa con dos personas y sus PIN (PIN equivocado, parcial y resto), impuesto del evento y buscador de competidores contra un proveedor simulado. Suite completa: 2547 pruebas correctas.

**Sin probar:** el proveedor real, que necesita una clave, y el celular.

**Para continuar**

1. Crear la cuenta de SerpApi, poner el secreto `DEV_MARKET_PRICES_KEY` y comprobar que da precios de cabañas.
2. Emitir lo que esperan los flujos de n8n y conectar «Avisos».
3. Lo demás sigue en los apartados 184 y 185.

## 189. Búsqueda de competidores por pueblo · Claude · 27 de diciembre de 2026

- **Precios automáticos** integrados en `develop` (PR #49) y desplegados en DEV con la clave de SerpApi.
- **Comprobado con datos reales, sin guardar nada:** Sierra Mazamitla $1,512.50 y Cabañas La Cascada, de Zacatlán, $2,814 por noche. El Mirador y Yoliztli aparecen sin precio.
- **Mejora:** la búsqueda pedía casi el nombre exacto. Ahora también lista los alojamientos de un pueblo y, si no hay, las rentas vacacionales. Suite completa: 2550 pruebas correctas.

**Sin probar:** la búsqueda por pueblo con el proveedor real, y el celular.

**Para continuar:** elegir los competidores del demo entre los que publican precio; después, los avisos a n8n.

## 190. Ubicación obligatoria al buscar competidores · Claude · 27 de diciembre de 2026

- **Búsqueda por pueblo** integrada en `develop` (PR #50).
- **Ubicación:** se pide siempre y se recuerda. El mismo nombre existe en varios pueblos: «La Huerta» traía una de Xilitla. El ejemplo del demo es Zacatlán.
- **Migración nueva:** `PropertyMarketArea`. Suite completa: 2551 pruebas correctas.
- **Redes sociales, consultado y sin programar:** Meta permite buscar por hashtag en Instagram y leer páginas de Facebook, previa verificación del negocio y revisión de la aplicación. TikTok no da búsqueda pública para uso comercial. Falta que el usuario decida para qué las quiere.

**Sin probar:** la ventana con el campo nuevo en el navegador, y el celular.

## 191. Tu zona, primera parte · Claude · 27 de diciembre de 2026

- **Rama `feature/zone-insights`**, creada desde `develop` con el PR #51. Se trabajó aparte a petición del usuario y se integró el mismo día con el PR #52.
- **Vista nueva dentro de Oportunidades:** ocupación por noche comparada con otro periodo, competidores con su precio, ferias y festivos, publicaciones guardadas por enlace y cuentas que se siguen.
- **Videos:** se ven dentro de la aplicación con el reproductor de cada red, sin clave y sin guardar nada de ellos. Desde junio de 2026 Meta tampoco pide clave para mostrar publicaciones.
- **Competidores:** guardar la lista ya no los borra y crea de nuevo; así conservan sus publicaciones.
- **Migración nueva:** `ZoneInsights`. Suite completa: 2578 pruebas correctas.
- **En DEV** quedaron guardados tres competidores de Zacatlán con su precio real.

**Probado en el navegador** con una base temporal: enlaces reales de TikTok, Facebook e Instagram, repetidos, filtros, fechas, comparación y modo oscuro. En ancho de celular, solo achicando el contenido.

**Para continuar**

1. Aprobar la maqueta «Lo que viene» (anticipación y plan de publicaciones) y programarla.
2. Decidir cuándo se integra la rama en `develop`.
3. Segunda parte: permiso de Meta, emociones con su costo estimado y avisos por n8n.

## 192. Base homologada y «Lo que viene» · Claude · 27 de diciembre de 2026

- **Misma rama**, `feature/zone-insights`, en la solución y con la base de desarrollo `AuraStay`. Integrada el mismo día con el PR #52.
- **Homologación:** modelo, migraciones y base coinciden. Se añadió la relación que faltaba, la de quién guardó los correos al huésped, y se documentaron las tres tablas de Identity. Se borró de LocalDB una base de pruebas vacía.
- **«Lo que viene»:** maqueta aprobada por el usuario. Línea de tiempo por temporada, plan de publicaciones con texto listo, calendario y anticipación calculada con las reservas propias.
- **Ferias:** ahora guardan lugar, qué anuncian y enlace, y se pueden corregir.
- **Migraciones nuevas:** `GuestEmailRuleEditor` y `PostPlan`, ya aplicadas a `AuraStay`. Suite completa: 2588 pruebas correctas.

**Falta:** detectar solo los anuncios de temporada, que necesita el permiso de Meta.

**Para continuar**

1. Revisión del usuario y decidir cuándo se integra la rama en `develop`.
2. Agregar a los diagramas de SQL Server las tablas que no están.
3. Segunda parte: permiso de Meta, emociones con su costo estimado y avisos por n8n.

**Corrección del mismo día, vista por el usuario:** las ventanas de feria y de publicación y las fechas de «Tu zona» usaban el calendario del navegador. Ahora usan `AppDatePicker`, que se adaptó para abrirse dentro de una ventana, y cada campo muestra su error.

**«Tu zona» completada con datos propios:** «Cosas que hacer esta semana», tarjetas de color con mini gráfica y competidores con barra de precio. Vacíos centrados: se midieron las pantallas del panel y se corrigieron «Tu zona» y Servicio. El calendario compartido sustituyó al del navegador en permisos, CMS y portal del huésped.

**Ajustes que vio el usuario:** pestañas de Oportunidades con `AppTabs`, paginador `TablePager` en los precios por decidir, carrusel `CardSlider` para más de tres competidores, separación bajo «Qué seguimos» y «Anotar una fecha» en vez de «Anotar una feria». El botón ahora dice «Buscar competidores»; en el equipo del usuario la búsqueda está apagada hasta guardar la clave `MarketPrices:ApiKey`.

**Precios por decidir en tabla:** `OpportunityTable` sustituye a las tarjetas sueltas; todo va en una sola tarjeta con 10 filas y el paginador al pie, del mismo tamaño que Reservas (`TablePager` con `Large`). En pantallas angostas cada fila se apila.

**Tarjetas de competidores como la maqueta:** `ZoneRivalCard` con papel, precio por noche, tres barras, diferencia de precio y cierre con lo que más publica. Las ilustraciones de la semana vuelven a su proporción, sin suelo alargado.

## 193. Revisión visual de Oportunidades · Claude · 27 de diciembre de 2026

Rama `feature/zone-insights`. El usuario revisó las tres vistas y pidió los cambios; el detalle de cada uno está al final del apartado 192.

- **Precios:** pestañas y paginador del sistema, y los precios por decidir en tabla.
- **Tu zona:** tarjetas de competidores como la maqueta, con carrusel, e ilustraciones en su proporción.
- **Textos:** «Anotar una fecha», porque no todo es una feria.
- **Guardar solo con datos:** «Guardar fecha» se activa con nombre y primer día; «Guardar publicación», con un enlace válido de Instagram, Facebook o TikTok. Mientras tanto la ventana dice qué falta.
- **Guardar desde un competidor:** «Guardar una» abre la ventana con ese competidor ya elegido.

**Migraciones que llegan a DEV con esta rama:** las de «Tu zona», `GuestEmailRuleEditor` y `PostPlan`.

**Para continuar**

1. Guardar la clave `MarketPrices:ApiKey` en el equipo del usuario para buscar competidores desde Visual Studio.
2. Permiso de Meta: comentarios, emociones y lo que mejor funciona a cada competidor.
3. Eventos a n8n y avisos, días para pagar y precio del sistema.

## 194. Bitácora al día y pendientes en una sola lista · Claude · 28 de diciembre de 2026

Pedido: corregir los desfases de la bitácora y dejar Docker al final, como parte de la arquitectura. Solo cambia documentación.

- **«Tu zona» y «Lo que viene»** ya están en `develop` (PR #52). Los apartados 191 y 192 decían que no.
- **Clave `MarketPrices:ApiKey`:** ya está en los secretos del equipo del usuario. Falta comprobar que la búsqueda responde.
- **Tabla de sesiones:** completada del 11 al 28 de diciembre.
- **Pendientes:** estaban repartidos entre los apartados 184 y 193. La lista de abajo los sustituye.

### Pendientes del usuario

Lo que solo puede hacer él. Claude no escribe contraseñas ni secretos, ni acepta contratos.

**Para conectar n8n, en este orden**

- [x] Aprobar la integración del PR de `feature/n8n-daily-events` en `develop`.
- [x] En DEV, Notificaciones: crear el destino `https://n8n.auralaps.com/webhook/aurastay-avisos`, elegir los eventos y copiar el secreto. Incluir «Resumen del día» y «Noches vacías por ofrecer».
- [x] En n8n, flujo «Avisos», nodo «Calcular firma»: crear la credencial con ese secreto.
- [ ] En Oportunidades: poner el precio mínimo de cada unidad. Sin él no hay ofertas de noches vacías.
- [x] Aprobar que se publiquen los tres flujos: «Avisos», «Tu negocio en un mensaje» y «Noches vacías».
- [ ] En DEV, apagar los dos webhooks de ejemplo («n8n Producción» y «n8n Respaldo»): apuntan a direcciones inventadas y siempre fallan.
- [ ] Decidir a qué correo llegan los avisos y poner la credencial de correo en n8n, antes de encender el envío.

**Trámites y cuentas**

- [ ] Meta: verificar el negocio y pedir la revisión de la aplicación.
- [ ] Resend: activar la cuenta y verificar el dominio, después de quitar de DEV las reservas de ejemplo.
- [ ] Crear en DEV las cuentas para probar la caja con dos PIN.

**Revisar y decidir**

- [ ] Probar en su celular Solicitudes de eventos, Oportunidades y «Tu zona».
- [ ] Buscar competidores por pueblo en su equipo, para confirmar que la clave responde.
- [ ] Conseguir quien revise los correos en francés y alemán.
- [ ] Decidir el precio del sistema.

**Al final, con la arquitectura**

- [ ] Confirmar el modelo del servidor de Hetzner y crear los registros DNS.
- [ ] Instalar Ubuntu Server en la computadora vieja y confirmar su procesador.
- [ ] Decidir dónde se guarda la copia de los respaldos.

### Pendientes vigentes

**1. n8n**

1. Hecho: ferias y eventos por vencer, repartidos en n8n con sus flujos publicados (apartado 198).
2. Hecho: equipaje y resguardo por vencer (apartado 198). La regla del resguardo se encendió en DEV el 29 de diciembre. **Unidad lista:** hecho, ya se emite al marcarla en la pestaña «Limpieza» (apartado 199).
3. Hecho: n8n descarta repetidos por la firma (apartado 195).
4. Hecho: destino suscrito, secreto puesto y tres flujos publicados (apartado 196). El primer resumen del día llegó el 29 de diciembre, tras volver a publicar dos flujos (apartado 197).
5. Guardar si el huésped acepta recibir ofertas, antes de ofrecerle noches vacías.

**2. Meta**

1. Verificar el negocio y pedir la revisión de la aplicación. Lo inicia el usuario.
2. Después: comentarios, emociones con su costo estimado, lo que mejor funciona a cada competidor y detectar los anuncios de temporada.

**3. Comprobar lo entregado**

1. Solicitudes de eventos, Oportunidades y «Tu zona» en un celular real.
2. La búsqueda de competidores por pueblo, con el proveedor real.

**4. Correos al huésped**

1. Quitar de DEV las reservas de ejemplo; después, activar Resend y verificar el dominio.
2. Que alguien que hable francés y alemán revise los textos, incluidas las frases nuevas del apartado 197.
3. Hecho: buzón de pruebas y diseño «Postal» integrados (apartado 197).
4. Ver los correos en Gmail, Outlook y un teléfono real, con Resend activo.

**5. Producto**

1. Sitio público conectado al CMS, con reserva directa.
2. Caja con dos PIN en DEV; antes hay que crear cuentas.
3. Pantalla principal de Reservas de mesa: la hace Codex.
4. Precio del sistema.
5. Agregar a los diagramas de SQL Server las tablas que no están.

**6. Arquitectura, al final**

Docker, servidores, respaldos y el aviso de días para pagar: [`aurastayinfrastructure.md`](aurastayinfrastructure.md), apartado 9.

**En espera:** etiquetas e impresora, hasta que se compre el equipo.

## 195. Resumen del día y noches vacías hacia n8n · Claude · 28 de diciembre de 2026

Rama `feature/n8n-daily-events`, integrada el mismo día con el PR #53 y desplegada en DEV (`0.2.0-dev.223`). Los flujos se publicaron después: apartado 196.

- **Resumen del día** (`daily.summary`): llegadas, salidas, saldos y unidades libres.
- **Noches vacías** (`nights.empty`): cada hueco con el precio propuesto por Oportunidades y el mínimo del dueño. No cambia ningún precio.
- **Cuándo:** una vez al día, desde las 8:00. Si la aplicación estuvo detenida, salen hasta las 14:00.
- **Canales:** solo webhook. Panel y correo se pueden encender en Notificaciones. Nadie los recibe hasta suscribir un destino.
- **Sin migración nueva.** El detalle técnico, en `docs/technical/modules/automation.md`.

**Comprobado:** 2603 pruebas correctas, en tres partes a la vez, con un n8n simulado; los tres grep de `CLAUDE.md`, sin resultados. **Sin probar entonces:** un envío real de AuraStay a n8n, ni la pantalla de Notificaciones en el navegador. Ambos, en el apartado 196.

**En n8n, con los correos apagados:**

- **«Avisos»** descarta repetidos por la firma y reparte cada aviso a su flujo.
- **«Noches vacías»** ya no calcula descuentos: redacta los precios que manda AuraStay.
- **«Tu negocio en un mensaje»** no necesitó cambios.
- **Probado con tres avisos inventados:** cada uno llegó a su flujo, y al repetirlos se descartaron los tres.

**Para continuar**

1. Hecho: conectar de verdad (apartado 196).
2. Emitir las ferias y los eventos por vencer.
3. Lo demás, en «Pendientes vigentes» del apartado 194.

## 196. n8n conectado y espera visible al probar un webhook · Claude · 28 de diciembre de 2026

Rama `feature/webhook-connecting-timer`, integrada el mismo día con el PR #54 y desplegada en DEV (`0.2.0-dev.230`).

**n8n conectado con DEV**

- El usuario creó el destino «Avisos» en Notificaciones, suscrito a los 20 eventos, y puso el secreto en el nodo «Calcular firma».
- Con su aprobación se publicaron «Avisos», «Tu negocio en un mensaje» y «Noches vacías». Los correos siguen apagados y los otros cuatro flujos, sin publicar.
- El `ping` firmado respondió **200 en 382 ms** y n8n dio la firma por buena.
- **Falta ver:** el primer resumen del día real, entre las 8:00 y las 14:00 del 29 de diciembre.

**Espera visible**

- Pedido: al probar, la pantalla no decía nada hasta que salía el 200.
- «Probar endpoint» ahora muestra «Conectando con el endpoint…» con los segundos y el límite de espera, y el botón queda apagado hasta la respuesta.
- La espera es la real: no se añade ningún retraso.
- Mientras se prueba o se guarda, todo el formulario queda bloqueado: también Cancelar, Guardar, la equis y Escape.

**Validación del webhook** (pedida por el usuario al revisarlo)

- **Nombre y dirección:** los caracteres raros ya no entran, y el servidor los rechaza aunque lleguen por otra vía. La dirección debe ser HTTPS, con dominio y de hasta 500 caracteres; el formulario aceptaba 2048 y la base, 500.
- **Secreto:** no se puede escribir. Solo lo genera AuraStay: 256 bits al azar, firma HMAC-SHA256 y cifrado en la base.
- **Botones:** «Guardar webhook» y «Probar endpoint» siguen apagados hasta que todo esté en regla, y se dice qué falta.
- **Fallo corregido:** «Webhook activo» no se guardaba y todo webhook nuevo quedaba encendido.

**Reglas por evento e historial de envíos** (pedido por el usuario)

- En «Correo staff», el interruptor quedaba encima del texto «A quien ve…». Ahora van uno al lado del otro.
- La columna «Panel Vyzor · SignalR» pasa a llamarse «Panel de AuraStay · Campana y avisos».
- El historial de envíos tiene la misma tabla que el historial de correos: buscador, Todos / Entregados / Fallidos, nombre del evento y paginador de 15 en 15.

**Comprobado:** 2637 pruebas correctas en tres partes a la vez, 34 de ellas nuevas, y los tres grep de `CLAUDE.md`, sin resultados. En el navegador, con un borrador sin guardar: formulario vacío, caracteres raros, bloqueo durante la prueba y «Sin respuesta en 5 s». También las reglas, el paginador y el buscador del historial de envíos, y el historial de correos, que no cambió. Sin probar en un celular.

**Para continuar:** «Pendientes vigentes» del apartado 194.

## 197. Buzón de pruebas y diseño nuevo de los correos al huésped · Claude · 28 de diciembre de 2026

Rama `feature/test-inbox`. Se terminó en local el 28 de diciembre y se integró el 29, con el permiso del usuario.

**Buzón de pruebas**

- **Pedido:** un servidor de correo de prueba para la demo, sin gastar muchos recursos.
- **Qué hay:** Mailpit 1.35.1 en Docker (`deploy/docker/mailpit.yml`), con un tope de 96 MB y un cuarto de núcleo. Usa unos 7 MB.
- **Qué cambia:** en DEV los correos llegan completos a `http://localhost:8025` y no le llegan a nadie. En el historial salen como «Buzón de pruebas».
- **Protección:** solo funciona en desarrollo, en la propia máquina y sin clave de Resend.
- **Corregido de paso:** DEV no tenía dominio de correo ni dirección pública, así que el remitente quedaba incompleto y la recuperación de contraseña no salía. Ahora toma valores de prueba si faltan.
- **Sin migración nueva.** El detalle técnico, en `docs/technical/common/email.md`.

**Comprobado:** 2650 pruebas correctas en tres partes a la vez, 13 de ellas nuevas, y los tres grep de `CLAUDE.md`, sin resultados. En el navegador: «Enviarme una prueba» llegó al buzón y quedó en el historial. **Sin probar:** en el servicio de DEV, hasta integrar.

**Diseño nuevo de los correos al huésped**

- Al ver las cinco plantillas en el buzón, el usuario no quedó conforme. Se le dieron [tres propuestas](https://claude.ai/artifact/HzUM6qfg91c2YgwnfV198J) y eligió la A, «Postal».
- **Cada correo tiene su escena y sus colores:** la cabaña de día, el recibo y la llave, la cabaña de noche, la niebla y el lago.
- El logo sigue saliendo de Apariencia; el color ya no se usa en estos correos. Una portada propia reemplaza la escena, salvo en el pago y la cancelación.
- El agradecimiento lleva una frase nueva y la llegada dice cuántos días faltan. Un hablante debe revisar el francés y el alemán.

**Alineación, corregida tras la revisión del usuario**

- «3 noches» quedaba entre 11 y 22 px más abajo que los números de las fechas. Ahora comparten fila.
- El pie iba a la izquierda, debajo de un botón centrado. Ahora va centrado en los cinco.
- Título, nombre del alojamiento y textos siguen a la izquierda, como en la maqueta. **Falta que el usuario confirme** que era eso lo que veía descentrado.

**Comprobado con el diseño nuevo:** la suite completa, con 2653 pruebas correctas; después de los retoques, incluida la alineación, se repitieron las 337 de avisos, correo y arquitectura. La alineación se midió en los cinco correos en español, a 320, 390 y 620 px. Los cinco correos en los cuatro idiomas llegaron al buzón, y se miraron a 320 y 390 px sin nada cortado. Se usaron datos de ejemplo: el envío por una reserva real lo cubren las pruebas automáticas. **Sin probar:** en Gmail, Outlook ni un teléfono de verdad.

**Hasta integrar:** DEV comparte la base y corre la versión anterior, así que puede quedarse con algún correo de prueba, que entonces no llega al buzón. Si falta uno, se envía otra vez.

**Comprobado el 29 de diciembre, antes de integrar:** la suite completa, 2653 pruebas correctas en cuatro partes a la vez, y los tres grep de `CLAUDE.md`, sin resultados. En el navegador, con la versión de la rama: los cinco correos en español llegaron al buzón con su escena, «3 noches» en la fila de las fechas y el pie centrado, y quedaron en el historial como «Buzón de pruebas».

**Primer resumen del día en n8n: llegó al reintentarlo.** AuraStay lo envió a su hora junto con las noches vacías, pero «Avisos» respondió 404 en cuatro intentos de cada uno: «Avisos» y «Noches vacías» habían dejado de estar publicados en n8n después de las 16:35 del día 28, sin que se sepa por qué. Con el permiso del usuario se publicaron otra vez y se reintentaron los dos envíos: 200 en ambos, y los tres flujos terminaron bien. Los correos de n8n siguen apagados.

**Para continuar**

1. El 30 de diciembre, comprobar que el resumen del día llega solo y que los flujos siguen publicados.
2. Hecho el 29 de diciembre: un correo enviado desde DEV llegó al buzón con su escena.
3. Lo demás, en «Pendientes vigentes» del apartado 194.

## 198. Avisos con plazo, fechas fuertes y equipaje hacia n8n · Claude · 29 de diciembre de 2026

Integrado en `develop` con el PR #56 y desplegado en DEV el 29 de diciembre.

- **Evento privado por atender** (`events.private`, nuevo): una solicitud con 24 horas sin respuesta, y un evento confirmado al que le faltan 7 días o menos, con lo que falta por cobrar y por hacer.
- **Fechas fuertes con unidades libres** (`local.events`, nuevo): una vez por semana, con los precios que ya propone Oportunidades. Solo unidades con precio máximo.
- **Resguardo próximo a vencer** (`ops.storage_expiring`): a 3 días o menos. Ya estaba en el catálogo, apagado; ahora viene encendido en panel y webhook donde nadie haya tocado la regla.
- **Equipaje** (`ops.luggage_updated`): al recibir y al entregar. También estaba en el catálogo sin que nada lo enviara.
- **Unidad lista: no se hizo.** La base no guarda cuándo queda lista una unidad.
- **Sin migración nueva.** El detalle técnico, en `docs/technical/modules/automation.md`.

**Comprobado:** 2659 pruebas correctas en cuatro partes a la vez, con un n8n simulado, y los tres grep de `CLAUDE.md`, sin resultados.

**Conectado con n8n el 29 de diciembre, con el permiso del usuario**

- En DEV, «Avisos» quedó suscrito a los dos eventos nuevos: 22 de 22.
- El flujo «Avisos» tiene dos salidas más: `events.private` va a «Eventos privados y fiestas» y `local.events`, a «Eventos y ferias».
- «Eventos y ferias» ya no calcula precios ni consulta festivos por su cuenta: redacta los que manda AuraStay.
- Los tres flujos están publicados y sus correos, apagados.
- **Probado con «Probar», con datos de ejemplo:** los dos avisos respondieron 200 al primer intento y cada uno terminó bien en su flujo. **Sin probar en n8n:** equipaje y resguardo, ni un aviso nacido de datos reales.

**Lo que DEV generó al desplegarse, a las 11:44:** las fechas fuertes de esta semana y dos resguardos por vencer. No llegaron a n8n: «Avisos» aún no estaba suscrito a lo primero, y la regla de lo segundo estaba apagada en DEV; se encendió después, en panel y webhook, con el permiso del usuario. No se repiten: las fechas fuertes vuelven a salir la semana del 4 de enero, y esos dos resguardos, solo si cambia su fecha.

**El despliegue del PR #55 falló** porque la descarga desde GitHub iba a unos 17 KB/s. DEV no se tocó. La descarga del PR #56 tardó dos minutos y llevó los dos cambios.

**Para continuar**

1. El 30 de diciembre, comprobar que el resumen del día llega solo y que los flujos siguen publicados.
2. El 4 de enero, comprobar que las fechas fuertes llegan solas.
3. Revisar a mano en Objetos perdidos los dos resguardos que ya no avisarán.
4. Lo demás, en «Pendientes vigentes» del apartado 194.

## 199. Limpieza de cabañas · Claude · 29 de diciembre de 2026

En la rama `feature/unit-cleaning`, sin integrar. Maqueta aprobada por el usuario, en `docs/design/unit-cleaning/`.

- **Pestaña «Limpieza» en Inicio**, con las cabañas ilustradas de siempre. El usuario descartó una pantalla nueva: el sistema no debe obligar a navegar entre páginas.
- **El Check-out deja la unidad «Por limpiar»**; se marca con «Empezar» y «Marcar lista», y hay «Deshacer».
- **Reservas** enseña la etiqueta y solo dice «Lista para reservar» si está limpia.
- **Registrar una llegada** en una unidad pendiente avisa, sin impedirla.
- **Permiso propio, «Limpieza de unidades»:** Housekeeping solo consulta Unidades, y dejarle editarlas le abría los precios.
- **`ops.unit_ready` ya se emite**, un minuto después de marcarla lista.
- **Migración `UnitCleaningPermission`**, aplicada en la base `AuraStay`. DEV comparte esa base y sigue con la versión anterior: no usa la tabla nueva.

**Comprobado:** la suite completa, 2686 pruebas correctas en cuatro partes a la vez; después de los últimos retoques se repitieron las de Limpieza, panel y arquitectura. Los tres grep de `CLAUDE.md`, sin resultados. En el navegador, con datos reales: empezar, marcar lista, volver a limpiar y deshacer, la etiqueta en Reservas, el modo oscuro y el ancho de celular forzado en la computadora. Las limpiezas de prueba se borraron.

**Sin probar en el navegador:** el aviso al registrar una llegada (la única de hoy tiene saldo y el botón está apagado), un Check-out real, el perfil Housekeeping con su propia cuenta y un teléfono de verdad.

**Para continuar**

1. Que el usuario revise la rama; después, PR a `develop`.
2. Los pendientes del apartado 198.

## 200. Observaciones del usuario: primer lote · Claude · 29 de diciembre de 2026

En la misma rama `feature/unit-cleaning`, sin commit. El usuario revisó Limpieza («me gusta») y entregó un paquete de observaciones. Este lote lleva solo lo que no necesita maqueta.

**Hecho**

- Pagos: el importe no pasa del saldo; la fecha va del día de la reserva a hoy.
- Caja: el cierre Z se apaga sin responsable; el corte X explica para qué sirve.
- Hora: componente `AppTimePicker` con el reloj del template, en los nueve campos que usaban el del navegador.
- Calendarios: los días que no se pueden elegir se ven deshabilitados.
- Servicios: el servicio nuevo aparece al guardarlo.
- Solicitudes: «Reservar la fecha para este evento» en lugar de «fecha de boda».
- Invitados: «Cancelar» ya no descuadra la ventana.
- Hallazgos: folio en mayúsculas, con formato y longitud.
- Servicio: «+» centrado y propina «Otro».

**Pendiente del paquete, sin maqueta**

- Caja: paginador y buscador en Salidas del turno y Mis cortes; reporte en Excel y PDF.
- Reportes: resumen financiero arriba de las pestañas; tablas iguales en Canales y Operación diaria; redes sociales en KPI y Metas.
- iCal: probar calendarios de prueba de las OTA.
- Huéspedes: un solo botón para pedir (los dos actuales abren la misma ventana); el pedido por teléfono no va al chat y se asigna a un responsable.
- Servicios: el área se elige de una lista; validación estricta.
- Agenda: apuntar huéspedes solo si están hospedados o dieron anticipo, y dentro de sus fechas.
- Solicitudes: especificar el «Otro evento»; correo de seguimiento; avisos al coordinador por n8n; WhatsApp con reglas contra el bloqueo del número.
- Invitados: acompañantes y captura rápida de listas.
- Restaurante: carta en PDF al crear; «Agregar servicio» en horarios; «Otra» etiqueta con icono genérico; cargar la foto del platillo sin pasar por Multimedia.
- Avisos entre cocina, servicio y meseros: hoy no existe ninguno.
- Validación con color y botones apagados en todos los formularios.

**Pendiente del paquete, con maqueta primero**

- Portal del huésped, tarjetas de restaurantes (hecho, 202), mesas ilustradas con sillas, reservar mesa con calendario y reloj (hecho, 206), y la cuenta a todo el ancho.

**Comprobado:** la suite completa, 2715 pruebas correctas; los retoques posteriores fueron solo de estilo y del script del reloj. En el navegador: pago, pedido, reloj, «+», invitados, alta de servicio (la de prueba se borró) y folio.

**Sin probar en el navegador:** el cierre Z y el corte X, la propina «Otro» y el reloj del portal del huésped.

**«Host desconocido» al reservar mesa:** no es la reserva. El webhook de ejemplo «n8n Producción» sigue activo y apunta a un servidor inexistente; la aplicación lo captura, pero Visual Studio se detiene. Se resuelve apagándolo. El webhook «Avisos» respondió 404 en su último envío: revisar que el flujo siga publicado.

## 201. Observaciones: Caja y Reportes · Claude · 29 de diciembre de 2026

Segundo lote del apartado 200. Limpieza y el primer lote van en el PR #58.

- **Caja:** buscador y paginador en Salidas del turno y Mis cortes; Excel y PDF de los cortes. El corte tampoco se confirma si el fondo que queda supera lo contado.
- **Reportes:** el resumen financiero está encima de las pestañas; Canales y Operación diaria usan la misma tabla que Reservas.

**Comprobado:** la suite completa, 2727 pruebas correctas. En el navegador, con la caja abierta y sin guardar nada: buscador, cierre Z sin responsable, aviso del corte X y las tres pestañas de Reportes. El último retoque de color y del fondo, el orden de «En casa» y la descarga del Excel y el PDF no se vieron en pantalla.

**Decisión pendiente:** redes sociales en KPI y Metas. No hay datos de Meta conectados: o se espera a la conexión o se capturan a mano.

**Para continuar:** los demás puntos sin maqueta del apartado 200 y, después, las maquetas.

## 202. Tarjetas de restaurantes · Claude · 29 de diciembre de 2026

El usuario pidió empezar por aquí: con un solo restaurante la tarjeta ocupaba media pantalla. Maqueta aprobada el mismo día («me gusta»), en `docs/design/venue-cards/`.

- Un solo restaurante: ficha a todo el ancho, con el horario de la semana y sin filtros.
- Varios: tarjetas con mesa ilustrada, si está abierto ahora y los días de cada turno.
- Desde las tarjetas ya se puede cambiar el horario, desactivar y eliminar.

**Comprobado:** en el navegador, la ficha única con una compilación de prueba que cargaba solo el primero, porque la base tiene cuatro.

**Para continuar:** Caja y Reportes (apartado 201) y estas tarjetas están en `feature/cash-reports`, sin commit.

## 203. Servicios del restaurante en Categorías · Claude · 29 de diciembre de 2026

El usuario preguntó de dónde salían Desayuno, Comida y Cena: eran una lista fija en el código. Aprobó pasarla a Categorías.

- Categorías tiene una sexta lista, «Servicios del restaurante». Se renombran, se ordenan, se quitan y llevan color propio.
- El modal ofrece esa lista y «Agregar servicio» ahí mismo. Las horas empiezan vacías y no se guarda hasta ponerlas.
- Tarjetas, tabla, filtros, reservas de mesa y carta pública usan el nombre y el color del servicio.
- La migración `RestaurantServices` está aplicada en `AuraStay`: los 45 horarios siguen con su día, servicio y horas.

**Cuidado:** DEV usa la misma base con el código anterior. Restaurante, Mesas y la carta fallan allí hasta que esta rama llegue a `develop`.

**Comprobado:** la suite completa, 2742 pruebas correctas según GitHub (aquí decía 2871). En el navegador, alta de «Brunch» desde el modal, Categorías, tarjetas y Mesas; el servicio de prueba se borró.

**Por aprobar:** la maqueta de «Aforo por restaurante», en `docs/design/venue-occupancy/`.

**Para continuar:** los apartados 201, 202 y este están en `feature/cash-reports`, sin commit.

## 204. Aforo por restaurante · Claude · 29 de diciembre de 2026

El usuario aprobó la maqueta y pidió subir lo anterior: los apartados 201, 202 y 203 están en `develop` desde el PR #59, y DEV ya usa la lista de servicios.

- Un solo restaurante: ficha a todo el ancho, horas agrupadas por servicio y «Reservar» en cada una.
- Varios: tarjetas con los lugares libres por hora; al tocar una se filtra la tabla.
- «Lleno a las 20:30» solo mira las horas que faltan del día.

**Comprobado:** la suite completa, 2740 pruebas correctas según GitHub (aquí decía 2869). En el navegador, con los cuatro restaurantes en claro y oscuro, y la ficha única con una compilación de prueba, también a 358 px de ancho.

**Corregido, con el visto bueno del usuario:** las mesas abiertas desde Servicio sin reserva no ocupaban lugar en su hora, ni en el aforo ni al reservar, y no salían en la agenda por turno. Ahora cuentan en el horario que ya empezó: una de las 13:59 cuenta en las 13:00.

## 205. Restaurante: PDF al crear, «Otra» etiqueta y foto del platillo · Claude · 29 de diciembre de 2026

El apartado 204 está en `develop` desde el PR #60 y desplegado en DEV. Con el visto bueno del usuario, siguen los tres puntos de Restaurante del apartado 200:

- **Carta en PDF** desde la ficha del restaurante, también al crearlo.
- **Foto del platillo:** se sube desde su ventana. Sustituye la casilla para escribir una ruta, que ningún platillo usaba.
- **«Otra» etiqueta:** texto libre, hasta seis por platillo. Se lee en la lista, la carta pública y Servicio. No avisa de alergias.
- Migración `DishPhotosAndCustomTags`, solo agrega; aplicada a `AuraStay`.

**Comprobado:** la suite completa, sin fallos; el total anotado, 2872, parece inflado como el de los apartados 203, 204 y 206, y GitHub no lo contó por separado. En el navegador: platillo con foto y etiqueta, visto en la lista y la carta pública, y un PDF publicado al guardar Kōji. Los datos de prueba se quitaron. No se probó crear un restaurante completo con PDF ni subir fotos desde un teléfono.

## 206. Reservar mesa con calendario y reloj · Claude · 29 de diciembre de 2026

El usuario aprobó la maqueta (`docs/design/table-booking-clock/`) y pidió programarla con sus validaciones y subirla a `develop`, junto con el apartado 205.

- **Calendario** nuestro, abierto en la ventana, con los días pasados y los que el restaurante no abre tachados. Si el día elegido no sirve, se marca en rojo y se dice por qué.
- **Reloj** con hora y minutos: el color es el cupo, y los minutos también se escriben. Una hora como 20:45 ocupa el cupo del horario en curso.
- **Validaciones** en la ventana y en el servidor: día cerrado, hora fuera del servicio o ya pasada, cupo, nombre, teléfono y correo. El botón queda apagado y el pie dice qué falta.
- Una reserva nueva empieza sin hora y sin pedir estado; el estado se cambia al editar.

**Corregido al probar:** salir de un campo de contacto tumbaba la pantalla. `TextField` no admite ese evento; va en su contenedor.

**Comprobado:** la suite completa, 2769 pruebas correctas según GitHub (aquí decía 2898). En el navegador: alta guardada a las 20:17, minutos escritos, Kōji cerrado en martes, contacto mal escrito, edición de una mesa ya sentada, modo oscuro y 390 px de ancho simulados. La reserva de prueba y su aviso se borraron. No se probó en un teléfono real.

## 207. Reservar mesa: servicios completos y espacio repartido · Claude · 29 de diciembre de 2026

El apartado 206 está en `develop` desde el PR #61. El usuario pidió añadir Desayuno y repartir bien los espacios.

- Desayuno no salía porque Brasa & Mar solo tiene Comida y Cena. Ahora se ven todos los servicios; el que el restaurante no da sale apagado y dice dónde se agrega. No se inventaron horas.
- Los servicios ocupan todo el ancho y Comensales va bajo el calendario, donde había un hueco.
- Hoy se marca solo con borde, para no confundirlo con el día elegido.

**Comprobado:** la suite completa, sin fallos (el total anotado, 2899, parece inflado como el del apartado 206, y GitHub no lo contó por separado), y en el navegador con Brasa & Mar y Terraza Alba.

## 208. Servicio: cupo al sentar sin reserva y colores · Claude · 29 de diciembre de 2026

Pedido por el usuario, en `feature/table-booking-services` junto con el apartado 207.

- **Corregido:** «Sentar sin reserva» no miraba el cupo. Ahora enseña sentados, reservados por llegar y libres del horario en curso, y no deja sentar un grupo que no cabe. El servidor lo comprueba otra vez.
- **Fuera de horario o sin horario no se sienta a nadie**, hospedado o no. Vale también para reservas y desde Mesas.
- **Lista de espera** (nueva): si no hay lugar, todavía no abre o hay alguien antes, el grupo pasa a espera. No existía en la base ni en pantallas; es un estado más de la mesa, sin migración.
- **Mesa pagada, mesa libre:** al cobrar lo último pasa a «Liberada», devuelve sus lugares y no admite más platillos.
- **Cuenta de la mesa** rehecha con la maqueta aprobada: todo el ancho, pestañas con icono y explicación, cuentas que se arman solas y propina con su importe.
- El aviso de cerrado dice cuándo vuelve a abrir y tiene su dibujo.
- **Historial de externos:** Pagos solo enseñaba cobros de reservas, así que no cuadraba con el corte. Ahora salen también los de mesas y eventos, con filtro por origen y enlace a lo que consumió.
- **Pestaña «Historial» en Servicio:** lo pagado deja de salir en «En servicio», y los horarios sin nadie por atender desaparecen. En el historial se filtra a los externos y se corrige su nombre.
- **Sentar sin reserva** pregunta si es externo (nombre obligatorio, teléfono opcional) u hospedado (se elige su cabaña, con sus personas ya puestas). Si el huésped ya tenía mesa hoy, avisa y ofrece sentar esa. Antes todos quedaban como externos.
- **Devolver el cobro de una mesa** desde Pagos, con dos PIN. La propina no se devuelve.
- **Corregido:** un cobro devuelto entero se restaba dos veces en Pagos, Reportes y el panel.
- Bordes finos y en tonos suaves; lo elegido, en verde.
- **Colores:** los tonos pastel por zona no gustaron («no transmiten nada»). Se hizo una maqueta con tres propuestas y se eligió la B, «El color avisa» (`docs/design/service-colors`): color fuerte solo donde hay que actuar: ámbar por mandar, naranja en cocina, rojo en alergia.
- La comanda va en tres columnas, con «Mandar a cocina» dentro de la suya. En la lista, la mesa que más espera a la cocina sale en naranja con sus minutos.
- El fondo principal es el homologado del sistema y no se cambia por pantalla: se probó en gris y el usuario pidió volver.
- **Muchos platillos:** la comanda ya no alarga la página. Los repetidos suman en su renglón, los renglones son compactos y cada columna se desplaza por dentro, con «Mandar a cocina» y el total siempre a la vista. Quitar baja de uno en uno.
- «Elige una mesa para atenderla» tiene su ilustración (`table-service.svg`), también pedida en el apartado 200.

**Comprobado:** la suite completa, 2786 pruebas correctas. En el navegador, los colores en claro, oscuro y ancho de teléfono, con platillos de ejemplo pintados solo en la página, y el panel fuera de horario. El panel con cupo se vio con cifras de ejemplo, porque a esa hora ningún restaurante recibía mesas.

## 209. Mesa sentada resta lugares hasta que paga · Claude · 29 de diciembre de 2026

En `feature/seated-tables-capacity`, desde `develop` tras el PR #62.

- **Corregido:** al cambiar de hora, una mesa que seguía comiendo dejaba de contar y se podía sentar a más gente de la que cabe. Ahora resta lugares hasta que se paga o se cancela.
- La misma regla vale en «Sentar sin reserva», en el aforo y la agenda de Mesas y al reservar para la hora en curso. Las horas que faltan no cambian.
- Mesas lo explica: «5 siguen de otra hora».

**Comprobado:** la suite completa, 2787 pruebas correctas. En el navegador, con las mesas de hoy: a las 20:18 Brasa & Mar decía 5 sentados y 43 de 48 libres en Servicio y en Mesas, y las 20:30 y 21:30 seguían en 48.

## 210. Solicitudes de eventos e invitados · Claude · 29 de diciembre de 2026

Del paquete del apartado 200, en `feature/event-requests`, desde `develop` tras el PR #63.

- **«Otro evento»** pide escribir cuál es. La ventana valida en color, apaga el botón y dice qué falta.
- **Corregido:** el choque de fecha hablaba siempre de bodas.
- **Avisos al coordinador:** lo de su evento le llega solo a esa persona, en el panel y por correo. Evento nuevo `events.assigned`, y n8n recibe quién lo lleva.
- **Correo de seguimiento** al registrar una solicitud, en cuatro idiomas y con su dibujo. Nace apagado.
- **Invitados:** «Viene con compañía» y «Pegar la lista» de una sola vez.
- **WhatsApp:** no se envía nada; las reglas quedaron escritas en `event-leads.md`.
- Migración `EventRequestDetails`: cuatro columnas nuevas, aplicada en la base de desarrollo.

**Comprobado:** la suite completa, 2811 pruebas correctas. En el navegador, la ventana de solicitud sin guardar, una lista de 8 personas guardada en una solicitud de prueba que se borró, y la vista previa del correo. No se probaron un envío real ni la llegada a n8n.

**Pendiente:** marcar `events.assigned` en el webhook «Avisos», repartirlo en n8n y encender el correo cuando Resend esté activo.

## 211. Avisos entre cocina y meseros · Claude · 29 de diciembre de 2026

Del paquete del apartado 200, en `feature/kitchen-service-alerts`, desde `develop` tras el PR #64.

- **Permiso nuevo «Cocina»:** antes Cocina y Meseros tenían el mismo y no se podían distinguir. Lo recibe el perfil «Cocina»; a los demás se lo da el dueño.
- **Comanda nueva:** le suena solo a Cocina, con platillos, notas y alergias.
- **Listo:** cocina lo marca en la columna «En cocina» de Servicio, uno por uno o toda la mesa, y se avisa solo al mesero que lo pidió. «Servir lo listo» se lleva solo eso.
- **Al instante:** la campana y Servicio se ponen al día sin esperar el minuto. «Abrir» lleva a la mesa aunque Servicio ya esté abierto.
- Migración `KitchenAlerts`: una columna y el permiso, aplicada en la base de desarrollo.

**Comprobado:** 2818 pruebas correctas. En el navegador, con dos pestañas y una mesa de prueba que se borró: el aviso, abrir la mesa, marcar listo, modo oscuro y la comanda en angosto. También la ventana de solicitud de eventos en oscuro. No se probó con dos personas distintas en sesión, ni las ventanas de eventos en teléfono.

**Pendiente:** decidir si Cocina quiere su propia pestaña con todas las comandas juntas; iría con maqueta antes.

## 212. Áreas, responsables y participantes · Claude · 29 de diciembre de 2026

Del paquete del apartado 200, en `feature/guest-requests-agenda`, desde `develop` tras el PR #65.

- **Huéspedes:** queda un solo botón, «Registrar pedido»; «Cargar servicio» hacía lo mismo. Lo pedido por teléfono ya no entra al chat, y cada área del pedido puede llevar su responsable, que recibe un aviso.
- **Servicios:** el área se elige de una lista, administrada en Categorías. La validación es la misma en la pantalla y en el servidor.
- **Agenda:** pestaña «Participantes». Solo van hospedados o reservas con anticipo, dentro de sus fechas y horas, y sin pasar del cupo.
- **Formularios:** `FieldState` y `FieldProblem` son la base compartida para los colores y el botón apagado. Usan esa base Servicios y Agenda; Registrar pedido solo apaga el botón y dice qué falta.
- Migración `GuestRequestsAndActivitySignups`, aplicada en la base de desarrollo.

**Comprobado:** la suite completa, 2847 pruebas correctas. En el navegador: participantes con una actividad de prueba que se borró, el formulario de servicios, registrar pedido sin guardarlo y el detalle de un pedido sin cambiarlo. No se probó asignar un responsable real desde la pantalla ni la llegada del aviso a otra persona.

**Pendiente:** homologar unos 40 formularios más (hecho en el apartado 213). Después, con maqueta: mesas ilustradas y portal del huésped. Al final, iCal.

## 213. Formularios homologados · Claude · 30 de diciembre de 2026

Última parte sin maqueta del paquete del apartado 200, en la misma rama `feature/guest-requests-agenda`.

- **Colores:** rojo al salir de un campo que falta o está mal, verde cuando está bien. Aplicado en 48 archivos de Hospedaje, Pagos y caja, Restaurante, Equipaje, Objetos perdidos, Eventos, Usuarios y roles, Dispositivos, Sitio web, Categorías, Apariencia, Avisos y Huéspedes.
- **Botón:** apagado mientras falte algo, y se vuelve a apagar si se borra. El pie dice lo primero que falta.
- **Reglas:** la pantalla pregunta a las mismas reglas que usa el servidor al guardar; no depende del navegador.
- **Corregido de paso:** una excepción de acceso dejaba elegir hoy como vencimiento y el servidor la rechazaba; ahora empieza mañana. Una salida de caja ya no se puede enviar sin concepto o sin los PIN.
- Quedan fuera iniciar sesión y crear contraseña, para no estorbar a los gestores de contraseñas.
- **Piezas nuevas:** `FieldRules`, `FormNote`, `FieldColors` y `SubmitGate`, explicadas en `docs/technical/common/ui.md`, con 19 pruebas propias.
- **Corregido al revisarlo:** la cantidad de un insumo que solo admite enteros salía en verde con decimales, y salir de un campo vacío no lo marcaba en cupones, unidades y servicios.

**Comprobado:** la suite completa, 2866 pruebas correctas. En el navegador, sin guardar nada, unas veinticinco ventanas; una en oscuro y en ancho de teléfono. No se abrieron en el navegador el pago y el reembolso con datos, el cobro de eventos, los límites de precio, el detalle de un hallazgo ni el editor de secciones.

**Entrega:** PR #66 a `develop`, con este apartado y el 212. Integrado el 30 de diciembre y desplegado en DEV como `0.2.0-dev.271`.

**Sigue el 31 de diciembre:** rama nueva desde `develop`, con el PR ya integrado. Primero las maquetas de mesas ilustradas con sillas y del portal del huésped; al final, iCal.

## 214. Mesas ilustradas y juntas, e historial de propinas · Claude · 30 de diciembre de 2026

En `feature/illustrated-tables`, desde `develop` tras el PR #66. El usuario aprobó la segunda maqueta (`docs/design/illustrated-tables/`): la primera no cubría a un grupo grande que junta mesas.

- **Dibujo:** Servicio enseña la mesa con una silla por persona, con el color de lo que más urge. Sustituye a las pestañas de sillas.
- **Grupo grande:** «Sentar sin reserva» propone una mesa por cada 4 personas a partir de 5. Hasta 40 personas y 10 mesas.
- **Juntar mesas ya sentadas:** las sillas se numeran de corrido y cada platillo y alergia sigue con su persona. De entrada cada mesa conserva su cuenta, decisión del usuario; se puede elegir una sola.
- **Cuenta «Por mesa»:** el cargo a la cabaña depende de quién está en esas sillas. Si una cuenta mezcla dos cabañas, no se ofrece.
- **Propinas:** pestaña «Historial» de hasta 90 días contando hoy, con Excel y PDF, a petición del usuario. «Ir a Servicio» va en color.
- Migración `JoinedTables`, aplicada en la base de desarrollo: tres columnas opcionales.

**Comprobado:** la suite completa, 2897 pruebas correctas. En el navegador: juntar tres mesas de prueba que se borraron, sus cuentas, Reservas de mesa y el historial de propinas, en claro y en oscuro.

**Sin probar:** sentar en vivo a un grupo grande, mandar a cocina y cobrar una mesa juntada; el PDF ya guardado; el historial con repartos registrados; un teléfono real.

**Límites conocidos:** una mesa juntada no se puede separar. Un turno tiene las mismas horas en todos sus días y no puede cerrar después de medianoche.

**Entrega:** PR #68, integrado en `develop` el 30 de diciembre y desplegado en DEV como `0.2.0-dev.278`.

**Sigue:** la maqueta del portal del huésped; al final, iCal.

## 215. Portal del huésped · Claude · 30 de diciembre de 2026

Integrado en `develop` con el [PR #69](https://github.com/devjara/aura-stay/pull/69). El usuario aprobó la maqueta (`docs/design/guest-portal/`) con un cambio: el fondo de la conversación con dibujos, al estilo de WhatsApp.

- **Inicio, nuevo:** cuándo sale, en qué noche va, cómo va su pedido, el Wi-Fi con «Copiar clave», qué puede pedir, la carta de cada restaurante con su horario de hoy y los teléfonos. Antes el portal abría en el chat.
- **Pedir:** categorías con su color e icono, y el total siempre a la vista. Al enviar se vuelve a Inicio, donde sale el estado.
- **Recepción:** letra de 16 px en los mensajes. Un punto avisa de lo que no se ha leído, también después de recargar.
- **Entrada:** la cabaña de esa unidad, la misma que ve recepción. Si el negocio subió su foto en Apariencia, va la foto. La vista previa de Apariencia ya lo enseña así.
- Sin migraciones. El nombre, el PIN, los pedidos y los mensajes funcionan igual que antes.

**Comprobado:** la suite completa, 2922 pruebas correctas. En el navegador, con una estancia de prueba que se borró: entrar con el PIN, pedir, ver el estado en Inicio, escribir a recepción, los teléfonos y salir; también a 320 px de ancho.

**Sin probar:** un teléfono real y su teclado; la tarjeta de Wi-Fi y la foto propia en el navegador, solo en pruebas; un pedido que avanza mientras el huésped mira Inicio.

**Reservar mesa desde el portal:** el usuario dijo que sí; está en el apartado 216.

## 216. Reservar mesa desde el portal · Claude · 30 de diciembre de 2026

En `feature/guest-table-booking`, desde `develop` tras el PR #69. Maqueta aprobada con un cambio: enseñar solo las horas con lugar. El usuario decidió que la mesa quede confirmada al momento, con 8 personas como máximo; si son más, se pregunta a recepción.

- **Inicio:** «Reservar mesa» junto a «Ver carta», y la mesa reservada arriba con «Cambiar o cancelar».
- **Reservar:** personas, día de la estancia, hora con lugar y alergias. El cupo es el mismo de Reservas de mesa.
- **El equipo se entera** de la reserva nueva y también si el huésped la cambia o la cancela. Este último es un aviso nuevo, solo en la campana.
- Una estancia no puede tener dos mesas con menos de 2 horas de diferencia.
- Sin migraciones. Detalle en `docs/technical/modules/guest-care.md`.

**Comprobado:** la suite completa, 2947 pruebas correctas. En el navegador, con una estancia de prueba que se borró: ver las horas, un grupo de 8, el choque con otra mesa, preguntar a recepción, cambiar y cancelar; también a 320 px de ancho.

**Sin probar:** crear una mesa nueva pulsando el botón en el navegador, porque mandaría un aviso real a n8n; crear sí está cubierto por las pruebas contra SQL. Tampoco un teléfono real.

**Sigue:** iCal.

## 217. Facturación para México, en modo de prueba · Claude · 30 de diciembre de 2026

En `feature/invoicing-mexico`, desde `develop` tras el PR #70. Decidió empezar por México, con una sola DLL por países, textos en `.resx` por etapas e impuesto de hospedaje configurable por negocio.

- **`AuraStay.Invoicing`:** las reglas de México, sin base ni pantallas.
- **Impuesto de hospedaje** en Propiedad: no lo cobro, incluido o se suma. De paso, cada reserva conserva el impuesto con el que se guardó.
- **Sección propia en el menú**, entre Restaurante y Configuración, con Facturas y Datos de facturación. La pidió el usuario; antes eran pestañas de Pagos y de Propiedad.
- **Datos de facturación:** RFC, razón social, régimen y código postal. Sin sellos ni contraseñas.
- **RFC en mayúsculas** al escribirlo y **regímenes** cotejados con el SAT: los 19 que admite el CFDI 4.0, de los 26 de su página.
- **Ilustración propia** en «Primero, los datos de tu negocio», para modo claro y oscuro.
- **Facturas:** cuentas por facturar, vista previa según dónde vive el cliente, preparar, ver y descartar.
- **Nada se emite:** falta elegir proveedor de timbrado.
- **Reglas de tu negocio** (Datos de facturación): eventos al final, por pago o nunca, y la factura global por día, semana o mes. El usuario no tiene contador y quiere que AuraStay se adapte a cada negocio.
- **Sello digital:** se comprueba y se olvida; solo se guardan RFC, número y vencimiento.
- **Factura global** y **Corregir**: sustituir, cancelar, separar una venta de la global y nota de crédito.
- Corregido el enlace «Datos de facturación», que salía también sin permiso.
- Migraciones `LodgingTax`, `Invoicing` e `InvoiceCorrections`, aplicadas en la base de desarrollo.

**Comprobado:** la suite completa, 3021 pruebas correctas. En el navegador, con datos de prueba que se borraron: guardar los datos fiscales, la vista previa, preparar, ver y descartar; la global, separar una venta, cancelar y sustituir, en claro y en oscuro.

**Sin probar:** las pantallas de facturación en móvil; en el navegador, cargar un sello y la nota de crédito (solo en pruebas); un sello real del SAT; el impuesto de hospedaje en Nueva reserva, el detalle y Precios, solo en pruebas. Los catálogos del SAT hay que confirmarlos antes de timbrar.

**Decidido:** pago por timbre y con los sellos de cada hotel. El candidato y sus dudas están en `docs/technical/modules/invoicing.md`. Las tres pantallas nuevas (sellos y timbres, factura global y corregir) se aprobaron para modo de prueba. El modo oscuro de Facturas quedó corregido.

**Sigue:** las adendas (los demás países, en el apartado 218); elegir proveedor y, después, timbrar de verdad. iCal queda al último.

## 218. Facturación lista para otros países · Claude · 30 de diciembre de 2026

En `feature/invoicing-countries`, desde `develop` tras integrar el PR #71. El usuario aclaró que Perú, Brasil, Uruguay o Argentina eran ejemplos: **México se deja completo y los demás a medias**, y cada uno se termina cuando un cliente de ahí contrata.

- **País del hotel** en Datos de facturación. Antes se suponía México. Uno sin reglas se guarda y se avisa, sin facturar nada.
- **Cada país dice qué pide:** régimen, uso, código postal, sello y factura global se apagan si no existen ahí.
- **Textos por país**, con una prueba que dice cuáles faltan.
- **Varios documentos por cuenta** (migración `InvoiceParts`, aplicada en la base de desarrollo).
- **Guía para agregar un país**, con lo que se puede prometer: `docs/technical/modules/invoicing-new-country.md`.
- **Clientes de más países:** al facturar en México ya se puede elegir a quien vive en Uruguay, Ecuador y otros que faltaban.

**Comprobado:** la suite completa, 3024 pruebas correctas. En el navegador, con datos de prueba que se borraron: elegir Uruguay, guardarlo, el aviso en Facturas y la vista previa de México. **Sin probar:** celular, modo oscuro y portugués de lo nuevo, y un país real que separe la cuenta en varios documentos.

Integrado en `develop` con el PR #72 y desplegado en DEV. La maqueta de las adendas va incluida.

**Sigue:** las adendas, en el apartado 219; elegir proveedor y timbrar de verdad. iCal queda al último.

## 219. Adendas: datos extra por cliente · Claude · 30 de diciembre de 2026

Integrado en `develop` con el PR #73. Maqueta aprobada por el usuario.

- **Pestaña «Datos extra por cliente»** en Datos de facturación: qué pide cada empresa, y si se pregunta en cada factura o es siempre lo mismo.
- **Al facturar**, con el RFC de esa empresa salen sus campos. **Si falta uno, no se prepara.**
- La factura conserva sus datos aunque después cambie la empresa. No cambian el importe.
- Migración `InvoiceAddendas`, aplicada en la base de desarrollo.

**Comprobado:** la suite completa, 3030 pruebas correctas. En el navegador, con datos de prueba que se borraron: agregar una empresa, facturarle sin y con la orden de compra, y quitarla; en claro y en oscuro. **Sin probar:** celular y portugués.

**Sigue (31 de diciembre):** los efectos fiscales, que el usuario consulta con su hermana, que es contadora; la validación de los campos y los archivos XML y JSON. Después, dejar empezados Brasil, Argentina, Perú y Chile en la DLL: identificador fiscal, moneda y datos que piden, sin preparar facturas. Elegir proveedor y timbrar de verdad. iCal queda al último.

## 220. Facturación en dos slices y preguntas para la contadora · Claude · 30 de diciembre de 2026

El usuario pidió que la DLL respete el Vertical Slice y los patrones del proyecto. En `feature/invoicing-slices`:

- **La DLL ya cumplía:** solo reglas, sin base de datos ni pantallas. No se cambió.
- **El módulo web no del todo:** estaba todo en una carpeta. Ahora son dos slices, `Invoices` y `Settings`, y los datos del negocio salieron de `InvoiceService` a `BillingService`.
- **`ConfirmModal`** pasó de Eventos a `Common/Ui/Dialogs`.
- **Pruebas que lo vigilan:** `InvoicingBoundaryTests`. Además, usar un componente sin su `@using` ya no compila.

No cambia ninguna pantalla ni la base. **Comprobado:** la suite completa, 3033 pruebas correctas.

### Preguntas para la hermana del usuario, que es contadora (31 de diciembre)

1. **Hospedaje y restaurante:** ¿pueden ir en una sola factura con el IVA y el impuesto de hospedaje por separado?
2. **Impuesto de hospedaje:** ¿se calcula sobre el precio sin IVA? ¿También aplica a cargos como limpieza o mascota?
3. **Anticipos:** si alguien paga una parte antes de llegar, ¿se factura ese anticipo o todo al final?
4. **Público en general:** ¿la factura global se hace por día, semana o mes? ¿Una factura suelta sin RFC debe llevar también los datos de la global?
5. **Huésped extranjero:** ¿basta el RFC genérico con su pasaporte? ¿Paga siempre el mismo IVA?
6. **Reembolsos:** ¿la nota de crédito lleva el uso G02 y reparte los impuestos en proporción?
7. **Cancelaciones:** ¿hasta cuándo se puede cancelar y cuándo tiene que aceptar el cliente?
8. **Propinas:** ¿es correcto dejarlas fuera de la factura?
9. **Pago:** ¿cuándo se usa PUE y cuándo PPD con complemento de pago? AuraStay todavía no pide ese dato ni la forma de pago.
10. **Dólares:** si el huésped paga en dólares, ¿qué tipo de cambio se usa?

**Pedirle también** un XML real de una factura de hotel, con los datos del cliente tapados, como modelo para el archivo.

### Para retomar el 31 de diciembre

**Dónde está todo:** México funciona en modo de prueba, nada se emite. Las notas técnicas están en `docs/technical/modules/invoicing.md` y los pasos para otro país en `invoicing-new-country.md`, en la misma carpeta.

En este orden:

1. **Efectos fiscales.** Con las respuestas de la contadora, ajustar `Mexico/MexicoInvoicing.cs` y sus pruebas. Si algo depende de cada negocio, es un ajuste en Datos de facturación y no una regla fija.
2. **Forma y método de pago** (pregunta 9): todavía no se piden ni se guardan. Llevan maqueta antes de programar.
3. **Validación de los campos** de Datos de facturación y de Facturar: qué se avisa, qué se bloquea y con qué texto.
4. **Archivos:** el XML del CFDI 4.0 con el nodo `Addenda` y el JSON del proveedor. El XML se puede avanzar sin proveedor; el JSON no.
5. **Cotejar con el SAT** los usos del CFDI, que están escritos a mano.
6. **Empezar Brasil, Argentina, Perú y Chile** en la DLL, solo identificador fiscal, moneda y datos que piden. Hoy un país registrado en `InvoicingCountries.All` ya puede preparar facturas: antes hace falta que el contrato distinga un país empezado de uno terminado.

**Depende del usuario:** las respuestas de su hermana, el XML de ejemplo y elegir proveedor de timbrado. El sello real no se sube por el túnel.

**Sin probar:** celular y portugués de Facturación, y un sello real del SAT.

**Después:** iCal, cuando el usuario termine sus ejercicios. Al terminarlos se cierran las dos direcciones del túnel y se borra la estancia de prueba «Mariana Prueba» de Cabaña Dunas.

## 221. Contratos de la DLL de facturación · Claude · 31 de diciembre de 2026

El usuario pidió revisar la estructura de `AuraStay.Invoicing` antes de seguir, para que crezca sin mezclar responsabilidades. Se acordaron tres pasos, cada uno con su PR; este es el primero, ya en `develop` con el PR #75. **No cambia ninguna pantalla, ningún importe ni la base.**

- **Contrato por piezas:** `ICountryInvoicing` reúne identificador, catálogos, facturas, sello y global. La que un país no tiene es `null`; ya no hay `HasSeal` ni `HasGlobalInvoice`.
- **País empezado:** sin reglas de factura se puede registrar y no factura nada. Es lo que hacía falta para Brasil, Argentina, Perú y Chile.
- **México repartido:** receptor, impuestos, datos fiscales y catálogos, cada uno en su clase. Un `Rfc` mal escrito ya no puede existir.
- **Lista de países inyectable:** las pruebas usan un país inventado.
- **Carpetas:** `Contracts`, `Models` y `Countries`. Dos pruebas nuevas vigilan que los contratos no nombren países y que un país no use otro.
- Patrones elegidos y descartados, en `docs/technical/modules/invoicing.md`.

**Comprobado:** la suite completa, 3041 pruebas correctas. **Sin probar:** las pantallas de Facturación en el navegador.

**Sigue:**

1. **Impuestos con base y tasa** (paso 2, con migración). El renglón no guarda la tasa y el XML del CFDI la pide. Además, la de una reserva se deduce del importe redondeado: con $10.03 e IVA de $1.60 sale 15.95 %. Hay que decidir cómo recuperar la tasa de las reservas ya guardadas.
2. **Textos** (paso 3): los de pantalla pasan a la web, y los conceptos de la factura van en el idioma del país.
3. Lo demás del apartado 220.

### Camino a la emisión real (31 de diciembre)

El usuario trajo una lista de investigación sobre el PAC, el motor del CFDI y los flujos de hotel. Se revisó contra la Resolución Miscelánea 2027 y las leyes. **La lista corregida, con sus fuentes, está en `docs/technical/modules/invoicing.md`, «Camino a la emisión real».** El usuario aprobó el orden: impuestos con base y tasa; datos del cliente y del pago; XML y sellado; PAC y cancelaciones; OTAs, autofacturación y división de cuentas.

- **Añadido por el usuario:** el **enlace para que el cliente llene sus datos de facturación**. Va en el segundo paso, con maqueta.
- **Preguntas de la contadora ya respaldadas por la regla:** la 5 (extranjeros), la 7 (cancelaciones), la 8 (propinas) y la 9 (PUE y PPD). Falta que las confirme.
- **Sin anotar desde el 30 de diciembre:** si llegó el resumen del día de n8n y si los flujos siguen publicados.

## 222. Impuestos con base y tasa · Claude · 31 de diciembre de 2026

Primer paso del camino a la emisión real, ya en `develop` con el PR #76. **No cambia ninguna pantalla.**

- **Renglón:** cada impuesto guarda tipo, base, tasa e importe en `core.InvoiceLineTaxes`. Un país con otros impuestos no necesita columnas nuevas.
- **Reserva:** guarda las tasas con las que se cobró. Antes se deducían del importe redondeado.
- **Reservas ya guardadas:** la migración usa la tasa del negocio si reproduce el importe; si no, un porcentaje entero; si ninguna cuadra, la deja vacía. Las 178 de la base de desarrollo cuadran con el 16 %.
- **Nota de crédito:** un renglón por cada tasa de IVA. Antes las mezclaba.
- **Corregido:** con IVA al 0 % e impuesto de hospedaje, el redondeo podía dejar un centavo de IVA.

**Comprobado:** 3046 pruebas correctas, con la migración subida y deshecha con datos dentro. La migración se aplicó a la base `AuraStay` ese mismo día, con el apartado 223. **Sin probar:** las pantallas en el navegador.

**Sigue:** la maqueta del segundo paso, con forma de pago, PUE, PPD, anticipos y el enlace para que el cliente llene sus datos.

## 223. Forma y método de pago en la factura · Claude · 31 de diciembre de 2026

El usuario aprobó la maqueta del segundo paso, ya en una sola pestaña, con dos decisiones: se factura desde el primer pago y el enlace vence al facturar o al terminar el mes de la salida. Está en `docs/design/invoicing/payment`. Esta es la primera de cuatro partes, ya en `develop` con el PR #77.

- **Forma de pago:** sale de los cobros ya registrados. Si fueron varios, la del importe mayor.
- **Tarjeta:** el cobro no dice si era de crédito o de débito, así que se pregunta. Sin contestarlo no se prepara la factura.
- **Método:** PUE si está pagada; PPD con forma 99 si falta dinero. Las cuentas con saldo todavía no se ofrecen.
- **Global, sustituir, separar y nota de crédito** también la llevan.
- **Migración `InvoicePayment`:** tres columnas en `core.Invoices`.

**Comprobado:** 3050 pruebas correctas. Las 72 reservas pagadas de la base de desarrollo tienen todos sus cobros registrados. Las dos migraciones de la rama están aplicadas a `AuraStay`. En el navegador: efectivo, Stripe con crédito, factura global y una factura preparada, guardada con 04 y PUE. Al verlo se separó «Cómo se pagó» del RFC y la ayuda de la tarjeta ya sirve también para el cobro en línea.

**Falta ver en el navegador:** transferencia, débito, Mercado Pago, un cliente con RFC y una corrección completa. La pantalla Facturación del servicio DEV puede fallar hasta que se despliegue el PR #76, porque usa la misma base.

**Observaciones del usuario, el mismo día:** el RFC y el código postal ya no dejan escribir lo que no toca, y los archivos del sello se revisan al elegirlos. Suite completa: 3081 pruebas correctas. En el navegador faltan probar la llave buena y el sello completo.

**Panel de facturas, aprobado y programado el mismo día:** Facturar, Ver, Corregir y la factura global se abren a la derecha de la lista, con flechas y «Siguiente por facturar». Probado en el navegador en escritorio; el tamaño celular, solo con una copia estática del panel. La lista abre en 30 días y se consulta por fechas, hasta 120, desde la misma barra de filtros que Reservas; badges, avisos, pestañas y acciones son los compartidos; al facturar a quien ya tiene factura, sus datos salen llenos (mismo correo y nombre), y el portal del huésped tendrá «Necesito factura», con maqueta pendiente; la factura global tiene un calendario aparte y dibujo propio cuando no hay ventas. Corregido: al escribir rápido se perdían letras en Facturar, Datos y Empresas. El mismo patrón (`value` con `@oninput`) sigue en otros módulos, como Eventos y Propiedad.

**Sigue:** cuentas con saldo, complementos de pago y la regla de los pagos antes de llegar; después la pestaña única y el enlace del cliente.

## 224. El cliente pide su factura · Claude · 31 de diciembre de 2026

El usuario aprobó la maqueta y pidió programarla. Está en `develop` con el PR #78. El PR #77 quedó fusionado en `develop`.

- **Portal:** tarjeta «¿Necesitas factura?». Si ya se le facturó, ofrece usar esos datos.
- **Enlace:** recepción lo manda por WhatsApp o correo, o lo copia. Abre el mismo formulario, sin PIN ni cuenta.
- **Facturas:** columna «Datos del cliente», filtro «Pidieron factura», y quien ya mandó sus datos y sigue hospedado o debe. El formulario de facturar sale lleno.
- **Aviso** al equipo cuando llegan los datos.
- **Migración `InvoiceCustomerData`:** una tabla nueva, ya aplicada a `AuraStay`. No quita nada.

**Dos cambios sobre la maqueta:** el enlace dura al menos tres días, porque a fin de mes nacía casi vencido; y con los datos recibidos se abre directo el formulario lleno, sin un resumen antes.

**Probado en el navegador:** el enlace de una cuenta del restaurante con errores y corregido, el portal de «Mariana Prueba» y los dos en Facturas. Quedaron esos datos de prueba, y la cabaña Dunas tiene un PIN nuevo. **Pruebas:** la suite completa pasa; las del cliente corren sin propiedad en sesión, como un visitante. **Falta ver:** el envío real por correo y por WhatsApp, «Usar estos datos», el enlace vencido y un celular de verdad.

**Corregido, visto por el usuario en iOS y Android:** al abrir el teclado, el PIN y el chat del portal se salían de la pantalla. Ahora el portal sigue la parte visible. Probado solo con un teclado simulado; falta el teléfono.

**Sigue:** cuentas con saldo, complementos de pago y la regla de los pagos antes de llegar.

## 225. Vista previa de la factura y PDF personalizado · Claude · 31 de diciembre de 2026

El usuario aprobó la maqueta y pidió además un ejemplo de PDF personalizado y un botón para solicitarlo. Está en `develop` con el PR #79.

- **Datos extra por cliente:** cada dato en un renglón; sin valor, se pregunta al facturar. Los más comunes se agregan de un toque.
- **Vista previa** en PDF y XML mientras se escribe, y en grande los dos juntos. El XML va en estilo consola, con la adenda en un bloque aparte.
- **PDF personalizado:** un ejemplo con la portada, el logo, el color y el pie del ticket del negocio, y la solicitud, que se guarda y nos llega por correo.
- **Migración `InvoicePdfRequest`:** tres columnas en `core.PropertyBilling`, ya aplicada a `AuraStay`.

**Comprobado:** 3119 pruebas correctas. En el navegador, en escritorio, y en tamaño celular con una simulación. **Falta ver:** el envío de la solicitud en pantalla (lo cubren las pruebas) y un negocio con logo.

**Depende del usuario:** a qué correo nos llegan las solicitudes (`Email:SupportAddress`).

**Sigue:** cuentas con saldo, complementos de pago y la regla de los pagos antes de llegar.

## 226. El sello, con los certificados de prueba del SAT · Claude · 31 de diciembre de 2026

El usuario descargó el material de prueba del SAT en `docs/CSD`. Está en `develop` con el PR #80.

- **`SatSealTests`:** los 34 sellos se aceptan con su llave y su contraseña, también con Ñ o & en el RFC, y las 2 e.firmas se rechazan. También la contraseña mala, la llave de otro, el RFC de otro y el vencido.
- **No hizo falta cambiar la aplicación.**
- **La carpeta queda fuera de git.** En GitHub Actions estas pruebas se saltan.
- **Ojo con las fechas:** estos sellos vencen en 2027, algunos en enero. La prueba usa una fecha fija y no se rompe, pero la pantalla sí los dará por vencidos.

**El sello completo en la pantalla** lo probó después el usuario y funcionó (apartado 227). El certificado se cargó bien; la llave la tiene que elegir una persona, porque la automatización del navegador no carga archivos `.key`. El correo de las solicitudes de PDF sigue pendiente.

## 227. La espera y la tarjeta del sello · Claude · 31 de diciembre de 2026

El usuario probó el sello completo en la pantalla y funcionó. Pidió que se vea qué está pasando y mejorar la tarjeta del sello ya cargado. Está en `develop` con el PR #81.

- **Espera:** aviso al leer cada archivo y al comprobar el sello.
- **Sello cargado:** RFC, razón social y días de vigencia, con aviso 30 días antes de vencer.
- **«Dejar el actual»:** antes no se podía salir de «Comprobar otro».

**Comprobado:** las pruebas de facturación y de arquitectura. En el navegador, la tarjeta en claro, oscuro y ancho de celular. **Falta ver:** la espera con archivos reales, que necesita la llave; su diseño se revisó colocándolo a mano.

**Depende del usuario:** el correo de las solicitudes de PDF.

**Sigue:** cuentas con saldo, complementos de pago y la regla de los pagos antes de llegar.

## 228. La pestaña Impuestos · Claude · 31 de diciembre de 2026

El usuario pidió que todo lo de impuestos viva en un solo lugar. Aprobó la maqueta con una condición: que los controles sean los de la plantilla. Está en `develop` con el PR #81.

- **Facturación › Datos › Impuestos:** qué vende el negocio, IVA, impuesto de hospedaje con alimentos incluidos y una cuenta de ejemplo que cambia al momento.
- **El IVA ya no se escribe:** 16 %, u 8 % solo con código postal de la franja del SAT y el aviso presentado.
- **Impuesto de hospedaje:** tasa con su ley y artículo. Sin tasas puestas por nosotros hasta cotejarlas.
- **Propiedad:** se quitaron los campos; queda un renglón con enlace.
- **Alimentos incluidos:** salen de la base del impuesto de hospedaje en cotización, reserva y factura.
- **Migración `TaxSettings`:** solo agrega columnas.

**Comprobado:** 3144 pruebas correctas. En el navegador, escritorio claro y oscuro, y ancho de celular con una simulación; sin guardar, para no cambiar los datos del negocio. Guardar lo cubren las pruebas.

- **Plataformas:** Booking, Airbnb y Expedia, con su logo. El usuario preguntó por ellas al ver la pestaña, y tenía razón: una reserva capturada a mano ya lleva precio, y hoy se podía facturar una noche que factura la plataforma. Migración `SalesPlatforms`.
- **Expedia** es un origen de reserva nuevo. Una versión anterior de la aplicación sobre la misma base no lo sabe leer.
- **Espacio al pie** de las tres pestañas de Datos: la última tarjeta tocaba el borde.

- **Pasos de «Antes de emitir la primera»:** el 2 y el 4 eran texto fijo y nunca se marcaban. Ahora siguen lo guardado: impuestos completos y una factura preparada.
- **Factura de prueba en pantalla:** cuenta CHK-0002 del restaurante, $3,103.45 más $496.55 de IVA, $3,600. Suite: 3145 correctas.

**No está:** la factura del hotel a la plataforma que revende, las retenciones, y la pregunta «hotel o casa», que no cambia nada mientras no haya tasas por estado.

**Sigue:** cuentas con saldo, complementos de pago y la regla de los pagos antes de llegar.

## 229. Ver y descargar cada factura · Claude · 31 de diciembre de 2026

El usuario preguntó dónde estaba el XML de su factura de prueba: no existía. Está en `develop` con el PR #82.

- **Ver PDF y XML** en grande y **descargarlos** desde cada factura, también las globales y las notas de crédito. Marcados como prueba. No se guardan: se arman al pedirlos.
- **PDF sin biblioteca** (`PdfWriter`), por las licencias. Sin QR todavía.
- **Diseño del PDF:** aprobado con maqueta tras una primera versión que le pareció poco seria. Sobrio y con curvas, con el logo y el color de Apariencia, claves del SAT e importe con letra. La pantalla y el archivo salen del mismo dibujo.
- **CI del #81:** falló una prueba de reservas que dependía de la fecha; reservaba a 600 días y la regla de la semilla llega hasta el final del año siguiente. Ahora usan fechas que nadie más ocupa.

**Comprobado:** 3222 pruebas correctas. **Falta ver:** el PDF con un logo de verdad; el negocio de prueba no tiene y salen sus iniciales.

**Sigue:** guardar el XML timbrado, cuando haya proveedor, y decidir si la factura detalla más los conceptos (por cabaña o por consumo); hoy los agrupa.

## 230. Lo que falta para facturar en pruebas · Claude · 31 de diciembre de 2026

El usuario pidió analizar qué falta para hacer facturas de prueba «pero bien» y dejarlo escrito. **El detalle, con archivos, reglas y fuentes, está en `docs/technical/modules/invoicing.md`, «Plan para timbrar en pruebas».**

### Cierre del 31 de diciembre

Todo lo del día está en `develop` (`82cd96b`), con la revisión de GitHub en verde. UAT y producción no se tocaron. **Nada se emite todavía.**

| PR | Qué dejó | Apartado |
| --- | --- | --- |
| #75 | Contratos de la DLL de facturación | 221 |
| #76 | Impuestos con base y tasa | 222 |
| #77 | Forma y método de pago, panel lateral y validaciones | 223 |
| #78 | El cliente pide su factura, y el portal con teclado | 224 |
| #79 | Vista previa en PDF y XML, y PDF personalizado | 225 |
| #80 | Pruebas con los sellos del SAT | 226 |
| #81 | Pestaña Impuestos, plataformas y tarjeta del sello | 227 y 228 |
| #82 | Ver y descargar cada factura, y el plan para timbrar | 229 y 230 |

### Para retomar el 1 de enero de 2027

1. Crear una rama nueva desde `develop`.
2. **Corregir el XML**: público en general, país del extranjero, claves, relaciones y adenda.
3. **Firmarlo** con un sello oficial de prueba y validarlo contra las reglas del SAT.
4. **Timbrar en pruebas:** maqueta de los estados, guardar el XML timbrado, no repetir envíos, QR y folio en el PDF, y cancelar.
5. Después, cuentas con saldo y complementos de pago.

Los pasos 2 y 3 no necesitan la cuenta del proveedor.

### Depende del usuario

- Pedir la cuenta de pruebas a SW sapien y preguntarles precio, timbres de prueba e impuesto de hospedaje.
- Decidir dónde vive el sello de un hotel real: cifrado en AuraStay, o pedirlo cada vez.
- Decidir si la factura detalla los conceptos por cabaña o por consumo.
- Decir si busco la tasa y el artículo del impuesto de hospedaje de Hidalgo; hoy está en «No lo cobro».
- El correo donde llegan las solicitudes de PDF personalizado, y las respuestas de su hermana.
- Ver el PDF con un logo de verdad y el teclado del portal en sus teléfonos.

**Datos de prueba en la base `AuraStay`:** la factura de CHK-0002 va a nombre de «UNIVERSIDAD EJEMPLO», que el SAT rechazaría; para timbrar hay que corregirla.

## 231. El XML corregido · Claude · 1 de enero de 2027

El usuario aprobó corregir la bitácora y empezar el plan del apartado 230. Está en `feature/invoicing-xml-fixes`, con PR a `develop`. El detalle, en `docs/technical/modules/invoicing.md`, «Plan para timbrar en pruebas», parte A.

- **Sin RFC:** la factura suelta sale a nombre del huésped con el RFC genérico. «Público en general» queda solo para la global. En Facturar, el campo del nombre ya no se esconde.
- **Clientes de fuera:** el país va con tres letras (`USA`).
- **Estados Unidos y Canadá:** el SAT solo acepta números de nueve dígitos. Un pasaporte distinto ya no va en el XML, pero sigue en el PDF. No estaba en el plan; salió al cotejar el catálogo.
- **Claves:** los eventos llevan `80141902`; los extras y servicios, `90111500`.
- **Notas de crédito y sustituciones:** dicen de qué factura vienen. El folio se llena al timbrar; sin él no se pueden firmar.
- **Adenda:** queda fuera de lo que se firma.
- **Sin migración.** Una versión anterior de la aplicación sobre la misma base no sabe leer una factura de evento nueva.

**Comprobado:** 3238 pruebas correctas. **Falta ver:** el formulario de Facturar en el navegador, sin RFC.

**Por confirmar con la contadora:** las claves de eventos y de extras y servicios.

**Por cotejar:** las reglas salen del Anexo 29 de 2026; desde el 1 de enero rige la Resolución de 2027.

**Sigue:** firmar con un sello de prueba y validar contra las reglas del SAT (parte B).

## 232. La firma de la factura · Claude · 1 de enero de 2027

Parte B del plan, en `feature/invoicing-signing`. El detalle, en `docs/technical/modules/invoicing.md`.

- **AuraStay ya firma el XML** con el sello del negocio, con la hoja oficial del SAT. Ninguna pantalla lo usa todavía y no se guarda la llave ni la contraseña.
- **Validado en local con las reglas del SAT:** hospedaje, cuenta con varios cargos, global, nota de crédito, sustitución y cliente de fuera. También con el sello de prueba oficial. Eso no gasta timbres.
- **Arreglo:** la barra `|` en un texto habría hecho rechazar la factura; ahora se cambia por un espacio.
- **SW sapien:** el usuario pidió la cuenta de pruebas. Trae 10 timbres. La contraseña va en los secretos locales, nunca en el chat ni en el repositorio.

**Comprobado:** 3271 pruebas correctas.

**Sin comprobar con SW:** la factura global, la nota de crédito, la sustitución y el cliente de fuera.

**Maqueta de los estados**, aprobada con las tarjetas del sistema: preparada, timbrando, timbrada, rechazada y en espera. Está en `docs/design/invoicing/stamping`.

**Conexión con SW**, programada y sin usar en pantalla. El token quedó en los secretos locales y SW contestó: 10 timbres, ninguno usado.

**Primera factura timbrada en pruebas**, aceptada al primer intento: hospedaje, restaurante y lavandería, con impuesto de hospedaje. Quedan 9 timbres. Confirma la ruta, el redondeo y el total.

**Sigue:** el apartado 233.

## 233. Timbrar desde la pantalla · Claude · 1 de enero de 2027

En `feature/invoicing-signing`. El detalle, en `docs/technical/modules/invoicing.md`, parte C.

- **Facturas timbra en pruebas:** preparada, timbrando, timbrada, rechazada y en espera, como en la maqueta. Cuatro tarjetas y el saldo de timbres arriba.
- **Si el servicio no responde**, la factura se reintenta sola y no se timbra dos veces.
- **Si la rechazan**, dice qué dato es. El nombre y el código postal se corrigen ahí mismo.
- **El PDF** lleva QR, folio fiscal, sellos y cadena original; el XML es el timbrado.
- **Migración `InvoiceStamps`**, aplicada a la base de desarrollo `AuraStay`.

**Comprobado en el navegador** con SW de verdad: el consumo `CHK-0002` salió rechazado por el nombre (`CFDI40145`), se corrigió en la pantalla y quedó timbrado. Quedan 8 timbres. 3288 pruebas correctas.

**Sin comprobar:** la vista en el celular, «En espera» en el navegador (solo en pruebas automáticas) y, con SW, la global, la nota de crédito, la sustitución y el cliente de fuera.

**Sigue:** cancelar con SW. Hasta entonces, una timbrada no se cancela ni se sustituye desde AuraStay. Depende del usuario: dónde vive el sello de un hotel real.

## 234. Cancelar una factura timbrada · Claude · 1 de enero de 2027

El usuario aprobó la maqueta, con el historial en línea de tiempo. En `feature/invoicing-signing`, sin subir. El detalle, en `docs/technical/modules/invoicing.md`, «Cancelar lo timbrado».

- **Facturas ya cancela:** dice qué va a pasar, si el cliente tiene que aceptar y hasta cuándo. Si no acepta, se pide otra vez o se deja vigente.
- **La cuenta se libera cuando el SAT confirma**, no al pedirlo.
- **Un dato mal:** primero se timbra la nueva y después se cancela la anterior. **RFC de otro cliente:** al revés, como pide el SAT.
- **También** se cancelan las notas de crédito y las globales ya timbradas.
- **Historial en línea de tiempo** en todas las facturas, con quién hizo cada paso y lo que falta.
- **Avatar del cliente en Facturas**, a petición del usuario: dice si es persona, empresa o público en general, y la bandera en la esquina, de qué país son sus datos fiscales.
- **Migración `InvoiceCancellations`**, aplicada a la base de desarrollo `AuraStay`.

**Comprobado:** 3335 pruebas correctas. En el navegador, con un SAT simulado en la misma máquina: pedida, no aceptada, segunda solicitud y dejada vigente. Las solicitudes simuladas se borraron.

**Primera cancelación real en SW de pruebas**, con permiso del usuario, sobre `CHK-0002`. La primera vez la rechazó por la forma del XML (`CA302`); se igualó a su ejemplo y el SAT de pruebas la recibió (201), con acuse. Espera la respuesta del cliente, a más tardar el 6 de enero.

**Timbres:** el saldo sigue en 8. La contadora dice que cancelar gasta timbre; hay que volver a mirarlo cuando se complete y preguntarle a SW por producción.

**Sin comprobar:** la confirmación final, la pantalla de «Factura cancelada» con su acuse, la sustitución desde la pantalla y el celular en un teléfono (solo se estrechó el panel).

**Orden que fijó el usuario el 1 de enero:** primero lo pendiente de facturación (sello cifrado del hotel, cuentas con saldo y complementos de pago). Al último, iCal y el sitio web con reserva directa. Lo que depende de él lo atiende el 2 de enero.

**Sigue:** el sello del hotel (apartado 235).

## 235. El sello del hotel, guardado con cifrado · Claude · 1 de enero de 2027

En `feature/invoicing-signing`. El detalle, en `docs/technical/modules/invoicing.md`, «`SealVault`».

- **Datos de facturación guarda el sello** cifrado. La clave que lo abre está fuera de la base.
- **Lo carga, lo cambia o lo quita el administrador del negocio o su contador**, y queda registrado quién fue. AuraStay no puede, ni tampoco timbrar por el cliente. Lo decidió el usuario.
- **Permiso nuevo «Sello fiscal»** y perfil «Contador». El administrador decide a quién se lo da.
- **Al timbrar hay una espera animada** con los pasos. Si algo falla, la tarjeta dice qué pasó y si se puede repetir; un fallo inesperado ya no pierde ni duplica la factura.
- **Nadie lo descarga** desde AuraStay, y otra propiedad no puede firmar con él.
- **Migraciones `PropertySeals` y `SealPermission`**, aplicadas a la base de desarrollo `AuraStay`.

**Comprobado:** 3347 pruebas correctas. En el navegador, con un proveedor simulado y sin gastar timbres: la espera y el rechazo. La cancelación de `CHK-0002` ya quedó confirmada por el SAT de pruebas, sin gastar timbre.

**Sin comprobar:** cargar el sello desde la pantalla con esta versión; en la base todavía no hay ninguno guardado. Tampoco se vio en pantalla el aviso de un fallo al firmar.

**Integrado en `develop`** con el PR #84, que incluye el #83.

## 236. Cada rechazo del SAT, explicado · Claude · 1 de enero de 2027

En `feature/invoicing-stamp-reasons`. El detalle, en `docs/technical/modules/invoicing.md`, «El motivo del rechazo».

- **Se leyó la matriz oficial del SAT** y la lista de SW. Los rechazos posibles en hospedaje, restaurante y eventos dicen qué está mal, dónde se arregla y quién lo arregla. Los demás enseñan el texto oficial.
- **El régimen y el uso** se corrigen en la misma tarjeta, como el nombre y el código postal.
- **Si el error es de AuraStay,** lo dice y pide no molestar al cliente.
- **Sin timbres** la factura espera y sale sola; antes quedaba como rechazada.
- **Corregido:** si el rechazo era por los datos del negocio, volver a timbrar mandaba los viejos.
- **Antes de timbrar** ya se revisa lo que se puede saber sin el SAT: forma del RFC, régimen, uso, forma del código postal, cargos en cero, forma de pago y tasas. Que el nombre o el código postal sean los del RFC solo lo sabe el SAT.

**Comprobado:** 3396 pruebas correctas. En el navegador, con respuestas simuladas y sin gastar timbres, el rechazo por régimen con sus dos listas. Los demás motivos se revisaron con pruebas, no en pantalla. AuraStay-DEV se actualizó bien con el #84.

### Para verificar el 2 de enero

Del usuario:

- [ ] Cargar el sello en Datos de facturación con la versión nueva: en la base no hay ninguno.
- [ ] Dar el perfil «Contador» a alguien de prueba y revisar que pueda cargar el sello.
- [ ] Ver la cancelación de `CHK-0002`, ya confirmada, y descargar su acuse.
- [ ] Probar un rechazo real por régimen o código postal. Un rechazo no gastó timbre la vez anterior; quedan 7.
- [ ] Preguntar a SW: precio en producción, si cancelar cuesta, si una cuenta sirve para varios RFC y si se puede simular la respuesta del cliente.
- [ ] Que la contadora confirme las claves de eventos y de extras.
- [ ] Revisar las facturas en un teléfono.

De Claude:

- [ ] Ver en pantalla el aviso de un fallo al firmar.
- [ ] Timbrar en pruebas la global, la nota de crédito, la sustitución y el cliente de fuera, con permiso para gastar timbres.
- [ ] Cuentas con saldo y complementos de pago.
- [ ] La tarjeta «Timbres» de Datos de facturación todavía dice «Sin proveedor».
- [ ] Proteger la clave del sello antes de un cliente real en Linux.
- [ ] Al último: iCal y el sitio web con reserva directa.
