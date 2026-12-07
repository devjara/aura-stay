# Autenticación y sesión

Entrar y salir del panel con Identity, cookie y alcance de propiedad. El login incorpora la marca del negocio cuando la instalación tiene una única propiedad activa.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/access-denied` | [src/AuraStay.Web/Features/Auth/AccessDenied.razor](../../src/AuraStay.Web/Features/Auth/AccessDenied.razor) |
| `/login` | [src/AuraStay.Web/Features/Auth/Login.razor](../../src/AuraStay.Web/Features/Auth/Login.razor) |
| `/logout` | [src/AuraStay.Web/Features/Auth/Logout.razor](../../src/AuraStay.Web/Features/Auth/Logout.razor) |

El login es público; el panel y sus operaciones requieren una sesión y las políticas de cada módulo.

## Datos y reglas funcionales

auth.Users, sellos de seguridad y permisos de la sesión; PrincipalAccessor, SessionUser y SessionTenantContext resuelven identidad y propiedad.

Los formularios de acceso conservan SSR estático, POST y antiforgery. Con varias propiedades activas el login usa AuraStay. No documentar contraseñas en estos archivos.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Entrar con credenciales válidas | Se crea una sesión con rol y propiedad; el destino de retorno se valida como local. |
| 2 | Enviar credenciales incorrectas repetidas | El control de intentos limita los accesos; no revela si existe la cuenta. |
| 3 | Acceder sin sesión o sin permiso | El panel exige autenticación y aplica la política de la página. |
| 4 | Salir o cambiar credenciales y rol | Se cierra la sesión o se invalida por el sello de seguridad según el ciclo de validación. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar cuentas de desarrollo cuya contraseña se haya establecido expresamente; la semilla no aporta una contraseña utilizable por defecto. |
| UAT | Usar el administrador creado con --setup y una cuenta de consulta propia de UAT; comprobar cookies separadas al mantener ambos ambientes abiertos. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Common/IdentitySessionTests.cs](../../tests/AuraStay.Tests/Common/IdentitySessionTests.cs)
- [tests/AuraStay.Tests/Common/SessionTenantContextTests.cs](../../tests/AuraStay.Tests/Common/SessionTenantContextTests.cs)
- [tests/AuraStay.Tests/Common/SessionUserTests.cs](../../tests/AuraStay.Tests/Common/SessionUserTests.cs)
- [tests/AuraStay.Tests/Common/LoginThrottleTests.cs](../../tests/AuraStay.Tests/Common/LoginThrottleTests.cs)
- [tests/AuraStay.Tests/Common/LocalUrlTests.cs](../../tests/AuraStay.Tests/Common/LocalUrlTests.cs)
- [tests/AuraStay.Tests/Common/PasswordPolicyTests.cs](../../tests/AuraStay.Tests/Common/PasswordPolicyTests.cs)
- [tests/AuraStay.Tests/Common/InstallationSetupTests.cs](../../tests/AuraStay.Tests/Common/InstallationSetupTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Auth](../../src/AuraStay.Web/Features/Auth)
- [src/AuraStay.Web/Features/Auth/Services/AuthService.cs](../../src/AuraStay.Web/Features/Auth/Services/AuthService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/authentication.md)

[Volver al índice](README.md)
