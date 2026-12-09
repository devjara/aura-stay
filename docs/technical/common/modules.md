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

`MenuDataService` es *scoped*, una lista por circuito, y `NavMenu` llama a
`Restrict` al iniciar. Quita las entradas con `PropertyModule` sin contratar y
las `SuperAdminOnly`. El menú se calcula una vez por circuito: quien tenga
sesión abierta ve el cambio al recargar. La ruta, en cambio, se protege en
cada navegación.

Hasta esta fecha el menú no filtraba nada: enseñaba todos los módulos y solo
las páginas protegían. Sigue sin filtrar por permisos; solo poda lo contratado
y lo de SuperAdmin.

## Pruebas

### [`tests/Modules/ContractedModulesTests.cs`](../../../tests/AuraStay.Tests/Modules/ContractedModulesTests.cs)

Sin base: mapeo de claves, poda del menú en los tres casos y SuperAdmin sin consulta.

### [`tests/Modules/ContractedModulesSqlTests.cs`](../../../tests/AuraStay.Tests/Modules/ContractedModulesSqlTests.cs)

Recorre el handler real con una caché sobre SQL Server. Comprueba que un Admin
no entra sin contrato, entra al activarlo y deja de entrar al desactivarlo; que
Reservas no se ve afectada; la creación de la fila que falta y la bitácora; y
el rechazo fuera de SuperAdmin. `ActorUserId` usa `SeedIds.Management` porque
la bitácora tiene clave foránea a `auth.Users`.
