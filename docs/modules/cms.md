# CMS y multimedia pendientes

Reserva de estructura para gestionar secciones y medios de las futuras pieles públicas. Todavía no hay una pantalla operativa en este slice.

## Rutas y acceso

| Ruta | Página |
|---|---|
| Sin ruta operativa | Estructura pendiente |

No hay política de página operativa en este slice.

## Datos y reglas funcionales

El modelo contempla cms.CmsSections y cms.MediaAssets; Features/Cms solo contiene .gitkeep.

No confundir el Centro de Marca o el PDF de la carta con un CMS terminado. No hay pruebas funcionales específicas de este slice.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Consultar el alcance actual | Se identifica como pendiente, sin prometer edición o publicación funcional. |
| 2 | Revisar el modelo | Se encuentran entidades y configuraciones, que por sí solas no implementan un flujo de usuario. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | No hay recorrido funcional de pantalla para este módulo. |
| UAT | No incluirlo como criterio de aceptación de una función implementada ni como comprobación HTTP de una ruta inexistente. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

Sin suite funcional específica del módulo.

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Cms](../../src/AuraStay.Web/Features/Cms)
- Entidades y configuraciones: `Common/Persistence`; no hay un servicio funcional de CMS registrado para una pantalla.
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)

[Volver al índice](README.md)
