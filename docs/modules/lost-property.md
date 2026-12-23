# Objetos perdidos

Registrar objetos encontrados, fotos y ubicación; localizar posibles estancias relacionadas y documentar entrega o disposición.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/luggage/lost-property` | [src/AuraStay.Web/Features/Luggage/LostProperty/LostProperty.razor](../../src/AuraStay.Web/Features/Luggage/LostProperty/LostProperty.razor) |

`ViewLostProperty`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ops.LostItems y ops.LostItemPhotos; la foto va a Cloudinary como privada y se ve con un enlace que caduca; LostPropertyService consulta reservas recientes para la relación con el huésped.

Es distinto del equipaje recibido voluntariamente. La etiqueta exige QR térmico mínimo de 30 mm; cámaras e impresora físicas siguen pendientes de aceptación.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Registrar un objeto encontrado | Se guarda el folio con categoría, fecha, lugar y evidencia válida. |
| 2 | Buscar y filtrar | La lista y los indicadores reflejan los objetos persistidos. |
| 3 | Entregar al reclamante | Se registran receptor, identificación declarada y método; no se simula verificar identidad. |
| 4 | Disponer o imprimir etiqueta | Se exige motivo cuando corresponde; la etiqueta usa marca y QR reales. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Probar objetos en distintos estados y con fotos, ligados y no ligados a una reserva. |
| UAT | Crear un hallazgo de aceptación y comprobar su historial y etiqueta en ambas anchuras. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Luggage/LostPropertyTests.cs](../../tests/AuraStay.Tests/Luggage/LostPropertyTests.cs)
- [tests/AuraStay.Tests/Luggage/LostPropertyRulesTests.cs](../../tests/AuraStay.Tests/Luggage/LostPropertyRulesTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandQrTests.cs](../../tests/AuraStay.Tests/Configuration/BrandQrTests.cs)
- [tests/AuraStay.Tests/Configuration/AppearanceFrontendTests.cs](../../tests/AuraStay.Tests/Configuration/AppearanceFrontendTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Luggage/LostProperty](../../src/AuraStay.Web/Features/Luggage/LostProperty)
- [src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyRules.cs](../../src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyRules.cs)
- [src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyService.cs](../../src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/lost-property.md)

[Volver al índice](README.md)
