# Apariencia y Centro de Marca

Personalizar por negocio color, logos, portada, tipografía, radio, login, portal, comprobantes y presentación de QR.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/configuration/appearance` | [src/AuraStay.Web/Features/Configuration/Appearance/Appearance.razor](../../src/AuraStay.Web/Features/Configuration/Appearance/Appearance.razor) |

`ViewAppearance`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

Los archivos de marca se sirven sin sesión en `/branding/{propertyId:guid}/logo/{variant}` mediante [Program.cs](../../src/AuraStay.Web/Program.cs); los ajustes y las subidas se autorizan por negocio en el servicio.

## Datos y reglas funcionales

core.Properties, core.PropertyBrandSettings y core.PropertyLogos; las imágenes van a Cloudinary (ver Common/Images). BrandingService guarda; BrandingCache distribuye BrandSnapshot; BrandQrService genera con QRCoder.

Color y logos tienen operaciones separadas de los ajustes. La marca se cachea cinco minutos. QR térmico mínimo de 30 mm con zona blanca; marco fuera del SVG. Falta validación física Android/iPhone y térmicas 58/80 mm. El alias /configuracion/apariencia fue retirado.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Guardar estilo, puntos de contacto y QR | Los ajustes persisten; un rechazo conserva el borrador y no anuncia éxito. |
| 2 | Subir o retirar portada y PNG monocromático | La imagen se guarda en esa operación; se relee el estudio sin perder los demás cambios del borrador. |
| 3 | Abrir login, portal, carta y comprobantes | Cada canal usa la marca de su propiedad y los respaldos definidos. |
| 4 | Consultar con permiso de Apariencia sin edición | La vista previa sigue disponible y las acciones de modificación quedan bloqueadas. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Comprobar guardar, recargar y abrir otra sesión; restaurar los ajustes originales tras el recorrido. |
| UAT | Repetir persistencia y login anónimo con el negocio de UAT. Preparar archivos válidos e inválidos en una base aislada para aceptación de subidas. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Configuration/AppearanceFrontendTests.cs](../../tests/AuraStay.Tests/Configuration/AppearanceFrontendTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandRulesTests.cs](../../tests/AuraStay.Tests/Configuration/BrandRulesTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandQrTests.cs](../../tests/AuraStay.Tests/Configuration/BrandQrTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandingSqlTests.cs](../../tests/AuraStay.Tests/Configuration/BrandingSqlTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Configuration/Appearance](../../src/AuraStay.Web/Features/Configuration/Appearance)
- [src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandDefaults.cs](../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandDefaults.cs)
- [src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandingCache.cs](../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandingCache.cs)
- [src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandingService.cs](../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandingService.cs)
- [src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandQr.cs](../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandQr.cs)
- [src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandQrService.cs](../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandQrService.cs)
- [src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandRules.cs](../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandRules.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/appearance.md)

[Volver al índice](README.md)
