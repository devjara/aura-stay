# Reparto de trabajo: Codex hace el frontend, Claude hace la lógica

Este documento **no dice cómo tiene que verse nada**. El diseño lo recibe Codex
por separado. Aquí solo se reparte **quién hace qué, dónde, y por dónde se
tocan las dos mitades**, para que podamos trabajar en paralelo sin pisarnos.

Lo escribe Claude, que es la otra mitad del reparto.

> **Estado al 1 de diciembre de 2026:** las cuatro pantallas de la primera
> entrega están **conectadas a SQL Server y probadas**. Desde entonces se
> conectaron también Insumos y almacén y **el chat de Atención al huésped**
> ([qué cambió y qué cuidar](#atención-al-huésped-el-chat-ya-está-conectado-los-pedidos-siguen-pendientes)).
> Lo de abajo, hasta
> «Cómo terminó», es el plan con el que se arrancó. Las entregas nuevas
> pendientes de backend están en [«Integraciones pendientes para Claude»](#integraciones-pendientes-para-claude).
> Última validación de código: **1262/1262 pruebas**. Portal móvil dedicado y pedidos compartidos temporales: [entrega vigente](#portal-móvil-entrega-de-codex).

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

---

## Punto de partida de la siguiente entrega (histórico)

**No queda nada pendiente de la primera entrega.** Este era el cierre previo
a los apartados 44–47 de la bitácora. Las cuatro pantallas leen y
escriben en la base, las 21 tablas usan `RowActions`, las pruebas pasan
(1089/1089) y `develop` está subido. Se puede recibir una vista nueva sin
arrastrar deuda.

El reparto es el mismo de arriba: Codex hace la pantalla contra su mock y
Claude la conecta. Cuando llegue, se rellena esta ficha:

| Dato | Valor |
|---|---|
| Pantalla | _por definir_ |
| Ruta | _por definir_ (kebab-case, como `/table-bookings`) |
| Carpeta del slice | `Features/<Área>/<Slice>/` |
| Módulo de permisos | _por definir_ (lo da de alta Claude en `ModuleAccess`) |
| Qué hay ya en la base | _mirar [`staydatabase.md`](staydatabase.md) antes de pedir una migración_ |

### Lista de comprobación para Codex antes de entregar

Todo esto salió de la primera entrega. Cada punto le costó a alguien una
corrección:

1. **Subir el trabajo.** Hacer commit de lo entregado. La vez anterior no se
   subió y hubo que reconstruirlo desde el árbol de trabajo.
2. **0 warnings y las pruebas en verde.**
3. **Componentes presentacionales.** Datos por `[Parameter]` y acciones por
   `EventCallback`. Solo la página raíz inyecta el servicio.
4. **Todo método del servicio que toque datos va `async`**, aunque el mock
   responda al instante.
5. **El modelo de vista no se llama como una entidad** (`DeviceRow`, no
   `Device`).
6. **Las acciones de fila van con `<RowActions>`.** Fuera de las tablas, toda
   acción lleva icono y texto. Ver la convención de arriba.
7. **`checked="@item.Active"`, siempre con `@`.**
8. **Si la carpeta queda fuera de `Features/` o `Components/`, lleva su
   propio `_Imports.razor`.**
9. **La página lleva `[Authorize(Policy = …)]`.** Si el módulo no existe aún,
   se pide y Claude lo crea. Hay una prueba que falla sin él.
10. **Nada de textos de demostración** («simulado», «en memoria»). Si hacen
    falta, que vivan en un solo sitio fácil de quitar.
11. **El idioma:** identificadores en inglés y textos en castellano. Antes de
    entregar, pasar el grep de [`CLAUDE.md`](CLAUDE.md).
12. **El menú, `Program.cs` y la documentación no se tocan.** Se piden.

### Lo que hace Claude al recibirla

1. Revisar el modelo de vista contra la base y avisar **antes** si algún campo
   no tiene de dónde salir.
2. Escribir la migración o la semilla, a partir de los datos del mock, y el
   servicio real.
3. Hacer el cambio de servicio, dar de alta el módulo de permisos y la entrada
   del menú.
4. Probar la pantalla en el navegador, anotarla en la bitácora y actualizar
   este documento.

---

## Integraciones pendientes para Claude

Actualizado por Codex por instrucción del usuario el **1 de diciembre de 2026**.
Esta sección sustituye la ficha «por definir» para las vistas ya entregadas.
La bitácora general es [aurastayprogress.md](aurastayprogress.md), apartados
44–48. La última ampliación funcional está en `25f2bf6`; el inventario base,
en `69c220c`. La actualización documental no ejecuta migraciones ni conecta
servicios reales.

| Vista | Ruta | Slice bajo `src/AuraStay.Web/Features/` | Política provisional | Estado real |
|---|---|---|---|---|
| Red local y offline | `/configuration/offline` | `Configuration/Offline/` | `ViewDevices` | Mock. **Sin backend por decisión del usuario**: se revisa a fondo antes |
| Atención al huésped | `/services/guest-care` | `Services/GuestCare/` | `ViewBookings` | **Chat conectado** (SQL + tiempo real, portal `/guest/{unidad}`, apartado 50). Pedidos y cargos siguen en mock, a decidir cómo se registra el cargo |
| Insumos y almacén, incluidas compras | `/hospitality/supplies` | `Hospitality/Supplies/` | `ViewUnits` (escribir: `units:edit`) | **Conectado** a `ops.SupplyItems` y `ops.SupplyMovements` (apartado 49) |

> **Insumos y almacén quedó conectado el 1 de diciembre de 2026.** Al final
> se eligió la proyección: no hay `ops.SupplyPurchases`, porque una compra es
> una entrada con pago. Los detalles están en el apartado 49 de la bitácora y
> en `staydatabase.md`. La propuesta de abajo se conserva como contexto.

Las raíces construyen sus mocks; no basta con cambiar un registro de DI.
Sustituir esas construcciones por servicios reales manteniendo los hijos
presentacionales y sus contratos. Al conectar, separar reglas compartidas
`*Rules` como en las entregas anteriores y comprobar permisos de escritura
en servidor; las políticas de la tabla solo permiten entrar a la pantalla.

### Insumos y almacén: contrato vigente de las tres pestañas

Leer `Models/SupplyViews.cs`, `Models/SupplyPurchases.cs` y
`Services/SupplyMockService.cs` dentro del slice. La raíz es `Supplies.razor`;
`SupplyCatalog`, `SupplyHistory`, `SupplyPurchases`, `SupplyEditor` y
`SupplyMovementEditor` reciben parámetros y emiten callbacks.

| Método del mock | Responsabilidad que debe conservar el servicio real |
|---|---|
| `GetSnapshotAsync()` | Devuelve `SupplySnapshot`: `Items`, `Movements`, `Purchases` y `Kpis`; sin descartar el historial de inactivos |
| `GetNextSkuAsync()` | Sugiere `INS-...`; no sustituye una restricción única ni resuelve concurrencia por sí solo |
| `SaveAsync(SupplyDraft, staff)` | Alta/edición, apertura con movimiento si stock positivo y ajuste auditado si cambia el saldo |
| `RegisterMovementAsync(SupplyMovementDraft, staff)` | Entrada/salida/conteo, saldo y versión; en entrada también compra y nuevo costo |
| `SetActiveAsync(id, expectedVersion, active)` | Desactiva/reactiva conservando saldo, SKU e historial |

`SupplyMovementDraft` agrega `PurchaseUnitCost` y `Payment`; la cantidad de
conteo es el total físico, no un incremento. `SupplyPurchaseRow` contiene
`Id`, `MovementId`, `ItemId`, fecha, nombre/SKU/categoría/medida históricos,
cantidad, `PreviousCost`, `UnitCost`, pago y referencia. `Total` y variación
son derivados; el porcentaje es nulo cuando el costo previo es cero o
desconocido. `MovementId` admite nulo en tres compras de ejemplo anteriores
al saldo de apertura; las entradas nuevas siempre lo informan.

El argumento `staff` del mock es una etiqueta para la demostración. El
servicio real debe obtener usuario y propiedad desde la sesión y conservar
el identificador del autor; no confiar en un nombre enviado por el cliente.
Las unidades de destino ahora se seleccionan por nombre desde
`BookingMockService`; mapear a `core.Units.Id` y validar su propiedad.

### Insumos y compras: propuesta de mapeo para revisar

Contrastados `staydatabase.md` y los `DbSet` actuales de `AppDbContext`:
no hay entidades de insumos, movimientos ni compras operativas. El
«inventario» de `core.Units` describe disponibilidad de alojamiento y
`ops.LuggageTags` pertenece a equipaje. No reutilizar ninguno como insumo.
Los nombres siguientes son **propuestas**, no tablas ya creadas:

| Tabla propuesta | Datos mínimos y relaciones |
|---|---|
| `ops.SupplyItems` | `PropertyId`, nombre, SKU, categoría, medida, ubicación, existencia, mínimo, costo opcional, proveedor de referencia, `IsActive`, auditoría y `RowVersion` |
| `ops.SupplyMovements` | Propiedad, FK a insumo, tipo, fecha UTC, antes/después, área, FK opcional a unidad, referencia/notas, autor e instantáneas de nombre/SKU/medida |
| `ops.SupplyPurchases` | Propiedad, FK a insumo y movimiento, cantidad, costo anterior nullable, nuevo costo, forma de pago, referencia e instantáneas del artículo/categoría; una compra por movimiento de entrada |

Alternativamente se pueden guardar los datos de compra en la entrada y
proyectar `SupplyPurchaseRow`, si Claude verifica que cubre el historial.
No crear dos fuentes independientes del gasto. Para producción, decidir
explícitamente si se admiten importaciones históricas sin movimiento.

- Índice único `(PropertyId, Sku)` normalizado, incluyendo inactivos;
  generación de folio segura ante dos altas simultáneas.
- Aislamiento por propiedad en consultas y comandos, incluyendo FKs.
  Desactivar no elimina historia: usar estado activo y `DeleteBehavior.Restrict`
  para impedir borrar insumos referenciados. El esquema tiene una lista
  cerrada de soft delete; ampliarla solo de forma explícita si se elige ese diseño.
- Cantidades hasta tres decimales en litros/kg; enteros en las demás medidas.
  Importes unitarios hasta dos decimales. El mock admite hasta un millón:
  comprobar precisión de cantidades y totales. `1,000,000 × 1,000,000`
  excede `decimal(12,2)`; ampliar la precisión del total o acotar y validar
  el dominio antes de persistir. No truncar ni dejar fallar la escritura SQL.
- Enums con conversión explícita según las convenciones de `staydatabase.md`.
  Pagos del contrato: `Cash`, `Transfer`, `Card`, `Courtesy`.
  No acoplarlos sin revisión al enum de cobros de reservas.
- Una entrada debe confirmar en **una transacción** movimiento, existencia,
  costo de referencia y compra, validando `RowVersion`. Reintentos del mismo
  comando no pueden repetir stock ni gasto; proteger el vínculo de compra
  con entrada y definir idempotencia del comando.
- Salidas nunca dejan saldo negativo. Conteos y edición del saldo generan
  ajustes auditados; apertura, conteo y salida no crean compras. La medida
  queda fija tras el primer movimiento. Ningún campo del cliente decide
  el saldo final o el costo anterior sin releer la fila vigente.
- Una cortesía exige costo cero y total cero; la entrada actualiza igualmente
  el costo de referencia a cero. Un precio anterior cero no permite calcular
  porcentaje. Los precios históricos no se reescriben al editar el catálogo.

Los KPIs globales no dependen de filtros: valor de existencias activas
(`Stock × UnitCost`, costo desconocido aporta cero), compras del mes,
efectivo frente a banco (transferencia + tarjeta), stock `<= mínimo`
incluyendo cero una sola vez, y compras del mes con aumento de costo.
El resumen y las barras de la tercera pestaña sí usan todos sus filtros.
«Últimos 7/30 días» incluye hoy; «Este mes» excluye fechas futuras.
El mock usa la fecha local de la máquina: al conectar, usar la zona horaria
operativa de la propiedad de forma consistente con los timestamps UTC.

**Caja chica hoy es clasificación del gasto por forma de pago.** No existe
saldo inicial de caja, arqueo, retiro, comprobación fiscal ni libro contable.
Una compra no se registra como cobro en `core.Payments`. Cualquier enlace
futuro con caja/cortes necesita un asiento de egreso explícito y una sola
referencia de origen, sin duplicar la compra ni ampliar el alcance sin petición.

Los seis ejemplos incluyen tres compras de hoy enlazadas a entradas y tres
previas a apertura; no volver a sumar sus cantidades al sembrar existencias.
La muestra tiene doce insumos y saldo conciliable por movimientos.
Mantener los filtros, el menú de acciones sin animación y las tres pestañas.

### Atención al huésped: el chat ya está conectado; los pedidos siguen pendientes

**Estado al 1 de diciembre de 2026** (`develop`, bitácora apartados 50 y 51):
el chat corre sobre SQL Server y en tiempo real entre el panel y el portal del
huésped. **Los pedidos, la carta y los cargos siguen en `GuestCareMockService`**,
montados ahora sobre las estancias reales. Las decisiones de fondo están en
[`guestcarechat.md`](guestcarechat.md).

#### Qué es de quién

| Pieza | Dónde | Dueño |
|---|---|---|
| Panel del personal | `GuestCare.razor` y sus componentes `Care*` | Codex el marcado, Claude el `@code` que habla con el servicio |
| Portal del huésped | `Chat/GuestPortal.razor`, `.razor.cs` y `.razor.css` (`/guest/{unidad}`) | Rediseño móvil de Codex; llamadas y seguridad del backend real conservadas |
| Servicios y reglas | `Chat/*.cs` | Claude |

El portal es el mismo enlace que llevan las placas QR/NFC de la unidad. Usa
`GuestLayout` dedicado (sin menú ni topbar) y es **anónimo**: se entra con el PIN de la
estancia, no con sesión de personal.

#### Lo que cambió del contrato

- `InHouseStay.Id` **es el id de la reserva real**. Las estancias salen de las
  reservas `checked_in`; ya no hay huéspedes inventados.
- `InHouseStay.Pin` llega **vacío**. El PIN se guarda con hash y **solo se ve
  una vez, al generarlo**, en un diálogo propio. El panel lo recuerda en memoria
  para copiarlo hasta que se recarga, y eso es a propósito. No diseñar nada
  que «muestre el PIN vigente» después.
- `CarePins` recibe `WithPin` (las estancias que ya tienen PIN emitido) y
  pinta tres estados: el PIN recién generado, «Entregado · oculto» o «Sin PIN».
  La acción dice «Generar PIN» o «Regenerar PIN» según el caso.
- `HasAccess(now)` sigue siendo la regla: **el PIN caduca a la hora de salida
  aunque no se haga el check-out**. Nuevo `IsOverdue(now)`: la estancia sigue
  en la bandeja con «Salida vencida · PIN caducado», y el servidor no le da PIN
  nuevo hasta que se amplíe la salida en la reserva.
- `CarePortalPreview` **se borró**. «Probar portal» abre el portal real en
  otra pestaña.
- **`CareOrderEditor` lista las estancias `CheckedIn`**, no las que tienen el
  PIN vigente. El PIN rige el portal, pero un huésped con la salida vencida que
  sigue en casa puede pedir por teléfono. La opción lleva «· salida vencida»
  cuando toca, y si no hay estancias lo dice.
- **Entrega programada:** el día va con el `Flatpickr` del tema, limitado
  entre hoy y la salida, y la hora con `<input type="time">`, como en
  `ActivityModal`. Nada de `datetime-local`.
- Arreglo ajeno al chat: `javaScriptInterop.js` redondea `window.scrollY`
  antes de mandarlo a .NET. Con zoom distinto de 100 % llegaba con decimales y
  rompía la conversión a `int` en cada scroll.

#### Reglas que el frontend no debe romper

1. **El id del mensaje lo genera la pantalla antes de enviar** (`Guid.CreateVersion7()`)
   y se conserva si el envío falla. Un reintento con el mismo id no duplica.
   Si se cambia el compositor, mantener eso.
2. **No validar contenido en el cliente más allá de lo cómodo.** El servidor
   decide si un mensaje es basura y devuelve el motivo en castellano como
   `InvalidOperationException`. La pantalla solo lo enseña tal cual. Desactivar
   «Enviar» con el cuadro vacío está bien; inventar otras reglas, no.
3. **Un botón `submit` desactivado bloquea el envío con Intro.** En el formulario
   del PIN el botón solo se desactiva mientras trabaja.
4. **Las notas internas no salen del panel.** El portal nunca recibe
   `CareMessageKind.Internal`; no hace falta ocultarlas en el marcado, pero
   tampoco añadir nada que las pida.
5. **Nada de JS para el tiempo real.** Los avisos llegan por el circuito de
   Blazor (`IChatBroadcaster`): no hay Hub ni cliente SignalR propio que
   enganchar.
6. **El portal no depende de las variables del tema.** `GuestLayout` no aporta el CSS
   de Vyzor que pinta `.form-control`, y por eso el campo del PIN salía
   invisible. Los colores del portal van explícitos en su `.razor.css`.

#### Lo que el servidor rechaza, para que el diseño tenga sitio donde decirlo

Todos estos mensajes llegan como texto de error y caben en una alerta bajo el
compositor:

| Caso | Mensaje |
|---|---|
| Vacío, solo espacios o invisibles | «Escribe un mensaje antes de enviarlo.» |
| Sin letras, cifras ni emoji («....», «???») | «El mensaje no tiene texto…» |
| Tecleo al azar o repetitivo («asdfgh», «jajajajaja», «hola hola hola hola») | «No pudimos entender el mensaje…» |
| Más de un enlace | «Por seguridad, envía como máximo un enlace por mensaje.» |
| El mismo texto en los últimos 10 min | «Ya recibimos ese mensaje…» |
| Más de 10 por minuto o 60 por hora | «Enviaste muchos mensajes seguidos…» / «…límite por hora…» |
| Tres mensajes basura en 10 min | Pausa de 5 min: «El chat está en pausa…» |
| PIN equivocado o estancia sin acceso | Mensaje genérico, sin decir cuál de los dos |
| 5 fallos de PIN en una estancia | Bloqueo de 15 min |
| 30 intentos de PIN desde la misma conexión | «Demasiados intentos desde esta conexión…» |

Las tiradas de un mismo carácter se recortan a tres antes de guardar: «Holaaaaaa»
queda «Holaaa» y trece emojis iguales quedan tres. Las cifras no se tocan.

#### Encargo para Codex: mejorar el chat

El chat funciona con datos reales; lo que falta es experiencia. Margen libre en
el **marcado y el CSS**:

- **Portal del huésped** (`GuestPortal.razor` / `.razor.css`). Hoy es
  funcional y sobrio. Hace falta:
  - pensarlo para el teléfono: el huésped llega escaneando la placa;
  - estados claros: cargando, PIN, conversación, sesión terminada, pausa;
  - autoscroll al último mensaje;
  - indicador de enviando;
  - el aviso de «no compartas datos sensibles» visible sin estorbar.
- **Panel** (`CareChatThread`, `ConversationInbox`, `CarePins`):
  - jerarquía de los no leídos;
  - distinguir de un vistazo la nota interna del mensaje al huésped;
  - el diálogo del PIN recién generado, que se ve una sola vez y tiene que
    leerse bien para dictarlo;
  - el estado «Salida vencida · PIN caducado».
- **Rechazos del servidor:** que cada mensaje de la tabla de arriba tenga un
  sitio digno (alerta junto al compositor) y que el texto escrito **no se
  borre** al rechazarse, para que el huésped lo corrija.
- **Accesibilidad:** `role="log"` y `aria-live` ya están; revisar foco tras
  enviar, contraste de burbujas y etiquetas.

**Sin tocar:**

- el `@code` de los servicios (`Chat/*.cs`) y la forma de llamarlos;
- la generación del id del mensaje antes de enviar;
- el `[AllowAnonymous]` del portal; el encargo posterior del usuario sustituye expresamente `AuthLayout` por `GuestLayout`;
- `[PersistentState] ClientIp`;
- que el filtro decida el servidor.

Si una mejora necesita un dato nuevo del servicio (por ejemplo «leído por el
huésped» en el panel, que existe en `GuestReadAtUtc` pero no se proyecta),
**se pide en la entrega y lo añade Claude**. No se lee la base desde la vista.

Antes de entregar, la lista de comprobación de siempre: iconos con texto en las
acciones, sin `checked` literal, `[Authorize]` o `[AllowAnonymous]` en toda
página (lo vigila `RouteAuthorizationTests`), identificadores en inglés y
prosa en castellano.

#### Lo que falta y es de Claude

- Pedidos, líneas y cargo al folio. Primero hay que decidir cómo se registra
  el cargo: no es un pago y no debe duplicar `BookingAddons`.
- Avisar a la campana de notificaciones cuando llega un mensaje.
- Backplane (Redis o Azure SignalR) si se despliega en más de una instancia.
- HTTPS en la red local: **sin él, los mensajes viajan en claro por la wifi
  del hotel.**

Sin WhatsApp interno, KDS, POS, recetas ni descuento de insumos.

### Red local y offline: integración aún pendiente

Contratos `Configuration/Offline/Models/OfflineViews.cs`; superficie de
`OfflineMockService`: `GetSnapshotAsync`, `SaveConfigurationAsync`,
`SetInternetAsync`, `RetryAsync`, `CreateBackupAsync`, `ProbeLanAsync`,
`ProbeDiskAsync`, `GetDailyOperationsAsync`. `SetInternetAsync` pertenece
al simulador: no debe convertirse en una afirmación de conectividad real.

- Persistir preferencias por propiedad y, donde corresponda, instalación;
  la ubicación de la única BD es decisión de despliegue. No crear dos bases
  operativas ni sincronización bidireccional al cambiar modo.
- Revisar `notify.WebhookDeliveries`, `WebhookEndpoints`, notificaciones e
  iCal existentes antes de modelar la cola general. Un solo dueño por envío;
  persistencia de intentos/estado, orden, recuperación tras reinicio y claves
  de idempotencia. No prometer entrega exactamente una vez solo por marcar
  un estado: el receptor/proveedor debe permitir deduplicación de reintentos.
- Implementar sondeos reales, túnel y verificación de volumen/capacidad;
  las latencias, estaciones, placas y disco mostrados son mock. Un respaldo
  real exige artefacto verificable, permisos y política de retención;
  la descarga actual es ficha JSON, no una copia `.bak` válida.
- Reutilizar medios y reservas para almacenamiento local y paquete diario.
  La réplica R2/S3 es copia cifrada saliente; no una segunda BD editable.
  Comprobar continuidad con internet caído y LAN disponible; el modo nube
  no promete escrituras locales cuando el servidor no está accesible.

### Criterio de cierre de la integración

1. Confirmar el mapeo contra entidades, configuraciones, migraciones y
   `staydatabase.md`; documentar decisiones y crear solo lo que falte.
2. Servicios reales, DI y permisos de lectura/escritura, manteniendo rutas
   y componentes. Eliminar indicadores de escenario local solo al conectar
   el comportamiento que describen.
3. Probar aislamiento por propiedad, concurrencia, reintentos, histórico,
   reversión completa ante error, cortesías, cargo único y caducidad de PIN.
4. Verificar saldo y compras en SQL, persistencia tras recarga y segundo
   circuito; SignalR con dos dispositivos y recuperación de cola tras corte.
5. Repetir el recorrido de navegador y actualizar esta ficha,
   `staydatabase.md` y la bitácora con evidencia real, sin presentar el mock
   como integración completada. Base previa: **1167/1167 pruebas**.

El árbol conserva cambios locales del menú de Configuración que venían de
antes; revisarlos por separado. Esta entrega documental no los modifica.

### Portal móvil: entrega de Codex

Actualización del 1 de diciembre de 2026, posterior al encargo de mejorar el
chat. Se mantiene la autenticación y el almacenamiento reales de Claude;
no se agregan respuestas automáticas ni un cliente SignalR aparte.

- `GuestLayout` y estilos explícitos: 100dvh, máximo 480 px, sin navegación
  del panel, cabecera/compositor fijos por flex y scroll independiente.
  Estados sin acceso vigente, PIN y Chat/Pedir servicios. Extensiones en
  diálogo nativo solo informativo, sin enlaces telefónicos ni WhatsApp.
- El código de la raíz pasa a `GuestPortal.razor.cs`. Se conservan
  `[PersistentState] ClientIp`, token protegido, `Guid` previo al envío y
  reintentos con el mismo id. Rechazos del servidor conservan texto y se
  muestran junto al compositor; las solicitudes rápidas usan `Portal.SendAsync`.
- `GuestPortalService.HasActiveStayAsync` comprueba `checked_in` y salida
  futura antes de mostrar PIN, sin exponer huésped. `GetStayAsync` exige
  token y devuelve la reserva real para catálogo/pedidos. No hay lectura
  directa de SQL desde el componente.
- Regeneración sigue usando el aviso existente. `BookingService` publica
  un `ChatEvent` tras confirmar una transición que deja `checked_in`, para
  expulsar sin esperar al sondeo. La hora de salida programa una revalidación
  exacta; el refresco de 15 segundos y la reconexión revalidan como respaldo.
- `guest-portal.js` solo resuelve DOM, scroll, foco, teclado y estado de
  reconexión nativo de Blazor. No transporta mensajes ni valida PINs.
- Pedidos del portal: `GuestOrderService` es la costura para persistirlos
  después; valida el token y relee la estancia antes de operar. Usa los
  catálogos existentes sin sembrar pedidos de ejemplo en el portal.
  `GuestOrderMemoryStore` singleton comparte pedidos entre circuitos,
  aislados por propiedad/reserva, con idempotencia del comando. Recepción
  los incorpora al hilo y bandeja, y actualiza sus estados con permiso
  `bookings:edit`. Los avisos usan `IChatBroadcaster`.
- Ninguno de estos pedidos escribe `Payments`, `BookingAddons` ni
  `CareChargeRow`. Incluso entregados quedan con cargo pendiente de confirmar
  al folio. Los ejemplos antiguos del panel siguen separados en
  `GuestCareMockService`; su cargo de prueba no es un cobro real.

Pendiente para Claude: persistir pedidos y resolver el cargo al folio sin
duplicar extras; sustituir el directorio inicial de extensiones (0/102/105/911)
por configuración real; decidir retención y límites del almacén temporal
antes de producción. El almacén de pedidos se pierde al reiniciar y no cruza
procesos, igual que el repartidor actual necesita backplane para escalar.

Validado: **1262/1262 pruebas**, navegador a 320/390 px y escritorio 480 px,
PIN real, intercambio SQL entre dos circuitos, privacidad de notas internas,
filtros, no leídos, pedidos gratis/con costo, entrega y revocación por PIN y
check-out. Se usó una copia SQL aislada porque las cinco estancias de
desarrollo tenían salida vencida; no se ampliaron reservas operativas.
La base temporal se elimina y se verifica su eliminación al cerrar las pruebas.

#### Revisión de Claude y estado en develop

La entrega se revisó y está en `develop` junto con el commit de Claude
**`fe5d594`**. `main` es producción y no se toca.

Claude tocó dos piezas del frontend. Ya están en `develop`; **no se
revierten**:

- **`CareOrderEditor.razor`:** lista las estancias `CheckedIn` con «· salida
  vencida» cuando toca, y la entrega programada usa `Flatpickr` (día, entre
  hoy y la salida) más `<input type="time">`. El detalle está arriba, en «Lo
  que cambió del contrato».
- **`wwwroot/js/javaScriptInterop.js`:** `Math.round(window.scrollY)` antes de
  `invokeMethodAsync`. Sin él, con zoom distinto de 100 % sale
  `JsonException … System.Int32` en cada scroll. Cualquier JS nuevo que mande
  números a un método de .NET con `int` tiene que redondear igual.

En el portal no se cambió nada: se comprobó que conserva `ClientIp` y que los
rechazos vienen del servidor. Se probó en el navegador con un PIN activo.
