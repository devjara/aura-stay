# Reglas de tarifa

Definir precios por fechas, unidad, días de semana, canal, prioridad y mínimo de noches; visualizar cruces entre reglas.

La prioridad se elige en un selector con las opciones de 1 a 10, sin entrada
libre que permita escribir 0 o 100. Los servicios también validan ese intervalo.

El campo «Tarifa por noche» explica que sustituye la tarifa base las noches
en que aplique la regla. Si el importe no es numérico, muestra una validación
en español con ejemplos.
Admite pesos y centavos entre $1.00 y $500,000.00, sin exigir saltos de diez pesos.

Los avisos de crear, editar, duplicar, activar, desactivar y eliminar reglas se
cierran automáticamente a los 7 segundos. Cada aviso nuevo reinicia el tiempo;
también se pueden cerrar manualmente.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/rate-rules` | [src/AuraStay.Web/Features/Hospitality/RateRules/RateRules.razor](../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRules.razor) |

`ViewPricing`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.RateRules; RateRuleService persiste las reglas y BookingQuoteEngine las consume al cotizar.

Si ninguna regla aplica, se cobra la tarifa base. Las reservas existentes conservan sus snapshots; cambiar una regla no las recotiza automáticamente.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear una regla válida | Se guardan sus fechas, alcance y condiciones. |
| 2 | Limitar días, canal y noches | La regla solo aplica cuando se cumplen sus condiciones. |
| 3 | Consultar solapamientos | Se muestran advertencias sin confundirlas con la resolución por prioridad. |
| 4 | Pausar o cambiar una regla | Una regla inactiva no participa en nuevas cotizaciones. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Combinar fin de semana y temporada con distintas prioridades para comprobar la tarifa elegida. |
| UAT | Crear reglas de aceptación sobre unidades propias y verificar su efecto en una cotización nueva. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/RateRules/RateRuleServiceTests.cs](../../tests/AuraStay.Tests/RateRules/RateRuleServiceTests.cs)
- [tests/AuraStay.Tests/RateRules/RateRuleModelTests.cs](../../tests/AuraStay.Tests/RateRules/RateRuleModelTests.cs)
- [tests/AuraStay.Tests/RateRules/RateRuleFilterTests.cs](../../tests/AuraStay.Tests/RateRules/RateRuleFilterTests.cs)
- [tests/AuraStay.Tests/RateRules/RateRuleMaskMappingTests.cs](../../tests/AuraStay.Tests/RateRules/RateRuleMaskMappingTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs](../../tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/RateRules](../../src/AuraStay.Web/Features/Hospitality/RateRules)
- [src/AuraStay.Web/Features/Hospitality/RateRules/Services/RateRuleResolution.cs](../../src/AuraStay.Web/Features/Hospitality/RateRules/Services/RateRuleResolution.cs)
- [src/AuraStay.Web/Features/Hospitality/RateRules/Services/RateRuleService.cs](../../src/AuraStay.Web/Features/Hospitality/RateRules/Services/RateRuleService.cs)
- [src/AuraStay.Web/Features/Hospitality/RateRules/Services/RuleOverlap.cs](../../src/AuraStay.Web/Features/Hospitality/RateRules/Services/RuleOverlap.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/rate-rules.md)

[Volver al índice](README.md)
