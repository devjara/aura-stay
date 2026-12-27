# Common/Persistence · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## `DbLocks`: comprobar y guardar por turnos · 26 de diciembre de 2026

Cuando una regla se comprueba y luego se guarda («¿quedan lugares?»), dos personas pueden
pasar la comprobación a la vez. `DbLocks.BeginAsync(db, recurso)` abre una transacción y
toma un turno con nombre en SQL Server (`sp_getapplock`): el segundo espera y comprueba
con lo del primero ya guardado. El turno se suelta al terminar la transacción, también si falla.

| Turno | Quién lo toma |
|---|---|
| `Seats` | Alta y edición de una reserva de mesa |
| `Nights` | Alta de una reserva; alta y edición de bloqueos |
| `Table` | Anotar platillos, repartir y cobrar las cuentas de una mesa |
| `Tips` | Reparto de propinas |

- **iCal no toma `Nights`:** lo que llega de una OTA no se puede rechazar. Si coincide con
  un alta, la siguiente sincronización vuelve a buscar choques y avisa.
- **La comprobación va después de tomar el turno**, nunca antes.
- **Espera 10 segundos;** pasado ese tiempo sale `BusyMessage`, un motivo nuestro.
- **Quien no toma el turno no espera:** cada sitio que escribe sobre lo mismo tiene que pedirlo.

## Operaciones que se pueden repetir · 26 de diciembre de 2026

Si la conexión se corta al guardar, nadie sabe si quedó. Por eso el formulario crea el
identificador de la operación al abrirse y lo conserva en cada reintento.

- **El identificador es el `Id` de la fila** de la reserva, del cobro o del reembolso. La
  clave primaria impide guardarla dos veces, y no hizo falta migración.
- **Repetir con los mismos datos** devuelve lo ya guardado.
- **Repetir con otros datos** se rechaza y se dice qué quedó registrado.

## `SqlConflicts`: por qué se rechazó un guardado · 26 de diciembre de 2026

Un `catch (DbUpdateException)` sin condición culpaba a «otra persona» de cualquier
error. Ahora se pregunta: `IsDuplicate` (2601, 2627), `IsReferenced` (547) e `IsRace`
(repetido o interbloqueo, 1205). Miran toda la cadena de causas, porque EF envuelve el
interbloqueo en `InvalidOperationException` y no en `DbUpdateException`.

- **Reservas de mesa:** quien reserva toma el turno del restaurante y el día (ver `DbLocks`).
  Con `Serializable`, ocho a la vez acababan en interbloqueo y a veces saltaba al leer los
  lugares, fuera de lo que se capturaba.
- **No se activó `EnableRetryOnFailure`:** EF no lo admite junto con las transacciones
  que abre el código, y repetir solo un cobro exigiría revisar cada una.

## Una operación, un contexto · 15 de diciembre de 2026

`AppDbContext` se registra dos veces en `Program.cs`: con `AddDbContext` (vive lo que dura el circuito) y con `AddDbContextFactory(..., ServiceLifetime.Scoped)`. La fábrica es `Scoped` para que cada contexto que crea resuelva el `ITenantContext` del circuito y conserve los filtros por propiedad.

En Blazor Server el contexto del circuito lo comparten todos los servicios de una pestaña, y EF no admite dos consultas a la vez sobre él: un temporizador, un evento del chat o dos clics seguidos lanzan `InvalidOperationException` («A second operation was started on this context»). La regla está en `CLAUDE.md`: cada método de un servicio abre su contexto con `IDbContextFactory<AppDbContext>`, y si la operación tiene varios pasos se lo pasa a sus ayudantes.

**Estado de la migración**

- **Con fábrica: todos los servicios que usa una pantalla.** Reservas (con los huéspedes), Pagos y caja, Unidades, Tarifas, Cupones, Extras, Reportes, Insumos y conteos, Equipaje y objetos perdidos, Eventos, Dispositivos, iCal, el centro de notificaciones completo, el correo de la propiedad, la tarjeta del personal, y lo que ya estaba (panel, campana, Restaurante, CMS, marca, chat, pedidos y bandeja de correo).
- **Con el contexto del circuito, a propósito:** `StaffAccessService` y `PasswordLinkService`. Los dos usan `UserManager<User>`, que va atado al `AppDbContext` del ámbito. Si el usuario se cargara con otro contexto, `UserManager.UpdateAsync` lo adjuntaría al suyo y fallaría con «already being tracked» cuando ese contexto ya lo tuviera. Son pantallas de administración, de poco tráfico simultáneo.
- **Sin circuito, no aplica:** `EmailDispatcher` (un ámbito por vuelta del servicio en segundo plano), `EmailEventHandler` (un ámbito por petición del webhook) e `InstallationSetup` (comando de consola).

**Lo que cambia en las pantallas.** Antes, dos cargas a la vez chocaban con una excepción. Ahora las dos corren, y la más vieja puede terminar después y pintar datos de un filtro anterior. Una pantalla que recarga por filtro usa `LatestLoad` ([`common/ui.md`](ui.md)), que solo deja pintar la última carga.

Los `_dbGate` de `GuestPortal` y `GuestCare` se quedan como defensa extra: con la fábrica ya no hacen falta para la base, pero ordenan las recargas de la pantalla.

**La regla se comprueba sola** (16 de diciembre de 2026):

- **`tests/Architecture/DbContextPerOperationTests`** recorre por reflexión los tipos de la aplicación. Falla si alguno recibe `AppDbContext` en el constructor o lo inyecta en un componente, y dice quién.
- **Las excepciones están en su lista `Allowed`, con el motivo:** `StaffAccessService`, `PasswordLinkService`, `EmailDispatcher` y `EmailEventHandler`. Otra prueba falla si una ya no recibe el contexto, para que la lista no crezca sola.
- **`tests/Architecture/SameServiceConcurrencySqlTests`** lanza varias lecturas a la vez sobre una misma instancia de Reservas, Caja, Cupones, Extras, Tarifas, Equipaje y Dispositivos.
- **Se comprobó que atrapan una vuelta atrás:** con un único contexto compartido, las cinco fallan con «A second operation was started on this context instance».

**Pruebas:** `tests/Support/Database/SqlContextFactory.cs` es la fábrica de las pruebas de SQL. Da un contexto nuevo en cada llamada, con los interceptores que pida la prueba.

## Código

### [`Common/Persistence/AppDbContext.cs`](../../../src/AuraStay.Web/Common/Persistence/AppDbContext.cs)

#### `ITenantContext`


Existe antes que la autenticación a propósito: los filtros globales se escriben una sola vez, al crear el modelo, y añadirlos después obligaría a revisar cada consulta ya escrita para ver si se colaba datos de otra propiedad. Lo implementa `SessionTenantContext`, que lee la claim de propiedad de la sesión, y las consultas no han tenido que cambiar al llegar la autenticación.

#### `AppDbContext`


Hereda de `IdentityUserContext{TUser, TKey}` y **no** de `IdentityDbContext`: la segunda añadiría `AspNetRoles` y `AspNetUserRoles`, dos tablas y un JOIN para guardar un enum de tres valores del dominio. El rol vive como columna en `auth.Users` y viaja en la sesión como `ClaimTypes.Role`, así que `[Authorize(Roles = …)]` funciona igual.

Las tablas que sí entran —usuarios, claims, inicios de sesión externos y tokens— se renombran y se mueven al esquema `auth` en `AuthConfigurations`.

#### `AppDbContext.RefreshTokens`


auth

`Users` la declara IdentityUserContext, junto con UserClaims,
UserLogins y UserTokens.

#### `AppDbContext.Properties`


core

#### `AppDbContext.CmsPages`


cms. Las páginas filtran por propiedad como todo lo demás. Bloques, contenidos y referencias no tienen `PropertyId`: filtran **a través de su página** (`x.Page!.PropertyId`, `x.Block!.Page!.PropertyId`…). Sin ese filtro EF avisa (10622) de que un hijo podría verse sin su página, y una consulta directa a `CmsBlockContents` leería contenido de otra propiedad.

#### `AppDbContext.ResortActivities`


events

#### `AppDbContext.Restaurants`


restaurant

#### `AppDbContext.NotificationTemplates`


notify

#### `AppDbContext.StorageRacks`


ops

#### `AppDbContext.ApplyGlobalFilters()`


La lista es **explícita y no por reflexión**: así se lee de un vistazo qué tablas están aisladas y qué tablas no, que es exactamente la pregunta que hay que poder contestar sin dudar en un sistema multi-cliente.  Un filtro global solo se pone en entidades con columna `PropertyId` propia. Uno que navegara (`r => r.Unit.PropertyId == …`) metería un JOIN en cada consulta de esa tabla y no se podría indexar; por eso `RateRule`, `IcalFeed` y `BookingLock` llevan la columna denormalizada.  Las hijas que solo se leen a través de su padre —acompañantes, noches, extras, bitácora, imágenes, horarios— **no** llevan filtro: el padre ya está filtrado, y darles la columna sería mantener un dato redundante para nada.

En `b.Entity<Unit>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) &...`:

Catálogos e inventario: propiedad + soft delete.

En `b.Entity<RateRule>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Operativas e historial: solo propiedad. Nada de soft delete en
reservas, pagos ni bitácoras.

En `b.Entity<WebhookSubscription>().HasQueryFilter(x =>`:

Las suscripciones son la quinta excepción a la regla de no navegar:
cuelgan de su endpoint sin PropertyId propio. Sin filtro, un
`db.WebhookSubscriptions` suelto —que es como se busca a quién mandar
un evento— devolvería los endpoints de otra propiedad.

En `b.Entity<LuggageTag>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

El pool de tags no lleva soft delete: un tag que se rompe se apaga
con IsActive, no se borra, porque los folios viejos siguen
nombrándolo. Los folios tampoco, como el resto del historial.

En `b.Entity<UnitAmenity>().HasQueryFilter(x =>`:

La tabla de unión sí lleva filtro, navegando a sus dos padres.

Es la excepción a la regla de no navegar, y tiene motivo: se lee
siempre junto con Unit y Amenity, así que el JOIN ya está ahí y el
filtro no añade coste. Sin él, una amenidad dada de baja dejaría
filas de unión apuntando a un padre que la consulta ya descartó, y
la navegación requerida vendría en null.

En `b.Entity<InquiryGuest>().HasQueryFilter(x =>`:

Los invitados de un evento son la segunda excepción, y por un motivo
distinto: la tabla no tiene PropertyId —cuelga de su solicitud—,
pero sí tiene navegación obligatoria al padre. Sin este filtro, un
`db.InquiryGuests` suelto devolvería los invitados de solicitudes de
otra propiedad, porque el filtro del padre no viaja solo.

Es además lo que pide EF Core: sin él avisa con EF10622, y la regla
de esta solución es compilar con cero warnings. Un aviso que se deja
pasar es el que esconde al siguiente.

En `b.Entity<LuggagePiece>().HasQueryFilter(x =>`:

Las piezas de un folio son la tercera excepción, y por lo mismo que
los invitados: no tienen PropertyId —cuelgan de su folio— pero sí
navegación obligatoria al padre. Sin este filtro, un
`db.LuggagePieces` suelto —que es como se calcula el pool de tags—
contaría los bultos de otra propiedad, y el mostrador vería tags
ocupados que no son suyos.

En `b.Entity<LostItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Objetos perdidos: historial, así que sin soft delete. Un objeto
devuelto o donado se queda como constancia.

En `b.Entity<Peripheral>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Dispositivos. Sin soft delete: un periférico que se retira se pone
en pausa, y una placa que se quita no deja historial que conservar.

En `b.Entity<SupplyItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Insumos. Sin soft delete: un insumo que ya no se compra se
desactiva, y su historial de movimientos y compras se conserva.

En `b.Entity<GuestConversation>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Chat de Atención al huésped. El portal del huésped no tiene sesión
de personal: sus consultas usan IgnoreQueryFilters y acotan por la
reserva que resolvió el PIN, nunca por un id que mande el cliente.

En `b.Entity<ServiceOrder>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Pedidos de servicio. El portal los lee igual que el chat: sin sesión
de personal, con IgnoreQueryFilters y acotando por la reserva que
resolvió el PIN.

En `b.Entity<StaffGoal>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Metas del personal: cada propiedad ve solo las suyas.

En `b.Entity<CashShift>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Turnos y cortes de caja.

En `b.Entity<AccessRole>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);`:

Perfiles de acceso y bitácora del equipo.

En `b.Entity<AccessRoleGrant>().HasQueryFilter(x =>`:

La matriz es la sexta excepción a la regla de no navegar: cuelga de
su perfil sin PropertyId propio. La comprobación de permisos no pasa
por aquí: lee con IgnoreQueryFilters y el id del usuario, porque se
ejecuta en un ámbito propio sin sesión.

En `b.Entity<LostItemPhoto>().HasQueryFilter(x =>`:

Las fotos son la cuarta excepción a la regla de no navegar, por lo
mismo que las piezas: cuelgan de su objeto sin PropertyId propio, y
sin filtro EF Core avisa con EF10622.

En `}`:

── Sin filtro global, a propósito ──

`auth.Users`: el login busca por correo **antes** de saber de qué
propiedad es el usuario, así que un filtro por PropertyId no
encontraría a nadie; y un SuperAdmin, que tiene PropertyId null,
sería invisible para siempre. El listado de usuarios del panel
filtra explícitamente en su propia consulta, que es donde el
alcance se conoce. Esto quita además el aviso EF10622 sobre
RefreshTokens, que son el extremo requerido de esa relación.

`Properties` y `PropertyModules`: son la raíz, y el selector de
propiedad del SuperAdmin tiene que verlas todas.

Las demás hijas (acompañantes, invitados de evento, noches, extras,
bitácora, imágenes, horarios, tokens): solo se leen a través de su
padre, que ya está filtrado.

### [`Common/Persistence/Configurations/AuthConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/AuthConfigurations.cs)

#### `UserConfiguration`


**Se aplica después de `base.OnModelCreating`**, así que lo de aquí gana: Identity deja la tabla en `AspNetUsers` del esquema por defecto y esto la devuelve a `auth.Users`, que es donde apuntan las claves ajenas de bloqueos, reglas y reservas. Por eso la migración a Identity no obliga a tocar ninguna de esas relaciones.

#### `UserConfiguration.Configure()`

En `b.Property(x => x.UserName).HasMaxLength(150).IsRequired();`:

── Columnas que vienen de IdentityUser ──

En `b.Property(x => x.PasswordHash).HasMaxLength(255);`:

El hash de Identity v3 ocupa 84 caracteres en base64; 255 deja sitio
a un formato futuro sin otra migración.

**Anulable a propósito**: «sin contraseña» es un estado legítimo y es
el que deja `--setup` en el usuario de sistema. Antes había un centinela de texto que no
verificaba nunca; ahora es NULL, que Identity ya entiende como que
esa cuenta no puede entrar. Un estado menos que inventar.

En `b.HasIndex(x => x.NormalizedUserName).IsUnique().HasDatabaseName("UX_Users_UserName");`:

Los dos índices son únicos en la base y no solo en código.

`RequireUniqueEmail` de Identity lo valida su UserValidator, es
decir, en memoria y antes de insertar: dos altas simultáneas pasan
las dos. Identity deja el índice de correo SIN unicidad; aquí sí la
lleva, porque la única garantía de que no haya dos cuentas con el
mismo correo es la que da el motor.

En `b.ToTable("Users", "auth", t => t.HasCheckConstraint(`:

Un Admin o Staff sin propiedad no puede ver nada, y un SuperAdmin con
propiedad fijada deja de ser global. La BD lo impide.

En `b.HasOne(x => x.AccessRole)`:

Restrict: un perfil con personas asignadas no se borra. La pantalla
pide reasignarlas primero, y la base lo garantiza.

#### `AccessRoleConfiguration.Configure()`

En `b.HasIndex(x => x.PropertyId)`:

Un solo perfil de sistema por propiedad.

#### `AccessRoleGrantConfiguration.Configure()`

En `t.HasCheckConstraint("CK_AccessRoleGrants_ViewFirst",`:

Editar o hacer acciones críticas sin poder ver no tiene sentido.

En `b.HasOne(x => x.Role)`:

Cascade: una fila de la matriz no significa nada sin su perfil.

#### `AuditEntryConfiguration.Configure()`

En `b.HasOne<User>()`:

SetNull: borrar una cuenta no borra lo que hizo. El nombre copiado
sigue diciendo quién fue.

#### `IdentityUserClaimConfiguration`


Se renombran de `AspNetUser*` a nombres del proyecto y se mueven al esquema donde vive el resto de la autenticación. No es cosmética: el `AppDbContext` es multi-esquema por diseño y dejar tres tablas con prefijo de framework en el esquema por defecto rompe esa lectura.

**No hay tablas de roles**, porque el contexto hereda de `IdentityUserContext` y no de `IdentityDbContext`: el rol es una columna con tres valores del dominio.

`UserTokens` está vacía hoy y es la que usarán los tokens de restablecimiento cuando exista el módulo de notificaciones; `UserLogins` la necesita el almacén de Identity y queda lista si alguna vez entra un acceso con proveedor externo.

#### `RefreshTokenConfiguration.Configure()`

En `b.HasOne<RefreshToken>()`:

Autorreferencia para seguir la familia de tokens rotados. Restrict:
borrar un token no debe arrastrar al que lo sustituyó.

### [`Common/Persistence/Configurations/CashConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/CashConfigurations.cs)

#### `CashShiftConfiguration`

#### `CashShiftConfiguration.Configure()`

En `b.HasIndex(x => x.PropertyId).IsUnique().HasFilter("[Status] = 'open'")`:

Una sola caja abierta por propiedad. Es el índice el que gana la
carrera de dos aperturas simultáneas, no el `if`.

En `t.HasCheckConstraint("CK_CashShifts_Closed",`:

Cerrado lleva hora de cierre, y solo cerrado la lleva.

#### `CashOutflowConfiguration.Configure()`

En `b.HasOne(x => x.Shift).WithMany(x => x.Outflows).HasForeignKey(x => x.CashShiftId).OnDelete(DeleteBehavior....`:

Restrict: un turno con dinero movido no se borra por detrás del arqueo.

#### `CashCutConfiguration.Configure()`

En `b.HasIndex(x => x.CashShiftId).IsUnique().HasFilter("[Type] = 'final'").HasDatabaseName("UX_CashCuts_OneFin...`:

Un turno tiene un solo Z: es el que lo cierra.

En `t.HasCheckConstraint("CK_CashCuts_Receiver",`:

El Z sin receptor es un cierre que nadie recibió.

#### `CashCutDenominationConfiguration.Configure()`

En `b.HasOne(x => x.Cut).WithMany(x => x.Denominations).HasForeignKey(x => x.CashCutId).OnDelete(DeleteBehavior...`:

Cascade: el desglose no significa nada sin su corte.

### [`Common/Persistence/Configurations/CoreConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/CoreConfigurations.cs)

#### `PropertyConfiguration.Configure()`

En `t.HasCheckConstraint("CK_Properties_LongStay",`:

Más de la mitad ya no es un descuento por estancia larga, es un error de dedo.

En `t.HasCheckConstraint("CK_Properties_BrandColor",`:

Siempre #RRGGBB en mayúsculas: lo normaliza BrandRules antes de
guardar, y la base no acepta otra forma.

En `b.Property(x => x.LongStayMinNights).HasDefaultValue(7).HasSentinel(-1);`:

Por defecto, lo que el código cobraba antes de ser configurable: las
propiedades existentes no cambian de precio con la migración.
El centinela −1 hace que EF mande siempre el valor al insertar: sin él,
un 0 (descuento apagado) se tomaría por «sin valor» y la base pondría 8.

#### `PropertyLogoConfiguration.Configure()`

En `b.HasKey(x => new { x.PropertyId, x.Variant });`:

Un logo por forma: subir otro lo sustituye.

En `t.HasCheckConstraint("CK_PropertyLogos_Size",`:

1 MB: un logo pesa decenas de KB, y se sirve en cada página. La
portada es una foto a pantalla completa: 4 MB.

En `t.HasCheckConstraint("CK_PropertyLogos_ContentType",`:

El monocromático va a una impresora térmica: solo PNG, que
conserva el fondo transparente.

#### `PropertyBrandSettingsConfiguration.Configure()`

En `b.ToTable("PropertyBrandSettings", "core", t =>`:

Las mismas listas que BrandRules: si alguien escribe a mano en la
base, tampoco pasa un valor que la pantalla no sabría pintar.

#### `UnitConfiguration.Configure()`

En `b.HasIndex(x => x.IcalExportToken)`:

Índice filtrado: el token es único entre los que existen, pero casi
todas las unidades lo tienen a null hasta que alguien pide su
enlace, y un único normal trataría esos nulos como colisión.

En `b.HasOne(x => x.Category)`:

Restrict: no se borra una categoría que tiene unidades.

#### `RateRuleConfiguration.Configure()`

En `b.Property(x => x.DaysOfWeekMask).HasConversion<byte>();`:

tinyint. La máscara pone el lunes en el bit 0; ver RuleDaysMask.

En `b.HasIndex(x => new { x.UnitId, x.StartDate, x.ThroughDate })`:

Por aquí entra la resolución de precio: rango por unidad, y el
desempate (Priority, CreatedAtUtc) de vuelta en el índice para no
tocar la tabla.

En `t.HasCheckConstraint("CK_RateRules_Span", "[ThroughDate] >= [StartDate]");`:

>= y no >: la vigencia es inclusiva, así que una regla de un solo
día tiene los dos extremos iguales.

En `t.HasCheckConstraint("CK_RateRules_Days", "[DaysOfWeekMask] BETWEEN 1 AND 127");`:

Una máscara en cero es una regla que no cobra ninguna noche.

#### `BookingConfiguration.Configure()`

En `b.HasIndex(x => new { x.UnitId, x.CheckIn, x.CheckOut })`:

El índice que hace instantánea la disponibilidad: solo las reservas
que de verdad ocupan inventario.

En `b.HasIndex(x => new { x.PropertyId, x.BookingCode }).IsUnique();`:

Único por propiedad, no global: dos resorts pueden generar la misma
serie de folios.

En `b.HasIndex(x => new { x.UnitId, x.ExternalUid })`:

Idempotencia de la importación iCal.

En `b.HasOne(x => x.Unit)`:

Una unidad con historial usa soft delete, así que nunca cascada.

#### `BookingGuestConfiguration.Configure()`

En `b.HasOne<Booking>()`:

Sin CHECK que ate el número de filas a la ocupación: la lista puede
estar incompleta a propósito, y es el caso normal.

#### `BookingAddonConfiguration.Configure()`

En `b.HasOne<Addon>()`:

Restrict: un extra ya vendido no se borra del catálogo.

#### `BookingStatusHistoryConfiguration.Configure()`

En `b.HasOne<Booking>()`:

Restrict, igual que los pagos: la bitácora no se borra en cascada.
Una reserva con historial no se elimina, se cancela.

#### `BookingLockConfiguration.Configure()`

En `b.HasIndex(x => x.ExpiresAtUtc);`:

El barrido de expirados corre seguido y es lo único que mira.

En `b.HasOne<Booking>()`:

Cascade: el lock es efímero y solo vive mientras el checkout está en
curso. SetNull dejaría locks huérfanos reteniendo inventario hasta
que expiren.

#### `ManualBlockConfiguration.Configure()`

En `b.HasIndex(x => new { x.UnitId, x.StartDate, x.EndDate });`:

La otra mitad de la disponibilidad: sin este índice, el de Bookings
sirve de poco, porque toda consulta lee las dos tablas.

En `t.HasCheckConstraint("CK_ManualBlocks_IcalFeed", "[IcalFeedId] IS NULL OR [Reason] = 'external_ical'");`:

Lo que trae un feed es siempre «Calendario de OTA»: si no, se
podría editar o liberar a mano y la siguiente vuelta lo
volvería a poner sin avisar.

En `b.HasOne<IcalFeed>()`:

Sin cascada: SQL Server rechaza dos caminos de borrado hasta la
misma tabla (Unidad → Bloqueos y Unidad → Feeds → Bloqueos). El
servicio borra los bloqueos del feed antes de borrar el feed.

#### `PaymentConfiguration.Configure()`

En `b.HasIndex(x => new { x.Provider, x.ProviderEventId })`:

Idempotencia estricta del webhook: el mismo evento no se aplica dos
veces aunque el proveedor lo reintente.

En `b.HasIndex(x => x.RefundsPaymentId).HasFilter("[RefundsPaymentId] IS NOT NULL");`:

Lo consulta el corte de caja para saber cuanto se ha devuelto ya de
un cobro antes de dejar reembolsarlo otra vez.

En `b.HasOne<Payment>()`:

Autorreferencia: un reembolso apunta al cobro que revierte. Restrict
por lo mismo que las demás: una fila de pago no se borra nunca.

En `b.HasOne<Booking>()`:

Los registros de pago jamás se eliminan en cascada.

En `b.HasIndex(x => x.CashShiftId).HasFilter("[CashShiftId] IS NOT NULL");`:

El corte suma por turno: es la consulta que más se repite del monitor.

### [`Common/Persistence/Configurations/ModuleConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/ModuleConfigurations.cs)

#### `CmsBlockContentConfiguration`

`RowVersion` para que dos editores del mismo bloque no se pisen: el segundo recibe `DbUpdateConcurrencyException`. `PublishedJson` admite `NULL` (nunca publicado), pero si tiene algo debe ser JSON.

#### `CmsBlockReferenceConfiguration`

El índice `(RefKind, RefId)` responde «dónde se usa» esta imagen o unidad sin recorrer los JSON.

#### `ResortActivityConfiguration`

#### `PrivateEventInquiryConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.DesiredDate }, "IX_PrivateEventInquiries_Agenda");`:

Dos índices sobre las mismas columnas, así que llevan nombre
explícito: sin él, EF Core los fusiona en uno y el plano se pierde.

En `b.HasIndex(x => new { x.PropertyId, x.DesiredDate }, "UX_PrivateEventInquiries_OneWeddingPerDay")`:

Una boda confirmada por día. La columna BlocksWeddingDate era un
dato, no una restricción: dos coordinadores confirmando la misma
fecha a la vez pasaban los dos.

#### `InquiryGuestConfiguration.Configure()`

En `b.HasIndex(x => new { x.InquiryId, x.SortOrder });`:

El orden de captura es el que se enseña, así que el índice es el que
sirve la ficha entera de una solicitud.

En `b.HasOne(x => x.Inquiry)`:

Cascade, como los acompañantes de una reserva: sin su solicitud, un
invitado no significa nada. Y al revés que la bitácora o los pagos,
aquí no hay nada que auditar: es una lista de trabajo.

#### `RestaurantConfiguration`

#### `RestaurantConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.Name })`:

Un nombre por propiedad entre los vivos: uno borrado no ocupa el
nombre, para poder volver a dar de alta «Olivo».

#### `RestaurantScheduleConfiguration.Configure()`

En `t.HasCheckConstraint("CK_RestaurantSchedules_Day", "[DayOfWeek] BETWEEN 0 AND 6");`:

Convenio de .NET en esta tabla: 0 = domingo. Es un día suelto,
no la máscara de RateRules (que pone el lunes en el bit 0).

#### `DishConfiguration.Configure()`

En `b.HasIndex(x => new { x.RestaurantId, x.Name }).IsUnique();`:

Un nombre por carta: dos «Pulpo a las brasas» en el mismo
restaurante no se distinguen en la comanda.

En `b.HasOne<Restaurant>()`:

Cascade: un platillo no vive sin su restaurante. Los pedidos que lo
nombran copian nombre y precio, así que no pierden nada.

#### `RestaurantReservationConfiguration.Configure()`

En `b.HasOne<Booking>()`:

SetNull: si se desvincula la habitación, la reserva de mesa sigue en pie.

#### `NotificationTemplateConfiguration`

#### `NotificationConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.Channel, x.CreatedAtUtc })`:

La campana de Vyzor solo pregunta por las no leídas.

#### `WebhookSubscriptionConfiguration.Configure()`

En `b.HasIndex(x => x.EventType);`:

Al buscar a quién mandar un evento se pregunta por el evento, no
por el endpoint.

En `b.HasOne(x => x.Endpoint)`:

Cascade: una suscripción no significa nada sin su endpoint.

#### `WebhookDeliveryConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });`:

El historial se lee de lo más reciente hacia atrás, y los KPI cuentan
las últimas 24 horas.

En `b.HasOne<WebhookEndpoint>()`:

SetNull: borrar el endpoint no borra lo que se le envió.

### [`Common/Persistence/Configurations/OpsConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/OpsConfigurations.cs)

#### `StorageRackConfiguration`

#### `LuggageTagConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();`:

Único por propiedad y no global: dos hoteles pueden tener cada uno
su TAG-01 grabado, y lo normal es que los tengan.

En `b.HasIndex(x => new { x.PropertyId, x.Uid })`:

Un chip no puede estar grabado en dos tags. Filtrado porque un lote
recién dado de alta tiene todos los UID en null.

#### `LuggageTicketConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.ReceivedAtUtc })`:

La bandeja con la que se abre el turno es «lo que sigue en bodega»,
y es casi toda la carga de la pantalla: un índice filtrado por los
no entregados la resuelve sin recorrer el histórico, que es lo que
crece sin parar.

En `b.HasOne(x => x.Booking)`:

SetNull, igual que en las reservas de mesa: borrar una reserva no
puede llevarse por delante el registro de unas maletas que están
físicamente en la bodega.

#### `LuggagePieceConfiguration.Configure()`

En `b.HasIndex(x => new { x.LuggageTicketId, x.Tag }).IsUnique();`:

Un tag no se repite dentro del mismo folio: pasaría si alguien
acerca dos veces la misma maleta al lector.

En `b.HasIndex(x => x.Tag);`:

De aquí sale el pool: «qué folio tiene tomado este tag» se pregunta
en cada lectura de la consola del mostrador.

En `b.HasOne(x => x.Ticket)`:

Cascade y no Restrict, al revés que el resto: una pieza no existe
sin su folio, y no hay ningún caso en que se quiera conservar la
fila de un bulto cuyo folio se borró.

#### `LostItemConfiguration`

#### `LostItemConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.FoundAtUtc })`:

La bandeja abre en «en resguardo», que es lo único que se mueve; el
histórico de devueltos y donados solo crece. Mismo recurso que los
folios del guardaequipaje.

En `t.HasCheckConstraint("CK_LostItems_Place",`:

Exactamente un lugar: o una unidad o un área común. Ninguno
sería un hallazgo sin sitio; los dos, uno que no se sabe dónde
fue.

En `t.HasCheckConstraint("CK_LostItems_Closed",`:

Un objeto se devuelve o se descarta, no las dos cosas.

En `t.HasCheckConstraint("CK_LostItems_Claim",`:

Cada cierre lleva su justificante: sin él, la fila no explica
dónde está el objeto.

En `b.HasOne(x => x.Unit)`:

Restrict: las unidades no se borran, se dan de baja con soft delete.

En `b.HasOne(x => x.Booking)`:

SetNull, como el guardaequipaje: borrar una reserva no puede hacer
desaparecer un objeto que está físicamente en el almacén.

#### `LostItemPhotoConfiguration.Configure()`

En `b.HasOne(x => x.Item)`:

Cascade: una foto no significa nada sin su objeto.

#### `PeripheralConfiguration`

#### `PeripheralConfiguration.Configure()`

En `t.HasCheckConstraint("CK_Peripherals_Network",`:

Un equipo de red sin dirección no se puede probar ni usar.

#### `SupplyItemConfiguration`

#### `SupplyItemConfiguration.Configure()`

En `b.Property(x => x.Stock).HasPrecision(12, 3);`:

Hasta 1,000,000 con tres decimales (litros y kilos), y los importes
con dos. El total de una compra no se guarda: se calcula, así que no
hay columna que pueda desbordarse con cantidad × costo.

#### `SupplyMovementConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.AtUtc });`:

El historial y las compras se leen por fecha, más recientes primero.

En `t.HasCheckConstraint("CK_SupplyMovements_Direction",`:

Cada tipo mueve el saldo en su sentido. Un conteo puede subir o
bajar, pero no quedarse igual: sin diferencia no hay ajuste.

En `t.HasCheckConstraint("CK_SupplyMovements_Purchase",`:

Solo una entrada puede ser compra, y una compra lleva costo y
pago a la vez. Una cortesía, costo cero.

En `t.HasCheckConstraint("CK_SupplyMovements_Unit", "[UnitId] IS NULL OR ([Type] = 'exit' AND [Area] = 'units')");`:

Solo una salida a unidades nombra una unidad.

En `b.HasOne(x => x.Item)`:

Restrict: un insumo con historial no se borra, se desactiva.

En `b.HasOne(x => x.Unit)`:

Restrict: las unidades se dan de baja con soft delete, no se borran.

#### `GuestConversationConfiguration`

#### `GuestConversationConfiguration.Configure()`

En `b.HasIndex(x => x.BookingId).IsUnique();`:

Una conversación por estancia: dos pestañas que abren a la vez la
misma no pueden crear dos.

#### `GuestMessageConfiguration.Configure()`

En `t.HasCheckConstraint("CK_GuestMessages_Internal", "[IsInternal] = 0 OR [Author] = 'staff'");`:

Solo el personal escribe notas internas, y solo el personal
lleva usuario.

En `b.HasOne(x => x.Conversation).WithMany(x => x.Messages).HasForeignKey(x => x.ConversationId).OnDelete(Delet...`:

Cascade: al archivar se borra la conversación y sus mensajes con ella.

#### `GuestConversationArchiveConfiguration.Configure()`

En `b.HasIndex(x => x.BookingId).IsUnique();`:

Un histórico por estancia: archivar dos veces no duplica.

#### `GuestPortalAccessConfiguration.Configure()`

En `b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);`:

Cascade: el acceso no significa nada sin su reserva.

#### `ServiceOrderConfiguration`

#### `ServiceOrderConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();`:

El folio no se repite en una propiedad, y el comando del cliente no
crea dos pedidos de la misma estancia: los dos índices son lo que
sostiene la idempotencia, no la comprobación en C#, que pierde la
carrera entre dos envíos simultáneos.

En `b.HasIndex(x => new { x.BookingId, x.CreatedAtUtc });`:

La bandeja lee por estancia y por fecha; el tablero, lo que sigue
abierto en la propiedad.

En `t.HasCheckConstraint("CK_ServiceOrders_Charge",`:

Un pedido entregado con cargo a la estancia tiene que decir a
qué folio se cargó: es la prueba del cargo. Una entrega anulada
la conserva, porque el cargo existió y se retiró después.

En `t.HasCheckConstraint("CK_ServiceOrders_Cancel",`:

Lo cancelado lleva motivo, y lo que no está cancelado no lo
lleva: un motivo suelto en un pedido vivo es un dato huérfano
que alguien acabará enseñando.

En `t.HasCheckConstraint("CK_ServiceOrders_Delivered",`:

Entregado lleva hora de entrega, y solo lo entregado la lleva;
una entrega anulada se entregó, así que también.

En `t.HasCheckConstraint("CK_ServiceOrders_Payment",`:

El cobro al entregar solo existe si se entregó.

En `t.HasCheckConstraint("CK_ServiceOrders_Reversed",`:

La anulación lleva motivo, hora y autor, y solo la anulación.

En `b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);`:

Restrict: una reserva con pedidos entregados es un folio con
cargos. No se borra por detrás de la contabilidad.

#### `ServiceOrderLineConfiguration.Configure()`

En `b.HasOne(x => x.Order).WithMany(x => x.Lines).HasForeignKey(x => x.ServiceOrderId).OnDelete(DeleteBehavior....`:

Cascade: una línea no significa nada sin su pedido.

#### `ServiceCatalogItemConfiguration`

#### `ServiceCatalogItemConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.Name }).IsUnique();`:

El huésped no distingue dos «Toallas»: el nombre es único en la propiedad.

En `t.HasCheckConstraint("CK_ServiceCatalogItems_Category", "[Category] <> 'food'");`:

Los alimentos son de la carta del restaurante.

### [`Common/Persistence/Configurations/StaffGoalConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/StaffGoalConfigurations.cs)

#### `StaffGoalConfiguration`

#### `StaffGoalConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.UserId, x.MetricKey, x.StartDate })`:

Dos asignaciones del mismo indicador que empiezan el mismo mes, por
dos pestañas a la vez: el índice gana la carrera que la comprobación
de traslape no puede ganar sola.

En `t.HasCheckConstraint("CK_StaffGoals_Origin",`:

De catálogo con su clave; personalizada sin ella.

#### `StaffGoalNoteConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.UserId, x.Month }).IsUnique();`:

Una nota por persona y mes.

### [`Common/Persistence/Configurations/SupplyCountConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/SupplyCountConfigurations.cs)

#### `SupplyCountConfiguration`

#### `SupplyCountConfiguration.Configure()`

En `b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();`:

El folio y el comando: lo que sostiene la idempotencia y el orden.

#### `SupplyCountLineConfiguration.Configure()`

En `b.HasIndex(x => new { x.SupplyCountId, x.SupplyItemId }).IsUnique();`:

Una partida por insumo y conteo.

En `t.HasCheckConstraint("CK_SupplyCountLines_Adjustment",`:

Sin diferencia no hay ajuste, y con diferencia tiene que haberlo.

### [`Common/Persistence/Entities/AuthEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/AuthEntities.cs)

#### `User`


Entidades de persistencia del esquema `auth`.

Son clases mutables y planas a propósito: EF Core las materializa y las
rastrea, y los records inmutables de los slices (Booking, ManualBlock,
RateRule…) siguen siendo lo que consumen los componentes. Los servicios
proyectan de estas a aquellos, así que la UI no carga con PropertyId,
RowVersion ni IsDeleted.


Hereda de `IdentityUser{TKey}`, así que de la clase base vienen `Id`, `UserName`, `Email` (con sus versiones normalizadas), `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, `LockoutEnd`, `AccessFailedCount` y `TwoFactorEnabled`.

**El sello de seguridad es el motivo de heredar.** Cambia al tocar la contraseña, el rol, la propiedad o el estado, y el validador de la cookie lo recomprueba cada pocos minutos: así desactivar a alguien **cierra su sesión abierta**, que antes no pasaba. Lo rota solo `SecurityStampInterceptor`, para que no dependa de que nadie se acuerde.

`UserName` es el correo. El panel no tiene alias y mantener dos identificadores para la misma persona solo crea la pregunta de cuál manda.

#### `User.FullName`


Va aparte de `UserName`, que es el correo con el que se entra. Viaja en la sesión como `AuthClaims.FullName`.

#### `User.Role`


Son tres valores fijos del dominio, no un catálogo que alguien administre: `AspNetRoles` y `AspNetUserRoles` serían dos tablas y un JOIN para guardar un enum. Viaja en la sesión como `ClaimTypes.Role`, así que `[Authorize(Roles = …)]` funciona igual.

#### `User.IsActive`


Se comprueba **después** de verificar la contraseña, nunca antes: avisar de «cuenta inactiva» a quien no la acertó revelaría que la cuenta existe. Y al cambiarlo se rota el sello de seguridad, que es lo que echa a quien ya estaba dentro.

#### `User.TeamArea`


`null` mientras gerencia no la fije: entonces Admin y SuperAdmin cuentan como Gerencia y el resto como Recepción. No da permisos; los permisos siguen saliendo del perfil de acceso.

#### `User.AccessRoleId`


Va **junto** a `Role`, sin sustituirlo. `Role` sigue siendo lo que viaja en la cookie y decide el alcance (SuperAdmin ve todas las propiedades). `AccessRoleId` decide los módulos. Al asignar el perfil de sistema «Administrador», `Role` pasa a `Admin`; con cualquier otro, a `Staff`.

`null` en un Staff significa «sin acceso a ningún módulo», no «acceso a todo».

#### `User.PinHash`


Todavía no hay pantalla que entre con PIN: se guarda para cuando la haya. Cuatro dígitos son diez mil combinaciones, así que el hash solo impide leerlo de la base; la protección de verdad será el bloqueo por intentos.

#### `AccessRole`


No es una tabla de roles de Identity: el rol de la cookie sigue siendo la columna `User.Role`. Esto es el catálogo de permisos por módulo que el administrador del hotel gestiona.

#### `AccessRole.IsSystem`


Uno por propiedad, garantizado por un índice único filtrado.

#### `AccessRoleGrant`


`Module` es una clave del catálogo en código (`ModuleAccess.Modules`), no una FK: los módulos son código, no datos. Un módulo sin fila es un módulo sin acceso.

#### `AuditEntry`


El nombre y el perfil del autor se copian al escribir: la bitácora tiene que seguir diciendo quién fue aunque esa persona cambie de perfil o se borre.

#### `RefreshToken`


Sigue siendo **solo tabla**: nada emite, hashea, rota ni valida un token. Es el esqueleto reservado para las Minimal APIs públicas de las cuatro pieles, que no tienen circuito y sí necesitarán portador. El panel va con la cookie de Identity.

### [`Common/Persistence/Entities/CashEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/CashEntities.cs)

#### `CashShift`


Turnos y cortes de caja, en el esquema `ops`. Fichero propio porque son
cuatro tablas que solo se entienden juntas.

La regla de todo el fichero: el corte CONGELA. Lo que se esperaba, lo que se
contó, quién lo contó y qué salió de la caja se copian al guardar. Si el
corte apuntara a las filas vivas, un reembolso tardío o un usuario
renombrado reescribirían un arqueo que ya se firmó.


**Uno abierto por propiedad.** Lo sostiene un índice único filtrado por `Status = 'open'`, no una comprobación en C#: dos recepciones abriendo a la vez pasarían las dos la comprobación.

**Los cobros se sellan con el turno** en `core.Payments.CashShiftId` al registrarse. El turno no guarda sumas: las calcula el corte y las congela.

#### `CashShift.UpdatedAtUtc`


Existe para mover el `RowVersion`: EF no escribe una fila sin cambios, y un corte X no cambia nada más del turno.

#### `CashShift.RowVersion`


Cada corte y cada salida de efectivo lo tocan. Así, una salida registrada mientras otro cuenta hace fallar el corte —que habría congelado un esperado sin ella— en vez de dejar un arqueo descuadrado.

#### `CashOutflow`


Las compras de Insumos pagadas en efectivo **no** se copian aquí: se leen de `ops.SupplyMovements`, que es su única fuente. Copiarlas daría dos filas del mismo dinero, y la segunda acabaría discrepando.

#### `CashCut`


Todos los importes se copian al guardar. El esperado lo calcula el servidor con lo que hay en la base en ese instante; lo que mande el navegador solo vale para el conteo y las confirmaciones de banco.

**Las identidades son declaradas** salvo la de quien registra, que sale de la sesión. `IdentitySource` lo dice con palabras para que el ticket no afirme más de lo que se comprobó.

#### `CashCut.OpeningFloat`


── Lo esperado, congelado ──

#### `CashCut.CountedCash`


── Lo contado ──

#### `CashCut.TransferExpected`


── Bancos: esperado por el sistema y confirmado por quien cuenta ──

#### `CashCut.CountedByUserId`


── Quién ──

#### `CashCutOutflow`


Copia y no FK: la fuente puede ser una fila de `ops.CashOutflows` o un movimiento de `ops.SupplyMovements`, y el ticket tiene que poder reimprimirse igual aunque cualquiera de las dos cambie.

### [`Common/Persistence/Entities/CoreEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/CoreEntities.cs)

#### `Property`


Entidades de persistencia del esquema `core`: propiedad, inventario,
tarifas, reservas, bloqueos y pagos.

#### `Property.LongStayPercent`


Lo administra quien opera la propiedad. No toca reservas ya guardadas.

#### `PropertyLogo`


**Dentro de la base, como el PDF de la carta:** la versión instalada en el negocio no tiene más configuración que la base, y un logo en disco o en un almacenamiento externo sería una pieza más que respaldar.

Solo PNG, JPEG o WebP, comprobado por la firma del archivo. **SVG no**: es texto que puede llevar código. Se sirve sin sesión en `/branding/{propiedad}/logo/{forma}`: lo ven el huésped y la carta del QR.

#### `PropertyBrandSettings`


**Sin fila, la marca de AuraStay.** Se crea al primer guardado. Los valores por omisión están en `BrandDefaults`, no aquí, para que una propiedad sin fila y una recién guardada sin cambios se vean igual.

El color y los logos no están aquí: el color sigue en `Property.BrandColor` y las imágenes en `PropertyLogo`. Guardar estos ajustes no los toca.

#### `Unit.IcalExportToken`


Va en la unidad y no en el feed porque el enlace que se exporta es uno por unidad: el mismo se pega en Booking, en Airbnb y en quien venga después. `IcalFeed.ExportToken` es anterior y asume uno por plataforma, que obligaría a dar de alta un feed de importación solo para poder exportar.  Nulo mientras nadie haya pedido el enlace de esa unidad.

#### `RateRule`


**La vigencia es inclusiva por los dos extremos**, y por eso el segundo se llama `ThroughDate` y no `EndDate`. En `Booking` y `ManualBlock` el extremo final es exclusivo porque marca una salida; una temporada no es una estancia.

#### `Booking.CheckInTime`


No se guarda una copia de la hora estándar, y es deliberado: copiarla haría indistinguible un check-in temprano negociado de uno heredado, y el día que la propiedad cambiara su política las reservas sin pacto seguirían prometiendo la hora vieja.

#### `Booking.SubtotalAmount`


Importes. Derivados y mantenidos por la aplicación en la misma
transacción que la fila que los mueve.

#### `Booking.ServicesAmount`


Columna propia y no sumada a `AddonsAmount`: un extra se contrató al reservar y un desayuno se pidió el martes a las once. Para los reportes no es lo mismo, y mezclarlos los haría indistinguibles sin recorrer dos tablas.

**Entra en `TotalAmount`.** Si no entrara, recepción cobraría el saldo del folio y el pedido quedaría invisible: el saldo que enseña Pagos es `TotalAmount - PaidAmount`. La escribe la misma transacción que entrega el pedido, con el `RowVersion` de la reserva como testigo, y el alta y la edición de la reserva la **conservan** en vez de recalcularla: el navegador no sabe lo que se pidió desde el portal.

#### `BookingGuest`


El titular nunca está aquí: vive en `Guest` a través de `Booking.GuestId`. La lista puede estar incompleta a propósito —los nombres se capturan cuando se tienen— y la ocupación que manda para tarifa y capacidad sigue siendo `Adults + Children`.

#### `BookingStatusHistory`


`Booking.RowVersion` protege la carrera entre dos transiciones, pero no deja rastro de ninguna. Sin esto nadie sabe quién hizo el check-in, cuándo, ni por qué se canceló.

#### `Payment.RefundsPaymentId`


Sin esta columna un reembolso parcial no se puede controlar: habría que adivinar a qué cobro pertenece comparando referencias, y `ProviderPaymentRef` es anulable, así que la adivinanza falla justo en los cobros en efectivo, que son los que más se reembolsan en recepción.

#### `Payment.CashShiftId`


Se sella al escribir y no se deduce por la fecha: `PaidAtUtc` la puede elegir quien cobra —un pago de ayer registrado hoy—, y por fecha caería en un turno ya cerrado y no lo contaría nadie.

`null` en lo que llega por webhook, en lo sembrado y en lo que se cobró sin turno abierto. Las pasarelas se cuentan en el corte por la ventana del turno, porque nadie las teclea.

### [`Common/Persistence/Entities/ModuleEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/ModuleEntities.cs)

#### `CmsPage`


Entidades de los esquemas de módulo: `cms`, `events`, `restaurant` y
`notify`. Van juntas porque ninguna tiene todavía slice que la consuma; se
separarán en ficheros propios cuando esos módulos se construyan.

#### `ResortActivity`

#### `InquiryGuest`


**La lista puede estar incompleta a propósito**, igual que la de acompañantes de una reserva. `EstimatedGuests` es lo que el cliente dijo al pedir presupuesto y sigue siendo lo que manda para el aforo y el menú; esta tabla son los nombres que han ido llegando, que en una boda aparecen con semanas de diferencia. De ahí el «12 de 90 capturados» de la ficha, y de ahí que **no** haya `CHECK` que ate el número de filas a la estimación: rompería el caso normal.

Sin `PropertyId` y sin filtro global, como las otras hijas: solo se lee a través de su solicitud, que ya está filtrada.

#### `InquiryGuest.Notes`


Texto libre y corto a propósito. Un catálogo cerrado de alergias se queda corto el primer día, y lo que necesita el coordinador es poder escribir «sin gluten, va en silla de ruedas» y que se lea.

#### `Restaurant`

#### `Dish`


Lleva `PropertyId` aunque se alcance por el restaurante: los indicadores de la carta cuentan platillos de toda la propiedad sin pasar por uno, y el filtro global necesita la columna (sección 8.3).

#### `DishDietTag`


Tabla hija y no una máscara de bits: la solución ya tiene dos convenios de días incompatibles y no necesita un tercero de etiquetas.

#### `RestaurantMenuDocument`


En la base y no en disco: la aplicación no tiene almacén de archivos, y un PDF en `wwwroot` no sobrevive a un despliegue ni se respalda con la base. Una carta pesa unos cientos de KB; el límite es 10 MB.

Uno por restaurante: subir otro lo sustituye. Se sirve en `/menu/{id}/pdf`, sin sesión, igual que la carta pública.

#### `NotificationTemplate`

#### `Notification.ReferenceCode`


Añadido el 1 de diciembre de 2026 para el centro de notificaciones. `RelatedEntityId` sirve para navegar pero no se puede enseñar, y sacar el folio de él obligaría a saber en qué tabla buscar según el tipo de evento. Es un *snapshot*: la alerta dice el folio que tenía el registro cuando ocurrió.

#### `EventRule`


Los eventos en sí no están en la base: son código (`NotificationCatalog`), porque solo existe un evento si algo del programa lo dispara. Sin fila para un evento valen los canales por defecto del catálogo; la fila aparece la primera vez que alguien toca un interruptor.

#### `WebhookEndpoint.ProtectedSecret`


Cifrado y no con hash, porque hay que poder recuperarlo para firmar cada envío. Si las claves de Data Protection se pierden, el secreto deja de poder leerse y hay que generar otro: es el precio de no tenerlo en claro en una copia de seguridad.

#### `WebhookDelivery`


**Sobrevive al endpoint.** Borrar un endpoint deja su historial con la FK en `null` y el nombre copiado en `EndpointName`: lo que se le mandó a n8n sigue siendo un hecho aunque el receptor ya no exista.

### [`Common/Persistence/Entities/OpsEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/OpsEntities.cs)

#### `StorageRack`


Entidades del esquema `ops`: la operación del mostrador. Hoy solo el
guardaequipaje; Objetos perdidos vendrá aquí mismo cuando tenga pantalla.

Va en fichero propio y no en ModuleEntities porque este esquema SÍ tiene
slice que lo consume —Features/Luggage/Storage—, que es justo la condición
que aquel fichero pone para separarse.


La capacidad se mide en **bultos y no en folios**: una familia con seis maletas ocupa seis huecos del rack. Contar folios diría que una bodega de veinte espacios aguanta veinte familias.

#### `LuggageTag`


**No lleva columna de estado, y es deliberado.** Si un tag está libre o tomado se deduce de los folios sin entregar. Una columna `IsInUse` que diga «en uso» sobre un folio ya cerrado es un tag perdido del inventario, y con cuarenta etiquetas físicas eso deja al mostrador sin poder recibir equipaje en una semana sin que nadie sepa por qué.  Esta tabla existe para saber **qué etiquetas se grabaron** y poder dar una de baja cuando se rompa, no para llevar su estado momento a momento.

#### `LuggageTag.Kind`


Añadido el 1 de diciembre de 2026, cuando Dispositivos pasó a gestionar esta tabla.

#### `LuggageTag.Uid`


Un lote de etiquetas se da de alta antes de leerlas: el UID se rellena al pasar cada una por el lector, y nunca se inventa.

#### `LuggageTag.Condition`


Sustituye al antiguo `IsActive`, que solo distinguía «sirve» de «no sirve». Que el tag esté **en uso** sigue sin guardarse: se deduce de los folios abiertos. Un tag dañado no entra en el pool aunque nadie lo tenga.

#### `LuggageTicket.BookingId`


Nullable a conciencia, no por descuido: mucha gente deja equipaje **sin estar hospedada** —llega antes de hacer el check-in, o ni siquiera se aloja— y la pantalla ya distingue ese caso como «Pre-check-in / Externo».

#### `LuggageTicket.PartialReason`


Sin motivo escrito, mañana nadie se acuerda de por qué faltaban dos bultos y lo que queda es un folio raro sin explicación. Que esté lleno es además lo que distingue una entrega parcial de una completa: no hay un segundo campo de estado.

#### `LuggageTicket.Booking`


Existe para que el folio pueda enseñar el código de reserva y la unidad **sin copiarlos**: son de la estancia, y duplicarlos daría un folio que sigue nombrando una unidad de la que al huésped ya movieron.

#### `LuggagePiece`


**Tabla propia y no una columna JSON del folio.** La verificación es pieza por pieza —es lo que la pantalla de entrega lee y escribe todo el rato— y el pool de tags se calcula de estas filas. En JSON ninguna de las dos cosas se puede indexar ni consultar.

#### `LuggagePiece.Tag`


Copiado y no una FK a `LuggageTag`: el tag se reutiliza, y el folio de hace tres meses tiene que seguir diciendo con qué etiqueta se guardó aunque esa etiqueta esté hoy en otra maleta. Es un snapshot, como `BookingNightlyRates.AppliedRuleName`.

#### `LostItem`


ops: objetos perdidos 

Distinto del guardaequipaje aunque compartan esquema y sección de menú: allí
se guarda lo que el huésped entrega a sabiendas, aquí lo que aparece
olvidado. Por eso no reutilizan tabla.


**No lleva columna de estado.** Encontrado, notificado, reclamado o descartado se deduce de qué marcas de tiempo están llenas, igual que el folio del guardaequipaje. Una columna aparte que dijera «Notificado» con `ClaimedAtUtc` lleno sería un objeto devuelto que la bandeja sigue contando como pendiente.

**El huésped no se copia.** Nombre, correo y teléfono salen de `Booking`: si recepción corrige el teléfono en la reserva, el aviso tiene que ir al teléfono corregido.

#### `LostItem.Area`


Texto y no tabla: las áreas (`Beach Club`, `Lobby`…) no existen en ningún otro sitio del modelo. Un CHECK obliga a que esté llena exactamente una de las dos columnas de lugar.

#### `LostItemPhoto`


**Tabla aparte y no una columna del objeto.** Una foto pesa cientos de KB y avisar, entregar o descartar no la tocan. Separada, esas escrituras no arrastran los bytes.

#### `Peripheral`


ops: dispositivos 

Los tags y pulseras no tienen tabla propia: son ops.LuggageTags. Dos
inventarios del mismo objeto físico acabarían contradiciéndose.

#### `Peripheral.LastProbeOk`


No hay un agente en el mostrador que mande latidos, así que «conectado» significa «respondió la última vez que se probó», con su hora al lado. Lo mismo que el último estado HTTP de un webhook.

#### `FixedPlate.TargetPath`


Va impresa en el QR, así que cambiarla deja inservibles las placas que ya estén colgadas. La pantalla lo sabe y la exporta de nuevo.

#### `SupplyItem`


ops: insumos y almacén 

Dos tablas y no tres. Una compra es una entrada que lleva costo y forma de
pago: guardarla aparte sería una segunda fuente del mismo gasto, y las dos
acabarían sumando distinto. La pestaña «Compras y costos» es una
proyección de las entradas con pago.

#### `SupplyItem.Stock`


Es una caché del último `SupplyMovement.After`: solo cambia junto con un movimiento, en la misma transacción.

#### `SupplyItem.Version`


Un entero y no un `rowversion` porque la pantalla ya razona con él (`ExpectedVersion`) y lo devuelve en cada formulario. Repetir el mismo comando falla por versión y no duplica stock ni gasto.

#### `SupplyMovement`


Inmutable. Guarda una foto del nombre, SKU, categoría y medida del insumo en ese momento: renombrarlo después no reescribe el historial ni las compras.

#### `GuestConversation`


ops: chat de Atención al huésped 

Decisiones en guestcarechat.md. Mientras dura la estancia, un mensaje por
fila. Al check-out, más el periodo de gracia, el hilo entero pasa a
GuestConversationArchive como JSON comprimido, y las filas sueltas se
borran en la misma transacción.

#### `GuestMessage`


El id lo genera quien escribe, antes de enviar. Un reintento llega con el mismo id y no se duplica.

#### `GuestConversationArchive`


Se consulta desde la reserva, y se respalda con el resto de la base. El contenido va comprimido con gzip; el formato está en `ChatTranscript`.

#### `GuestPortalAccess`


Se guarda con hash: el personal lo ve una sola vez, al generarlo. Deja de servir solo, al hacer check-out, porque cada acceso comprueba que la reserva siga en casa.

#### `GuestPortalAccess.IssuedAtUtc`


Va dentro del token de sesión del portal: regenerar el PIN lo cambia y expulsa a quien entró con el anterior.

#### `ServiceOrder`


ops: pedidos de servicio a la unidad 

Lo que el huésped pide desde el portal, y lo que recepción levanta por
teléfono. Antes vivía en memoria (`GuestOrderMemoryStore`): se perdía al
reiniciar y no podía cargarse al folio, porque un cargo que desaparece con
el proceso no es un cargo. Decisiones en guestcarechat.md, sección 10.


Las líneas guardan **copia** del nombre y del precio con los que se pidió: el catálogo cambia de precio y el pedido de ayer siguió costando lo que costó. Por eso `ServiceOrderLine` no es una FK al catálogo.

`CommandId` es la idempotencia: lo genera quien pide, antes de enviar, y un reintento con el mismo valor no crea un segundo pedido. El índice único está por propiedad y reserva, que es el alcance donde dos envíos del mismo formulario pueden competir.

#### `ServiceOrder.Total`


Columna derivada, como los agregados del folio (`staydatabase.md`, sección 1): se escribe en la misma transacción que las líneas. Sin ella la bandeja tendría que sumar las líneas de cada pedido para pintar una lista.

#### `ServiceOrder.ChargeReference`


Es la prueba de que el cargo se escribió: mientras sea `null`, la pantalla no puede decir «cargado al folio». Lo rellena la misma transacción que mueve `Bookings.ServicesAmount`.

#### `ServiceOrder.RefundPaymentId`


Junto con `PaymentId` deja escrito el viaje completo del dinero: entró por un cobro y salió por este reembolso.

#### `ServiceOrder.RowVersion`


Dos recepciones entregando el mismo pedido a la vez cargarían el folio dos veces. Con esto la segunda falla y la pantalla lo dice.

#### `ServiceCatalogItem`


Los alimentos no están aquí: salen de la carta del restaurante (`restaurant.Dishes`), que es su dueña. Un CHECK lo impide.

Antes este catálogo se proyectaba de los extras de reserva (`core.Addons`) y de cinco asistencias escritas en el código. Los extras son otra cosa —se contratan con la reserva y tienen tipo de cobro—, y una lista en el código no la puede cambiar gerencia.

Borrar es físico y no hace falta `IsDeleted`: las líneas de pedido guardan copia de la clave, del nombre y del precio, así que un servicio retirado no reescribe ningún folio. Para dejar de ofrecerlo sin perderlo, se apaga.

### [`Common/Persistence/Entities/StaffGoalEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/StaffGoalEntities.cs)

#### `StaffGoal`


**Las metas vienen de arriba.** Gerencia fija el objetivo y registra el avance; el sistema no mide a nadie por su cuenta. Por eso no hay valores «automáticos»: una métrica como «ocupación» o «RevPAR» es de la propiedad, no de una persona, y atribuírsela a alguien sería inventar.

`MetricKey` solo dice que el objetivo salió del catálogo de indicadores (y sirve para no asignar dos veces el mismo en una vigencia); el avance se escribe igual que en una meta personalizada.

#### `StaffGoalNote`


Solo la leen y escriben Admin y SuperAdmin, y eso lo comprueba el servidor: ocultarla en pantalla no basta.

### [`Common/Persistence/Entities/SupplyCountEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/SupplyCountEntities.cs)

#### `SupplyCount`


**Por qué hace falta, si `ops.SupplyMovements` ya admite conteos.** Un movimiento solo nace cuando hay diferencia. Un conteo en el que todo cuadró no deja ninguno, y sin esta tabla desaparecía sin rastro: nadie podría demostrar que la bodega se revisó.

Los ajustes siguen siendo movimientos de tipo conteo con `Reference = Code`. Aquí no se repite el saldo: se guarda qué se vio.

#### `SupplyCountLine`


Copia nombre, SKU, medida, ubicación y costo: el conteo tiene que poder reimprimirse igual aunque el insumo se renombre o cambie de bodega.

### [`Common/Persistence/EnumMaps.cs`](../../../src/AuraStay.Web/Common/Persistence/EnumMaps.cs)

#### `EnumMaps`


Los mapas son **explícitos** y no derivados del nombre del miembro: la conversión automática de EF Core (`HasConversion<string>()`) emite el nombre en PascalCase, y varias columnas no lo usan (`WebDirect` → `web`, `DeepCleaning` → `deep_clean`, `MercadoPago` → `mercadopago`). Una regla automática acertaría en la mayoría y fallaría en silencio en esas tres, que es la peor combinación.  Cambiar una cadena de aquí es una **migración de datos**, no un refactor: estas son las que están escritas en las filas y las que viajan a las APIs públicas.

#### `EnumMaps.LuggagePieceKind`


`sports` y no `sports_gear`: es la única de las cuatro cuyo nombre en
C# lleva dos palabras, y la columna no gana nada con el sufijo.

#### `EnumMaps.StockMeasure`


ops: insumos y almacén.

#### `EnumMaps.ChatAuthor`


ops: chat de Atención al huésped.

#### `EnumMaps.ServiceOrderState`


ops: pedidos de servicio a la unidad.

#### `EnumMaps.TeamArea`


Metas del personal. Los enums viven en Reporting.Models porque son de esa
pantalla; las cadenas, como todas, se fijan aquí.

#### `EnumMaps.For()`


Al leer, una cadena desconocida **lanza** en vez de caer al primer valor del enum. Un valor que la aplicación no reconoce es un dato corrupto o de una versión más nueva, y tratarlo como `pending` por descarte lo volvería invisible.

### [`Common/Persistence/Interceptors/SecurityStampInterceptor.cs`](../../../src/AuraStay.Web/Common/Persistence/Interceptors/SecurityStampInterceptor.cs)

#### `SecurityStampInterceptor`


El sello viaja en la cookie y el validador de Identity lo recomprueba cada pocos minutos: si el de la base ya no coincide, la sesión muere. Eso convierte «desactivar a alguien» en «echarlo del panel», que es lo que no pasaba antes: hasta ahora `IsActive` solo se miraba al entrar, y una cookie deslizante en el equipo de recepción podía durar indefinidamente.

**Va en un interceptor y no en los sitios que escriben.** Que una pantalla de administración futura se acuerde de rotar el sello es precisamente lo que no hay que confiar a la memoria de nadie: el día que se olvide, el despido no tendrá efecto y no habrá ningún error que lo delate. Aquí ocurre dentro del mismo `SaveChanges`, así que el cambio y la invalidación son la misma transacción.

**Límite conocido:** `ExecuteUpdateAsync` no pasa por el rastreador de cambios y por tanto **no dispara esto**. Es la contrapartida de usar el rastreador como fuente de verdad. Por eso `--set-password` dejó de usar `ExecuteUpdate` y va por `UserManager`: quien escriba sobre `User` en lote tiene que rotar el sello a mano, y está anotado en la bitácora.

#### `SecurityStampInterceptor.Watched`


`PropertyId` y `Role` están por el mismo motivo que `IsActive`: los dos viajan como claims y deciden qué datos ve la sesión. Mover a alguien de propiedad sin rotar el sello lo dejaría mirando el hotel anterior hasta que cerrara el navegador.  `PasswordHash` entra para el caso en que alguien lo escriba directamente por EF; cuando lo cambia `UserManager` el sello ya viene rotado y la comprobación de abajo lo respeta.

En `nameof(User.AccessRoleId)`:

Cambiar de perfil cambia lo que la sesión puede abrir. Los permisos
se leen de la base y no de la cookie, pero el menú y las pantallas
abiertas se pintaron con el perfil anterior: mejor empezar de cero.

#### `SecurityStampInterceptor.Rotate()`


Es público para poder probarlo: el rastreador de cambios funciona sin conexión a ninguna base, así que llamando aquí directamente se comprueba la regla —y sobre todo el caso de `Context.Update(user)`— sin levantar un servidor.

En `if (Changed(entry.Property(nameof(User.SecurityStamp))))`:

Si quien llama ya rotó el sello —Identity lo hace al cambiar la
contraseña— no se vuelve a tocar: dos rotaciones no son más
seguras que una, y pisar la suya oculta lo que hizo.

#### `SecurityStampInterceptor.Changed()`


**La distinción no es un detalle:** el almacén de Identity actualiza con `Context.Update(user)`, que marca la entidad *entera* como modificada. Con `IsModified` a secas, cada intento fallido de contraseña —que solo incrementa el contador— parecería un cambio de rol, de propiedad y de estado a la vez, y le cerraría al usuario sus otras sesiones por equivocarse al teclear.

### [`Common/Persistence/SystemIds.cs`](../../../src/AuraStay.Web/Common/Persistence/SystemIds.cs)

#### `SystemIds.SystemUser`

Fijo y no aleatorio: la importación iCal firma con él los bloqueos que crea, y `CreatedByUserId` es NOT NULL en bloqueos y reglas de tarifa. Lo crea `--setup`, inactivo y sin contraseña.

### [`Common/Persistence/Setup/InstallationSetup.cs`](../../../src/AuraStay.Web/Common/Persistence/Setup/InstallationSetup.cs)

#### `InstallationSetup`


**Es la única forma de preparar una base.** Desde el 9 de diciembre de 2026 no hay semilla: los datos de prueba solo existen en el proyecto de pruebas. Crea una propiedad sin unidades, sin reservas y sin catálogos, como la encontraría un cliente nuevo. Sirve para desarrollo local, dev, UAT y cualquier instalación real.

**Lo que crea:** la propiedad con los valores por omisión, sus módulos, el rol Administrador (protegido), la cuenta del administrador sin contraseña y el usuario de sistema. Este último lleva el id fijo de `SystemIds.SystemUser` porque la importación iCal firma con él los bloqueos que crea.

**Una sola vez.** Si ya hay una propiedad no toca nada: volver a correrlo sobre una base en uso no debe poder pisar nada.

#### `InstallationSetup.RunAsync()`


**Lanza `ArgumentException`:** Nombre o correo no válidos.

En `db.PropertyModules.AddRange(`:

Los mismos módulos que la base de desarrollo: Hospitality encendido
y el resto apagado hasta que el negocio los contrate.

En `var adminRole = new E.AccessRole`:

El rol protegido no lleva permisos uno por uno: ModuleAccess le da
todo por ser de sistema.

En `db.Users.Add(Account(SystemIds.SystemUser, propertyId, "Sistema", "sistema@aurastay.invalid", UserRole.Staff,...`:

No es una persona: firma lo que entra por iCal o por la web. Nunca
inicia sesión, por eso va inactivo y sin contraseña.

### [`Common/Persistence/TenantContext.cs`](../../../src/AuraStay.Web/Common/Persistence/TenantContext.cs)

#### `TenantScope`


Es un `readonly record struct` y no dos salidas sueltas para que no exista el estado imposible «propiedad concreta *y además* acceso total»: se construye entero o se usa `None`.

#### `TenantScope.None`


Es el valor al que se cae ante cualquier duda. Con `PropertyId = null` y sin acceso total, los filtros globales comparan una columna `Guid` no anulable contra `NULL`, que en SQL no casa con ninguna fila: el fallo deja la pantalla vacía en vez de enseñar los datos de otro hotel. Esa es la dirección correcta del fallo.

#### `SessionTenantContext`


Sustituye al relleno de desarrollo que devolvía la propiedad semilla para todo el mundo. Ninguna consulta cambia: los filtros globales ya estaban puestos y solo ha cambiado de dónde sale el valor que consumen.

**De dónde sale el principal** lo resuelve `PrincipalAccessor`: hay dos orígenes —`HttpContext` en una petición y `AuthenticationStateProvider` dentro de un circuito— y esa lógica la comparte con `SessionUser`, que la necesita para la bitácora de reservas.

**El valor se fija una sola vez por ámbito** (*latch*). El ámbito de un circuito dura lo que el circuito, y la sesión no cambia por debajo: cerrar sesión navega con recarga y tira el circuito entero. Fijarlo evita además que dos consultas de la misma pantalla se ejecuten con alcances distintos si el proveedor de estado cambiara a media vida.

#### `SessionTenantContext.Scope`

En `_resolved = true;`:

Se marca resuelto ANTES de resolver: si la lectura falla, el
fallo es uno y queda en el log una vez, en vez de repetirse en
cada consulta de la pantalla.

#### `SessionTenantContext.ReadScope()`


Estática y pura: es la regla que decide quién ve qué, y así se puede probar sin servidor, sin base de datos y sin circuito.

En `if (user.FindAll(ClaimTypes.Role).Any(c => c.Value == nameof(UserRole.SuperAdmin)))`:

El rol decide el acceso total, no la ausencia de la claim de
propiedad: una claim que falta por un error de programación no debe
poder leerse como «puede verlo todo».

Se busca `ClaimTypes.Role` a mano en vez de `IsInRole`, que depende
del `RoleClaimType` con el que se construyó la identidad. Aquí el
tipo de claim lo escribe AuthService y se sabe cuál es.

En `if (claims.Length != 1)`:

Dos propiedades en la misma sesión no es un caso de uso: es una
sesión mal construida. No se elige una.

#### `SystemTenantContext`


`--setup` y `--set-password` corren sin petición HTTP y sin sesión, así que con `SessionTenantContext` no verían ninguna fila. Siembran y administran la instalación completa, de modo que su alcance es legítimamente todo.

**Solo se registra cuando el proceso arranca con uno de esos interruptores**, y nunca para servir peticiones. Eso lo decide `Program.cs` leyendo los argumentos antes de construir el contenedor: un interruptor de «ver todo» que se pudiera activar en caliente, por configuración o por una cabecera, sería la forma más silenciosa de anular el aislamiento multi-propiedad.

## Pruebas

### [`tests/Common/InstallationSetupTests.cs`](../../../tests/AuraStay.Tests/Common/InstallationSetupTests.cs)

#### `InstallationSetupSqlTests`


No usa la base compartida de las demás pruebas: esa ya viene sembrada, y lo que se prueba aquí es justo arrancar sin nada.

Aun así va en la colección `SqlCollection`, para no correr a la vez que las demás. Al borrar su base se llama a `SqlConnection.ClearAllPools()`, que vacía las conexiones de todo el proceso, no solo las suyas. Si otra prueba está a mitad de un `SqlTestDatabase.Rollback()`, pierde su conexión y la siguiente falla con «Implicit distributed transactions have not been enabled». Una clase de pruebas que cree o borre una base tiene que ir en esa colección.
