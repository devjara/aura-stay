# Objetos perdidos · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/lost-property.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Luggage/LostProperty/LostProperty.razor`](../../../src/AuraStay.Web/Features/Luggage/LostProperty/LostProperty.razor)

En `private IReadOnlyList<LostPropertyCard> _items = [];`:

Lee y escribe en ops.LostItems. El mock de Codex sigue existiendo como
fuente de la semilla y banco de pruebas, pero ya no sirve esta pantalla.

En `private void NewDraft() => _draft = new() { Location = _units.FirstOrDefault() ?? "" };`:

El borrador nace en la primera unidad real: el valor por defecto de la
tarjeta es un nombre del mock, que puede no existir en esta propiedad.

### [`tests/Support/Fixtures/LostPropertyMockService.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/LostPropertyMockService.cs)

Datos de prueba. Desde el 9 de diciembre de 2026 vive en el proyecto de pruebas y la aplicación no lo usa: la «semilla» que se menciona abajo es la de la base temporal de las pruebas.

#### `LostPropertyMockService`


Ya no la sirve: la pantalla lee de `LostPropertyService`. Sigue existiendo como **fuente de la semilla** —`DatabaseSeeder` la construye con `new`— y como banco de pruebas. Las reglas no están aquí sino en `LostPropertyRules`, compartidas con el servicio real, para que las pruebas de este mock cubran también lo que se ejecuta.

### [`Features/Luggage/LostProperty/Services/LostPropertyRules.cs`](../../../src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyRules.cs)

#### `LostPropertyRules`


**Existe para no repetir lo que pasó en el guardaequipaje.** Allí las reglas quedaron escritas dos veces —en el mock y en el servicio sobre SQL— y las pruebas, que ejercitan el mock, dejaron de cubrir el código que se ejecuta (apartado 34 de la bitácora). Aquí el mock y `LostPropertyService` llaman a estas mismas funciones, así que las pruebas del mock prueban también la regla real.

Todo es puro: recibe el borrador o el objeto y devuelve el valor saneado, o lanza `InvalidOperationException` con el texto que la pantalla enseña tal cual.

#### `LostPropertyRules.Categories`


etiquetas ↔ dominio 

La pantalla habla con etiquetas en castellano y la base con enums que se
guardan en snake_case. La traducción vive aquí para que el mock y el
servicio no puedan discrepar sobre qué significa «Correo».

#### `LostPropertyRules.Normalize()`


**Parámetro `units`:** Las unidades válidas. El mock pasa su lista fija; el servicio, las de `core.Units`. Por eso no se lee de `PropertyOptions`.

En `if (clean.HighValue)`:

Un área común también admite huésped: unas gafas olvidadas en el
Beach Club tienen dueño si alguien lo identifica.

#### `LostPropertyRules.NormalizeNotice()`

#### `LostPropertyRules.Status()`


Mismo criterio que el folio del guardaequipaje: una columna de estado que dijera «Notificado» con `ClaimedAtUtc` lleno sería un objeto entregado que la bandeja sigue contando como pendiente.

#### `LostPropertyRules.DecodePhoto()`


Acepta las dos formas que llegan: base64, que es lo que produce la carga de imágenes del formulario, y texto escapado, que es como vienen los SVG de muestra del mock.

### [`Features/Luggage/LostProperty/Services/LostPropertyService.cs`](../../../src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyService.cs)

#### `LostPropertyService`


**Misma superficie pública que `LostPropertyMockService`**, más `GetUnitsAsync`: el mock tenía las unidades clavadas en `PropertyOptions.Units` y aquí salen de `core.Units`.

**Las reglas no están aquí** sino en `LostPropertyRules`, compartidas con el mock. Este archivo solo traduce entre filas y tarjetas.

**El aislamiento tampoco.** `LostItems` y sus fotos llevan filtro global por propiedad en `AppDbContext`; ninguna lectura nombra `PropertyId`. Al escribir sale de `ITenantContext`.

**La base guarda UTC y la tarjeta habla en hora local** en `LostPropertyCard.FoundAt`. La conversión ocurre aquí y en ningún otro sitio. Las demás marcas de la tarjeta ya se llaman `…Utc` y pasan tal cual.

#### `LostPropertyService.GetItemsAsync()`

#### `LostPropertyService.GetRecentStaysAsync()`


Las que ya empezaron y acabaron hace como mucho `RecentStayDays` días: los huéspedes en casa y los que se fueron hace poco. Una reserva futura no puede haber olvidado nada.

#### `LostPropertyService.SaveAsync()`

#### `LostPropertyService.Query()`

#### `LostPropertyService.RequireAsync()`


Las reglas se evalúan sobre la tarjeta —que es lo que conocen— y la tarjeta sale de la misma fila, así que el correo o el teléfono contra los que se valida un aviso son los de la reserva en este momento.

#### `LostPropertyService.NextCodeAsync()`


Máximo más uno, leyendo solo los de esta propiedad por el filtro global. Si dos recepcionistas registran a la vez, el índice único hace fallar al segundo y `SaveOrExplainAsync` le pide repetir: mejor eso que dos bolsas con el mismo QR.

#### `LostPropertyService.ToCard()`

En `Location = row.Area ?? row.Unit?.Name ?? "Unidad dada de baja",`:

Si la unidad se dio de baja, el filtro global la esconde y la
navegación llega nula: se dice en vez de pintar un hueco.

## Pruebas

### [`tests/Luggage/LostPropertyRulesTests.cs`](../../../tests/AuraStay.Tests/Luggage/LostPropertyRulesTests.cs)

#### `LostPropertyRulesTests`


Probarlas aquí es probar las dos implementaciones a la vez, que es justo para lo que se sacaron a `LostPropertyRules`.
