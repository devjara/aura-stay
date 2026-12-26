# Dispositivos, placas y tags

Registrar periféricos del mostrador, administrar placas fijas y el inventario físico de etiquetas y pulseras, y exportar arte QR con marca.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/devices` | [src/AuraStay.Web/Features/Devices/Registry/DeviceRegistry.razor](../../src/AuraStay.Web/Features/Devices/Registry/DeviceRegistry.razor) |
| `/configuration/devices` | [src/AuraStay.Web/Features/Devices/Registry/DeviceRegistry.razor](../../src/AuraStay.Web/Features/Devices/Registry/DeviceRegistry.razor) |

`ViewDevices`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ops.Peripherals, ops.FixedPlates y ops.LuggageTags; la ocupación del tag se deduce de folios abiertos de guardaequipaje.

La tarjeta de cada equipo dice cuándo fue su última prueba correcta; la conexión no se vigila de forma continua. Una conexión TCP aceptada no demuestra impresión correcta. USB y navegador requieren comprobación humana. La placa /guest/agenda sigue pendiente de decidir su destino.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Registrar y probar un periférico | La prueba refleja el tipo de conexión; TCP se intenta desde el servidor. |
| 2 | Leer o asignar UID | El lector que escribe como teclado aporta el UID; no se inventa una lectura. |
| 3 | Exportar placa o tag | El QR lleva el destino real, la marca y el texto de marco configurado. |
| 4 | Consultar un tag en uso | Se identifica su folio; la liberación ocurre al entregar el equipaje. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar periféricos de prueba y folios de desarrollo para contrastar disponibilidad de tags. |
| UAT | Comprobar en la red y equipo reales del mostrador; revisar impresora, lector y escaneo de las placas. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Devices/HardwareServiceSqlTests.cs](../../tests/AuraStay.Tests/Devices/HardwareServiceSqlTests.cs)
- [tests/AuraStay.Tests/Devices/HardwareRulesTests.cs](../../tests/AuraStay.Tests/Devices/HardwareRulesTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandQrTests.cs](../../tests/AuraStay.Tests/Configuration/BrandQrTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Devices/Registry](../../src/AuraStay.Web/Features/Devices/Registry)
- [src/AuraStay.Web/Features/Devices/Registry/Services/HardwareRules.cs](../../src/AuraStay.Web/Features/Devices/Registry/Services/HardwareRules.cs)
- [src/AuraStay.Web/Features/Devices/Registry/Services/HardwareService.cs](../../src/AuraStay.Web/Features/Devices/Registry/Services/HardwareService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/devices.md)

[Volver al índice](README.md)
