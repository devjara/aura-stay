# Unidades y galerías

Administrar unidades de alojamiento, categoría, capacidad, precio base, amenidades, estado y galería ordenada.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/units` | [src/AuraStay.Web/Features/Hospitality/Units/Units.razor](../../src/AuraStay.Web/Features/Hospitality/Units/Units.razor) |

`ViewUnits`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.Units, core.UnitCategories, core.UnitImages, core.Amenities y core.UnitAmenities.

El estado de inventario y los intervalos de disponibilidad son conceptos distintos. Las fechas ocupadas se revisan en Disponibilidad.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear o editar una unidad | Se validan sus datos y queda en el inventario de la propiedad. |
| 2 | Filtrar inventario | Búsqueda, categoría, capacidad y estado limitan las tarjetas mostradas. |
| 3 | Gestionar fotos y portada | La galería mantiene orden y una portada coherente al retirar imágenes. |
| 4 | Cambiar estado | La consulta y los indicadores reflejan el estado guardado. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Revisar unidades con distintas capacidades, estados y galerías. |
| UAT | Dar de alta al menos una unidad real de aceptación; comprobar nombre y slug antes de usar el portal. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Units/StayUnitTests.cs](../../tests/AuraStay.Tests/Units/StayUnitTests.cs)
- [tests/AuraStay.Tests/Units/UnitFilterTests.cs](../../tests/AuraStay.Tests/Units/UnitFilterTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Units](../../src/AuraStay.Web/Features/Hospitality/Units)
- [src/AuraStay.Web/Features/Hospitality/Units/Services/UnitService.cs](../../src/AuraStay.Web/Features/Hospitality/Units/Services/UnitService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/units.md)

[Volver al índice](README.md)
