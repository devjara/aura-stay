# Facturación (en modo de prueba)

Sección propia del menú, entre Restaurante y Configuración. Por ahora, solo con las reglas de México; los demás países se preparan cuando un cliente los contrata.

## Rutas y acceso

| Ruta | Página | Permiso |
|---|---|---|
| `/invoicing/invoices` | [Facturas](../../src/AuraStay.Web/Features/Invoicing/Invoices/Invoices.razor) | Pagos |
| `/invoice-data/{Token}` | [Datos del cliente](../../src/AuraStay.Web/Features/Invoicing/Requests/InvoiceDataPage.razor) | Sin sesión, con enlace |
| `/invoicing/settings` | [Datos de facturación](../../src/AuraStay.Web/Features/Invoicing/Settings/InvoicingSettings.razor) | Propiedad |

Ver pide consultar ese módulo; preparar, corregir o guardar, editarlo.

## Facturas

Reúne las cuentas cerradas y pagadas de los últimos 90 días. Se elige dónde vive el cliente, se revisa la vista previa y se prepara la factura; también se puede descartar. Los eventos privados salen según lo que el negocio eligió en Datos de facturación.

- **Factura global:** junta las ventas de un día, una semana o un mes a nombre de «Público en general». Se quitan las de quien vaya a pedir la suya.
- **Cliente sin RFC:** su factura sale a su nombre, con el RFC genérico.
- **Corregir:** se elige qué pasó (un dato mal, repetida, la venta no se hizo, un cliente de la global pidió la suya o se devolvió dinero) y la pantalla dice lo que va a pasar antes de hacerlo.

- **Cómo se pagó:** sale de los cobros registrados. Si fue con tarjeta, se pregunta si era de crédito o de débito.
- **Pedir los datos al cliente:** se le manda un enlace por WhatsApp o correo, o los llena en el portal del huésped. El formulario de facturar sale lleno.
- **Ver y descargar:** cada factura se abre en PDF y XML y se descarga. Van marcados como prueba.
- **Plataformas:** no se ofrece facturar una reserva cuando la plataforma es quien factura al huésped.

Todavía no se manda nada al SAT ni la factura al cliente.

## Datos de facturación

- **País del hotel:** decide las reglas. Si todavía no están hechas, se guarda el país y la pantalla lo avisa.
- **Negocio:** RFC, razón social, régimen y código postal.
- **Reglas:** cómo se facturan los eventos (todo al final, cada pago o nunca) y cada cuánto se junta la factura global.
- **Datos extra por cliente:** pestaña para las empresas que piden datos suyos, como la orden de compra (adendas). Al facturarles, no se puede preparar sin ellos. Al lado se ve cómo saldría su factura en PDF y en XML, con un ejemplo de PDF personalizado y un botón para pedirnos el suyo.
- **Sello digital:** se comprueba y se olvida; no se guardan los archivos ni la contraseña.

- **Impuestos:** pestaña con qué vende el negocio, el IVA, el impuesto de hospedaje con su ley y artículo, y las plataformas donde vende. En Hospedaje › Propiedad solo queda un enlace.

## Referencias de implementación

Las decisiones técnicas están en [`technical/modules/invoicing.md`](../technical/modules/invoicing.md). Para agregar un país: [`invoicing-new-country.md`](../technical/modules/invoicing-new-country.md).
