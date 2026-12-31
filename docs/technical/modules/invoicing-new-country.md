# Facturación · agregar un país

México está hecho. Los demás países se terminan cuando un cliente de ahí contrata (decisión del usuario, 30 de diciembre de 2026). Esta guía es para esa semana.

## Qué se puede prometer

**Una semana** alcanza para dejar el país configurado **en modo de prueba**, si sus reglas están claras y el cliente responde a tiempo. Un país con reglas por ciudad o en plena reforma puede tardar más: se estima al terminar el paso 1.

**Emitir de verdad va aparte** y no depende solo de AuraStay: el cliente entrega sus certificados, se contrata un proveedor y la autoridad fiscal lo habilita. No se promete fecha hasta conocer esos tres datos.

## Qué pedirle al cliente

- Su identificador fiscal, razón social y régimen, y si es persona o empresa.
- Dos o tres documentos reales de hospedaje y restaurante, con los datos del huésped tapados. Enseñan más que la norma.
- Qué hace con el huésped extranjero, con el que no da sus datos y con el restaurante cargado a la habitación.
- Cómo corrige un error y cómo devuelve dinero.
- Con quién emite hoy y si tiene contador que confirme las reglas.
- Los certificados **no** se mandan por correo ni chat: los carga el cliente cuando haya proveedor.

## Pasos

1. **Investigar y anotar** en `docs/technical/modules/invoicing.md`, con enlace a la fuente oficial: identificador y dígito verificador, documentos, tasas (hospedaje y restaurante pueden ser distintas), exenciones a extranjeros, correcciones y plazos.
2. **Reglas:** `src/AuraStay.Invoicing/Countries/<Country>/<Country>Invoicing.cs`, que implementa `ICountryInvoicing` y solo reúne las piezas, una clase por pieza. No se copia ni se hereda de México. Lo que no exista ahí se apaga:

   | Miembro | Si el país no lo usa |
   | --- | --- |
   | `Catalog.RegimesFor`, `Catalog.UsesFor` | Lista vacía; el campo no sale |
   | `Catalog.PostalCodeLength` | `0`; no se pide |
   | `Seal` | `null`; no sale la tarjeta del sello |
   | `Global` | `null`; no sale la factura global |
   | `File` | `null`; no sale la vista previa en Datos extra por cliente |
   | `Invoices.HasAddenda` | `false`; la pestaña avisa de que ahí no hay |

   Para dejarlo solo **empezado**, `Invoices` va en `null`: se puede registrar y no factura nada.

   `Invoices.Plan()` devuelve uno o varios documentos por cuenta. Al sustituir recibe solo los renglones de un documento y debe devolver uno.
3. **Registrarlo** en `InvoicingCountries.BuiltIn`. Si tiene `Invoices`, desde ese momento se puede usar en Datos de facturación.
4. **Textos propios** en `InvoicingTexts.resx` y en cada idioma, con el país al final: `UiHintLocal_BR`. `Every_country_has_its_own_texts` dice cuáles faltan.
5. **Pruebas** en `tests/AuraStay.Tests/Invoicing/<Country>InvoicingTests.cs`, con los documentos reales del cliente como ejemplos: los importes deben salir iguales, al centavo.
6. **Ver las pantallas** con ese país, en computadora y celular.
7. **Proveedor**, cuando el cliente lo contrate.

## Lo que todavía es de México y habrá que revisar

- **Impuestos por renglón:** una lista con tipo, base, tasa e importe. Un impuesto nuevo es un `TaxKind` más y su texto en `EnumMaps`. Los totales de la factura (`core.Invoices`) y la vista solo separan IVA e impuesto de hospedaje: con un tercero hay que ampliarlos.
- **Dos decimales.** Chile, Colombia y Paraguay suelen cobrar sin centavos.
- **Una moneda por país.** Uruguay y Perú cobran también en dólares.
- **Los cuatro motivos de cancelación** son los del SAT; `CancelCode` traduce la clave, no agrega motivos. Donde una factura no se cancela, sino que se anula con nota de crédito, cambia la pantalla Corregir.
- **El sello** son dos archivos y una contraseña. Un país con uno solo necesita otra tarjeta.
- **Reembolsos con varios documentos:** cada reembolso va a un solo documento; repartirlo está por hacer.
- **Los datos fiscales** caben en 20 caracteres; el régimen y el código postal, en 10.
