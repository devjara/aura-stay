# Autenticación y sesión · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/authentication.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Auth/AccessDenied.razor`](../../../src/AuraStay.Web/Features/Auth/AccessDenied.razor)

En `<PageTitle>Sin acceso · AuraStay</PageTitle>`:

A dónde manda la cookie a quien tiene sesión pero no permiso, cuando se lo
deniega el servidor en la primera carga (antes de que exista el circuito).
Antes era /login, que a alguien con sesión no le dice nada. Dentro del
circuito el mismo mensaje lo pinta el NotAuthorized de Routes.razor.

### [`Features/Auth/AuthLayout.razor`](../../../src/AuraStay.Web/Features/Auth/AuthLayout.razor)

En `<div class="auth-shell">`:

Layout de autenticación: sin sidebar, sin topbar, sin switcher y sin una
sola llamada a JSRuntime.

MainLayout hace interop en OnAfterRenderAsync (estado del menú, scroll,
color picker) y eso no existe en renderizado estático, que es el modo en
el que tiene que correr el login para poder escribir la cookie. De ahí un
layout propio y no una variante del principal.

### [`Features/Auth/Identity/AuraStayClaimsFactory.cs`](../../../src/AuraStay.Web/Features/Auth/Identity/AuraStayClaimsFactory.cs)

#### `AuraStayClaimsFactory`


**Esta clase es obligatoria, no un adorno.** El validador del sello de seguridad no solo comprueba el sello: cuando coincide, **vuelve a generar el principal** con esta fábrica y reemplaza la cookie. Si los claims propios se añadieran a mano al iniciar sesión —como se hacía antes—, la primera revalidación los borraría y a los pocos minutos `SessionTenantContext` se quedaría sin propiedad: el panel se vaciaría solo, sin ningún error. Poniéndolos aquí, cada regeneración los vuelve a escribir.

De la base vienen `NameIdentifier`, `Name` (el correo, porque `UserName` es el correo), `Email` y el claim del sello. Aquí se añaden los tres que son del dominio.

#### `AuraStayClaimsFactory.DomainClaims()`


Estática y pura, aparte del método de arriba: es la parte que decide qué ve la sesión, y así se prueba sin levantar un `UserManager` con su almacén y su base de datos detrás. Lo que queda en `GenerateClaimsAsync` es la llamada a la clase base, que es código del framework.

En `yield return new Claim(AuthClaims.FullName, user.FullName);`:

El nombre para mostrar va en un claim propio y no se pisa
`ClaimTypes.Name`, que Identity reserva para `UserName`. Son dos
cosas distintas: con qué entras y cómo te llamas.

En `if (user.PropertyId is { } propertyId)`:

La claim de propiedad se OMITE cuando el usuario no tiene ninguna,
en vez de ir vacía.

Solo un SuperAdmin está en ese caso, y quien decide el acceso total
es el rol. `SessionTenantContext` exige exactamente una claim y que
sea un Guid, así que una cadena vacía no valdría de nada: no se
distingue de un valor corrupto. El resultado es que una sesión sin
claim de propiedad y sin rol SuperAdmin no ve ninguna fila, que es
la dirección correcta del fallo.

### [`Features/Auth/Identity/AuraStayPasswordValidator.cs`](../../../src/AuraStay.Web/Features/Auth/Identity/AuraStayPasswordValidator.cs)

#### `AuraStayPasswordValidator`


Se añade al validador de serie en vez de sustituirlo, así que las dos reglas corren: la longitud mínima la exige también `IdentityOptions.Password`, y los interruptores de clase de carácter quedan apagados allí porque la regla de aquí es «tres clases de cuatro», no «todas».

### [`Features/Auth/Identity/AuraStaySignInManager.cs`](../../../src/AuraStay.Web/Features/Auth/Identity/AuraStaySignInManager.cs)

#### `AuraStaySignInManager`


Identity no conoce el concepto de usuario desactivado, y `CanSignInAsync` es su punto de extensión para añadirlo: lo consulta `PreSignInCheck`, así que cualquier camino que pase por `PasswordSignInAsync` rechaza a un desactivado sin que haya que acordarse.

**Pero el login del panel no pasa por ahí**, y es deliberado. `PreSignInCheck` corre *antes* de verificar la contraseña, de modo que devolvería «no permitido» a quien solo acertó el correo: un oráculo para averiguar qué cuentas existen en el hotel, que es justo lo que el formulario evita con tanto cuidado. `AuthService` compone los primitivos de `UserManager` en el orden correcto —bloqueo, contraseña, y solo entonces `IsActive`— y esta clase queda como defensa en profundidad para el resto.

Quien ya estaba dentro cuando lo desactivan no se va por aquí: lo echa el sello de seguridad que rota `SecurityStampInterceptor`.

### [`Features/Auth/Identity/LoginDecoy.cs`](../../../src/AuraStay.Web/Features/Auth/Identity/LoginDecoy.cs)

#### `LoginDecoy`


Sin esto, un correo inexistente responde en microsegundos y uno real en cientos de milisegundos: la diferencia es un oráculo que permite enumerar las cuentas del hotel sin acertar ninguna contraseña. Identity no trae nada para esto —`CheckPasswordAsync` necesita un usuario— así que el señuelo se construye con **el mismo `IPasswordHasher`** que usan las cuentas reales, para que el coste coincida aunque mañana cambien las iteraciones.

**El hash se calcula una vez por proceso.** Calcularlo en cada intento costaría dos pasadas de PBKDF2 en lugar de una, y un correo inexistente tardaría el doble que uno real: el mismo oráculo, al revés. La carrera entre dos peticiones que lo inicializan a la vez es inofensiva —las dos producen un hash válido y gana la última— y sale más barata que un candado en el camino del login.

### [`Features/Auth/Login.razor`](../../../src/AuraStay.Web/Features/Auth/Login.razor)

En `<PageTitle>Iniciar sesión · AuraStay</PageTitle>`:

Renderizado ESTÁTICO a propósito (`[ExcludeFromInteractiveRouting]`).

Una cookie HttpOnly se escribe en la respuesta HTTP, y dentro de un
circuito interactivo de Blazor esa respuesta ya se envió: no hay dónde
poner la cabecera. Por eso el formulario es un POST de verdad, con token
antiforgery, y el resto de la aplicación sigue siendo interactiva.

En `<div class="mb-3">`:

El token antiforgery lo inyecta el propio EditForm en un
formulario estático; `UseAntiforgery` lo valida antes de
que este código llegue a ejecutarse.

En `<div id="auth-recover" class="auth-stage @(ShowRecovery ? "" : "d-none")">`:

Las dos vistas se renderizan juntas y un script de 20 líneas
alterna cuál se ve, así que el cambio es inmediato y sin
recargar, como pedía el diseño. El enlace lleva además
`?modo=recuperar` para que funcione igual sin JavaScript.

En `<input type="hidden" name="Recover.Submitted" value="true" />`:

Delata que el envío vino de aquí, para que la respuesta
siga mostrando esta etapa. Sin esto, el POST vuelve sin
`?modo=recuperar` y la página pinta el formulario de
acceso con la confirmación escondida en el panel
colapsado.

En `<span class="auth-lang" role="group" aria-label="Idioma">`:

Selector de idioma: ES activo, EN desactivado con el motivo
en el tooltip. La localización no está construida, y un
botón que no cambia nada parecería un fallo.

En `private bool ShowRecovery =>`:

Tres caminos llevan a la de recuperación: el enlace con `?modo=recuperar` (que es el camino sin JavaScript), el envío del propio formulario de recuperación —que vuelve sin ese parámetro— y el envío fallido por validación, porque `Recover` solo se rellena cuando el POST venía de ese formulario.

En `Form ??= new LoginForm();`:

Las dos propiedades vienen del POST cuando hay envío; en un GET
llegan nulas y hay que crearlas aqui, no en el inicializador, o el
enlace del formulario las machacaria.

En `if (HttpContext.User.Identity?.IsAuthenticated == true)`:

Quien ya tiene sesión no ve el formulario.

En `var password = Form.Password ?? string.Empty;`:

La contraseña se saca del formulario y se borra de él antes de
cualquier otra cosa.

Blazor rellena `Form` desde el POST, así que al repintar el
formulario con el error volvería a escribirla en el `value` del
input: la contraseña acabaría en el HTML de la respuesta y en el
DOM, y el navegador pinta encima un bloque gris sobre el campo ya
relleno. El correo sí se conserva, que es lo que la persona espera
al reintentar.

En `if (!AuthService.LooksLikeEmail(Form.Email))`:

Validación de correo con la misma lista blanca que el resto de la
aplicación. La contraseña NO se sanea: limpiarla la cambiaría en
silencio y la persona no podría entrar nunca con lo que teclea.

En `if (AuthService.LooksLikeEmail(Recover.Email))`:

El mismo mensaje salga lo que salga, incluso si el correo no pasa la
validación: cualquier diferencia convertiría esto en un comprobador
de qué correos existen.

### [`Features/Auth/Logout.razor`](../../../src/AuraStay.Web/Features/Auth/Logout.razor)

En `<PageTitle>Cerrar sesión · AuraStay</PageTitle>`:

Cerrar sesión es un POST con token antiforgery, nunca un GET.

Con un GET, bastaría que alguien incrustara <img src="/logout"> en
cualquier página para echar al personal de recepción a mitad de un
check-in. El coste es un clic de confirmación, que además sirve para no
cerrar sesión por un enlace pulsado sin querer.

### [`Features/Auth/Services/AuthService.cs`](../../../src/AuraStay.Web/Features/Auth/Services/AuthService.cs)

#### `LoginOutcome.Inactive`


Se comprueba **después** de verificar la contraseña, nunca antes. Avisar de "cuenta inactiva" a quien no acertó la contraseña revelaría que la cuenta existe; a quien sí la acertó no se le revela nada que no supiera ya.

#### `LoginResult`


**Parámetro `RetryAfter`:** Solo con `LoginOutcome.Throttled`.

#### `AuthService`


**Identity como biblioteca, no como producto.** La pantalla de acceso es nuestra —diseño, renderizado estático, recuperación en línea— y por debajo están los primitivos de Identity: el hasheo, el bloqueo por intentos persistido, el sello de seguridad que cierra sesiones abiertas y los proveedores de token. No entra su interfaz generada ni sus tablas de roles.

**Cookie y no JWT en el navegador.** En Blazor Server el estado vive en el circuito del servidor; un token accesible desde JavaScript quedaría expuesto a cualquier XSS, y dentro del circuito SignalR no hay respuesta HTTP donde escribir cabeceras, así que no habría forma de rotarlo de modo seguro. Los JWT y `auth.RefreshTokens` son para las Minimal APIs públicas de las cuatro pieles, que no tienen circuito.

**Por qué no se llama a `PasswordSignInAsync`.** Ese método corre `PreSignInCheck` antes de verificar la contraseña, así que responde «no permitido» a quien solo acertó el correo de una cuenta desactivada: un oráculo de enumeración. Aquí se componen los primitivos de `UserManager` en el orden que no filtra nada —freno, bloqueo, contraseña y solo entonces `IsActive`— que es exactamente lo que hace `CheckPasswordSignInAsync` por dentro, con los pasos puestos en otro orden.

#### `AuthService.SignInAsync()`

En `var verdict = throttle.Check(email, address);`:

El freno por dirección va primero: así un ataque no llega ni a la
base de datos ni a gastar las iteraciones de PBKDF2 de un intento.

Complementa el bloqueo de Identity y no lo sustituye: el de Identity
es por cuenta y persiste en la base; este es por origen y vive en
memoria. El personal del hotel comparte una IP pública, así que los
dos límites son distintos a propósito.

En `decoy.Spend(password);`:

Se gasta el tiempo igual, contra un hash señuelo: responder
rápido cuando el correo no existe delata qué cuentas hay.

En `await users.AccessFailedAsync(user);`:

Identity cuenta el fallo y bloquea la cuenta al llegar al tope.

En `return await users.IsLockedOutAsync(user)`:

Si este intento fue el que colmó el vaso, el mensaje honesto es
el del freno y no el de credenciales.

En `log.LogInformation("Usuario desactivado intentó entrar: {Email}.", normalized);`:

No cuenta como fallo de ningún freno: la contraseña era
correcta, y castigar a quien acierta no frena ningún ataque.

En `IsPersistent = staySignedIn,`:

"Mantener sesión iniciada" decide si la cookie sobrevive al
cierre del navegador. Sin marcarlo es de sesión, que es lo que
conviene en el equipo compartido de recepción.

En `await signIn.SignInAsync(user, properties);`:

Los claims no se construyen aquí: los pone AuraStayClaimsFactory,
que es también la que usa el validador del sello al regenerar la
cookie. Montarlos a mano en este punto haría que la primera
revalidación los borrase.

#### `AuthService.SignOutAsync()`

En `await signIn.SignOutAsync();`:

El de Identity y no `http.SignOutAsync`: borra también las cookies
auxiliares de acceso externo y de segundo factor, que es lo que
hace falta el día que alguna de las dos se use.

#### `AuthService.RequestPasswordResetAsync()` (retirado el 14 de diciembre de 2026)

Solo escribía en el log: no había por dónde mandar el correo. Lo sustituye
`PasswordLinkService.SendResetAsync()`, que sí lo manda.

### [`Features/Auth/Services/PasswordLinkService.cs`](../../../src/AuraStay.Web/Features/Auth/Services/PasswordLinkService.cs)

#### `PasswordLinkService`

Fuera de `AuthService` a propósito: `AuthService` lo usan también las
herramientas de consola (`--set-password`, `--setup`), y no necesitan la
bandeja de correo.

El enlace lleva el token de restablecimiento de Identity
(`GeneratePasswordResetTokenAsync`). Caduca a las 24 horas (el plazo por
defecto de `DataProtectorTokenProvider`, que no se cambia) y **deja de servir
en cuanto la contraseña cambia**, porque va atado al sello de seguridad. Por
eso el mismo enlace no se puede usar dos veces.

#### `PasswordLinkService.SendResetAsync()`

**Siempre responde lo mismo**, exista el correo o no: lo contrario sería el
mismo oráculo de enumeración que el formulario de acceso evita con tanto
cuidado. Solo escribe al log si la cuenta no existe o está suspendida.

**Freno:** si ya salió un correo de recuperación a esa cuenta en los últimos
dos minutos (`ResetCooldown`), no manda otro. Sin eso, el formulario serviría
para llenarle el buzón a alguien.

Una cuenta sin propiedad (SuperAdmin) firma con la propiedad de la
instalación (`BrandingCache.SingleActivePropertyAsync`). Si no hay ninguna, o
falta `Email:PublicBaseUrl`, no se manda nada y queda un error en el log.

#### `PasswordLinkService.CompleteAsync()`

Un token inválido o caducado da el mismo mensaje que una cuenta inexistente
o suspendida: «el enlace ya se usó o caducó». Los errores de la política de
contraseña sí se enseñan tal cual, porque los necesita para elegir otra.

### [`Features/Auth/SetPassword.razor`](../../../src/AuraStay.Web/Features/Auth/SetPassword.razor)

`/account/set-password?uid=…&token=…`. Anónima y en renderizado estático,
como `Login`: la abre alguien que todavía no tiene sesión. Está en las listas
cerradas de `RouteAuthorizationTests` y `StaffAccessRulesTests`.

El token viaja en la URL. No se filtra a recursos externos (la portada de
Cloudinary) porque toda la aplicación manda `Referrer-Policy: no-referrer`.

Al terminar redirige a `/login?contrasena=lista`, que enseña «Contraseña
lista».

#### `AuthService.SetPasswordAsync()`


No hay contraseñas por defecto en el repositorio. La semilla deja las cuentas **sin hash**, que Identity ya entiende como que no pueden entrar, y la primera contraseña real la pone quien administra la instalación desde la consola, de modo que nunca llega a estar escrita en el código.

Va por el token de restablecimiento de Identity y no escribiendo el hash: así corre la validación de contraseña, se rota el sello de seguridad —y por tanto se cierran las sesiones abiertas de esa persona— y queda una sola ruta para cambiar una contraseña.

#### `AuthService.EmailRule`


Rechaza en vez de sanear, igual que `EmailField`: si el valor recibido no coincide con su versión limpia, es que traía algo que no debería, y arreglarlo en silencio aquí intentaría autenticar un correo distinto del que la persona escribió.

### [`Features/Auth/_Imports.razor`](../../../src/AuraStay.Web/Features/Auth/_Imports.razor)

En `@using System.Net.Http`:

Las carpetas fuera de Components/ no heredan su _Imports.razor. Sin esto,
directivas como @onchange se renderizan como atributos HTML literales, sin
error ni warning. Está documentado en el README como trampa de Razor.

## Pruebas

### [`tests/Common/IdentitySessionTests.cs`](../../../tests/AuraStay.Tests/Common/IdentitySessionTests.cs)

#### `IdentitySessionTests`


Ninguna prueba abre una conexión. Los claims salen de un método puro, y el rastreador de cambios de EF Core funciona sin base de datos, así que la regla del interceptor se puede comprobar entera llamándolo a mano.

#### `IdentitySessionTests.The_session_carries_name_role_and_property()`


── Los claims del dominio ──

#### `IdentitySessionTests.Changing_a_watched_field_rotates_the_security_stamp()`


── El sello de seguridad ──

#### `IdentitySessionTests.A_failed_attempt_does_NOT_close_the_other_sessions()`


El almacén de Identity actualiza con `Context.Update(user)`, que marca la entidad **entera** como modificada. Mirando solo `IsModified`, cada intento fallido de contraseña —que únicamente incrementa el contador— parecería un cambio de rol, de propiedad y de estado a la vez, y le cerraría al usuario sus otras sesiones por equivocarse al teclear.

En `db.Update(user);`:

como hace el almacén de Identity

En `user.AccessFailedCount += 1;`:

lo único que cambia de verdad

#### `IdentitySessionTests.Principal()`


── Andamios ──

En `var claims = new List<Claim>`:

Se imita lo que monta la clase base de la fábrica: el identificador,
el nombre de usuario (el correo) y el sello. Encima van los del
dominio, que son los que se están probando.

#### `IdentitySessionTests.Base()`

En `.UseSqlServer("Server=no-se-usa;Database=no-se-usa;Trusted_Connection=True")`:

Cadena de conexión inerte: el rastreador de cambios no abre
ninguna conexión, y estas pruebas no llaman a SaveChanges.

### [`tests/Common/LocalUrlTests.cs`](../../../tests/AuraStay.Tests/Common/LocalUrlTests.cs)

#### `LocalUrlTests.Anything_leaving_the_site_lands_on_the_root()`

En `[InlineData("https://aurastay-falso.test/")]`:

otro sitio, sin disimulo

En `[InlineData("//aurastay-falso.test/login")]`:

dos barras: el navegador lo ve absoluto

En `[InlineData("/\\aurastay-falso.test/login")]`:

barra y contrabarra: lo mismo

En `[InlineData("reservas")]`:

relativa sin barra

#### `LocalUrlTests.A_line_break_cannot_split_the_header()`

En `Assert.Equal("/", LocalUrl.SafeOrRoot(url));`:

Con un carácter de control dentro, la cabecera Location se podría
partir e inyectar otra detrás.

### [`tests/Common/LoginThrottleTests.cs`](../../../tests/AuraStay.Tests/Common/LoginThrottleTests.cs)

#### `LoginThrottleTests.Old_failures_expire_and_stop_counting()`

En `for (var i = 0; i < LoginThrottle.AccountAttempts - 1; i++)`:

Cuatro fallos, luego una pausa larga: la ventana los olvida, así
que el quinto no debe bloquear nada.

#### `LoginThrottleTests.A_successful_login_clears_the_account_bucket()`

En `for (var i = 0; i < LoginThrottle.AccountAttempts - 1; i++)`:

Vuelve a tener los cinco intentos completos.

#### `LoginThrottleTests.A_successful_login_does_NOT_clear_the_address_bucket()`

En `for (var i = 0; i < LoginThrottle.AddressAttempts; i++)`:

Si un acceso correcto reiniciara el contador de la IP, a quien
tenga una cuenta cualquiera le bastaría intercalar un acceso bueno
cada pocos intentos para probar contraseñas de los demás sin
límite. Este test es el que impide volver a escribirlo así.

#### `LoginThrottleTests.One_colleague_does_not_lock_out_the_others_on_the_same_IP()`

En `for (var i = 0; i < LoginThrottle.AccountAttempts; i++)`:

Todo el personal del hotel sale por una sola IP pública. Cinco
fallos de recepción no pueden dejar a gerencia fuera.

#### `LoginThrottleTests.Many_different_emails_from_one_IP_end_up_locking_the_IP()`

En `for (var i = 0; i < LoginThrottle.AddressAttempts; i++)`:

El cubo de la cuenta no frena un barrido que cambia de correo en
cada intento; el de la dirección sí.

#### `LoginThrottleTests.The_account_bucket_ignores_case_and_whitespace()`

En `for (var i = 0; i < LoginThrottle.AccountAttempts; i++)`:

Si no, probar "Recepcion@…" y " recepcion@… " serían cubos
separados y el límite se multiplicaría por cada variante.

### [`tests/Common/PasswordPolicyTests.cs`](../../../tests/AuraStay.Tests/Common/PasswordPolicyTests.cs)

#### `PasswordPolicyTests`


Ya no se prueba el hasheo: lo hace ASP.NET Core Identity. Lo que sigue siendo nuestro es **qué contraseña se acepta**, que no es la regla de Identity —«tres clases de cuatro» en vez de «todas»— y por tanto sí hay que comprobarla.

#### `PasswordPolicyTests.The_rule_is_twelve_characters_and_three_classes()`

En `[InlineData("marea alta 2026", true)]`:

minúsculas + dígitos + espacio = 3 clases

En `[InlineData("MareaAlta2026", true)]`:

minúsculas + mayúsculas + dígitos

En `[InlineData("mareaaltados2026", false)]`:

solo minúsculas y dígitos

En `[InlineData("MAREA-ALTA-DOS!", false)]`:

mayúsculas y símbolos

En `[InlineData("Corta-1", false)]`:

7 caracteres

#### `PasswordPolicyTests.The_Identity_validator_accepts_what_the_policy_accepts()`


── La conexión con Identity ──
