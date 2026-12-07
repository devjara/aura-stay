# Common/Input · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Common/Input/InputSanitizer.cs`](../../../src/AuraStay.Web/Common/Input/InputSanitizer.cs)

#### `InputSanitizer.Text()`


No quita HTML a propósito: Blazor ya escapa al renderizar, así que hacerlo aquí solo serviría para mutilar textos legítimos ("5 < 10"). Lo que sí se va son los caracteres de control y los invisibles, que no aportan nada y sirven para disfrazar contenido.

En `if (!lastWasSpace && builder.Length > 0)`:

Los saltos de línea y tabuladores cuentan como espacio simple.

#### `InputSanitizer.PersonName()`

En `if (char.IsLetter(ch) || IsCombiningMark(ch) || NamePunctuation.Contains(ch))`:

IsLetter cubre acentos y ñ; las marcas combinantes cubren los
diacríticos sueltos de un texto sin normalizar (p. ej. "n" + "~").

#### `InputSanitizer.Email()`


La RFC 5322 permite en la parte local casi cualquier símbolo (`!#$%&'*+/=?^_`{|}~`) e incluso comillas con espacios dentro. Aquí se deja fuera a propósito: en un hotel esas direcciones no existen, y dejarlas pasar significa que un campo de correo acepta `$%^$&^%&@#$@#$` sin pestañear. El coste de la decisión es que un correo exótico y legítimo se rechazaría; el beneficio, que el 99,9% restante no puede meter basura.  Caracteres admitidos: letras, dígitos, `.` `_` `-` `+` y una `@`.

En `if (seenAt)`:

Solo la primera cuenta; las demás son ruido o un pegado doble.

#### `InputSanitizer.Digits()`

#### `InputSanitizer.Phone()`


Tolera que peguen el número con su lada internacional ("+52 55 1234 5678", "+1 305 555 0123") y la quita, porque la lada ya la lleva el selector de país. También quita el 1 de móvil heredado de México ("+521 55…"). Quién decide si el número está completo es `IsCompletePhone`, no esto: aquí solo se limpia.

#### `InputSanitizer.StripDialCode()`

En `if (country.Iso == "MX" && rest.Length == country.MaxDigits + 1 && rest[0] == '1')`:

México marcaba un 1 extra en los móviles hasta 2019; mucha gente
lo sigue escribiendo y el número queda con un dígito de más.

#### `InputSanitizer.IsCombiningMark()`


Diacrítico que se pega a la letra anterior (tilde, diéresis…).

#### `InputSanitizer.IsInvisible()`

En `ch is '﻿'`:

BOM

En `or (>= '​' and <= '‏')`:

ancho cero + marcas LTR/RTL

En `or (>= '‪' and <= '‮')`:

incrustación y anulación bidi

En `or (>= '⁠' and <= '⁤')`:

juntadores invisibles

En `or (>= '⁦' and <= '⁩')`:

aislamiento bidi

### [`Common/Input/PhoneCountries.cs`](../../../src/AuraStay.Web/Common/Input/PhoneCountries.cs)

#### `PhoneCountry`


**Parámetro `Iso`:** Código ISO 3166-1 alfa-2. Es lo que se guarda en el modelo.

**Parámetro `DialCode`:** Lada internacional, sin el "+".

**Parámetro `Name`:** Nombre en español, para el desplegable.

**Parámetro `MinDigits`:** Mínimo de dígitos del número nacional.

**Parámetro `MaxDigits`:** Máximo de dígitos del número nacional.

**Parámetro `Grouping`:** Tamaño de cada grupo al formatear, separado por guiones ("2-4-4" → "55 1234 5678"). Vacío = no agrupar, que es lo razonable cuando la longitud varía mucho.

#### `PhoneCountries.Catalog`

En `new("MX", "52",  "México",             10, 10, "3-3-4")`:

── América ──
3-3-4 es el caso general; CDMX (55/56), Monterrey (81) y
Guadalajara (33) llevan lada de dos dígitos.

En `new("ES", "34",  "España",              9,  9, "3-3-3"),`:

── Europa ──

En `new("AU", "61",  "Australia",           9,  9, "3-3-3"),`:

── Resto del mundo ──

En `new(OtherIso, "", "Otro país", 4, 15, "")`:

Comodín: rango amplio y sin agrupar, porque no sabemos el plan local.

## Pruebas

### [`tests/Common/InputSanitizerTests.cs`](../../../tests/AuraStay.Tests/Common/InputSanitizerTests.cs)

#### `PhoneSanitizingTests.Phone_keeps_the_ten_digits()`

En `[InlineData("5512345678", "5512345678")]`:

ya limpio

En `[InlineData("55 1234 5678", "5512345678")]`:

con espacios

En `[InlineData("(55) 1234-5678", "5512345678")]`:

con paréntesis y guion

En `[InlineData("+52 55 1234 5678", "5512345678")]`:

lada internacional

En `[InlineData("+521 55 1234 5678", "5512345678")]`:

el 1 de móvil heredado

En `[InlineData("52 55 1234 5678", "5512345678")]`:

lada sin el +

En `[InlineData("tel: 55-1234-5678 ext", "5512345678")]`:

con letras pegadas

#### `PhoneSanitizingTests.Phone_invents_no_digits()`

En `[InlineData("ABCDEFGHIJ", "")]`:

solo letras: no queda nada

En `[InlineData("551234", "551234")]`:

incompleto, se respeta

#### `PhoneSanitizingTests.Phone_trims_the_excess()`

En `Assert.Equal("2345678901", InputSanitizer.Phone("23456789012345"));`:

Sin prefijo reconocible se corta por los 10 primeros dígitos.

#### `PhoneSanitizingTests.FormatPhone_groups_only_when_complete()`

En `[InlineData("551234", "551234")]`:

incompleto: sin separadores inventados

#### `TextSanitizingTests.Text_strips_invisibles_and_control_characters()`

En `var raw = "Ana​María‮\u0007";`:

Espacio de ancho cero, anulación bidi y un carácter de control.

#### `TextSanitizingTests.Text_does_not_mangle_legitimate_text()`

En `Assert.Equal("5 < 10 & 20 > 15", InputSanitizer.Text("5 < 10 & 20 > 15"));`:

No quitamos HTML: Blazor ya escapa al renderizar, y hacerlo aquí
rompería textos válidos.

#### `PersonNameSanitizingTests.PersonName_strips_what_is_not_a_name()`

En `[InlineData("Ana@correo.com", "Anacorreo.com")]`:

el punto es válido en un nombre ("Jr.")

#### `ValidationAttributeTests.PhoneNumber_validates_ten_digits()`

En `[InlineData("", true)]`:

vacío lo decide [Required]

#### `ValidationAttributeTests.Email_is_stricter_than_the_DataAnnotations_one()`

En `[InlineData("ana@example", false)]`:

dominio sin punto

En `[InlineData("ana@@example.com", false)]`:

dos arrobas

En `[InlineData("@example.com", false)]`:

sin parte local

En `[InlineData("ana@example.c", false)]`:

TLD de una letra

#### `ValidationAttributeTests.PersonName_rejects_what_would_need_sanitising()`

En `[InlineData("A", false)]`:

por debajo del mínimo

En `[InlineData("Ana123", false)]`:

el saneado lo cambiaría

#### `InternationalPhoneTests.Each_country_imposes_its_own_length()`

En `Assert.True(InputSanitizer.IsCompletePhone("5512345678", Mx));`:

10

En `Assert.False(InputSanitizer.IsCompletePhone("551234567", Mx));`:

9

En `Assert.True(InputSanitizer.IsCompletePhone("3055550123", Us));`:

10

En `Assert.True(InputSanitizer.IsCompletePhone("612345678", Es));`:

9

En `Assert.False(InputSanitizer.IsCompletePhone("61234567", Es));`:

8

#### `InternationalPhoneTests.A_number_valid_in_one_country_may_not_be_in_another()`

En `Assert.True(InputSanitizer.IsCompletePhone("612345678", Es));`:

9 dígitos: bien en España, corto en México.

#### `InternationalPhoneTests.The_dialling_code_is_stripped_when_pasted_inside()`

En `[InlineData("MX", "+521 55 1234 5678", "5512345678")]`:

el 1 heredado

#### `InternationalPhoneTests.The_wildcard_country_produces_no_links()`

En `Assert.True(InputSanitizer.IsCompletePhone("123456789", Other));`:

Sin lada no se puede armar un número internacional.

#### `InternationalPhoneTests.The_catalog_groupings_match_their_lengths()`

En `Assert.True(`:

Si no cuadra, FormatPhone nunca agruparía y el formato sería ruido.

#### `EmailJunkTests.Symbol_garbage_does_not_survive_sanitising()`

En `Assert.Equal("@8", cleaned);`:

Solo quedan los caracteres de la lista blanca y una sola arroba.

#### `EmailJunkTests.An_email_that_would_need_sanitising_is_rejected()`

En `[InlineData("ana$ruiz@example.com")]`:

símbolo fuera de la lista blanca

En `[InlineData("ana@@example.com")]`:

dos arrobas

En `[InlineData("ana ruiz@example.com")]`:

espacio en medio

#### `EmailJunkTests.A_normal_email_passes()`

En `[InlineData("Ana.Ruiz@Example.COM")]`:

las mayúsculas sí se perdonan

#### `MexicanGroupingTests.Big_cities_group_differently_from_the_rest()`

En `[InlineData("5512345678", "55 1234 5678")]`:

CDMX, lada de 2

En `[InlineData("5612345678", "56 1234 5678")]`:

CDMX

En `[InlineData("8112345678", "81 1234 5678")]`:

Monterrey

En `[InlineData("3312345678", "33 1234 5678")]`:

Guadalajara

En `[InlineData("9981234567", "998 123 4567")]`:

Cancún, lada de 3

En `[InlineData("2400028511", "240 002 8511")]`:

el caso que salía partido mal

#### `MexicanGroupingTests.Both_groupings_add_up_to_the_same_digits()`

En `Assert.Equal(10, Mx.GroupSizes.Sum());`:

Si una de las dos no sumara 10, esos números saldrían sin formato.
