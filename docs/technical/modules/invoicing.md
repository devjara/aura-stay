# Facturación · notas técnicas

## Estado · 31 de diciembre de 2026

Hechas las reglas de México, los datos fiscales, las reglas del negocio y la comprobación del sello (Datos de facturación), los impuestos, los datos que manda el cliente, y Facturas con la factura global, las correcciones y la descarga en PDF y XML. Todo en `develop` hasta el PR #82 y en modo de prueba. El XML ya está corregido (PR #83) y en `feature/invoicing-signing` las facturas se firman, se timbran y se cancelan con SW, **solo en su ambiente de pruebas: nada tiene validez fiscal**. Lo que sigue está en «Plan para timbrar en pruebas».

## `AuraStay.Invoicing`

Una sola DLL, sin base de datos ni pantallas:

| Carpeta | Qué tiene |
| --- | --- |
| `Contracts` | Las interfaces. No nombran a ningún país. |
| `Models` | Lo que entra y sale de las reglas. Tampoco nombran a ninguno. |
| `Countries` | `InvoicingCountries`, la lista, y una carpeta por país. Un país no usa otro. |
| `Resources` | Los textos. |

**Por qué una DLL y no una por país:** cada cliente tiene su contenedor con la misma versión de AuraStay, y el país es un dato de su propiedad. Con una DLL por país habría que armar una entrega distinta para cada uno. Separarlas solo compensa si un país lo mantiene otro equipo o se actualiza a otro ritmo, y el contrato ya lo permite.

**México completo y los demás a medias.** Lo decidió el usuario el 30 de diciembre de 2026: un país se termina cuando un cliente de ahí contrata. Los pasos están en [`invoicing-new-country.md`](invoicing-new-country.md).

### Dónde va cada cosa

Es el mismo Vertical Slice del resto de AuraStay. La DLL no es una capa aparte por la que pasa todo: es una biblioteca de reglas, sin estado, que usan los slices.

| Pieza | Qué tiene | De quién depende |
| --- | --- | --- |
| `AuraStay.Invoicing` | Reglas fiscales y sus textos | De nadie, solo de .NET |
| `Features/Invoicing/Settings` | Datos del negocio, sello, adendas y permisos (`BillingService`, `InvoiceAddendas`, `InvoicingAccess`) | De la DLL |
| `Features/Invoicing/Invoices` | Facturas, factura global y correcciones (`InvoiceService`, `InvoiceCorrections`) | De la DLL y de `Settings`, nunca al revés |

### Patrones

Decididos con el usuario el 31 de diciembre de 2026. Un patrón entra cuando resuelve un problema que ya existe.

| Patrón | Dónde | Por qué |
| --- | --- | --- |
| Estrategia | `ICountryInvoicing` | Los servicios no cambian con el país |
| Composición de piezas | `TaxIds`, `Catalog`, `Invoices`, `Seal`, `Global`, `File` | Un país solo escribe lo que tiene. Lo que no existe es `null`, y no puede haber un «sí tiene» que falle al usarse |
| Lista inyectable | `IInvoicingCountries` | Las pruebas usan un país inventado |
| Objeto de valor | `Rfc` | Si existe, está bien escrito y limpio |

**Con el XML y el proveedor:** *Builder* para armar el CFDI por partes, *Adapter* para el proveedor, una tabla de transiciones para el estado de la factura, y *Outbox* con clave repetible, para no perder ni duplicar un timbre. La interfaz del proveedor se escribe al elegirlo.

**Descartados:** una clase base de país (obligaría a los demás a heredar la forma de México), *Abstract Factory* (la composición ya lo cubre), repositorios sobre EF y un mediador.

Las tablas siguen en `Common/Persistence`, como las de los demás módulos. La persistencia usa tres enumeraciones de la DLL (`PartyKind`, `ChargeKind` y `CancelReason`) para no repetirlas.

`InvoicingBoundaryTests` falla si la DLL depende de algo más que .NET, si `Contracts` o `Models` nombran un país, si un país usa otro, si la aplicación nombra la carpeta de un país o si `Settings` usa `Invoices`.

### El país del hotel

`PropertyBilling.Country` decide las reglas; la residencia del huésped, solo los datos que se le piden. Se elige en Datos de facturación, entre los de `HotelCountries`. No sale de `PhoneCountries` porque esa lista es la del teléfono y no tiene Uruguay ni Ecuador.

- **Sin reglas todavía:** se guarda solo el país, las pantallas lo avisan y no se prepara nada. Los datos fiscales anteriores no se borran.
- **No se cambia de país** con facturas preparadas: se corregirían con las reglas equivocadas.

### Lo que cada país enciende o apaga

`RegimesFor` y `UsesFor` vacíos, `PostalCodeLength` en cero, `Seal` y `Global` en `null`, y `HasAddenda`. Esta última es un dato y no una pieza: las reglas del país no hacen nada con la adenda.

Con `Invoices` en `null` el país está **empezado**: tiene identificador y catálogos, y `BillingProfile.In()` lo trata como un país sin reglas, así que no se factura nada.

`BillingProfile.Rules` se guarda junto a `Country`. Para cambiar de país se usa `In()`, que cambia los dos; al guardar, el servidor vuelve a buscar las reglas y no se fía de las que llegan.

La pantalla no pregunta «¿es México?» en ningún sitio.

### Textos por país

Los que nombran a la autoridad o a sus documentos llevan el país al final (`UiHintLocal_MX`) y se piden con `rules.Text("UiHintLocal")`. No hay texto de respaldo a propósito: enseñar el de México en otro país sería peor que fallar en las pruebas.

### `InvoiceCharge.Paid`

Es lo que pagó el cliente, con impuestos. El país lo separa en base e impuestos. Así la factura suma siempre lo cobrado: el redondeo cae en el IVA y nunca en el total. A tasa 0 cae en la base, para que no aparezca un centavo de IVA.

### `InvoiceTax`

Cada renglón lleva la lista de sus impuestos con tipo, base, tasa e importe; el XML del CFDI pide los cuatro. Con un país nuevo se añade un `TaxKind`, no una columna. `Merge` suma los del mismo tipo y tasa y nunca mezcla dos tasas.

A tasa 0 el IVA también se escribe, con importe 0. **Exento no es lo mismo que tasa 0** y todavía no se distingue.

**Para el XML:** con impuesto de hospedaje, el IVA puede quedar a poco más de un centavo de base por tasa, porque absorbe dos redondeos. El SAT revisa ese margen en cada concepto; hay que comprobarlo al armar el archivo y, si hace falta, usar más decimales en la base.

### `InvoiceCustomer.Residence`

Dónde vive, no su nacionalidad. Un argentino que vive en México se factura como cliente de México.

### Impuestos del negocio

Desde el 31 de diciembre de 2026 se cambian en **Facturación › Datos › Impuestos** y solo ahí (`TaxSettings`, `TaxSettingsService`). Propiedad enseña un renglón con enlace (`/invoicing/settings?tab=taxes`).

- **Dónde viven:** las tasas siguen en `core.Properties`, porque las usan las reservas. Lo fiscal (`Sells`, `BorderNotice`, `LodgingTaxLaw`) va en `core.PropertyBilling`. Se guardan sin RFC.
- **`ITaxRateRules`:** las tasas que la ley deja elegir. Un país sin ella escribe su IVA.
- **IVA en México:** 16 %, u 8 % con código postal de la franja, aviso presentado y hasta el 31 de diciembre de 2027. Al escribir un código postal de fuera vuelve a 16 %. Con 8 % guardado, «Tu negocio» no deja mudar el código postal fuera de la franja. `CheckIssuer` no mira la fecha: **al terminar el estímulo, la pestaña lo avisa, pero nadie cambia la tasa solo.**
- **`BorderZone`:** sale del catálogo `c_CodigoPostal` del SAT (copia de phpcfdi/resources-sat-catalogs del 31 de diciembre de 2026), columna de estímulo fronterizo: 6176 códigos en 51 rangos. Un rango puede abarcar códigos que no existen. Hay que regenerarlo si el SAT cambia el catálogo.
- **Impuesto de hospedaje:** el hotel escribe la tasa con su ley y artículo. No hay tasas puestas por AuraStay hasta cotejarlas con cada ley; por eso la pestaña no pregunta si es hotel o casa.
- **Alimentos incluidos:** importe por persona y noche, sin IVA. Se quitan de la base del impuesto de hospedaje y salen en su propio renglón. No suben el precio. Solo valen si la ley del estado los deja fuera; eso lo decide el hotel.
- **`TaxExample`:** usa `BookingQuoteEngine` y separa igual que la factura.
- **Plataformas (`SalesPlatforms`, `core.PropertyPlatforms`):** cómo paga cada una. Vale para las reservas capturadas con ese origen, porque el iCal no trae precio. Apagada, sus reservas se tratan como directas.
  - **Revende la noche (`Resale`):** la factura la plataforma. El hospedaje y los alimentos incluidos salen de «Por facturar» y de la global; lo que vendió el hotel se queda. Las facturas ya hechas no cambian. **Sin hacer:** la factura del hotel a la plataforma.
  - **Le deposita al hotel (`Platform`):** factura el hotel, por lo que pagó el huésped. La reserva se captura con ese precio, no con el depósito.
  - **La plataforma paga el impuesto de hospedaje:** no se suma al cotizar ni se separa en la factura.
  - **Retenciones de la plataforma:** sin hacer, falta cotejarlas.
- **Pasos de «Antes de emitir la primera»:** «Reglas de tu negocio» se marca con los datos completos y sin nada pendiente en Impuestos (`BillingProfile.HasRules`), y enseña las tasas vigentes. «Factura de prueba», cuando ya se preparó alguna, aunque se descartara. AuraStay no sabe si al negocio le toca cobrar impuesto de hospedaje: por eso el paso dice si no lo cobra.

### `InvoiceRates.LodgingTax`

Sale de Propiedad, donde cada negocio elige si lo cobra, si va incluido o si se suma. En los dos últimos casos la factura lo separa con la misma cuenta, porque parte de lo pagado.

### `TaxIdCheck.Doubtful`

El RFC tiene la forma y la fecha correctas y su dígito verificador no cuadra. Hay RFC reales así, de modo que se avisa y no se bloquea: decide el SAT.

### `InvoiceSettlement` y `PaymentTerms`

Entra cómo se ha pagado la cuenta y el país devuelve sus claves. `PaymentMeans.Card` no dice si es de crédito o de débito porque el cobro no lo guarda: si la forma de pago depende de eso, falta `InvoiceField.Payment` y la pantalla lo pregunta. Un país que no pide forma de pago deja `Payment` en `null`.

### `Countries/Mexico`

| Archivo | Qué hace |
| --- | --- |
| `MexicoInvoicing` | Solo reúne las piezas |
| `MexicoInvoices` | Revisa al negocio y arma el CFDI, la nota de crédito y la clave de cancelación |
| `MexicoRecipient` | El receptor: persona sin RFC, quien vive fuera, cliente con RFC o, en la global, público en general |
| `SatCountries` | La clave del país y qué identificadores extranjeros acepta |
| `MexicoTaxes` | Separa lo pagado en base e impuestos |
| `MexicoPayments` | La forma y el método de pago |
| `FiscalData` | Nombre y código postal, iguales para negocio y cliente |
| `Rfc`, `MexicoTaxIds` | El RFC, y lo que la pantalla pregunta mientras se escribe |
| `SatCatalog`, `MexicoCatalog` | Las claves del SAT, y las mismas con su nombre |
| `SealReader` | El sello |


- Hospedaje y restaurante van en un solo CFDI 4.0. El impuesto de hospedaje se calcula solo sobre el hospedaje.
- **Vive fuera:** RFC `XEXX010101000`, régimen 616, uso S01 y el código postal del negocio. Se guardan su país y su documento.
- **Persona sin RFC:** `XAXX010101000` con su nombre. «PUBLICO EN GENERAL» solo va en la global (`InvoiceCustomer.IsGeneralPublic`): en una factura suelta de ingreso el SAT exigiría `InformacionGlobal` (Anexo 29 de 2026, VI.1, punto 5).
- **Empresa:** el nombre va sin «S.A. de C.V.» y en mayúsculas, como lo pide el CFDI 4.0.

### `MexicoPayments`

Reglas de la [guía de llenado del CFDI 4.0](https://bhrmx.com/wp-content/uploads/2022/01/GuiaAnexoCFDI4.0.pdf), leída el 31 de diciembre de 2026 en una copia de 2022 porque el sitio del SAT no respondía. **Falta cotejar la versión vigente.**

- **Pagada por completo:** `PUE`, con la forma con la que se cobró más, sumando los cobros iguales. Con dos importes iguales elige el negocio; AuraStay toma la que se cobró primero.
- **Con saldo:** forma `99` y método `PPD`. La regla está lista, pero todavía no se ofrecen cuentas con saldo: antes hacen falta los complementos de pago.
- **Sin cobros registrados:** no se factura. Inventar una forma de pago obligaría a cancelar.
- **Nota de crédito:** la misma forma que su factura.
- **Parcialidad o anticipo** (apéndice 6): si ya se sabe qué se reservó y cuánto cuesta, pagar una parte es una venta en parcialidades. Solo es anticipo si no se conoce el servicio o el precio. Un depósito en garantía no es ninguno de los dos.

**Por confirmar:** Stripe y Mercado Pago se tratan como tarjeta. Mercado Pago también cobra con saldo o en efectivo, y ahí la clave sería otra. Con varias tarjetas distintas se hace una sola pregunta, por la del importe mayor.

### `SealReader`

Comprueba el sello (CSD) en memoria: que los archivos se lean, que la contraseña abra la llave, que la llave sea de ese certificado, que no sea la e.firma, que sea del RFC del negocio y que no esté vencido. La e.firma se distingue porque su certificado no trae sucursal (`OU`).

Solo devuelve RFC, número y vencimiento. Guardarlo es cosa de `SealVault`. `SaveSealAsync` borra los archivos de la memoria al terminar.

`ProblemOf` revisa cada archivo al elegirlo, sin contraseña: terminación, contenido y, en el certificado, dueño, vencimiento y que no sea la e.firma. De la llave solo comprueba que tenga la forma de una llave cifrada. El que no sirve no se queda puesto. El `accept` del navegador no basta: se salta con «Todos los archivos».

### `SealVault`: el sello guardado

Lo decidió el usuario el 1 de enero de 2027, y sustituye a la regla de no guardarlo nunca: sin él no se firma solo, ni se reintenta una cancelación de madrugada.

- **`core.PropertySeals`**, una fila por propiedad: certificado, llave y contraseña **cifrados juntos** con Data Protection. Va aparte de `PropertyBilling` para que leer los datos del negocio no arrastre el sello.
- **La clave no está en la base.** Vive en `DataProtection:KeysPath`; con una copia de la base sola no se abre. Por eso las dos copias no deben guardarse juntas.
- **Atado a su propiedad:** el identificador entra en el cifrado. Otra propiedad no lo abre ni copiando la fila, y `ISealSource.FindAsync` pide la propiedad: antes bastaba escribir el RFC de otro.
- **Lo carga el negocio, no AuraStay.** Lo decidió el usuario el 1 de enero de 2027: el administrador, o a quien él se lo permita, como su contador. Es el permiso «Sello fiscal» (`ModuleAccess.Seal`), que pide `SealEditorAsync`. Recepción edita los datos del negocio, pero no la firma.
- **La cuenta de AuraStay** (`SuperAdmin`) no lo carga, no lo quita, no factura, no timbra y no cancela: `InvoicingAccess.IsVendor` la rechaza aunque tenga una propiedad. Si un cliente lo autoriza por escrito, es él quien da de alta a esa persona en su negocio con el perfil Contador; no hay un atajo en el código.
- **Cada cambio** queda en la bitácora del equipo, con quién lo hizo.
- **Perfil «Contador»:** edita Pagos, Propiedad y Sello fiscal, y ve Reportes. La migración `SealPermission` lo crea en los negocios que no tengan un perfil con ese nombre; las instalaciones nuevas lo traen en `RoleTemplates`.
- **No se descarga:** ninguna pantalla ni método de la interfaz lo devuelve. `BusinessSeal.ToString()` no enseña nada, por si llega a un registro.
- **Si se pierden las claves, o se carga en otro equipo,** no se cae: la tarjeta dice «Falta cargarlo» y se suben los archivos otra vez. DEV instalada y Visual Studio comparten la base pero no las claves, así que el sello solo firma donde se cargó.
- **Quitarlo se rechaza** si hay una cancelación pedida sin firmar (`ErrSealInUse`).
- **`StoredSeals`** es la fuente al firmar. En desarrollo, si no hay sello guardado, usa `TestSealFolder`.

**Antes de producción en Linux:** allí las claves de Data Protection quedan en disco sin cifrar. En Windows las protege la máquina (DPAPI). Hace falta un certificado o un volumen cifrado: ver `aurastayinfrastructure.md`, apartado 9.

### `SealCard`

- **Espera:** al elegir un archivo se ve «Leyendo el archivo…», y al comprobar, un aviso encima del formulario. El formulario no se quita: si se va el `InputFile`, el navegador ya no entrega el archivo.
- **`ShortestWait`:** la comprobación tarda tan poco que el aviso parpadeaba. Se ve 0.9 s como mínimo, también cuando falla.
- **Sello cargado:** RFC, razón social y los días de vigencia. En ámbar desde 30 días antes de vencer, y también si venció o es de otro RFC.
- **«Dejar el actual»** cierra el formulario sin tocar el sello cargado.
- **Los comprobados antes del 1 de enero de 2027** no tienen archivos: salen como «Falta cargarlo».

### `FieldTyping` y `FiscalInput`

Lo que un campo fiscal deja escribir. El país lo define (`ITaxIdRules.Typing`) y `FiscalInput` lo aplica en el navegador (`attachTyping`, en `input-guard.js`) y otra vez en el servidor.

- **RFC:** `Rfc.Prefix` acepta cualquier principio de un RFC bueno: letras, año, mes, día y homoclave. La fecha completa y el dígito verificador los revisa `Rfc`.
- **Persona y empresa usan la misma expresión.** Si «Empresa» quitara la cuarta letra, al pegar el RFC de una persona saldría otro RFC bien formado, de alguien más. Se deja escribir y se avisa que es de persona.
- **Corregir en medio** solo quita los caracteres que no caben en el campo. Con la regla de posición, borrar una letra se llevaría lo que va detrás.
- **No se exige vocal en la segunda letra** ni se compara con el nombre: hay RFC reales sin ella, y el nombre no basta para saber los apellidos.

### `CreditNote()`

Reparte lo devuelto entre base e impuestos en la misma proporción que la factura original, con un renglón por cada tasa de IVA. El impuesto de hospedaje conserva su propia base, que solo es el hospedaje.

### `SatCatalog`

**Regímenes:** cotejados el 30 de diciembre de 2026. Los nombres son los de la [página del SAT](https://www.cloudb.sat.gob.mx/datos_fiscales/regimen). Esa página enlista 26; el catálogo `c_RegimenFiscal` del CFDI 4.0 (copia pública de phpcfdi) admite 19. No se ofrecen 602, 604, 609, 613, 617, 618 ni 619, porque el SAT rechazaría la factura.

La pantalla ofrece los 19 mientras el RFC no esté completo; después, solo los de persona o los de empresa.

**Usos:** escritos a mano. **Antes de timbrar de verdad** hay que cotejarlos.

## Pantallas y tablas

`Features/Invoicing`, con sección propia en el menú, entre Restaurante y Configuración. Lo pidió el usuario el 30 de diciembre de 2026; antes eran pestañas de Pagos y cortes y de Propiedad.

- `/invoicing/invoices`: `Invoices/Invoices.razor`, con el permiso de Pagos.
- `/invoicing/settings`: `Settings/InvoicingSettings.razor`, con el de Propiedad.

No hay un permiso propio de Facturación en la matriz.

Tablas `core.PropertyBilling`, `core.Invoices` y `core.InvoiceLines`, migraciones `Invoicing`, `InvoiceCorrections`, `InvoiceParts`, `InvoiceAddendas` `InvoiceLineTaxes`, que añade `core.InvoiceLineTaxes`, e `InvoicePayment`.

### «Primero, los datos de tu negocio»

Sale en Facturas mientras falten los datos fiscales, con el dibujo `EmptyArt.Invoicing`: el hotel, su hoja de datos y el sello. Va como `FirstUse` y sin «+», porque el botón lleva a completar datos y no crea nada.

### Reglas del negocio

El usuario no tiene contador y decidió que AuraStay se adapte a cada negocio. Donde caben varias formas de trabajar, es un ajuste y no una regla fija:

- **Eventos privados** (`EventInvoicing`): todo al final, cada pago o no facturarlos aquí. Un evento que ya tiene una factura por pago termina así aunque se cambie el ajuste, para no facturar dos veces.
- **Factura global** (`InvoicePeriod`): día, semana o mes. Es lo que se propone al abrirla; se puede cambiar en cada una.
- **Impuestos:** en la pestaña Impuestos.

Los cuatro motivos de cancelación no son un ajuste: los fija el SAT.

### `InvoiceService`

- **Qué cuentas salen:** estancias con salida y mesas cobradas en el restaurante, pagadas por completo, de los últimos 90 días y sin factura. Una estancia con saldo o todavía en casa no sale, porque su cuenta puede cambiar. Una mesa con devolución tampoco. Lo cargado a la habitación va en la factura de la estancia.
- **Eventos:** según el ajuste del negocio, con el impuesto propio del evento.
- **Una por cuenta:** se prepara con el turno `DbLocks.Invoicing`, uno por propiedad, y un índice único lo garantiza en la base. Repetir la misma operación devuelve la que ya estaba.
- `PrepareAsync` rehace los cargos con lo que hay en la base; si el total cambió desde que se abrió la pantalla, se niega.
- La factura guarda sus datos e importes: no cambia aunque después cambien la reserva o el negocio. Un reembolso posterior no la toca: para eso está la nota de crédito.
- **Permisos:** preparar y descartar, edición de Pagos; los datos fiscales, edición de Propiedad.

### `InvoicePayments`

Lee los cobros de cada cuenta, sin propinas y sin lo devuelto. Al corregir o al separar una venta de la global usa los cobros **como estaban al facturar**: lo devuelto después lleva su nota de crédito y no cambia la forma de pago. La respuesta sobre la tarjeta se guarda en `Invoices.PaymentCard` para no volver a pedir el voucher al corregir un dato, y se puede cambiar ahí mismo.

Las facturas de prueba anteriores a la migración no llevan forma de pago y su tarjeta no la enseña.

### Factura global: `PrepareGlobalAsync()`

Junta las ventas de un periodo a nombre de «PUBLICO EN GENERAL», con un renglón por venta. Se pueden quitar las de quien vaya a pedir la suya. El servidor vuelve a comprobar que cada venta sea del periodo, siga libre y sume lo mismo.

### `InvoicesPanel` e `InvoiceSidePanel`

Facturar, ver, corregir y la factura global se abren en un panel junto a la lista, nunca en otra pantalla.

- **Se guarda el id abierto** (`_selected`), no el objeto: al recargar, el panel enseña lo que hay en la base.
- **El avatar dice quién es y la bandera, de qué país son sus datos fiscales** (`CustomerAvatar`, `CustomerLook`). Persona, con sus iniciales; empresa, cuadrado con un edificio; público en general, gris con un grupo. Sin datos fiscales no lleva bandera y dice «Sin datos fiscales todavía». No es la nacionalidad del huésped.
- **Las flechas siguen la lista filtrada** y cambian de página si hace falta. Se saltan las cuentas que no se pueden facturar.
- **Al preparar** queda abierta la factura, con un botón a la siguiente cuenta por facturar. Al descartar vuelve a abrirse su cuenta.
- **Pasar a otra cuenta borra lo tecleado** en la que estaba abierta.
- **Ancho:** desde 1200 px va al lado; por debajo se pone encima, y desde 768 px hacia abajo sube desde abajo. El selector `aside.invoice-side.card` es así de específico porque el tema pone `position: relative` a `.card`.
- **`.scrollToTop` se esconde** con el panel abierto (`aurastay.css`): tapaba el botón de preparar.

### Diseño homologado

Facturación no tiene estilos propios para lo que ya existe en el sistema; lo pidió el usuario el 31 de diciembre de 2026:

- **Estados:** `InvoiceStatePill`, con `badge bg-*-transparent` e icono, como `BookingStatusPill`.
- **Acciones de la tabla:** `RowActions`. El clic nace en otro componente, por eso `OpenAsync` pide repintar.
- **Avisos:** `alert alert-light border` y `alert alert-warning`.
- **Opciones para elegir:** `category-pill`. **Día, Semana y Mes:** `AppTabs`.

### `PastCustomers`: datos del huésped al facturar

Lo pidió el usuario el 31 de diciembre de 2026. Al abrir una cuenta sale el correo del cliente y, si ya se le facturó, el formulario lleno con los datos de su última factura vigente. «Escribir otros» lo vacía.

- **Exige el mismo correo y el mismo nombre.** Recepción puede usar el correo del negocio para varias personas, y a ninguna debe salirle el RFC de otra.
- **No cuentan** las de Público en general, las descartadas, las canceladas ni las de otro país.
- **Los datos extra de la empresa no se copian:** una orden de compra cambia en cada factura.
- **La nacionalidad no elige el país:** lo que cuenta es dónde vive.
- El correo todavía no se guarda en la factura; llega con el enlace del cliente.

### Fechas que se consultan

`InvoiceFilterBar` es la barra de filtros de Reservas y Pagos: buscador, qué mostrar, Desde y Hasta. Abre en los últimos 30 días y llega a 120 contando hoy. No lleva botones de periodo: el usuario los quitó el 31 de diciembre de 2026 porque el calendario ya hace lo mismo.

- **Se leen siempre los 120 días** y `InvoiceBoard.Between` recorta en memoria: cambiar de fechas no vuelve a la base.
- **`LoadedFrom` lee 30 días más**, que la lista no enseña. Sin ellos, la factura global del primer mes saldría sin las ventas de sus primeros días y nadie lo notaría.
- **Una cuenta cuenta por el día en que se cerró; una factura, por el día en que se preparó.**

### Campos que se leen mientras se escribe

Van con `@bind:get`, `@bind:set` y `@bind:event="oninput"`, nunca con `value="@x" @oninput="…"`. Con lo segundo, Blazor devuelve al navegador cada letra que recibe y borra las que se escribieron mientras tanto; se nota al escribir rápido o con una conexión lenta.

### `GlobalInvoiceEditor`

El periodo se elige con las flechas o, fuera de ese recuadro, con un calendario que lleva al día, la semana o el mes de la fecha elegida.

- **Sin ventas en el periodo** sale el dibujo `EmptyArt.Sales` y un botón a la venta más reciente. La vista previa y el botón de preparar se esconden.
- **El panel lleva `role="dialog"`** para que Esc cierre primero el calendario y no el panel: `AppDatePicker` busca ese rol.
- **El calendario se dibuja en el `body`**; `aurastay.css` lo sube sobre el panel, que en pantallas angostas va encima de todo.

### `InvoiceCorrections`

| Qué pasó | Qué hace | Motivo SAT |
| --- | --- | --- |
| Un dato salió mal | Prepara otra con los mismos importes, ligada, y cancela la anterior | 01 |
| Está repetida | Cancela; la cuenta vuelve a «Por facturar» | 02 |
| La venta no se hizo | Cancela; la cuenta no vuelve | 03 |
| Un cliente de la global pidió la suya | Cancela la global, prepara la del cliente y rehace la global sin esa venta | 04 |
| Se devolvió dinero | Nota de crédito ligada; la factura sigue vigente | — |

- Cada reembolso admite una sola nota. Cuentan los posteriores a la primera factura de la cadena, sin propinas.
- Con una nota de crédito vigente, la factura no se cancela ni se descarta.
- Una ya timbrada no cambia al momento: ver «Cancelar lo timbrado».
- Repetir la misma operación devuelve lo que ya se hizo.

### `InvoiceCharges.ForStay()`

El hospedaje y los extras usan las tasas con las que se cobró la reserva, que se guardan en ella. Solo si una reserva vieja no la tiene se deduce del importe, y en cuentas pequeñas el redondeo engaña: $1.60 de $10.03 parece 15.95 %. El impuesto de hospedaje **incluido** no se guarda en la reserva: se usa el ajuste de hoy; restaurante y servicios, las de hoy, porque su precio ya lleva el IVA y no guardan tasa. El hospedaje es lo que queda del total, así que los cargos siempre suman lo cobrado.

### `Invoice.Part`

Hay países que separan una cuenta en varios documentos, como hospedaje y restaurante. Cada uno es una fila con su número, y los índices únicos son por cuenta y número. Se ven, se descartan y se cancelan juntos; sustituir cambia solo uno. México usa siempre el 1.

### Datos extra por cliente (adendas): `InvoiceAddendas`

Pestaña de Datos de facturación, aprobada con maqueta el 30 de diciembre de 2026. Cada empresa, por su identificador fiscal, dice qué datos quiere en su factura y si se preguntan cada vez o son fijos. En `core.InvoiceAddendas`, un dato sin valor es uno que se pregunta.

- **Bloquea:** si falta un dato, la factura no se prepara. Lo decidió el usuario, porque la empresa puede rechazarla. El servidor lo vuelve a comprobar al preparar, sustituir y separar de la global.
- **Se copian a la factura** (`Invoices.Extras`): cambiar o quitar la empresa no toca las ya preparadas. La nota de crédito lleva los de su factura.
- **No son fiscales:** no cambian importes ni pasan por las reglas del país.
- **Solo donde existen:** `HasAddenda` de cada país. Un cliente que vive fuera no tiene.
- **Falta el archivo:** todavía no se escribe el nodo `Addenda` del XML. Depende del proveedor y, si la empresa tiene formato propio, de su guía técnica. No está confirmado que la API de Facturama las admita.

**Un valor vacío se pregunta.** Desde el 31 de diciembre de 2026 ya no se elige entre «preguntar» y «siempre el mismo»: `Clean` guarda como `null` lo que llega en blanco. Los datos de siempre (`UiAddendaCommon`) se agregan de un toque.

### Vista previa: `IInvoiceFileRules`, `InvoicePreview`

Aprobada con maqueta el 31 de diciembre de 2026 (`docs/design/invoicing/payment/Extra*.dc.html`). Enseña la factura de una venta de ejemplo, con los datos y las tasas del negocio, mientras se escribe.

- **`MexicoFile`** arma el CFDI con `XElement`: por renglones para verlo (`Write`) y entero para descargarlo (`Text`, con los espacios de nombres). `ToSign` da solo lo que se firma: sin adenda, y falla si la factura original no tiene folio fiscal. Es la base del paso 3; faltan sello, certificado, folio y la validación. `Sample` admite datos a medio escribir, por eso no pasa por `Plan`.
- **Impuesto de hospedaje:** va en el complemento de impuestos locales (`implocal`). **Falta confirmarlo con el proveedor**, igual que las claves de producto de `Concept`.
- **`<Dato nombre valor>`** dentro de `Addenda` es un formato nuestro, no uno oficial.
- **`InvoiceFileView`:** estilo consola, lo pidió el usuario. La adenda lleva fondo y título propios para que el encargado no la confunda.
- **`InvoicePaper`:** enseña en SVG la misma hoja que se descarga.

### La hoja de la factura: `InvoiceSheet`, `InvoicePrint`

Diseño aprobado por el usuario el 31 de diciembre de 2026 («más profesional, con más seriedad, pero no cuadrada»): hoja blanca, una curva con el color del negocio y el total en una píldora. La maqueta está en claude.ai, «PDF de la factura».

- **Se dibuja una sola vez:** `InvoiceSheet.Draw` da un `Sheet`, `PdfWriter` lo descarga y `SvgWriter` lo enseña. Antes eran dos diseños y podían desajustarse. En un celular la hoja se desplaza de lado, como un PDF.
- **Marca:** color, logo, pie y contacto del ticket, de Apariencia. El logo cuadrado va completo dentro de un círculo; si solo hay alargado, va sin círculo; sin logo, las iniciales.
- **Hojas:** los conceptos siguen en otra hoja si no caben, y el total nunca se separa de sus sumas. Cada hoja dice que es de prueba.
- **Lo del país va en `IInvoicePrintRules`:** claves, tipo de comprobante e importe con letra, siempre en español para México. Sin esas reglas, la hoja sale sin claves ni letra.
- **Cantidad 1 y precio igual al importe**, como en el XML: la factura agrupa lo cobrado.

### Archivos de cada factura: `InvoiceFiles`, `InvoiceFileActions`

Pedido el 31 de diciembre de 2026. Cada documento preparado se ve en grande y se descarga en PDF y XML.

- **No se guardan:** se arman al pedirlos con lo que quedó en `core.Invoices`, también el emisor de ese día. Al timbrar sí habrá que guardar el XML que devuelva el proveedor, porque es el que vale.
- **Siempre dicen que son de prueba:** una marca en cada hoja del PDF, un comentario en el XML y el nombre del archivo, que no lleva datos del cliente.
- **Factura global:** `InformacionGlobal`, clave `01010101`, unidad `ACT`, «Venta» y la cuenta en `NoIdentificacion`.
- **Nota de crédito:** tipo `E` y clave `84111506`.
- **`InvoiceRelation`:** la nota de crédito (01) y la que sustituye (04) llevan `CfdiRelacionados`. El folio fiscal de la otra no existe hasta timbrar; mientras, el archivo de prueba enseña un texto en su lugar. La venta que sale de una global no lleva relación.
- **Claves de cada cargo:** hospedaje `90111501`, restaurante `90101501`, evento `80141902` («Reuniones y eventos») y extras o servicios `90111500` (la clase «Hoteles y moteles y pensiones»). Están en el catálogo; **falta que la contadora confirme las dos últimas**.
- **`ChargeKind.Event`** se guarda como `event`, sin migración. Los eventos facturados antes siguen como `other`.

### PDF personalizado: `InvoicePdfRequests`

Lo pidió el usuario el 31 de diciembre de 2026, porque la mayoría de los clientes quiere el suyo. «Ejemplo personalizado» (`InvoicePaperCustom`) usa la portada, el logo, el color y el pie del ticket de Apariencia, o las iniciales si no hay logo, y no se puede elegir para facturar: solo enseña cómo podría quedar.

- «Solicitar PDF personalizado» guarda lo que quiere el negocio en `core.PropertyBilling` (`PdfRequestNotes`) y nos escribe a `Email:SupportAddress`. Pedirlo otra vez cambia lo anterior.
- **Sin esa dirección no llega correo:** queda guardado y un aviso en el log.
- El correo va después de guardar: si falla, la solicitud no se pierde.

### `CountryFlags`

Son las de la maqueta aprobada, dibujadas en SVG: Windows no pinta las banderas de los emojis.

## Proveedor de timbrado

Decidido por el usuario el 30 de diciembre de 2026: se paga por timbre y cada hotel factura con sus propios sellos (CSD), cargados desde AuraStay. El proveedor está por elegir.

Candidato: Facturama, API Multiemisor. Según su documentación y su página de precios, consultadas ese día:

- Sellos por RFC en `/api-lite/csds`, emisión en `/api-lite/4/cfdis`, factura global, nota de crédito relacionada y cancelación con los cuatro motivos.
- $1,650 al año por el módulo de API y $0.50 por folio hasta 10,000, IVA incluido; los folios vencen al año.
- **Riesgo:** la consulta de sellos devuelve la llave y la contraseña. Quien tenga la cuenta de AuraStay con el proveedor tendría los sellos de todos los hoteles. Hay que preguntarles si se puede desactivar.
- **Sin confirmar:** el complemento de impuestos locales (hospedaje), dólares y la descarga del PDF.
- Un reintento repite el mismo folio y la misma fecha, para no emitir dos veces.

Sin adoptar nada todavía: no hay cuenta ni código que hable con ellos.

## Camino a la emisión real

Lista del usuario revisada el 31 de diciembre de 2026 contra la Resolución Miscelánea Fiscal 2027 (DOF del 29 de diciembre de 2026, vigente desde el 1 de enero de 2027) y las leyes publicadas por la Cámara de Diputados. **No sustituye a un contador.**

### Orden aprobado

1. **Impuestos con base y tasa.** Hecho el 31 de diciembre de 2026: ver `InvoiceTax`.
2. **Datos del cliente y del pago.** Maqueta aprobada el 31 de diciembre de 2026, en [`docs/design/invoicing/payment`](../../design/invoicing/README.md). Va por partes:
   - Forma y método de pago. **Hecho:** ver `MexicoPayments`.
   - Cuentas con saldo, complementos de pago y la regla de los pagos antes de llegar.
   - La pestaña única.
   - El **enlace para que el cliente llene sus datos de facturación**. **Hecho,** también en el portal: ver «Enlace de datos del cliente».
3. **XML, sellado y validación local.** Es lo siguiente: ver «Plan para timbrar en pruebas».
4. **PAC, cancelaciones reales y pruebas.**
5. **OTAs, autofacturación y división de cuentas.**

### Enlace de datos del cliente

Lo pidió el usuario el 31 de diciembre de 2026. **Hecho:** slice `Features/Invoicing/Requests`. El huésped escribe sus datos desde el portal, o cualquier cliente desde un enlace, con el mismo formulario (`InvoiceDataForm`) y las reglas del país. No es la autofacturación del paso 5: **el hotel revisa y factura**.

**Tabla.** `core.InvoiceCustomerData`, una fila por cuenta: guarda el enlace, una foto de la cuenta (lugar, fechas, total) y lo que mandó el cliente. No se llama `InvoiceRequest` porque ese nombre ya es de la DLL.

**El enlace.** 32 bytes al azar. La columna usa la intercalación `Latin1_General_BIN2`: con la de la base, dos enlaces que solo cambian en mayúsculas serían el mismo. Vence al salir la factura o al terminar el mes de la salida, y si ese mes ya pasó, el mes en curso. **Nunca dura menos de tres días:** quien sale el 31 recibiría un enlace vencido. Al descartar la factura vuelve a servir.

**Lo que no enseña.** Un enlace puede reenviarse. Al reabrirlo solo dice que ya hay datos; corregir empieza en blanco. Vencido, no dice de qué cuenta era. En el portal sí salen el nombre y las tres últimas letras del identificador, porque pide el PIN; el PIN es de toda la cabaña.

**Usar los de la última factura.** El navegador nunca recibe el identificador completo: manda la elección y el servidor copia los datos.

**El uso del CFDI no se pregunta.** AuraStay toma el primero de `UsesFor(régimen)`, y recepción puede cambiarlo.

**Sin identificador no se guarda.** En el panel, una persona sin RFC sale con su nombre y el RFC genérico. Quien pide factura la quiere a su nombre.

**Sin sesión del panel.** `CustomerDataService` no tiene propiedad en sesión: consulta con `IgnoreQueryFilters()` y la propiedad escrita en cada consulta. `OfStayAsync` y `SendForStayAsync` son internos porque confían en que `PortalInvoiceService` ya comprobó la sesión del huésped.

**WhatsApp.** El token se crea antes del clic para que el botón sea un enlace normal; abrir la ventana después de guardar lo bloquearía el navegador. Sin teléfono, WhatsApp deja elegir el contacto.

**El aviso** `invoicing.customer_data` sale la primera vez que llegan los datos, no en cada corrección, y no lleva el identificador.

**En Facturas.** `WaitingGuest` es quien ya mandó sus datos y sigue hospedado, o debe: se ve, pero no se factura. Con datos recibidos, el formulario abre lleno y tienen prioridad sobre los de la última factura.

### Reglas que mandan

| Tema | Regla | Fuente |
| --- | --- | --- |
| Factura global | Diaria, semanal o mensual, enviada dentro de las 24 horas del cierre, con el IVA separado | RMF 2.7.1.21 |
| RFC genérico | `XAXX010101000` sin RFC; `XEXX010101000` para quien vive fuera | RMF 2.7.1.23 |
| Forma de pago | La real, del catálogo; 99 si todavía no se paga | RMF 2.7.1.28 |
| PPD | El complemento de pago, a más tardar el día 5 del mes siguiente | RMF 2.7.1.31 |
| PUE | Si se paga a más tardar el último día del mes de la factura. Si no se paga, o cambia la forma, se cancela y se sustituye | RMF 2.7.1.38 |
| Cancelar con aceptación | El cliente tiene 3 días; si no contesta, se acepta. Antes se cancelan los documentos relacionados | RMF 2.7.1.33 |
| Cancelar sin aceptación | Hasta $1,000, notas de crédito, público en general, extranjeros y dentro de las 24 horas, entre otros. La regla, según otra fuente, dice «día hábil siguiente»: no se calcula, se le pregunta al SAT en cada factura | RMF 2.7.1.35, [esquema del SAT 2026](https://www.sat.gob.mx/minisitio/Factura/documentos/Esquema_de_cancelacion_de_CFDI_2026.pdf) |
| Cancelar con aceptación | El cliente tiene 3 días hábiles. Si no contesta, la primera solicitud se cancela sola; si ya rechazó una, las siguientes necesitan que acepte | RMF 2.7.1.34, [preguntas del SAT 2026](https://www.sat.gob.mx/minisitio/Factura/documentos/PreguntasFrecuentes_CancelacionFactura25082026.pdf) |
| No cancelable | Con un documento relacionado vigente, como una nota de crédito. La sustitución no estorba: el vínculo se rompe al pedir la cancelación | Esquema del SAT 2026 |
| RFC de otro cliente | El SAT pide motivo 02: primero se cancela y después se emite la correcta. La pantalla lo decide al comparar el RFC (`CancelRows.IsSameCustomer`) | Esquema y preguntas del SAT 2026 |
| Plazo para cancelar | Hasta el mes de la declaración anual de ese ejercicio | CFF 29-A |
| Hora del documento | El PAC rechaza más de 72 horas o una fecha futura, con el huso del código postal de expedición | RMF 2.7.2.9 |
| Guardar los archivos | 5 años | CFF 30 |
| Anticipos | Factura del anticipo en su mes; al final, la del total y un egreso, relacionadas. La regla es para personas morales del Título II | RMF 3.2.24 |
| Plataformas | Quien da el hospedaje entrega el CFDI de lo que pagó el huésped | RMF 12.3.4 |

### Correcciones a la lista

- **La prueba piloto no se hace con un CFDI real de $1.** Un comprobante sin operación detrás se considera falso (CFF 29-A, fracción IX). Se prueba con el ambiente de pruebas y después con una venta verdadera.
- **Las reservas de OTA no se bloquean en general.** Solo cuando la plataforma revende y factura ella.
- **Motivo 01:** primero se timbra la nueva, con relación 04, y luego se cancela la anterior.
- **Cancelar no libera la cuenta al pedirlo**, sino cuando el SAT lo confirma. Con el motivo 03 no se libera nunca.
- **El QR solo existe después de timbrar.** Una proforma no lo lleva y dice «sin validez fiscal».
- **Impuesto de hospedaje:** la tasa cambia por estado; sigue siendo un dato de cada negocio.

### Lo que faltaba en la lista

- Repetir un envío sin timbrar dos veces, y saber qué pasó cuando el proveedor no contestó.
- Saldo de timbres **central**: hay un contenedor por cliente y una sola bolsa. Quedarse sin timbres no debe frenar una salida.
- Guardar el sello cifrado. **Hecho:** ver `SealVault`. La llave no sale de AuraStay.

**Sin confirmar:** precios y contrato de los PAC, el manifiesto y la tasa fronteriza del 8 %.

### Plan para timbrar en pruebas

Escrito el 31 de diciembre de 2026, tras comparar nuestro XML con el Anexo 20 y el Anexo 29 de 2026. **Programadas las partes A y B; lo demás, no.** Falta cotejar las reglas con los anexos de 2027.

**A. Corregir el XML.** Hecho el 1 de enero de 2027, salvo lo que se indica:

| Problema | Arreglo | Regla |
| --- | --- | --- |
| Una factura suelta a `PUBLICO EN GENERAL` exigía `InformacionGlobal` | Lleva el nombre del huésped (`MexicoRecipient`) | Anexo 29, VI.1, punto 5 |
| `ResidenciaFiscal` llevaba ISO-2 (`US`) | ISO-3 al escribir el XML (`SatCountries.CodeOf`); en la base sigue ISO-2 | Anexo 20, `ResidenciaFiscal` |
| De Estados Unidos y Canadá, `NumRegIdTrib` debe tener nueve dígitos, y un pasaporte puede no cumplirlo | Si no cumple, no se escribe (`SatCountries.AcceptsTaxId`). Solo es obligatorio con comercio exterior | Anexo 20, `NumRegIdTrib`, y `c_Pais` |
| Faltaba `CfdiRelacionados` en notas de crédito (01) y sustituciones (04) | `InvoiceRelation`. **Falta guardar el folio fiscal**, en la parte C | Anexo 20 |
| La adenda iba dentro del XML que se mandaría | `ToSign` no la lleva; se agrega después de timbrar | Por confirmar con el proveedor |
| Eventos, extras y servicios usaban `01010101` | Una clave por tipo de cargo (`MexicoPrint.CodesOf`) | Catálogo del SAT |
| Nombre, código postal y RFC del receptor deben coincidir con los del SAT | **Pendiente, son datos de prueba:** usar `URE180429TM6`, `UNIVERSIDAD ROBOTICA ESPAÑOLA`, CP 86991; `UNIVERSIDAD EJEMPLO` no pasa | Anexo 20, nodo Receptor |

El redondeo y el total con `implocal` los aceptó SW en pruebas. En otra moneda se exige `TipoCambio`, pero hoy no se puede: `CheckCurrency` rechaza lo que no sea pesos.

**B. Firmar.** Hecho el 1 de enero de 2027. Ninguna pantalla lo usa todavía.

- **`SealReader.Sign`** recibe lo que da `ToSign`, pone `NoCertificado`, `Certificado` y `Sello`, y devuelve también la cadena original. El RFC del sello se compara con el del emisor escrito en el archivo. No guarda la llave ni la contraseña.
- **`OriginalString`** usa las hojas del SAT, copiadas sin cambios en `Countries/Mexico/Sat` y dentro de la DLL: no sale a internet. Las de complementos que no usamos se cargan vacías. **Al agregar un complemento, como el de pagos, hay que copiar también su hoja**; sin ella sus datos faltarían en la cadena y el sello no valdría.
- **La barra `|`** separa los datos de la cadena y el SAT no la admite en los textos: se cambia por un espacio en todo el archivo (`MexicoFile.Value`).
- **El esquema se valida en las pruebas, no en la aplicación.** `cfdv40.xsd` depende de un catálogo de 6 MB que el SAT actualiza; una copia vieja rechazaría facturas buenas. En producción valida el proveedor.

**C. Timbrar en pruebas.** Hecho el 1 de enero de 2027, en `Features/Invoicing/Stamping`.

- **`IStampingProvider`** es la interfaz y `SwStampingProvider`, el adaptador de SW. Recibe el archivo firmado, nunca el sello. De fábrica apunta a los servidores de pruebas.
- **El token** va en `Invoicing:Sw:Token`, en los secretos locales. Si lo guardado no tiene tres partes o lleva espacios, `SwOptions.Enabled` es falso y no se manda nada: una vez se guardó el comando en lugar del token.
- **Cuatro resultados** (`StampOutcome`): timbrada, rechazada, sin respuesta y sin autorización. Solo es rechazo un 400 con motivo; todo lo dudoso se trata como sin respuesta, porque la factura pudo haberse timbrado, y se repite con la misma clave.
- **`customid`** es `InvoiceStamp.SendKey`: la misma en cada reintento y otra al volver a firmar. Si el envío ya se había timbrado, SW contesta error 400 pero trae el timbre: cuenta como timbrada.
- **`IStampRules.Attach`** pone el timbre en el XML firmado, sin cambiar lo que se firmó. Lo rechaza si el `SelloCFD` no es el de esa factura.
- **Comprobado con un timbre real de prueba** el 1 de enero de 2027, al primer intento: folio `0FEAD468-FF52-49A0-A389-E457C793F462`, con hospedaje, restaurante, lavandería, centavos sueltos e impuesto de hospedaje en `implocal`. Confirma la ruta, el redondeo y los totales. El archivo está en `tests/AuraStay.Tests/Invoicing/Sat/stamped.xml`. La segunda, desde la pantalla el mismo día, pasó por un rechazo y su corrección. Quedan 8 timbres. Falta probar así la global, la nota de crédito, la sustitución y el cliente de fuera.

- **`core.InvoiceStamps`** guarda el envío aparte de la factura: `Invoices.Status` sigue en `prepared`, que significa vigente, y las consultas de cuentas, reembolsos e índices no cambian. Sin fila, no se ha mandado.
- **`InvoiceStampingService.BeginAsync`** firma y guarda el archivo antes de mandarlo, con el turno de Facturación de la propiedad. La fecha del archivo va un minuto atrás: un reloj adelantado haría que se rechace.
- **`StampSender`** aparta la factura tres minutos (`Turn`), la manda y guarda la respuesta. Lo llaman la pantalla y `StampWorker`, cada minuto. Sin respuesta, reintenta al minuto y luego a los 2, 5, 15, 30 y 60. Reintentar siempre es seguro: manda el mismo archivo con la misma clave.
- **Lo mandado no se toca:** `StampRows.CheckUntouchedAsync` impide descartar lo mandado, salvo si fue rechazado; cancelar y sustituir, mientras no haya respuesta. La nota de crédito sí se puede, y para timbrarla la original debe estar timbrada.
- **El motivo del rechazo** se explica con `IStampRules.IssueOf`, que devuelve un `StampIssue`: dónde se arregla (`StampPlace`), el texto y, si es del cliente, qué dato. Los códigos están en `MexicoStampIssues`, sacados de la [matriz de errores del SAT](http://omawww.sat.gob.mx/tramitesyservicios/Paginas/documentos/MatrizDeErrores_CFDI_v40_20260325.xls) del 24 de marzo de 2026 y de la [lista de SW](https://developers.sw.com.mx/knowledge-base/listado-de-codigos-de-errores/). Manda el código; sin uno, se busca el campo que nombra el mensaje. `CFDI40145`, el nombre, se comprobó con un rechazo real.
- **Solo se explica lo que puede pasar en hospedaje, restaurante y eventos.** Comercio exterior, a cuenta de terceros, pedimentos, partes y retenciones quedan fuera: enseñan el texto oficial. `StampIssueTests` revisa la matriz completa, así que un código olvidado se nota. Al salir otra matriz, hay que actualizar las dos listas.
- **Los errores del archivo son nuestros** (`StampPlace.Ours`): sumas, decimales o estructura. Se dice así para que nadie le pida datos al cliente sin necesidad.
- **Sin timbres o sin acceso a SW** (`AU…`, `S…`) no es un rechazo aunque llegue con error 400: la factura espera y sale sola.
- **Si el rechazo es por los datos del negocio,** al volver a timbrar se toman los de hoy (`RefreshBusinessAsync`). La factura guarda una copia de los de cuando se preparó y repetiría el error. Por cualquier otro motivo no se tocan.
- **Corregir ahí mismo** sirve para el nombre, el código postal, el régimen y el uso. Sale una factura nueva y la rechazada queda cancelada. No lleva relación con ella, porque nunca existió para el SAT.
- **El sello:** `ISealSource`. `StoredSeals` usa el que cargó el negocio; si no hay, `TestSealFolder` lee los del SAT de `docs/CSD`, únicamente en desarrollo y con un proveedor de pruebas. Sin sello o sin token, la pantalla queda como antes y no ofrece timbrar.
- **Mientras se timbra:** `StampProgress` enseña el paso en que va, animado, desde el clic. A los 12 segundos avisa que está tardando. Con `prefers-reduced-motion` no se mueve lo decorativo.
- **Si algo falla,** el motivo se queda en la tarjeta, además del aviso. Si falló al firmar, no se envió nada y se puede repetir. Si falló ya enviada, pide no hacer otra: se comprueba sola.
- **Un fallo inesperado al enviar, o un timbre ilegible,** cuenta como sin respuesta (`StampSender.AskAsync` y `Attach`): queda en espera y se reintenta con la misma clave, así que no se timbra dos veces.
- **Un rechazo sin campo conocido** abre solo la respuesta completa; antes había que buscarla.
- **El PDF y el XML** de una timbrada salen del archivo guardado (`IStampRules.Read` y `Text`). La adenda se agrega después, fuera de lo firmado.

**Falta:** decidir el respaldo de cinco años.

#### Cancelar lo timbrado

Programado el 1 de enero de 2027. **Comprobado con una cancelación real de prueba** el mismo día: `1551BC01-306D-45A0-98CA-532B92BBEDF1`, motivo 02. El SAT de pruebas contestó 201 con su acuse, quedó «En proceso» y una hora después la confirmó.

- **`core.InvoiceCancellations`** guarda una fila por solicitud, porque un cliente puede decir que no y se vuelve a pedir. La factura sigue en `prepared` (vigente) hasta que el SAT confirma; ahí `CancelSender.ConfirmAsync` la cancela y libera la cuenta.
- **Estados** (`CancelState`): `Held`, espera a que se timbre la que la sustituye; `Sending`, pidiéndose; `Asking`, espera al cliente; `Refused`, no aceptó o venció el plazo; `Failed`, no se recibió; `Kept`, se dejó vigente; `Cancelled`.
- **Un dato mal:** primero se timbra la nueva, con relación 04, y luego se cancela la anterior con motivo 01 y el folio de la nueva. **Con el RFC de otro cliente es al revés:** se cancela con motivo 02 y la nueva espera (`WaitsForCancel`), sin ligarse. La venta que sale de una global espera igual, con motivo 04.
- **`Invoice.IsSuperseded`** marca la que tiene otra en camino. Deja que convivan la vieja y la nueva sin romper los índices únicos por cuenta.
- **`MexicoCancel`** escribe y firma la solicitud a mano en la DLL (`rsa-sha1`, `c14n`, lo que pide el SAT), sin añadir un paquete. `CancelRequestTests` la comprueba con `SignedXml`. La llave no sale de AuraStay.
- **`xmlns:xsd`, `xmlns:xsi` y `FolioSustitucion` van siempre**, este último vacío si no hay sustituta. Sin ellos la firma es válida, pero SW la rechazó con «CA302 - Sello mal formado»; con ellos, como en su ejemplo, la aceptó. Parece que SW rehace el XML antes de comprobarla.
- **Se firma una sola vez** y se guarda: reintentar manda lo mismo. 201 y 202 son recibida; 205, que el SAT aún no la ve, se reintenta; lo dudoso también. Solo un motivo claro la detiene.
- **Se pregunta al SAT, no a SW,** en qué va: su servicio de consulta no lleva token. El rechazo anterior sigue a la vista allí, así que en la segunda solicitud no cuenta hasta que cambie.
- **El plazo de tres días hábiles** (`AnswerBy`) es orientativo: salta fines de semana y los días del artículo 12 del Código Fiscal, pero no los que el SAT declare inhábiles. Manda lo que conteste el SAT.
- **`CancelRows`** son las reglas compartidas; **`InvoiceCancelService`**, lo que llama la pantalla. `StampWorker` sigue las cancelaciones cada minuto. `Attempts` es la marca de concurrencia: si dos envíos coinciden, el que llega tarde no pisa al otro.
- **La nota de crédito timbrada** se cancela con motivo 02 y su reembolso queda otra vez pendiente.
- **Dejarla vigente** descarta la que esperaba su lugar. Si la sustituta ya está timbrada no se ofrece: las dos están vigentes y hay que insistir.
- **Pantalla:** `InvoiceCancelCard` dice en qué va, `InvoiceCorrection` avisa si el cliente tiene que aceptar e `InvoiceTimeline` es el historial de todas las facturas.

**Timbres:** el saldo de pruebas no bajó ni con el rechazo ni al recibir la cancelación (8 antes y después). La contadora del usuario dice que cancelar sí gasta timbre: al confirmarse tampoco bajó: quedan 7 por otra factura timbrada ese día. Falta preguntarle a SW por producción.

**Sin comprobar con SW:** el motivo 01 con folio de sustitución, y si en pruebas se puede simular que el cliente acepta o rechaza.

**D. Después de la primera factura:** cuentas con saldo, complementos de pago y pagos antes de llegar. Obligatorio antes de cobrar anticipos con clientes reales.

**Proveedor para probar: SW sapien.** La cuenta de pruebas se pidió el 1 de enero de 2027 y trae 10 timbres; más, con su ejecutiva. Contratarlo para producción sigue sin decidir. Su servicio *Stamp* recibe el XML ya firmado, así que la llave no sale de AuraStay y cambiar de proveedor cuesta poco. Detecta envíos repetidos por sello o por `customid`, que vale 72 horas, y permite cancelar. Pruebas en `services.test.sw.com.mx`. El acceso da un token de dos horas, o uno sin vencimiento desde su administrador. También acepta la cancelación ya firmada. **Falta preguntarles:** precio y si una cuenta timbra para varios RFC. Facturama tiene pruebas gratis, pero lo leído pide subirles la llave y la contraseña. Finkok no se pudo leer.

Fuentes: [Anexo 29 de 2026](https://www.sat.gob.mx/minisitio/NormatividadRMFyRGCE/documentos2026/rmf/anexos/Anexo_29_RMF2026-09012026.pdf), [Anexo 20 de 2022 (copia de un tercero)](https://www.gncys.com/anexo20/docs/Anexo20_2022.pdf), [Stamp de SW](https://developers.sw.com.mx/knowledge-base/stamp/), [customid](https://developers.sw.com.mx/knowledge-base/stamp-v4-customid/), [cancelación](https://developers.sw.com.mx/knowledge-base/cancellation-of-cfdi/), [cuenta de pruebas](https://developers.sw.com.mx/knowledge-base/usuario-de-prueba/) y [sellos en Facturama](https://facturama.mx/docs/es/catalogos/csds-pruebas).

## Textos

`Resources/InvoicingTexts.resx` es el castellano, que también se usa si falta un idioma; `InvoicingTexts.pt.resx` es el portugués. Los nombres de los regímenes son oficiales y no se traducen. `InvoicingTextsTests` falla si a un idioma le falta un texto.

## Por decidir

- **Proveedor de timbrado (PAC).**
- **Propinas:** no se facturan; quien arme los cargos debe dejarlas fuera. No forman parte de la base del IVA (criterio 30/IVA/N).
- **Antes de timbrar de verdad**, confirmar con el SAT o el proveedor:
  - El uso G02 de la nota de crédito.
  - Los anticipos de un evento cuando el negocio es persona física: la regla 3.2.24 es para personas morales.

## Pruebas

`InvoiceChargesTests` e `InvoiceServiceSqlTests`: cargos, doble clic, dos personas a la vez, descartar, moneda, permisos, eventos según el ajuste, factura global, sustituir, cancelar, nota de crédito y separar una venta. `SatSealTests` recorre los sellos y las e.firmas de prueba que publica el SAT, si están en `docs/CSD`; sin esa carpeta se saltan, como en GitHub Actions. La carpeta lleva llaves y contraseña y git la ignora: no se sube aunque sea de prueba. El nombre del archivo no dice si es sello o e.firma (hay sellos renombrados): lo dice su carpeta. `SealTests` inventa sus certificados. `SignedInvoiceTests` firma cada tipo de factura, comprueba el sello con la llave pública y valida el resultado contra el esquema y los catálogos del SAT, guardados en `tests/AuraStay.Tests/Invoicing/Sat` (bajados el 1 de enero de 2027; `catCFDI.xsd` va comprimido). `SwStampingTests` prueba el envío con respuestas inventadas, sin salir a internet. `InvoiceServiceSqlTests.Stamping` recorre los estados: timbrada, sin respuesta, envío cortado, rechazo corregido y permisos. `InvoiceServiceSqlTests.Cancelling` recorre la cancelación: confirmada, no aceptada y pedida otra vez, dejada vigente, sustitución, RFC de otro cliente, nota de crédito, global y dos envíos a la vez. `CancelRequestTests` cubre la firma, los plazos y las respuestas de SW y del SAT. `A_country_without_rules_is_saved_and_invoices_nothing` y `The_documents_of_an_account_go_together` cubren el país sin reglas y la cuenta en varios documentos. `A_company_is_not_invoiced_without_the_data_it_asks_for` cubre las adendas. `A_started_country_invoices_nothing` y `A_country_with_other_pieces_needs_no_change_in_the_services` usan un país inventado: uno empezado, y uno que separa la cuenta en dos y no tiene sello, global ni adendas. `Every_text_used_by_the_screens_exists` falla si una pantalla pide un texto que no está.

`The_payment_form_follows_the_payments_of_the_account` cubre la forma de pago al preparar, corregir y devolver.

`Upgrading_recovers_the_rate_of_each_tax` sube y deshace la migración `InvoiceLineTaxes` con datos dentro.

`tests/AuraStay.Tests/Invoicing/MexicoInvoicingTests.cs`. El RFC `EKU9003173C9` es el de pruebas del SAT.
