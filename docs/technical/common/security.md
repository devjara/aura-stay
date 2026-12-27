# Common/Security · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Common/Security/AuthClaims.cs`](../../../src/AuraStay.Web/Common/Security/AuthClaims.cs)

#### `AuthClaims`


Viven aquí y no en el servicio de autenticación porque tienen **dos extremos**: `AuthService` las escribe en la cookie y `SessionTenantContext` las lee para aislar los datos. Si el nombre estuviera en el emisor, la capa de persistencia tendría que depender de la de características para leer su propia sesión, que es la dependencia al revés.  Las claims estándar (`NameIdentifier`, `Name`, `Email`, `Role`) no se repiten aquí: las nombra `ClaimTypes`.

#### `AuthClaims.PropertyId`


**Ausente** cuando el usuario es `SuperAdmin`, no vacía: una cadena vacía no se distingue de un valor corrupto, y el alcance de los datos no es sitio para una ambigüedad. Quién ve todo se decide por el rol.

#### `AuthClaims.FullName`


Propio y no `ClaimTypes.Name`, que Identity reserva para `UserName` —aquí el correo— al construir el principal. Son dos cosas distintas: con qué entras y cómo te llamas. Es el claim que sustituirá a los `CurrentStaff` clavados en las vistas.

### [`Common/Security/LocalUrl.cs`](../../../src/AuraStay.Web/Common/Security/LocalUrl.cs)

#### `LocalUrl`


**Qué evita.** El login acepta un `ReturnUrl` para devolver a la persona a donde quería ir. Sin comprobarlo, `/login?ReturnUrl=https://aurastay-falso/` sería un enlace que empieza en el dominio real del hotel —y por eso resulta creíble— y termina en una copia del panel pidiendo las credenciales otra vez. Es un redirector abierto, y la defensa es no salir nunca del propio sitio.  Está en una clase aparte, y no dentro del componente, para poder probar cada forma de escapar: las dos barras, la barra con contrabarra, el esquema explícito y el salto de línea en la cabecera.

#### `LocalUrl.SafeOrRoot()`

En `if (candidate.Any(char.IsControl))`:

Un carácter de control dentro de la cabecera Location permitiría
partirla e inyectar otra (CRLF injection).

En `if (candidate[0] != '/')`:

Tiene que empezar por una sola barra.

En `if (candidate.StartsWith("//", StringComparison.Ordinal)`:

"//otro-dominio" y "/\otro-dominio" los resuelve el navegador como
absolutos, aunque empiecen por barra.

### [`Common/Security/LoginThrottle.cs`](../../../src/AuraStay.Web/Common/Security/LoginThrottle.cs)

#### `ThrottleVerdict`


**Parámetro `Blocked`:** Hay que rechazar el intento sin tocar la base.

**Parámetro `RetryAfter`:** Cuánto falta para poder reintentar.

#### `LoginThrottle`


**Dos cubos con límites distintos a propósito.** El de la cuenta es estrecho (pocos fallos) porque protege una contraseña concreta. El de la IP es mucho más ancho porque en un hotel todo el personal sale por la misma IP pública: con el mismo límite en los dos, una recepcionista que se equivoca tres veces dejaría a sus compañeros fuera, y el freno pensado para frenar ataques acabaría tumbando la operación.  **El propio freno es un vector de denegación de servicio** si se escribe ingenuamente: quien envíe un millón de correos distintos llena el diccionario hasta agotar la memoria del servidor. De ahí el tope de entradas y la poda: al llegar al tope se descartan las más antiguas.  En memoria y por instancia. Con varias instancias detrás de un balanceador el límite efectivo se multiplica por el número de nodos; cuando eso pase, esto se cambia por un contador compartido (Redis) sin tocar quien lo llama.

#### `LoginThrottle.RegisterSuccess()`


Solo el de la cuenta. El de la IP se deja intacto a propósito: si entrar con una credencial válida reiniciara el contador de la dirección, a quien tenga una cuenta cualquiera le bastaría intercalar un acceso correcto cada pocos intentos para probar contraseñas de los demás sin límite.

#### `LoginThrottle.PruneIfCrowded()`

En `if (_buckets.Count <= MaxTrackedKeys)`:

Si tras la poda sigue lleno, es un ataque en curso: se tiran las
entradas más antiguas. Perder un contador antiguo es preferible a
quedarse sin memoria, y el cubo de la IP del atacante es reciente,
así que sobrevive.

### [`Common/Security/ModuleAccess.cs`](../../../src/AuraStay.Web/Common/Security/ModuleAccess.cs)

#### `ModuleAccess`


Una política por módulo y nivel, con nombre `module:{clave}:{nivel}`. No se registran una a una: `ModulePolicyProvider` las construye al vuelo a partir del nombre. Las constantes existen porque un atributo solo acepta constantes: `[Authorize(Policy = ModuleAccess.ViewBookings)]`.

Las claves son las de la matriz de Usuarios y roles y las que se guardan en `auth.AccessRoleGrants.Module`. Cambiar una deja huérfanas sus filas.

**Un permiso por pantalla en Inventario y Equipaje** (23 de diciembre de 2026). `units` abría Propiedad, Unidades e Insumos, y `luggage` abría Guardaequipaje y Objetos perdidos: no se podía dar una sin las otras. Ahora `properties`, `supplies` y `lost-property` son claves propias. La migración `SplitInventoryAndLuggagePermissions` copia el nivel que cada perfil y cada excepción tenían.

### [`Common/Security/EditGuard.cs`](../../../src/AuraStay.Web/Common/Security/EditGuard.cs)

Desde el 23 de diciembre de 2026, cada método que escribe empieza con `await guard.RequireAsync(ModuleAccess.X)`. Lanza `EditDeniedException`, que hereda de `InvalidOperationException`: las pantallas que ya atrapaban esa la enseñan sin cambios. En las demás la recoge `SectionErrorBoundary`, que saca el aviso y recarga la sección, sin registrarlo como avería.

`EditGate` (`Common/Ui`) hace la misma pregunta antes de abrir un formulario, para no rechazarlo después de llenarlo. Es comodidad: quien protege es el servicio.

**No lo llevan** marcar avisos leídos, que es de cada persona, ni `PublishAsync`, que también corre sin sesión.

**Pruebas.** `EditGuardTests` recorre los métodos de escritura de los doce servicios y exige que un perfil de solo ver sea rechazado. Un servicio nuevo se añade a su lista.

### [`Common/Security/RoleTemplates.cs`](../../../src/AuraStay.Web/Common/Security/RoleTemplates.cs)

Los ocho perfiles con los que nace una propiedad. `--setup` los crea, y la migración `NotificationReadsAndBaseRoles` los añade solo a las propiedades que no tienen ningún perfil propio. **No se vuelven a aplicar:** desde ahí los decide el dueño.

#### `ModulePolicyProvider`


Las demás las sigue resolviendo el proveedor de serie.

#### `AccessGrantCache`


**De la base y no de la cookie.** Si los permisos viajaran como claims, quitarle un módulo a un perfil no surtiría efecto hasta que cada persona volviera a iniciar sesión. Aquí surte efecto en `Lifetime` como mucho, y al instante en este servidor, porque la pantalla de Usuarios llama a `Invalidate` al guardar.

**Un ámbito propio por consulta.** En un circuito de Blazor el `AppDbContext` es uno por pestaña y la pantalla puede estar usándolo: compartirlo daría «A second operation was started». El ámbito nuevo no tiene sesión, así que la consulta salta los filtros globales y busca por el id del usuario, que es más estricto que cualquier filtro.

SuperAdmin y Admin lo tienen todo, sin consulta: su rol viaja en la cookie, y cambiarlo rota el sello de seguridad.

#### `ModuleAccessHandler`

Desde el 8 de diciembre de 2026 hace dos comprobaciones. La primera es el
permiso de la persona (`AccessGrantCache`). La segunda solo aplica a los
módulos que se contratan (`LicensedModules.For`): que la propiedad de la
sesión lo tenga activo (`PropertyModuleCache`). Esa segunda vale **también para
Admin**: tener todos los permisos no da un módulo que el negocio no contrató.
SuperAdmin pasa siempre. Ver [Common/Modules](modules.md).

Al estar en el handler, cubre en un solo sitio las rutas (`[Authorize(Policy)]`)
y las acciones que preguntan a `IAuthorizationService`, como el `_canEdit` del CMS.

### [`Common/Security/PasswordPolicy.cs`](../../../src/AuraStay.Web/Common/Security/PasswordPolicy.cs)

#### `PasswordPolicy`


Es lo único que sobrevive del hasher propio: **el hasheo lo hace ahora ASP.NET Core Identity** (PBKDF2-HMAC-SHA256, con las iteraciones configuradas en `Program.cs`). Dos implementaciones de hasheo en el mismo proyecto son peores que una, aunque las dos estén bien.

La regla sí se queda, porque no es la de Identity: Identity pide «mayúscula Y dígito Y símbolo» con interruptores independientes, y aquí la regla es **tres clases de cuatro**, que admite una frase larga sin símbolos y rechaza igual una contraseña pobre. Se conecta a Identity como un `IPasswordValidator`, que es su punto de extensión para esto.

**No se sanea, se rechaza.** Limpiar caracteres de una contraseña la cambia en silencio: la persona teclearía lo mismo mañana y no entraría, sin ninguna pista de por qué. Esa es la diferencia con los campos de texto normales, donde sanear es lo correcto.

### [`Common/Security/PrincipalAccessor.cs`](../../../src/AuraStay.Web/Common/Security/PrincipalAccessor.cs)

#### `PrincipalAccessor`


**Dos orígenes, porque hay dos mundos.** En una petición HTTP —el renderizado estático de `/login` y `/logout`, y las futuras Minimal APIs— el principal está en el `HttpContext`. Dentro de un circuito de Blazor Server **no hay `HttpContext`**: la petición que lo abrió terminó hace rato, y pedirlo devuelve `null`. Ahí el principal lo tiene el `AuthenticationStateProvider`, que el circuito rellena al arrancar desde la cookie.

Esto estaba dentro de `SessionTenantContext` y salió de ahí cuando el servicio de reservas necesitó el **id del usuario** para la bitácora de estados y para los cobros. Dos copias de esta lógica serían dos sitios donde arreglar el día que Blazor cambie de dónde cuelga el estado; y la que se olvidara seguiría compilando.

**Se resuelve una sola vez por ámbito** (*latch*). El ámbito de un circuito dura lo que el circuito y la sesión no cambia por debajo: cerrar sesión navega con recarga y tira el circuito entero. Fijarlo evita además que dos consultas de la misma pantalla vean principales distintos, y que un fallo de lectura llene el log con la misma advertencia por consulta.

#### `PrincipalAccessor.Current`

En `_resolved = true;`:

Se marca resuelto ANTES de resolver: si la lectura falla, el
fallo es uno y queda en el log una vez.

#### `PrincipalAccessor.Resolve()`

En `if (_http.HttpContext is { } context)`:

Petición HTTP: renderizado estático y APIs.

En `var provider = _services.GetService<AuthenticationStateProvider>();`:

Circuito de Blazor Server.

En `if (!state.IsCompletedSuccessfully)`:

No se espera la tarea: a esto lo consumen los filtros globales
de EF Core, que son sincronos, y bloquear aqui en el hilo del
circuito es como se cuelga una aplicacion Blazor. En la practica
ya esta completada: el renderizador fija el estado de
autenticacion antes de renderizar el componente raiz, asi que
cualquier consulta de una pantalla llega despues.

En `_log.LogWarning(ex, "No se pudo leer el estado de autenticacion del circuito.");`:

ServerAuthenticationStateProvider lanza esto si nadie fijo el
estado todavia.

### [`Common/Security/SessionUser.cs`](../../../src/AuraStay.Web/Common/Security/SessionUser.cs)

#### `SessionUser`


Existe porque las tablas de bitácora lo piden. `BookingStatusHistory` y `Payment` guardan **quién** hizo el cambio, y las dos columnas son anulables con un significado concreto: `null` quiere decir «no fue una persona» —web, webhook o iCal—. Escribir `null` porque el servicio no sabía quién era convertiría esa columna en ruido: la única tabla que existe para saber qué pasó de verdad diría que el check-in lo hizo la web.

El id sale de `ClaimTypes.NameIdentifier`, que es donde lo pone la fábrica de claims de Identity (`IdentityOptions.ClaimsIdentity .UserIdClaimType`, que no se cambia). Eso importa: al rotar el sello de seguridad el principal se **regenera** con esa misma fábrica, así que esta claim sobrevive a la revalidación igual que las del dominio.

#### `SessionUser.ReadId()`


Estática y pura, como `SessionTenantContext.ReadScope`: así se prueba sin servidor, sin base de datos y sin circuito.

En `if (claims.Length != 1)`:

Dos ids en la misma sesión no es un caso de uso: es una sesión mal
construida. No se elige uno, igual que con la claim de propiedad.

## `RequestLimits.cs`

Desde el 27 de diciembre de 2026 hay un límite de peticiones por minuto y por conexión. Antes solo se frenaban el inicio de sesión y el PIN del portal.

| Qué | Tope por minuto |
|---|---|
| Páginas y portales | 600 |
| Rutas `/api` (n8n, calendarios, avisos de Resend) | 120 |
| Archivos estáticos y `/health` | Sin tope |

- **El tope de páginas es alto** porque todo el hotel sale con una sola IP. Frenar contraseñas sigue siendo tarea de `LoginThrottle`, que cuenta fallos.
- **Al pasarse**, responde 429 con `Retry-After`.
- **En IPv6 cuenta la red /64:** un solo equipo dispone de toda ella y podría cambiar de dirección en cada petición.
- **Depende de la IP real.** En Docker la escribe Caddy, que es el único que alcanza la aplicación. Con otro proxy delante hay que comprobar que la manda.
- **No detiene un ataque desde miles de equipos.** Eso se para antes de llegar al servidor, en la red de Hetzner o en un servicio como Cloudflare.

La cabecera `Content-Security-Policy` impide que otra página incruste el sistema. No limita los scripts: el tema usa scripts en línea y habría que prepararlo antes.

Pruebas: `Common/RequestLimitsTests.cs`, con un servidor HTTP real.
