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

`DatabaseSeeder` pide sus dependencias a un proveedor de servicios.
Se le da lo mínimo.

#### `SqlTestDatabase.DisposeAsync()`

En `SqlConnection.ClearAllPools();`:

Se cierran las conexiones del pool antes de borrar: si no, SQL Server
rechaza el DROP porque la base sigue en uso.

#### `SqlCollection`


Crear la base, migrarla y sembrarla lleva segundos; hacerlo por clase multiplicaría la corrida. Cada prueba crea sus propias reservas para no depender de lo que dejó otra.

### Datos de prueba: `tests/Support/Fixtures/`

Desde el 9 de diciembre de 2026 la aplicación no trae semilla ni mocks: no existe `--seed` y una base nueva solo se prepara con `--setup`. Lo que antes vivía en `Common/Persistence/Seed/` y en los `*MockService` de cada módulo está aquí, en el proyecto de pruebas, y solo lo usan las pruebas: `SqlTestDatabase` llena con `DatabaseSeeder` la base del contenedor, y las pruebas de reglas construyen los mocks con `new`. Los mocks siguen delegando en las clases `*Rules` reales, así que sus pruebas cubren código de producción.

`SeedIds` también vive aquí. La aplicación solo conserva `SystemIds.SystemUser`, el usuario de sistema que crea `--setup`.

### [`tests/Support/Fixtures/DatabaseSeeder.cs`](../../tests/AuraStay.Tests/Support/Fixtures/DatabaseSeeder.cs)

#### `DatabaseSeeder`


**Los datos los generan los propios mocks**, no una copia de su lógica: el sembrador construye `BookingMockService`, `AvailabilityMockService` y `RateRuleMockService`, lee su semilla y la traduce a filas. Así lo que devuelve un `SELECT` es exactamente lo que pintan las cuatro vistas, y la comparación entre las dos sirve de prueba al sustituir cada servicio por EF Core. Reimplementar aquí la generación daría dos datasets parecidos y ninguna forma de saber cuál está mal.  Es idempotente: si ya hay una propiedad, no hace nada.

#### `DatabaseSeeder.RunAsync()`

En `await CompleteInventoryAsync(db, log, ct);`:

Antes esto era un `return` seco. Ya no: el detalle del
inventario —m², descripción, fotos y amenidades— se añadió
cuando se construyó la pantalla de Unidades, y las bases
sembradas antes se quedarían sin él para siempre. Rehacer la
base no es alternativa: se llevaría por delante las reservas,
los bloqueos y los cupones que ya haya.

En `var mockBookings = new BookingMockService();`:

Los tres mocks, con el dueño de cada dato en su sitio: las reservas
las tiene BookingMockService, y los otros dos se las piden.

En `await CompletePaymentsAsync(db, log, ct);`:

Tambien en la base nueva: los pagos que salen de las reservas son
todos exitosos y de un solo canal, y la pantalla de cortes necesita
ver al menos una pasarela distinta, un fallido y un pendiente.

En `await CompleteLuggageAsync(db, log, ct);`:

El guardaequipaje va despues de las reservas a proposito: sus folios
resuelven la estancia por el codigo de reserva, y si se sembrara
antes no habria ninguna que encontrar y los cuatro vinculos
quedarian nulos.

En `await CompleteLostPropertyAsync(db, log, ct);`:

Objetos perdidos, por el mismo motivo: vinculan sus hallazgos con
estancias reales.

En `await CompleteNotificationsAsync(db, services, log, ct);`:

Notificaciones al final: sus alertas citan reservas, objetos y
folios de equipaje, y toman de ellos los datos reales.

En `await CompleteDevicesAsync(db, log, ct);`:

Dispositivos despues del guardaequipaje: completa sus tags.

En `await CompleteStaffAccessAsync(db, log, ct);`:

Perfiles de acceso al final: se asignan a las cuentas ya creadas.

En `await CompleteSuppliesAsync(db, log, ct);`:

Almacén: sus salidas a unidades nombran unidades reales.

En `await CompleteRestaurantsAsync(db, log, ct);`:

Restaurantes después de las reservas: algunas mesas de hoy se
vinculan con huéspedes que de verdad están en casa.

#### `DatabaseSeeder.CompleteServiceCatalogAsync()`


Hasta el 4 de diciembre de 2026 la carta y las mesas vivían en memoria, y `restaurant.Restaurants` estaba vacía. Por eso es un «Complete»: las bases ya sembradas también los reciben.

Las mesas son de ayer, hoy y mañana respecto al día en que se siembra, y algunas de hoy se vinculan con estancias en casa, copiando nombre y contacto de la reserva: un código de alojamiento inventado es lo que luego alguien busca en Reservaciones y no encuentra.

Siembra el catálogo de servicios en cada propiedad que todavía no tiene ninguno. Corre también sobre una base existente: es como llegó el catálogo a las propiedades que ya operaban.

#### `DatabaseSeeder.CompleteRestaurantsAsync()`

En `var stays = await (`:

Repartidas por el día y no las primeras: si todas las estancias
cayeran en el desayuno, parecería que los de casa no cenan.

#### `DatabaseSeeder.SeedProperty()`

En `TaxRatePercent = 16.00m,`:

De aquí saldrá el TaxRate que hoy está clavado en 0.16m en
Booking y en PricingEngineMock.

En `WhatsAppEnabled = true,`:

El switch que hoy está hardcodeado a true en las vistas.

En `db.PropertyModules.AddRange(`:

Solo Hospitality está construido. Los otros cuatro módulos existen
en el menú como entradas inertes, y aquí quedan apagados: es el dato
que el sidebar leerá en vez de la lista fija de MenuData.Service.

#### `DatabaseSeeder.SeedUsers()`


Van antes que cualquier dato operativo porque `CreatedByUserId` es NOT NULL en bloqueos y reglas de tarifa: sin estas filas no se puede insertar ni un bloqueo.  **Ninguno puede iniciar sesión.** Se siembran **sin contraseña**, que es como ASP.NET Core Identity representa una cuenta que no puede entrar: no son credenciales, son el destino de las claves ajenas. La primera contraseña real la pone `--set-password`, de modo que no hay ninguna escrita en el repositorio ni en el historial de Git.

En `static E.User Staff(Guid id, string fullName, string email, UserRole role, bool active)`:

Las filas se construyen a mano y no con UserManager.CreateAsync:
la semilla necesita ids FIJOS para que la base se pueda recrear sin
que cambien, y CreateAsync no deja elegirlos. A cambio hay que
rellenar lo que normalmente rellena Identity, que es lo que hace
este ayudante.

En `var normalized = email.ToUpperInvariant();`:

Identity busca por la version normalizada, no por el correo tal
cual: sin esto, FindByEmailAsync no encontraria a nadie.

En `UserName = email,`:

El correo es tambien el nombre de usuario: el panel no tiene
alias, y dos identificadores para la misma persona solo
crean la pregunta de cual manda.

En `PasswordHash = null,`:

Sin contrasena. Identity lo entiende como que esta cuenta no
puede entrar.

En `SecurityStamp = id.ToString("N").ToUpperInvariant(),`:

Derivados del id y no aleatorios, por la misma razon que los
ids: sembrar dos veces tiene que dar la misma base. Los dos
sellos solo necesitan ser estables y opacos.

En `var system = Staff(`:

No es una persona: es el autor de lo que entra por web, iCal o
webhook y necesita un responsable en la tabla.

#### `DatabaseSeeder.CompleteIcalFeedsAsync()`


Los pagos que salen de las reservas son todos `Succeeded`, de un solo proveedor y sin `ProviderEventId`, porque el mock de reservas solo guarda importe, fecha y método. Con eso, tres de los cinco bloques del corte y dos de los cuatro estados nacen vacíos.

**Hace tres cosas, y cada una se salta sola si ya está hecha:** rellena el `ProviderEventId` de los cobros de pasarela que no lo tengan; pasa a Mercado Pago uno de cada tres cobros de Stripe, pero solo si no hay ya ninguno; y añade unos pocos movimientos fallidos y pendientes, también solo si no hay ninguno.

**No toca `Bookings.PaidAmount`, y no hace falta que lo toque.** Lo que añade es fallido y pendiente, que por definición no es dinero entrado; lo que cambia de proveedor no cambia de importe. El saldo de cada reserva queda exactamente igual que antes de correr esto.

Conecta unos cuantos calendarios de OTA, si no hay ninguno.

La tabla existe desde la migración inicial pero nunca se sembró, así que la pantalla de Sincronización iCal nacería vacía y no habría forma de ver un error ni un feed pausado sin crearlos a mano.

Se reparten por categorías distintas y por las tres OTAs a propósito, y uno apunta a un host `.invalid`: el RFC 2606 reserva ese sufijo para que no pueda existir de verdad, así que ese feed falla siempre y de la misma manera en cualquier máquina. Es lo que hace que el banner de errores y «Reintentar fallidos» tengan algo que enseñar.

No pone `LastSyncedAtUtc` ni eventos: eso lo escribe la primera sincronización. Sembrarlo sería inventar un pasado que nadie vivió.

En `(int Unit, IcalPlatform Platform, string Host, bool Active)[] plan =`:

(índice de unidad, plataforma, host, encendido). El índice se toma
en módulo para que funcione con el inventario que haya.

En `var slug = unit.Id.ToString("N")[^16..];`:

La cola y no la cabeza: los Id de unidad son secuenciales y
comparten los primeros caracteres, así que recortar por delante
daba la misma dirección para las seis.

En `var taken = await db.IcalFeeds`:

El índice único es (UnitId, Platform): con un inventario corto
el módulo puede repetir pareja, y sembrar dos reventaría.

#### `DatabaseSeeder.CompletePaymentsAsync()`

En `var gateway = await db.Payments`:

── 1. Id de evento a los cobros de pasarela que no lo traen ──

En `var slug = payment.Id.ToString("N")[..16];`:

Con el formato del proveedor de verdad: es lo que se pega en su
panel para buscar el cobro, así que otro formato lo haría
inútil justo cuando hace falta.

En `if (string.IsNullOrWhiteSpace(payment.ProviderPaymentRef)`:

La referencia del mock es un "PAY-123456" genérico. Se sustituye
solo en los cobros de pasarela: en los de recepción ese folio es
el que el recepcionista apuntó, y ahí sí es el dato bueno.

En `if (!await db.Payments.AnyAsync(x => x.Provider == PaymentProvider.MercadoPago, ct))`:

── 2. Una parte de Stripe pasa a Mercado Pago ──

En `for (var i = 2; i < stripe.Count; i += 3)`:

Uno de cada tres, por posición y no al azar: así el reparto sale
igual en cada máquina. Una demo que cambiara de números en cada
ordenador no se puede comentar por teléfono.

En `var hasTrouble = await db.Payments.AnyAsync(`:

── 3. Unos pocos fallidos y pendientes ──

En `var reception = await db.Payments`:

El recepcionista que ya firma los cobros sembrados. Se lee de la
propia tabla en vez de buscar el usuario por su rol: así estas
filas quedan a nombre de quien firma las demás.

En `var owing = await db.Bookings`:

Solo reservas con saldo: un intento fallido sobre una ya
liquidada no tendría sentido.

En `var offsets = new[] { 0, 2, 5, 9, 18 };`:

Fechas recientes y repartidas, para que el filtro de periodo
tenga algo que enseñar en «Hoy» y en «Últimos 7 días», y no solo
en «Todo».

En `var isFailed = i % 2 == 0;`:

Alternos: tarjeta rechazada por la pasarela, y transferencia
anunciada que el banco todavía no confirma. Son los dos
casos reales de un hotel, y además uno es automático y el
otro lo teclea recepción, que es la otra columna que hay que
poder ver llena.

En `RecordedByUserId = isFailed ? null : reception,`:

El fallido lo reporta el webhook; el pendiente lo anota
recepción cuando el huésped avisa de la transferencia.

#### `DatabaseSeeder.SeedInventory()`


Deterministas porque el código todavía referencia las unidades por nombre: mientras dure la transición a `UnitId`, un id estable permite escribir consultas a mano y volver a crear la base sin que los enlaces dejen de valer.

En `AreaSqm = detail.AreaSqm,`:

Lo que la semilla dejaba en blanco hasta que existió la
pantalla de Unidades. No faltaba esquema: las columnas y las
dos tablas hijas estaban desde la migración inicial, igual
que pasaba con el PricingType de los extras.

En `var amenities = AmenityCatalog`:

El catálogo de amenidades, compartido por todas las unidades.

En `IconKey = null`:

Sin clave de icono a propósito: AmenityIcons lo adivina del
nombre, y sembrarla aquí dejaría sin ejercitar justo el
camino que usarán las amenidades creadas desde el modal.

#### `DatabaseSeeder.CompleteInventoryAsync()`


**Solo añade.** Escribe m² y descripción donde están en `NULL`, da de alta las amenidades del catálogo que no existan por nombre, y cuelga fotos y amenidades *solo* de las unidades que no tengan ninguna. Una unidad con una sola foto puesta a mano se queda como está: completar no es rehacer.

**Y no cambia ningún estado.** Sería lo único que haría falta para que la tira de KPIs enseñe sus tres colores, y aun así no se hace: poner una unidad en mantenimiento la saca de la venta, y eso es una decisión del hotel, no de un script. En una base nueva la semilla sí reparte los estados, porque ahí no hay nada que respetar.

Es idempotente: correrlo dos veces no duplica nada.

En `var existing = await db.Amenities.ToListAsync(ct);`:

── Catálogo de amenidades ──

En `var filledDetail = 0;`:

── Detalle por unidad ──

En `if (unit.Images.Count == 0 && detail.Photos.Length > 0)`:

Solo si no tiene ninguna: una galería a medio montar es trabajo
de alguien, y añadirle fotos de muestra por detrás sería
pisarlo.

#### `DatabaseSeeder.UnitDetail`


Vive aquí y no en `BookingMockService`, al revés que el resto de la semilla, y es deliberado: aquel modela la unidad **vista desde la venta** —nombre, categoría, tarifa y capacidad, lo justo para cotizar— y cargarlo con fotos y metros cuadrados obligaría a la rejilla del calendario a arrastrar datos que no pinta.

**Dos unidades no nacen activas**, y hace falta que así sea: con las ocho en venta, el KPI de «fuera de servicio» marca cero y las tres pastillas de color de la tabla no tienen ninguna fila que enseñar. Es el mismo motivo por el que la semilla ganó «Limpieza diaria», el único extra por noche del catálogo.

#### `DatabaseSeeder.AmenityCatalog`


Catorce y no siete porque la rejilla de chips del modal con siete elementos cabe en una línea y no enseña cómo se comporta cuando hay que buscar entre varias, que es el caso real de un hotel.

#### `DatabaseSeeder.Photo()`


**No son fotos del hotel y no deben parecerlo.** Son los archivos de ejemplo que ya vienen en `wwwroot/assets/images/media`: existen, cargan y no salen a ningún servidor ajeno. La alternativa —apuntar a un servicio de marcadores de posición en internet— haría que el panel pidiera imágenes a un tercero en cada carga, y que la galería se viera vacía sin conexión.

#### `DatabaseSeeder.DetailFor()`

En `"Loft Salina" => new(46,`:

Sin fotos y retirado: es el caso que la tabla tiene que saber
enseñar. Una unidad inactiva y sin portada no es un error de la
semilla, es el estado real de un alojamiento que todavía no se ha
dado de alta del todo, y la columna de media existe para localizarlo.

#### `DatabaseSeeder.SeedAddons()`

En `addons.Add(new E.Addon`:

«Limpieza diaria» no sale del mock: ninguna reserva sembrada la
contrató, y por eso no está en su catálogo. Entra aquí porque es el
único extra «por noche» del negocio, y sin ella la columna de tipo
de cobro de la pantalla no tendría ninguna fila azul que enseñar
—el mismo problema que tenían los seis filtros de Cupones con tres
cupones idénticos—. No es un dato inventado: es la quinta entrada
que PricingCatalog ya suponía, traída a la tabla que manda.

#### `DatabaseSeeder.ChargeFor()`


**Antes se sembraban los cinco como `per_stay`** y el comentario decía que «en V1 todos son por estancia». No era cierto del negocio: un desayuno buffet se cobra por persona, y cobrarlo una sola vez le regala el de todos los acompañantes. El dato falso no se notaba porque ninguna pantalla leía la columna.

El reparto es **el que `PricingCatalog` ya suponía** en el motor de precios, traído a la tabla que manda. Mientras el motor siga con su lista escrita a mano hay dos copias, y por eso coinciden a propósito: el día que el motor lea `core.Addons`, la cifra no cambia.

En `_ => AddonPricingType.PerStay`:

Traslado, masaje, cena y cuna son cargo único por reserva. El masaje
y la cena son del negocio: se contratan para la pareja, no por
cabeza, y así los cotiza ya el motor.

#### `DatabaseSeeder.DescriptionFor()`


El catálogo del mock solo tiene nombre y precio, así que la columna quedaba en `null` en las seis filas. Con todas vacías, la pantalla de servicios premium enseñaría «Sin descripción» seis veces y no se vería ni el truncado ni el buscador por descripción.

#### `DatabaseSeeder.SeedPromoCodes()`


Los tres primeros —`AURA10`, `VERANO15` y `RESIDENTE20`— no se pueden tocar de código ni de porcentaje: `BookingMockService` los reparte entre las reservas que esta misma semilla escribe, y `PricingCatalog` y varias pruebas los nombran. Lo que sí se les da aquí es **forma distinta**, porque tres cupones idénticos dejaban la pantalla de Cupones con los seis filtros y los cuatro indicadores vacíos.

**`CurrentUses` sale de las reservas**, no de un número inventado. Es un contador derivado: si dijera siete y hubiera seis reservas apuntando al cupón, la barra de usos mentiría desde el primer arranque. Los cinco cupones nuevos son la excepción, y se dice por qué en cada uno.

Las fechas de calendario (Navidad, Semana Santa) van en su fecha de verdad y el resto es relativo a hoy, igual que en las reglas de tarifa.

En `var redeemed = mock.Snapshot`:

Cuántas veces redime cada código el lote de reservas que se siembra
a continuación. Es la fuente de CurrentUses.

En `ValidTo = through,`:

ValidTo es inclusiva, como ThroughDate.

En `Add("AURA10", DiscountType.Percentage, 10m, 1,`:

── Los tres que las reservas redimen ──

En `Add("AURA10", DiscountType.Percentage, 10m, 1,`:

El de siempre: sin mínimo y sin límite.

En `Add("VERANO15", DiscountType.Percentage, 15m, 3,`:

Con mínimo de noches y un límite holgado.

En `Add("RESIDENTE20", DiscountType.Percentage, 20m, 2,`:

Un uso por encima de lo canjeado, para que quede por encima del
80 % y encienda el indicador de «por agotarse». Se calcula a
partir del recuento real en vez de fijar un número: el lote de
reservas cambia con la fecha de arranque, y un 7 escrito a mano
podría quedar por debajo de los canjes y romper la restricción
CK_PromoCodes_Uses.

En `Add("BIENVENIDA500", DiscountType.Fixed, 500m, 2,`:

── Los cinco que existen para los demás estados ──

Ninguna reserva sembrada los nombra, así que su CurrentUses no
tiene reservas detrás. Es deliberado y es la única forma de que
«agotado» y el bloqueo de borrado se puedan ver: el generador de
reservas solo reparte los tres códigos de arriba.

En `Add("BIENVENIDA500", DiscountType.Fixed, 500m, 2,`:

Monto fijo, para que la columna de descuento tenga los dos
colores. Vence en cinco días: enciende «por vencer».

En `Add("NAVIDAD25", DiscountType.Percentage, 25m, 3,`:

Programado: su vigencia todavía no empieza.

En `Add("TIKTOK10", DiscountType.Percentage, 10m, 1,`:

Agotado: sin usos libres aunque esté encendido y vigente. Es
también el que no se deja borrar.

En `Add("SEMANASANTA12", DiscountType.Percentage, 12m, 4,`:

Expirado: Semana Santa del año pasado.

En `Add("PRENSA30", DiscountType.Percentage, 30m, 1,`:

Apagado: preparado y sin encender, para el filtro «Inactivos».
Sin canjes, así que además es el que sí se puede borrar.

#### `DatabaseSeeder.SeedGuests()`


Es la primera decisión de normalización del modelo: si dos reservas traen el mismo correo, comparten fila y el historial del huésped existe. Los mocks no distinguen, así que aquí es donde se ve el efecto.

En `PhoneNational = booking.GuestPhone,`:

El número nacional pelado y el ISO del teléfono, separados,
igual que en el modelo de los slices.

En `NationalityCode = null,`:

NationalityCode queda null a propósito: los mocks no
capturan nacionalidad, y es un dato distinto del país del
teléfono. Rellenarlo con el del teléfono sería inventar.

#### `DatabaseSeeder.SeedBookings()`

En `CreatedByUserId = b.Source == MBook.BookingSource.Manual ? users.Reception : null,`:

Lo que entra por web o por iCal no tiene autor humano.

#### `DatabaseSeeder.SeedNightlyRates()`


El mock guarda una sola `RatePerNight` plana, así que todas las noches salen iguales y con `AppliedRuleName = "Tarifa Base"`. No se reparte el `+25%` de viernes y sábado de `PricingEngineMock` porque la reserva sembrada no lo cobró: esa columna es un *snapshot* de lo que se facturó, y rellenarla con lo que hoy diría el motor desajustaría la suma contra `SubtotalAmount`.

#### `DatabaseSeeder.SeedBookingAddons()`

En `AddonNameSnapshot = addon.Name,`:

Snapshot: el nombre y el precio del momento de la compra, no
los del catálogo de hoy.

#### `DatabaseSeeder.SeedPayments()`

En `var type = ordered.Count == 1 && p.Amount >= b.Total`:

Un solo cobro que cubre el total es un pago completo; el primero
de varios es el anticipo y los siguientes, saldo.

En `ProviderEventId = null,`:

Sin ProviderEventId: no hubo webhook. La columna existe para
la idempotencia de los cobros en línea de verdad, y su índice
único está filtrado justo por eso.

En `RecordedByUserId = provider == PaymentProvider.Stripe ? null : users.Reception,`:

Cobrado en recepción salvo que haya entrado por pasarela.

#### `DatabaseSeeder.SeedStatusHistory()`


La semilla **no reconstruye las transiciones intermedias** porque no las conoce: los mocks guardan el estado final y nada más. Inventar una cadena `pending → confirmed → checked_in` con fechas fabricadas llenaría de ficción la única tabla que existe para saber qué pasó de verdad.

#### `DatabaseSeeder.SeedManualBlocks()`

En `EndDate = block.To,`:

To exclusivo en el modelo, EndDate exclusivo en la tabla: el
mismo convenio, así que la copia es directa.

En `ReleasedAtUtc = null,`:

Ninguno de la semilla se liberó antes de tiempo.

#### `DatabaseSeeder.SeedRateRules()`

En `ThroughDate = rule.Through,`:

Through inclusiva en el modelo, ThroughDate inclusiva en la
tabla. El nombre distinto es justo lo que evita confundirla
con el EndDate exclusivo de los bloqueos.

En `DaysOfWeekMask = (RuleDaysMask)(byte)rule.Days,`:

Las dos máscaras ponen el lunes en el bit 0, así que el
valor numérico se conserva.

#### `DatabaseSeeder.MapStatus()`

#### `DatabaseSeeder.MapProvider()`

En `MBook.PaymentMethod.OnlineGateway => PaymentProvider.Stripe,`:

La pasarela de la demo es Stripe; el día que haya dos, esto sale del
propio movimiento y no de una suposición.

#### `DatabaseSeeder.DeterministicId()`

#### `DatabaseSeeder.CompleteResortActivitiesAsync()`


**Relativa a hoy, no a fechas fijas.** Se siembran la semana en curso y la siguiente contando desde el día en que se ejecuta. Unas fechas escritas a mano convertirían la agenda en pasado a las pocas semanas, y «Actividades hoy» y el cuadrante semanal —que es lo que esta pantalla enseña— saldrían siempre vacíos.

El patrón es el de un resort de verdad: lo mismo cada semana, con clases diarias por la mañana y espectáculos el fin de semana. Un par quedan sin publicar a propósito, para que se vea la diferencia entre borrador y publicada sin tener que crear una.

En `var today = DateOnly.FromDateTime(DateTime.Today);`:

El lunes de esta semana. DayOfWeek pone el domingo en 0, así que se
desplaza para que la semana empiece en lunes.

En `var plan = new (int Day, string Title, string Description, string Location,`:

día de la semana (0 = lunes), título, descripción, ubicación,
inicio, fin, cupo, publicada

En `(5, "Cine bajo las estrellas", "Proyección al aire libre sobre la arena, con mantas y palomitas.", "Playa P...`:

Sin hora de fin: la proyección termina cuando termina la
película, y la tabla tiene que saber enseñar solo la de inicio.

En `(6, "Torneo de voleibol en playa", "Equipos mixtos de cuatro, inscripción en recepción.", "Playa Privada", ...`:

Sin publicar: se confirma según el tiempo del fin de semana.

En `IsPublished = item.Published`:

La cata de la semana que viene sigue en borrador: falta
cerrar con el proveedor.

#### `DatabaseSeeder.CompletePrivateEventInquiriesAsync()`


**Relativa a hoy.** Las fechas deseadas se calculan como días desde la ejecución, no escritas a mano: con fechas fijas los tramos «Próximos 30 días» y «Próximos 90 días» del filtro quedarían vacíos a las pocas semanas, y «Confirmadas (próximas)» marcaría cero.

**Una sola boda confirmada.** La tabla tiene un índice único filtrado que no deja dos el mismo día, así que la semilla siembra una confirmada y deja otra boda distinta en revisión sobre esa misma fecha: es el choque que la pantalla tiene que saber explicar, y sin él no habría forma de probar la regla sin inventarse datos a mano.

En `var staff = await db.Users`:

Los coordinadores son usuarios reales: AssignedToUserId es clave
foránea contra auth.Users, así que no se puede inventar un nombre.

En `var plan = new (int Days, PrivateEventType Type, string Title, string Client, string Email,`:

días desde hoy, tipo, título, cliente, correo, teléfono, invitados,
estado, coordinador (índice o -1), bloquea fecha, notas

En `(18, PrivateEventType.Wedding, "Boda Fernanda & Luis", "Fernanda Caballero", "fer.caballero@ejemplo.com",`:

Misma fecha que la anterior: el choque que la pantalla explica.

En `CreatedAtUtc = now.AddHours(-6 * ++received)`:

Escalonadas hacia atrás: una bandeja en la que todo entró
en el mismo segundo no deja ver qué lleva más tiempo sin
contestar, que es justo lo que se mira al abrirla.

#### `DatabaseSeeder.CompleteInquiryGuestsAsync()`


**No se siembran los nueve eventos, y es el punto.** La ficha existe para enseñar tres situaciones distintas, y si todas las solicitudes llegaran con la lista completa no se vería ninguna:

- La **luna de miel Peralta**, con sus dos invitados: la lista completa y pequeña, donde el recuento cuadra con la estimación.
- La **cena Molina**, 7 nombres de 12, con las dos alergias que las notas de la solicitud ya mencionaban: la lista a medias, que es el caso normal de un evento en curso.
- La **boda Sofía & Marc**, 14 de 65, con las cuatro generaciones y un par sin especificar: la que hace visible la cuadrícula entera y el avatar neutro.
- Las demás se quedan **vacías a propósito**, para que el estado «todavía no hay nombres» se vea en la demo y no se descubra en producción.

Las ids son nuevas en cada siembra y no deterministas: a diferencia de los cupones, aquí nada apunta a un invitado desde fuera, así que no hay nada que empatar.

En `Guid? ByTitle(string title) => inquiries`:

Por título y no por índice: el plan de solicitudes se reordena y una
posición fija acabaría colgándole los invitados de una boda a una
convención.

En `var plan = new (string Title, (string Name, EventGuestKind Kind, string? Note)[] Guests)[]`:

título de la solicitud, y sus invitados: nombre, clase, nota

En `("A. Fournier", EventGuestKind.Adult, null),`:

Los dos que llegaron en una lista por correo, con el nombre
y nada más. Entran como adultos, que es lo que son salvo que
alguien diga lo contrario, y lo que había que saber de ellos
—si eran menores— se marca cuando se sepa.

#### `DatabaseSeeder.CompleteLuggageAsync()`


**Los datos los genera `LuggageMockService`**, igual que el resto de este archivo: el mock se construye, se lee su semilla y se traduce a filas. Reimplementar aquí los cinco folios daría dos datasets parecidos y ninguna forma de saber cuál está mal.

**El nombre del huésped sale de la reserva cuando hay reserva, no del mock.** El mock inventó sus propios nombres y no cuadran con los códigos que cita: `AUR-2026-0087` es de Camila Castro en la Suite Poniente, y el mock lo daba como Camila Toledo en la Suite Aura. Al leer de la FK, la pantalla saca el código y la unidad de la estancia real, así que dejar el nombre inventado pintaría un folio que se contradice solo. Los que no tienen reserva —el único externo— sí conservan el nombre del mock.

Las horas del mock son relativas a «ahora» y locales; las columnas son UTC. La conversión ocurre aquí.

En `var racks = await db.StorageRacks.ToListAsync(ct);`:

── Bodegas ──

Se siembran aunque ya hubiera alguna: sin bodegas no hay folio que
pueda colgar de ninguna parte, y es la tabla de la que depende todo
lo demás.

En `if (!await db.LuggageTags.AnyAsync(ct))`:

── Pool de tags ──

Los cuarenta que el mostrador tiene grabados. Sin columna de
estado: si un tag está tomado se deduce de los folios abiertos.

En `var stays = await db.Bookings`:

── Folios ──

En `GuestName = stay?.Guest ?? ticket.GuestName,`:

El de la estancia si la hay; si no, el que trae el mock.

#### `DatabaseSeeder.CompleteLostPropertyAsync()`


**Las estancias del mock no se copian.** Cita códigos que en la base son otra cosa: `AUR-2026-0093` y `AUR-2026-0095` son reservas *futuras*, y nadie olvida un reloj en una cabaña en la que todavía no ha dormido. Es el mismo problema que tuvo la semilla del guardaequipaje con los nombres. Cada hallazgo vinculado se ata a una estancia real que estaba en curso el día que se encontró —o, si no hay ninguna, a la última que había terminado—, y su lugar pasa a ser la unidad de esa estancia. Así el huésped, el teléfono y la unidad que pinta la pantalla cuentan la misma historia.

Lo demás —descripción, categoría, antigüedad, estado, foto— sí sale del mock, que es como se siembra todo en este proyecto.

Va después de las reservas por lo mismo que el guardaequipaje: sin ellas no habría estancias con las que vincular.

En `NotifyChannel = item.NotifiedAtUtc.HasValue ? NotifyChannel.WhatsApp : null,`:

El mock marca notificados sin decir por dónde; la base
exige que un aviso diga su canal para poder auditarlo.

#### `DatabaseSeeder.CompleteSuppliesAsync()`


**El saldo concilia.** Cada insumo abre con una entrada y los movimientos de después lo llevan hasta la existencia que se guarda: la suma del historial y la columna `Stock` dicen lo mismo.

**Las tres compras «previas a la apertura» del mock no se siembran.** No tienen movimiento, y en la base una compra es una entrada con pago: sembrarlas obligaría a inventar entradas que sumarían existencias que ya están en el saldo de apertura. Las importaciones históricas sin movimiento quedan fuera hasta que alguien las pida.

Las salidas a unidades se atan a una unidad real por su nombre: el mock se construye con los nombres de la base.

#### `DatabaseSeeder.CompleteNotificationsAsync()`


**Las alertas no se copian tal cual.** Nombran huéspedes y unidades del mock que no cuadran con los folios que citan: «Camila Toledo en Suite Aura» es, en la base, Camila Castro en Suite Poniente. El texto se corrige con el dato real de cada folio, igual que hizo la semilla del guardaequipaje con los nombres. La reserva de mesa no se toca porque las mesas siguen en mock y no hay con qué contrastarla.

**Los endpoints apuntan a `*.aurastay.example`, que no existe.** El historial sembrado dice que respondieron 200, y es solo muestra: en cuanto alguien pulse «Probar», el envío real fallará por DNS y el endpoint pasará a rojo, que es la verdad. Los secretos se guardan cifrados con Data Protection, como los que se den de alta a mano.

En `foreach (var rule in await mock.GetRulesAsync())`:

── Reglas ──

En `var endpoints = await mock.GetEndpointsAsync();`:

── Endpoints y suscripciones ──

En `foreach (var delivery in await mock.GetDeliveriesAsync())`:

── Historial de entregas ──

En `var bookings = await db.Bookings`:

── Alertas del panel, con los datos reales de cada folio ──

En `var cancelled = await db.Bookings`:

La alerta de cancelación cita AUR-2026-0091, que en la base está
confirmada. Se ata a la última reserva que de verdad se canceló.

#### `DatabaseSeeder.CompleteStaffAccessAsync()`


**Las personas del mock no se siembran.** «Andrea Morales» o «Camila Ruiz» serían cuentas de verdad en `auth.Users`, con las que alguien podría intentar entrar. Las cuentas son las que ya había: Gerencia pasa a Administrador y Recepción al perfil Recepción. La bitácora empieza vacía: la del mock contaba cosas que nunca pasaron.

En `CreatedAtUtc = created.AddMilliseconds(i)`:

Un milisegundo de diferencia para que el orden de la
pantalla sea el del mock.

#### `DatabaseSeeder.CompleteDevicesAsync()`


**Los tags no se crean: se completan.** Los cuarenta del guardaequipaje ya están en `ops.LuggageTags`; aquí reciben el material y el UID que el mock les daba por número, y tres pasan a dañado o extraviado como en el mock (solo si ningún folio los tiene). Se añaden además las 12 pulseras del mock. Lo que no se copia es qué tag está en uso ni a quién: eso lo deducen los folios reales.

Las placas de alojamiento del mock citaban unidades inventadas («Habitación 204», «Villa Palma»). Se reasignan a unidades reales y su ruta toma el slug de cada una. Los escaneos no se siembran: no hay página pública que los registre, y una cifra sembrada sería inventada.

En `foreach (var p in await mock.GetPeripheralsAsync())`:

── Periféricos ──

En `var held = await db.LuggageTickets`:

── Tags existentes: material, UID y estado físico ──

En `var wristbands = (await mock.GetTagsAsync()).Where(t => t.Kind == ReusableTagKindView.Wristband).ToList();`:

── Pulseras ──

En `var units = await db.Units`:

── Placas ──

### [`tests/Support/Fixtures/RestaurantSeed.cs`](../../tests/AuraStay.Tests/Support/Fixtures/RestaurantSeed.cs)

#### `RestaurantSeed`


Son los datos que vivían en `MenuMockService`, traídos a un sitio que no es un servicio: los escribe `DatabaseSeeder` en `restaurant.*` y las pruebas los usan como catálogo en memoria. Un solo origen, para que lo sembrado y lo probado no se separen.

**Los ids son fijos**, también los de los platillos. Un pedido de Atención al huésped guarda la clave `dish:{id}`; con ids al azar cambiaría en cada base nueva.

#### `RestaurantSeed.Venues`

En `new(KojiId, "Kōji", "Alta Cocina Asiática", "Resort Elegante", 24, null, true,`:

Solo cena y cerrado lunes y martes: es el de plazas contadas.

#### `RestaurantSeed.BuildDishes()`

En `(BrasaId, DishCategory.Starters, "Ostiones de Baja",`:

── Brasa & Mar · 14 ──

En `(OlivoId, DishCategory.Starters, "Burrata de Puglia",`:

── Olivo · 10 ──

En `(KojiId, DishCategory.Starters, "Edamame con sal de yuzu",`:

── Kōji · 9 ──

En `(AlbaId, DishCategory.Breakfast, "Buffet de desayuno",`:

── Terraza Alba · 11 ──

#### `RestaurantSeed.Tables`


Kōji abre de miércoles a domingo: el sembrador lleva sus reservas al primer día que abra desde el de sembrar. Las horas son las que ofrece cada turno; la que no encaje se descarta en vez de dejar una reserva en un horario que no existe.

### [`tests/Support/Fixtures/ServiceCatalogSeed.cs`](../../tests/AuraStay.Tests/Support/Fixtures/ServiceCatalogSeed.cs)

#### `ServiceCatalogSeed`


Las asistencias conservan los nombres de la lista que antes estaba escrita en el código («Toallas», «Limpieza», «Hielo», «Pedir cuenta», «Falla de luz / agua»), para que el huésped vea lo mismo que veía.

El spa ya no sale de los extras de reserva. Aquellos incluían «Traslado aeropuerto» y «Cuna para bebé» bajo la etiqueta Spa. Ahora son servicios de spa de verdad; el masaje de 60 minutos conserva su precio, 1 200.

### [`tests/Support/Database/TestStays.cs`](../../tests/AuraStay.Tests/Support/Database/TestStays.cs)

#### `TestStays`


Cada prueba trae la suya para no depender de lo que dejó otra ni del estado de la semilla, que se calcula relativo a hoy. Cuelgan de una unidad sembrada; `core.Bookings` no impide dos reservas en la misma unidad —eso lo hace `core.BookingLocks` al reservar—, así que no chocan.

