# AuraStay — Progreso

**Última sesión:** 25 de noviembre de 2026
**Estado al cierre:** compila con 0 errores y 0 warnings · 261/261 tests en verde
**Rama:** `bloqueos-manuales-y-reglas-de-tarifa`, 1 commit por delante de
`main`, sin fusionar · **sin remoto configurado**

Bitácora por sesiones, en el orden en que se hizo cada cosa. Para el detalle
técnico de cada pieza, el [`README.md`](README.md) es la referencia; esto es la
bitácora: qué se hizo, qué se decidió y por qué, y qué quedó pendiente.

> **Revisado el 26 de noviembre de 2026** contra el repositorio: build y tests
> reproducidos, cada decisión descrita comprobada en el código, y corregidos
> tres datos desfasados —el commit de cierre, el número de entradas de menú
> inertes y la supuesta centralización de la cultura monetaria— más cuatro
> hallazgos que no estaban anotados.

| Sesión | Secciones | Commit al cierre |
|---|---|---|
| 24 de noviembre de 2026 | 1 – 7 | `92c6cf2` |
| 25 de noviembre de 2026 | 8 – 9 | `e6e301d` |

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
| `RateRuleKpis` se comparaba por referencia | Un `record` con un miembro `IReadOnlyList<>` usa el comparador por defecto de ese miembro, que para una lista es igualdad de referencia: dos cálculos del mismo estado salían distintos. Un record que promete semántica de valor y no la cumple es peor que una clase que no la promete. Lo cazó el test `Los_kpis_no_cambian_al_filtrar`; se escribieron `Equals` y `GetHashCode` a mano | Comentario en `RateRuleKpis.cs` |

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
  detener el proceso antes.

---

## Estado de las pruebas

**340 tests, todos en verde.**

| Área | Tests | Qué cubren |
|---|---|---|
| `tests/.../Common/` | 175 | Saneado y validación (101): teléfonos (incluidos los internacionales: longitud por país, lada pegada dentro del número, agrupación, enlaces, país comodín), nombres, correos (con el string exacto de basura que se colaba), códigos, invisibles. Autenticación (31): política de contraseña y su traducción a `IdentityResult`, freno de intentos, redirección local. Identity (21): los claims del dominio, que el aislamiento lee lo que la fábrica escribe, y las seis ramas del interceptor del sello. Aislamiento multi-propiedad (23): la claim de propiedad y el SQL que sale de ella |
| `tests/.../Availability/` | 39 | 15 de geometría de medias celdas (con un barrido que comprueba que ningún tramo pinta fuera de la ventana en 7, 14 o 30 días) y 24 del servicio |
| `tests/.../ManualBlocks/` | 42 | 9 de fases y recorte de noches, 13 del filtro, 20 del servicio: las tres ramas de liberar, todo-o-nada del lote, editar sin chocar consigo mismo, KPIs estables al filtrar e invariantes del seed |
| `tests/.../RateRules/` | 69 | 20 de modelo (vigencia inclusiva, máscara de días, traslape que mira días, porcentaje contra la base), 16 del filtro (los 5 estados y los 4 grupos de días) y 33 del servicio: resolución por prioridad y desempate, que el veredicto del aviso coincida con quien cobra, alta en lote, edición que no refresca la fecha de alta, apagado, borrado y KPIs |
| `tests/.../Bookings/` | 10 | El seed: canales, estados, volumen, doble ocupación imposible, importes, alojados, teléfonos |

### La cobertura está invertida respecto al riesgo

El reparto de arriba no sigue al tamaño del código:

| Slice | Código | Tests |
|---|---|---|
| `Availability` | 3.391 líneas | 504 líneas · 39 tests |
| **`Bookings`** | **2.932 líneas** | **205 líneas · 10 tests, solo el seed** |
| `RateRules` | 2.694 líneas | 1.148 líneas · 69 tests |
| `ManualBlocks` | 1.066 líneas | 779 líneas · 42 tests |

Bookings es el segundo slice más grande y el peor probado, y es el que guarda
los tipos que usan todos (`Unit`, `Money`, `Booking`) y `PricingEngineMock`,
que **no tiene ni una referencia en tests**. La cotización del modal de alta es
el único número que se le enseña al usuario sin validar en ninguna parte. Hoy
eso está en la última fila de «lo que queda» y debería encabezarla.

Además de los tests, Reservaciones y Disponibilidad se verificaron en el
navegador: apertura del detalle, alta de punta a punta con huésped extranjero
(`AUR-2026-0169 · Mary O'Connor · +1 305 555 0123`), arrastre y creación de
bloqueos, filtros, navegación de fechas, columna fija al hacer scroll, y modo
oscuro.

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

## Lo que queda

| Pendiente | Nota |
|---|---|
| `AppDbContext`, esquemas y migraciones | Modelo relacional ya definido y revisado en [`staydatabase.md`](staydatabase.md): 6 esquemas, 31 tablas, `DeleteBehavior` por relación y las reglas de mapeo. Los servicios mock ya tienen firma `async` para que el cambio no toque los componentes. El orden de trabajo y lo que el código actual tiene que cambiar están en su sección 10 |
| **`Unit` no tiene `Id`: la clave es el nombre** | `UnitName` se usa en 180 sitios de 27 ficheros y 36 veces en los tests, y todas las FKs del esquema apuntan a `Units.Id`. Es el primer trabajo del mapeo, y va junto con mover `Unit` y `Money` fuera del slice de Bookings |
| 8 vistas de Hospitality restantes | Motor de precios, cupones, extras, propiedades, unidades, pagos, iCal, reportes |
| **Enchufar las reglas de tarifa al motor** | `PricingEngineMock` sigue con su `+25%` de viernes y sábado hardcodeado y no consulta `RateRuleMockService`. El servicio ya expone `Resolve` y `RateFor`; hacerlo cambia la cotización del modal de alta, así que va con la vista de Motor de precios y sus tests |
| Vistas de los módulos restantes | Restaurant, Events, CMS y Notifications siguen en `type: "empty"`: **7** entradas, de **15** inertes en total contando las 8 de Hospitality |
| Minimal APIs de las 4 pieles | — |
| Wiring en `Program.cs` | EF, MediatR, FluentValidation, SignalR. EF ya está; faltan MediatR, FluentValidation y SignalR. El `AddSession()` duplicado se quitó al cablear la autenticación: la llamada suelta no configuraba nada y la de abajo es la que manda |
| Pasada de navegador de Bloqueos manuales | Modal, multi-unidad, banner de conflicto y liberar, con clics |
| Pasada de navegador de Reglas de tarifa | Modal, chips de día, atajos, aviso de traslape, switch en fila, duplicar y borrado en dos pasos |
| Aislamiento multi-propiedad **sin prueba en vivo** | `ITenantContext` ya lee la claim `property_id` de la sesión (apartado 11), con 23 tests, el SQL generado comprobado y el camino HTTP verificado en el navegador. Lo que no se puede comprobar todavía es el extremo: **ninguna vista consulta EF**, todas siguen con los mocks, así que no hay pantalla donde ver el filtro actuar sobre datos reales. El primer servicio con EF es esa prueba |
| Segunda propiedad para probar el aislamiento | La semilla trae **una sola** propiedad y sus tres usuarios, así que no existe el escenario donde el filtro tiene algo que ocultar. Hace falta una segunda propiedad con su usuario para ver que no se cruzan |
| Recuperación de contraseña sin envío | Responde el mensaje genérico y escribe en el log; no hay módulo de notificaciones por donde mandar el correo. El token ya se puede generar: los proveedores de Identity están registrados y `auth.UserTokens` existe |
| **Sin pantalla de usuarios** | El interceptor del sello está probado y cableado, pero **nada en la interfaz cambia `IsActive`, el rol ni la propiedad todavía**: hoy solo se puede hacer por SQL, y por SQL el interceptor no se dispara. La pantalla de administración es lo que cierra el círculo |
| `ExecuteUpdate` no dispara el interceptor | Es la contrapartida de usar el rastreador de cambios como fuente de verdad. `--set-password` ya se pasó a `UserManager` por eso; quien escriba en lote sobre `auth.Users` tiene que rotar el sello a mano |
| Segundo factor sin activar | Las columnas (`TwoFactorEnabled`) y los proveedores de token están, pero nada lo ofrece ni lo exige. Entra con la segunda etapa, junto al envío de correo |
| Roles sin usar | La cookie lleva `ClaimTypes.Role`, pero ninguna vista exige rol todavía: `AuthorizeRouteView` ya tiene el mensaje de "no tienes acceso" preparado para cuando se declaren |
| Tests de `OverlayAnimator`, `Money` y `PricingEngineMock` | Es lógica pura en C# y hoy no tiene ni un test; la cotización en vivo del modal de alta no se valida en ninguna parte |

Tres cosas hardcodeadas a propósito, a la espera de otros módulos:

| Hardcodeado | Espera a | Dónde |
|---|---|---|
| `whatsapp_enabled = true` | Módulo CMS | `Bookings.razor`, `Availability.razor` |
| Cultura monetaria `es-MX` | Multi-moneda del CMS | `Money.Culture` **y una copia suelta** en `BookingKpiRow.razor:70` (`new CultureInfo("es-MX")`): dos fuentes de verdad en el dato que esta fila existe para vigilar. Unificar en `Money.Culture` es una línea |
| `CurrentStaff = "Recepción"` / `"Gerencia"` | **Ya no espera a nada**: la autenticación existe y el claim `ClaimTypes.Name` lleva el nombre. Cambiarlo es la primera tarea que la sesión habilita | `ManualBlocks.razor`, `Availability.razor`, `RateRules.razor` |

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

Un tipo que cruza slices no debería vivir dentro de uno de ellos: `Unit` y
`Money` no son de Reservaciones, solo nacieron ahí. Y el proyecto que existe
para esto, **`AuraStay.Modules.Contracts`, tiene 0 ficheros `.cs`**.

El momento de moverlos es **antes del mapeo de base**, no después: el
`AppDbContext` y sus migraciones van a fijar los tipos en el sitio donde estén,
y Motor de precios añade el cuarto consumidor. Moverlos luego cuesta una
migración de más.
