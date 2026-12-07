# Common/Validation · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Common/Validation/InputAttributes.cs`](../../../src/AuraStay.Web/Common/Validation/InputAttributes.cs)

#### `PhoneNumberAttribute`


Valida sobre el número ya saneado, así que da igual que llegue como "55 1234 5678", "(55) 1234-5678" o "+52 55 1234 5678": los tres son el mismo teléfono. Lo que rechaza es que no haya diez dígitos.

#### `PhoneNumberAttribute.IsValid()`

En `if (value is not string number || string.IsNullOrWhiteSpace(number))`:

Vacío lo decide [Required]; este atributo solo opina del formato.

En `string[] members = context?.MemberName is { } member ? [member] : [];`:

MemberName viene vacío cuando se valida el atributo suelto (en un test,
por ejemplo); ValidationResult acepta la lista vacía sin problema.

#### `PhoneNumberAttribute.ResolveCountry()`


`context` llega nulo si alguien invoca el `IsValid(object)` público en lugar de validar el objeto entero. En ese caso no hay propiedad hermana que consultar y se usa el país por defecto, que es lo razonable: validar algo es mejor que reventar.

#### `PersonNameAttribute`


Compara el valor con su versión saneada en vez de usar una expresión regular propia. Así la regla vive en un solo sitio (`InputSanitizer.PersonName`) y no puede desincronizarse con lo que el campo deja teclear.

#### `EmailAttribute.IsValid()`

En `if (!string.Equals(email, raw?.ToLowerInvariant(), StringComparison.Ordinal))`:

Si sanear cambió algo más que las mayúsculas, el valor traía símbolos
fuera de la lista blanca o arrobas de más. No lo damos por bueno en
silencio: avisamos, igual que hace PersonName.

En `if (at <= 0 || at != email.LastIndexOf('@') || at == email.Length - 1)`:

Una sola arroba, con algo antes y un dominio con punto detrás.

En `&& domain.Length - dot - 1 >= 2`:

TLD de dos letras o más
