# AuraStay — Progreso

**Fecha:** 24 de noviembre de 2026
**Estado al cierre:** compila con 0 errores y 0 warnings · 150/150 tests en verde · aplicación detenida

Resumen de todo lo construido hoy, en el orden en que se hizo. Para el detalle
técnico de cada pieza, el [`README.md`](README.md) es la referencia; esto es la
bitácora: qué se hizo, qué se decidió y por qué, y qué quedó pendiente.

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
Hoy están activas **Reservas** y **Disponibilidad**.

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

**Dos falsas alarmas propias**, corregidas en su momento: se afirmó que el
backdrop del panel no atenuaba (la inspección del DOM probó que sí) y que los
checkboxes de extras estaban rotos (un script propio los había pulsado dos
veces).

## Incidencias de la sesión

- **Bloqueo de `AuraStay.Web.exe`.** Dejar la aplicación corriendo bloquea el
  binario y rompe la compilación siguiente (`MSB3027`/`MSB3021`). Se detiene el
  proceso antes de cada build.
- **El `README.md` se vació** por un `perl -0pi` mal construido (manipular
  `@ARGV` dentro de una edición in-place). Se recuperó íntegro del fichero
  temporal donde había acabado el contenido. **El repositorio no tiene git**,
  así que no había red de seguridad: conviene inicializarlo.

---

## Estado de las pruebas

**150 tests, todos en verde.**

| Área | Tests | Qué cubren |
|---|---|---|
| `tests/.../Common/` | 101 | Saneado y validación: teléfonos (incluidos los internacionales: longitud por país, lada pegada dentro del número, agrupación, enlaces, país comodín), nombres, correos (con el string exacto de basura que se colaba), códigos, invisibles |
| `tests/.../Availability/` | 39 | 15 de geometría de medias celdas (con un barrido que comprueba que ningún tramo pinta fuera de la ventana en 7, 14 o 30 días) y 24 del servicio |
| `tests/.../Bookings/` | 10 | El seed: canales, estados, volumen, doble ocupación imposible, importes, alojados, teléfonos |

Además de los tests, las dos vistas se verificaron en el navegador: apertura
del detalle, alta de punta a punta con huésped extranjero
(`AUR-2026-0169 · Mary O'Connor · +1 305 555 0123`), arrastre y creación de
bloqueos, filtros, navegación de fechas, columna fija al hacer scroll, y modo
oscuro.

---

## Lo que queda

| Pendiente | Nota |
|---|---|
| `AppDbContext`, esquemas y migraciones | Los servicios mock ya tienen firma `async` para que el cambio no toque los componentes |
| 7 vistas operativas restantes del panel | Tarifas, cupones, unidades, pagos, iCal, reportes, bloqueos manuales |
| Minimal APIs de las 4 pieles | — |
| Wiring en `Program.cs` | EF, MediatR, FluentValidation, SignalR |
| **Inicializar git** | Hoy no hay historial ni forma de deshacer |

Dos cosas hardcodeadas a propósito, a la espera del módulo CMS:
el switch `whatsapp_enabled` y la cultura monetaria (`es-MX`, centralizada en
`Money.cs` para cuando haya multi-moneda).
