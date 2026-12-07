# Infraestructura de pruebas · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`tests/Common/RouteAuthorizationTests.cs`](../../tests/AuraStay.Tests/Common/RouteAuthorizationTests.cs)

#### `RouteAuthorizationTests.Only_the_known_pages_are_anonymous()`

En `Assert.Equal(["Error401", "GuestPortal", "Login", "PublicMenuPage"], anonymous);`:

PublicMenuPage es la carta que abre el QR de la mesa: solo lectura,
un restaurante activo y sus platillos disponibles hoy.

### [`tests/Common/RowActionsTests.cs`](../../tests/AuraStay.Tests/Common/RowActionsTests.cs)

#### `RowActionsTests.Every_component_folder_sees_the_web_directives()`


Sin él, Razor no reconoce `@onclick` como directiva: lo escribe como un atributo HTML literal, compila sin un solo warning, y el botón se pinta y no hace nada. Pasó con `Common/Ui/Actions` y solo se vio pulsando en el navegador.

#### `RowActionsTests.FindWebProject()`


Se sube desde este fichero fuente y no desde la carpeta de salida: las
pruebas también se compilan fuera del repositorio cuando Visual Studio
tiene el bin/ bloqueado.

### [`tests/Common/SessionTenantContextTests.cs`](../../tests/AuraStay.Tests/Common/SessionTenantContextTests.cs)

#### `SessionTenantContextTests`


Estas pruebas son el aislamiento multi-propiedad: si `ReadScope` se equivoca, un hotel ve las reservas de otro. Por eso cada caso dudoso —claim ausente, vacía, basura, repetida— tiene su propio caso y todos esperan **no ver nada**, nunca «ver todo».

#### `SessionTenantContextTests.An_Admin_with_a_property_sees_that_property()`


── La regla ──

#### `SessionTenantContextTests.With_no_principal_it_sees_nothing()`


── Todo lo dudoso cae en «no ve nada» ──

#### `SessionTenantContextTests.Unauthenticated_it_sees_nothing()`

En `var anonymous = new ClaimsPrincipal(`:

Una identidad sin tipo de autenticación es anónima, aunque traiga
claims: así las construye el middleware cuando no hay cookie.

#### `SessionTenantContextTests.A_property_claim_that_is_not_a_Guid_sees_nothing()`

En `[InlineData("0199c0de-0000-7000-8000-00000000000")]`:

un dígito de menos

En `[InlineData("00000000-0000-0000-0000-000000000000")]`:

Guid.Empty

#### `SessionTenantContextTests.On_an_HTTP_request_the_scope_comes_from_the_HttpContext()`


── De dónde sale el principal ──

#### `SessionTenantContextTests.The_console_context_sees_everything()`


── Las herramientas de consola ──

#### `SessionTenantContextTests.The_generated_SQL_filters_by_the_session_property()`


── Lo que de verdad importa: que los filtros de EF lo consuman ──


Las pruebas de arriba comprueban la regla; esta comprueba el cable. Se genera el SQL sin conectar a ninguna base: basta el modelo, y así la prueba corre en cualquier máquina. Si alguien quitara un filtro global, el id dejaría de aparecer y esto fallaría.

En `Assert.Contains("[PropertyId]", Where(sql), StringComparison.Ordinal);`:

Se mira el WHERE y no todo el SQL: `PropertyId` aparece siempre en
la lista de columnas del SELECT, así que buscarlo en el texto
completo pasaría la prueba aunque no hubiera filtro.

#### `SessionTenantContextTests.With_no_scope_the_SQL_cannot_return_rows()`


El filtro compara la columna contra `NULL`, y el procesador de nulos de EF Core sabe que eso nunca es cierto: borra esa mitad del predicado y deja `WHERE @ef_filter__IsSuperAdmin = 1` con el parámetro declarado en `0`. El resultado es un WHERE que no puede casar, y que además **ya no menciona la columna**: por eso no basta con comprobar que no aparece el id del hotel.  Es la red de seguridad del aislamiento: si la sesión no se puede leer, la pantalla sale vacía en vez de abrirse.

En `Assert.Contains("IsSuperAdmin", where, StringComparison.Ordinal);`:

Lo único que queda en el WHERE es el acceso total, y llega en false.

#### `SessionTenantContextTests.CreateTenantContext()`


── Andamios ──

#### `SessionTenantContextTests.CreatePrincipalAccessor()`


La lectura del principal salió de `SessionTenantContext` a `PrincipalAccessor` cuando el servicio de reservas necesitó el id del usuario para la bitácora. Los casos que prueban los dos orígenes siguen siendo los mismos; lo que cambió es a quién se los montas.

#### `SessionTenantContextTests.CreateDbContext()`

En `.UseSqlServer("Server=no-se-usa;Database=no-se-usa;Trusted_Connection=True")`:

Cadena de conexión inerte: `ToQueryString` solo necesita el
modelo y el traductor del proveedor, no abre ninguna conexión.

### [`tests/Common/SessionUserTests.cs`](../../tests/AuraStay.Tests/Common/SessionUserTests.cs)

#### `SessionUserTests`


`BookingStatusHistory.ChangedByUserId` y `Payment.RecordedByUserId` son anulables con un significado concreto: `null` quiere decir «no fue una persona». Por eso lo que importa aquí no es solo que el id se lea bien, sino que **ante la duda salga `null`** y no un GUID inventado.

#### `SessionUserTests.It_reads_the_id_the_claims_factory_writes()`


Es la misma comprobación que ya existe para el alcance de datos, y por el mismo motivo: al rotar el sello de seguridad el principal se **regenera** con esa fábrica. Si el id viniera de otro sitio, desaparecería a los cinco minutos y la bitácora empezaría a decir que los check-ins los hacía la web.

En `var claims = AuraStayClaimsFactory.DomainClaims(user).ToList();`:

DomainClaims no incluye el id: ese lo pone la clase base de la
fábrica, con el tipo de claim de IdentityOptions. Se compone aquí la
identidad igual que queda en la cookie.

### [`tests/Support/Database/BeforeSaveInterceptor.cs`](../../tests/AuraStay.Tests/Support/Database/BeforeSaveInterceptor.cs)

#### `BeforeSaveInterceptor`


Es la forma de escribir una carrera sin depender de la suerte. Dos tareas lanzadas a la vez casi nunca se cruzan donde importa; con esto, la otra recepción hace su trabajo completo **después** de que esta leyó la fila y **antes** de que la guarde, que es exactamente el hueco que el índice único y el `RowVersion` tienen que cerrar.

Una sola vez porque los almacenes reintentan: el segundo guardado ya no es la carrera, es la recuperación que se quiere ver.

### [`tests/Support/Database/SqlTestDatabase.cs`](../../tests/AuraStay.Tests/Support/Database/SqlTestDatabase.cs)

#### `SqlTestDatabase`


**Por qué SQL Server y no el proveedor en memoria de EF.** Lo que estas pruebas tienen que sostener —que un índice único gane una carrera, que un `RowVersion` rechace un cobro doble, que una transacción no deje medio pedido escrito— lo hace el motor, no EF. El proveedor en memoria no tiene índices únicos, ni `rowversion`, ni transacciones: las pruebas pasarían y no demostrarían nada.

**Dónde.** Por defecto, LocalDB (`(localdb)\MSSQLLocalDB`), que viene con Visual Studio y no pide Docker. La variable de entorno `AURASTAY_TEST_SQL` la sustituye por cualquier otro servidor; el nombre de la base lo pone siempre esta clase, para que dos corridas no se pisen.

**Qué lleva.** Las migraciones del proyecto —las mismas que producción— y la semilla de desarrollo. Que la semilla corra sobre una base recién migrada es, de paso, una prueba que no existía.

#### `SqlTestDatabase.CreateContext()`


Sin filtro porque los almacenes que se prueban ya llevan la propiedad explícita —el portal no tiene sesión— y las comprobaciones leen la base tal cual quedó.

#### `SqlTestDatabase.InitializeAsync()`

En `var services = new ServiceCollection()`:

La semilla pide sus dependencias a un proveedor de servicios, igual
que en `--seed`. Se le da lo mínimo.

#### `SqlTestDatabase.DisposeAsync()`

En `SqlConnection.ClearAllPools();`:

Se cierran las conexiones del pool antes de borrar: si no, SQL Server
rechaza el DROP porque la base sigue en uso.

#### `SqlCollection`


Crear la base, migrarla y sembrarla lleva segundos; hacerlo por clase multiplicaría la corrida. Cada prueba crea sus propias reservas para no depender de lo que dejó otra.

### [`tests/Support/Database/TestStays.cs`](../../tests/AuraStay.Tests/Support/Database/TestStays.cs)

#### `TestStays`


Cada prueba trae la suya para no depender de lo que dejó otra ni del estado de la semilla, que se calcula relativo a hoy. Cuelgan de una unidad sembrada; `core.Bookings` no impide dos reservas en la misma unidad —eso lo hace `core.BookingLocks` al reservar—, así que no chocan.

### [`tests/Support/SeedMenuCatalog.cs`](../../tests/AuraStay.Tests/Support/SeedMenuCatalog.cs)

#### `SeedMenuCatalog`


Sustituye a `MenuMockService` en las pruebas de Atención al huésped. Lee los mismos datos que siembra `DatabaseSeeder`, así que lo probado y lo sembrado no se separan.
