# Usuarios, roles y bitácora

Administrar el equipo, sus perfiles y la matriz de consulta, edición y acciones críticas por módulo; consultar la actividad de administración.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/configuration/users-and-roles` | [src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor](../../src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor) |
| `/admin/roles` | [src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor](../../src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor) |
| `/adminroles` | [src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor](../../src/AuraStay.Web/Features/Admin/Roles/StaffAccess.razor) |

`ViewUsers`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

auth.Users, auth.AccessRoles, auth.AccessRoleGrants y auth.AuditEntries.

No hay envío de invitación por correo. El PIN de personal no se devuelve en texto. La caché de permisos tiene vigencia de 30 segundos; el sello de seguridad se revisa periódicamente.

## Perfiles de partida

| Perfil | Edita | Solo ve |
|---|---|---|
| Administrador | Todo, protegido | — |
| Recepción | Reservas, Propiedad, Unidades, Insumos, Pagos, Equipaje, Objetos perdidos, Notificaciones, Apariencia | Tarifas, Reportes |
| Housekeeping | Limpieza, Insumos, Objetos perdidos | Unidades |
| Bell Desk / Equipaje | Reservas, Equipaje, Objetos perdidos | Dispositivos |
| Hostess / Restaurante | Reservas, Restaurante | — |
| Meseros | Restaurante | Reservas |
| Cocina | Restaurante | — |
| Coordinador de Eventos | Reservas, Eventos, Restaurante | Reportes |

**Gerencia no es un perfil de partida** desde el 26 de diciembre de 2026: solo el Administrador autoriza acciones críticas hasta que cree un rol que las tenga. Las propiedades que ya tenían ese rol lo conservan.

**Qué hace cumplir el servidor.** **Ver** y **editar**, en todos los módulos: quien solo ve recibe un aviso y no se guarda nada. **Críticas**, en Usuarios y roles, Pagos y Restaurante. Registrar un pago desde una reserva pide editar Reservas, no Pagos.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear una cuenta | Se asigna perfil y se muestra una contraseña temporal una sola vez. |
| 2 | Cambiar permisos o suspender una cuenta | Los permisos se consultan en el servidor y la caché se invalida al guardar. |
| 3 | Intentar eliminarse o retirar al último administrador activo | Se protege la continuidad de acceso a la propiedad. |
| 4 | Consultar actividad | Los filtros muestran acciones persistidas y su actor. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Probar perfiles y permisos con usuarios de desarrollo; conservar al menos un administrador activo. |
| UAT | Preparar un usuario con consulta y sin edición para aceptación; no cambiar el perfil de la cuenta administradora para simularlo. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Admin/StaffAccessTests.cs](../../tests/AuraStay.Tests/Admin/StaffAccessTests.cs)
- [tests/AuraStay.Tests/Admin/StaffAccessRulesTests.cs](../../tests/AuraStay.Tests/Admin/StaffAccessRulesTests.cs)
- [tests/AuraStay.Tests/Common/RouteAuthorizationTests.cs](../../tests/AuraStay.Tests/Common/RouteAuthorizationTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Admin/Roles](../../src/AuraStay.Web/Features/Admin/Roles)
- [src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessRules.cs](../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessRules.cs)
- [src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessService.cs](../../src/AuraStay.Web/Features/Admin/Roles/Services/StaffAccessService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/users-and-roles.md)

[Volver al índice](README.md)
