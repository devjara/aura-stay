# Common/Modules · notas técnicas

Módulos que se contratan por propiedad. Hoy solo el sitio web (`cms`): el CMS
solo existe para quien tiene su web con AuraStay. Funcional en
[Módulos contratados](../../modules/contracted-modules.md).

## Código

### [`Common/Modules/LicensedModules.cs`](../../../src/AuraStay.Web/Common/Modules/LicensedModules.cs)

#### `LicensedModules`

Las claves son las de `core.PropertyModules.ModuleKey`, no las de la matriz de
permisos: son dos ejes distintos. El permiso dice qué puede hacer **una
persona**; el módulo contratado, qué tiene **el negocio**. Para entrar hacen
falta los dos.

#### `LicensedModules.For()`

Solo `cms` está conectado. La tabla también tiene filas `events`, `restaurant`,
`notifications` y `hospitality`, sembradas desactivadas salvo `hospitality`.
Esos módulos ya tienen pantallas en uso: conectarlos aquí los ocultaría a todo
el mundo de golpe. Se suman cuando se decida venderlos por separado.

### [`Common/Modules/PropertyModuleCache.cs`](../../../src/AuraStay.Web/Common/Modules/PropertyModuleCache.cs)

#### `PropertyModuleCache`

Mismo patrón que `AccessGrantCache`: singleton, 30 segundos y un ámbito propio
por consulta, porque en un circuito el `AppDbContext` es uno por pestaña.

**Falla cerrado.** Si la base no responde, devuelve ningún módulo y no guarda
el resultado. Mejor esconder el CMS un momento que enseñarlo a quien no lo
contrató.

#### `PropertyModuleCache.IsAvailableAsync()`

SuperAdmin pasa sin consultar: es quien prepara el contenido antes de activar
el módulo, y no tiene propiedad en la sesión.

#### `PropertyModuleCache.Invalidate()`

`ContractedModuleService` la llama al guardar, así que en este servidor el
cambio rige al instante. Otro proceso (dev y UAT son procesos distintos) lo ve
en `Lifetime` como mucho.

## Menú

`MenuDataService` es *scoped*, una lista por circuito, y `MainLayout` llama a
`Restrict` al iniciar. Quita las entradas con `PropertyModule` sin contratar,
las `SuperAdminOnly` y, desde el 23 de diciembre de 2026, las que el perfil no
permite consultar (`Module`). El permiso puede ir en el grupo o en cada pantalla: Inventario y Equipaje lo llevan en cada una. Un grupo o un título sin entradas también se va. El menú se calcula una vez por circuito: quien tenga
sesión abierta ve el cambio al recargar. La ruta, en cambio, se protege en
cada navegación.

Una entrada nueva declara su `Module`: sin él la ve todo el mundo.
`Every_entry_declares_a_known_permission` falla si se olvida.

### [`Common/Modules/MenuPlan.cs`](../../../src/AuraStay.Web/Common/Modules/MenuPlan.cs)

Decide la forma del menú por **cuántas pantallas** puede abrir la persona, no
por el nombre de su perfil: los perfiles los inventa el dueño.

| Pantallas | Menú |
|---|---|
| Hasta 12 | Una cinta. Con 6 o menos, tarjetas anchas con descripción |
| De 13 a 20 | Cinta con una pestaña por sección; el Dashboard sale en todas |
| Más de 20 | El menú lateral de siempre |

- **SuperAdmin y Admin** pueden abrirlo todo, así que conservan el menú lateral.
- **`Find`** marca también las rutas hijas, como la ficha de una persona.
- **`BarScreens`** es la barra del teléfono: si caben cinco van todas; si no,
  cuatro (primero las `IsDaily`) y «Más».
- **`Tone`** es la clave del permiso y elige el color en `aurastay.css`
  (`.menu-tone`). Un módulo nuevo necesita su par de colores ahí.

## Pruebas

### [`tests/Modules/MenuPlanTests.cs`](../../../tests/AuraStay.Tests/Modules/MenuPlanTests.cs)

Sin base: qué ve cada combinación de permisos, los límites de 12 y 20
pantallas, las pestañas, la pantalla marcada y la barra del teléfono.

### [`tests/Modules/ContractedModulesTests.cs`](../../../tests/AuraStay.Tests/Modules/ContractedModulesTests.cs)

Sin base: mapeo de claves, poda del menú en los tres casos y SuperAdmin sin consulta.

### [`tests/Modules/ContractedModulesSqlTests.cs`](../../../tests/AuraStay.Tests/Modules/ContractedModulesSqlTests.cs)

Recorre el handler real con una caché sobre SQL Server. Comprueba que un Admin
no entra sin contrato, entra al activarlo y deja de entrar al desactivarlo; que
Reservas no se ve afectada; la creación de la fila que falta y la bitácora; y
el rechazo fuera de SuperAdmin. `ActorUserId` usa `SeedIds.Management` porque
la bitácora tiene clave foránea a `auth.Users`.
