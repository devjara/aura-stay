# Reparto de trabajo: Codex hace el frontend, Claude hace la lógica

Este documento **no dice cómo tiene que verse nada**. El diseño lo recibe Codex
por separado. Aquí solo se reparte **quién hace qué, dónde, y por dónde se
tocan las dos mitades**, para que podamos trabajar en paralelo sin pisarnos.

Lo escribe Claude, que es la otra mitad del reparto.

---

## Las cuatro pantallas

| Pantalla | Ruta | Carpeta del slice |
|---|---|---|
| Objetos Perdidos | `/luggage/lost-property` | `Features/Luggage/LostProperty/` |
| Notificaciones | `/notifications` | `Features/Notifications/Center/` |
| Dispositivos | `/devices` | `Features/Devices/Registry/` |
| Usuarios y Roles | `/admin/roles` | `Features/Admin/Roles/` |

Las rutas quedan fijadas aquí para que no bailen. Dos avisos sobre ellas:

- **Dispositivos y Usuarios y Roles ya están en el menú como enlaces a páginas
  que no existen** (`/devices` y `/adminroles`). Son dos enlaces rotos hoy
  mismo. Claude arregla el menú cuando las páginas aterricen; Codex no toca
  `MenuData.Service.cs`.
- `/adminroles` pasa a `/admin/roles` porque el resto del panel usa kebab-case
  (`/manual-blocks`, `/ical-sync`, `/table-bookings`). Si Codex prefiere otra,
  que lo diga antes de escribirla, no después.

---

## Quién hace qué

### Codex — solo frontend

1. **La página** (`@page`), sus componentes hijos y el marcado.
2. **Los modelos de vista**: los `record` que la pantalla pinta.
3. **El servicio mock** que los rellena con datos de ejemplo.
4. El CSS propio que haga falta, en `wwwroot/assets/css/aurastay.css`.

Codex trabaja **contra su mock de principio a fin**. No espera a Claude para
nada: la pantalla tiene que verse y funcionar entera con datos inventados.

### Claude — lógica y persistencia

1. Entidades, configuraciones de EF Core y **migraciones**.
2. El **servicio real** sobre `AppDbContext`, con la misma superficie pública
   que el mock de Codex.
3. La **semilla**, traduciendo los datos del mock de Codex a filas.
4. El **cambiazo**: registrar el servicio real, cambiar el `@inject` de la
   página y ajustar lo que haya que volver asíncrono.
5. El menú, el `Program.cs` y la documentación del repositorio.

---

## La costura: el modelo de vista es el contrato

**Lo que Codex decide que la pantalla necesita, Claude tiene que producirlo
desde la base.** Esa es toda la negociación.

Por eso el modelo de vista lo define Codex y no Claude: es quien sabe qué
campos pinta cada fila. Si alguno no se puede respaldar con datos reales,
Claude lo dice y se cambia entre los dos — **antes** de que Codex construya
media pantalla encima.

### Reglas de la costura

**Los componentes de Codex son presentacionales.** No acceden a datos:

- ❌ Nada de `@inject` de un servicio dentro de un componente hijo.
- ❌ Nada de `DbContext`, `HttpClient` ni llamadas de red.
- ✅ Los datos entran por `[Parameter]`.
- ✅ Las acciones salen por `EventCallback`.

La **única** excepción es la página raíz (`@page`), que sí inyecta el servicio
y orquesta: pide los datos, los reparte a los hijos y recibe sus eventos. Es
el patrón de las 17 vistas que ya existen; `LuggageStorage.razor` es el
ejemplo más reciente y completo.

**Todo método del servicio que lea o escriba datos va `async`**, aunque el
mock devuelva `Task.FromResult` al instante. Si nace síncrono, el día que
Claude lo conecte a SQL hay que repintar media pantalla para añadir `await`.
Ya pasó en Guardaequipaje y costó una tarde.

Excepción, y pequeña: algo que se llame **desde el marcado** —un
`NombreDeBodega(id)` dentro de un `@` en la plantilla— puede ser síncrono,
porque ahí no se puede esperar. Que sean pocos y evidentes.

---

## Propiedad de los ficheros

Para que no haya conflictos de merge:

| De Codex | De Claude |
|---|---|
| `Features/<Slice>/*.razor` | `Common/Persistence/**` |
| `Features/<Slice>/Models/*.cs` | `Common/Domain/Enums.cs` |
| `Features/<Slice>/Services/*MockService.cs` | `Features/<Slice>/Services/<X>Service.cs` |
| `Features/<Slice>/_Imports.razor` | `Program.cs` |
| `wwwroot/assets/css/aurastay.css` (añadiendo al final) | `Services/MenuData.Service.cs` |
| | `README.md`, `aurastayprogress.md`, `staydatabase.md` |

**Codex no toca nada de la columna derecha.** Si necesita algo de ahí —un enum
del dominio, un registro en el contenedor, una entrada de menú— lo pide y
Claude lo hace.

El CSS es el único fichero compartido de verdad. Codex añade **al final**, en
un bloque con su comentario, y no edita lo que ya hay.

---

## Dos convenciones del repositorio que no son diseño

Están en [`CLAUDE.md`](CLAUDE.md) y aplican igual a Codex.

**1. El código en inglés, la prosa en castellano.** Sin excepciones. Todo
identificador —clases, métodos, propiedades, nombres de fichero, rutas, ids de
HTML, clases CSS propias— en inglés. Todo lo que alguien lee —textos de la
interfaz, comentarios, `<summary>`, mensajes de error— en castellano.

**2. Un modelo de vista no puede llamarse como una entidad.** Esta solución ya
arrastra dos tipos llamados `Unit` con verdades distintas, y duele. Si la
entidad va a llamarse `Device`, el modelo de vista se llama otra cosa
(`DeviceCard`, `DeviceRow`, lo que sea). Precedentes: la entidad es
`RestaurantReservation` y la vista `TableBooking`; la entidad es
`LuggageTicket` y la vista `StorageTicket`.

---

## Qué hay ya en la base, pantalla por pantalla

Importa porque dice **cuánto vive el mock de Codex** en cada caso.

| Pantalla | Tablas | Filas | Qué le falta |
|---|---|---|---|
| **Usuarios y Roles** | `auth.Users` (21 columnas), `auth.RefreshTokens` | **3 usuarios reales** | Nada: Claude puede conectarla casi de inmediato |
| **Notificaciones** | `notify.Notifications`, `notify.NotificationTemplates` | 0 y 0 | Una **semilla**, no una migración |
| **Objetos Perdidos** | ninguna | — | Una **migración** nueva en el esquema `ops` |
| **Dispositivos** | ninguna | — | Una **migración** nueva |

Traducción práctica: en **Usuarios y Roles** el mock de Codex dura poco y es
casi un andamio, mientras que en **Objetos Perdidos** y **Dispositivos** es lo
único que habrá durante un rato. En los cuatro casos el mock **no se tira
después**: pasa a ser la fuente de la semilla, que es como se siembra todo en
este proyecto.

Dos apuntes para quien diseñe Objetos Perdidos: es una pantalla **distinta**
del Guardaequipaje y no debe mezclarse con ella —una guarda lo que el huésped
entrega a sabiendas, la otra lo que aparece olvidado— aunque compartan el
esquema `ops` y la sección de menú.

---

## Cómo se entrega

1. Codex construye la pantalla completa contra su mock y la deja compilando
   con **0 warnings** (es la regla de la solución) y las pruebas en verde.
2. Avisa de qué modelo de vista quedó, que es el contrato.
3. Claude escribe la migración o la semilla, el servicio real y hace el
   cambiazo, y anota en la bitácora qué cambió y por qué.

Si en el paso 3 aparece que un campo del modelo no existe en ningún sitio,
**se dice, no se inventa una columna para taparlo**. Ya hubo un caso: la
semilla del guardaequipaje nombraba huéspedes que no coincidían con las
reservas que citaba, y se arregló tomando el nombre de la reserva real en vez
de conservar el inventado.

---

## Referencias útiles

- [`README.md`](README.md) — las piezas compartidas: saneado de entradas,
  `SearchField`, `TablePager`, `OverlayAnimator`.
- [`aurastayprogress.md`](aurastayprogress.md) — qué se decidió en cada
  pantalla y por qué.
- [`staydatabase.md`](staydatabase.md) — el modelo relacional.
- `Features/Luggage/Storage/` — el ejemplo más reciente de una pantalla
  completa, con su mock, su servicio sobre SQL y sus cuatro modales.

---

## Cómo terminó: entregado, conectado y probado (1 de diciembre de 2026)

Codex entregó las cuatro pantallas completas contra sus mocks, compilando con
0 warnings. **No las subió**: Claude hizo los commits de su trabajo
(`611d350` y `93f4a44`) antes de conectar nada. Las cuatro leen y escriben hoy
en SQL Server, y se probaron pulsando en el navegador.

| Pantalla | Estado | Detalle en la bitácora |
|---|---|---|
| Objetos Perdidos | `ops.LostItems` + `ops.LostItemPhotos` | apartado 36 |
| Notificaciones | `notify.*`, webhooks firmados de verdad | apartado 37 |
| Dispositivos | `ops.Peripherals`, `ops.FixedPlates` y los tags en `ops.LuggageTags` | apartado 38 |
| Usuarios y Roles | `auth.Users` + perfiles, matriz y bitácora; autorización por módulo | apartado 39 |

La tabla «Qué hay ya en la base» de arriba describe el punto de partida y ya
no es el estado actual.

### Lo que tuvo que cambiar del contrato

El patrón aguantó: los mocks pasaron a ser semilla y banco de pruebas, y las
reglas de validación se movieron a clases `*Rules` compartidas por el mock y el
servicio real. Esto es lo que no encajaba con los datos reales:

- **Dispositivos no tiene inventario de tags propio.** El mock tenía su lista,
  pero el guardaequipaje ya tenía la suya. Se usa la misma tabla, y «en uso» se
  deduce de los folios. Por eso «Liberar» ya no libera: lleva a Guardaequipaje.
- Los códigos de tag van con **dos dígitos** (`TAG-41`), no tres: `TAG-041` se
  ordenaba entre `TAG-04` y `TAG-05`.
- **Lo que el servidor no puede saber se dejó de simular.** El UID se lee con
  el lector, que escribe como un teclado. Un equipo USB lo confirma quien está
  en el mostrador. Los escaneos de placas son cero.
- **Usuarios y Roles:**
  - El PIN es solo de ida: el modelo ganó `HasPin` y el servicio nunca lo
    devuelve.
  - No hay correo de invitación: `SendInvitation` se ignora y el alta enseña una
    contraseña temporal una sola vez.
  - El «propietario protegido» pasó a ser «tú mismo» y «el último administrador
    activo».
- **Las personas, alertas y entradas de bitácora inventadas no se sembraron**,
  o se reescribieron con datos reales. Una cuenta de mock sembrada sería una
  cuenta con la que alguien podría entrar.

### Para la próxima entrega de frontend: dos trampas que aparecieron

1. **`checked="item.Active"` sin `@`.** Razor lo toma como texto literal: el
   interruptor sale encendido siempre, también en lo que está en pausa. Estaba
   en tres componentes (periféricos, placas y webhooks). Va siempre
   `checked="@item.Active"`.
2. **Textos de demostración que sobreviven al mock.** Al conectar, quedaron
   «Simulación local · Cambios en memoria», «Aviso simulado» y un diálogo que
   prometía lo contrario de lo que hace el servidor. Mejor que esos textos
   vivan en un solo sitio fácil de encontrar, o que no existan.

### Retoques después de la entrega

- **Placas QR/NFC fijas tiene paginador** (`TablePager`, diez por página, como
  el resto del panel). Al cambiar un filtro vuelve a la primera página.
- Todas las páginas del panel llevan `[Authorize(Policy = ModuleAccess.View…)]`.
  **Una página nueva tiene que llevarlo**: hay una prueba que falla si falta.

### Convención nueva: las acciones de fila van con `RowActions`

Desde el 1 de diciembre de 2026, ninguna tabla pinta sus botones de acción a
mano. La columna «Acciones» es siempre:

```razor
<RowActions MenuLabel="@($"Acciones de {row.Name}")" Actions="@([
    new("Editar", "ti ti-pencil", ActionTone.Edit, () => OnEdit.InvokeAsync(row)),
    new("Eliminar", "ti ti-trash", ActionTone.Danger, () => OnDelete.InvokeAsync(row),
        !row.CanDelete, row.CanDelete ? null : "Por qué no se puede"),
])" />
```

- **Hasta tres acciones**: botones con icono, texto y el color de su tono.
- **Cuatro o más**: menú de tres puntos con icono, texto y color.
- Las etiquetas son de una o dos palabras; la explicación larga va en `Hint`.
- El color lo da el tono (`View`, `Edit`, `Utility`, `Positive`, `Caution`,
  `Danger`), nunca una clase `btn-*` escrita a mano. La tabla está en el README.
- Una acción condicional es `cond ? new(...) : null`; los nulos se ignoran.
- Lo que no se puede hacer se **desactiva diciendo por qué** (`Hint`), no se
  esconde.

Tercera trampa para la lista: una carpeta nueva con componentes `.razor`
fuera de `Features/` o `Components/` necesita su `_Imports.razor` con
`Microsoft.AspNetCore.Components.Web`. Sin él, `@onclick` se escribe como
atributo HTML, compila sin warnings y el botón no hace nada. Ahora hay una
prueba que lo detecta.

**Fuera de las tablas, lo mismo.** Un botón que es una acción (limpiar
filtros, editar, eliminar, copiar, agregar, quitar, deshacer, marcar leída)
lleva icono **y** texto, con el color de su tono. Solo se quedan en icono los
controles: flechas de anterior/siguiente, los +/− de cantidad, el ojo de
mostrar contraseña, cerrar un popover, el cambio tabla/tarjetas y el
reordenado de fotos.
