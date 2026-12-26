# Guardaequipaje

Recibir equipaje por folio, asignar bodega y tags, verificar piezas por lectura y registrar la entrega con comprobante.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/luggage/storage` | [src/AuraStay.Web/Features/Luggage/Storage/LuggageStorage.razor](../../src/AuraStay.Web/Features/Luggage/Storage/LuggageStorage.razor) |

`ViewLuggage`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ops.LuggageTickets, ops.LuggagePieces, ops.StorageRacks y ops.LuggageTags; LuggageService es la fuente del estado operativo.

Cada folio guarda quién lo recibió y quién lo entregó, y sale en la actividad de cada persona. Los folios anteriores al 26 de diciembre de 2026 no tienen ese dato.

La selección NFC en pantalla no demuestra lectura de hardware. No se libera un tag desde Dispositivos mientras haya equipaje en bodega. Falta validación física del QR impreso.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Recibir una o varias piezas | Se guarda el folio, sus piezas y ubicación usando tags disponibles. |
| 2 | Leer QR o NFC | Se identifica el tag y se verifica la pieza del folio correcto. |
| 3 | Completar entrega | Se registra el resultado y se liberan los tags por el estado del folio. |
| 4 | Imprimir ticket de recepción | El QR real codifica el folio y usa marca, pie y ancho del negocio. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar folios ligados a reserva y sin reserva; comprobar que dos folios no se apropien del mismo tag. |
| UAT | Configurar bodega y tags propios; probar lectura con el equipo del mostrador y ticket de 58/80 mm. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Luggage/LuggageStorageTests.cs](../../tests/AuraStay.Tests/Luggage/LuggageStorageTests.cs)
- [tests/AuraStay.Tests/Devices/HardwareServiceSqlTests.cs](../../tests/AuraStay.Tests/Devices/HardwareServiceSqlTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandQrTests.cs](../../tests/AuraStay.Tests/Configuration/BrandQrTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Luggage/Storage](../../src/AuraStay.Web/Features/Luggage/Storage)
- [src/AuraStay.Web/Features/Luggage/Storage/Services/LuggageService.cs](../../src/AuraStay.Web/Features/Luggage/Storage/Services/LuggageService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/luggage-storage.md)

[Volver al índice](README.md)
