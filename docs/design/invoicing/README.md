# Facturación

Maqueta aprobada el 30 de diciembre de 2026. Es la base de las pantallas; los datos son de ejemplo.

- `Main.dc.html`: pestaña «Facturas» en Pagos y cortes.
- `Emitir.dc.html`: facturar una cuenta, según dónde vive el cliente.
- `Configuracion.dc.html`: pestaña «Facturación» en Propiedad.
- `Celular.dc.html`: hotel en Brasil, pago con Pix y nota.
- `Fuera.dc.html`: hotel en México con un huésped de Brasil o Argentina.

Desde el 30 de diciembre de 2026 Facturación es una sección propia del menú; las maquetas todavía la muestran como pestaña de Pagos y cortes y de Propiedad.

El primer país es México. Las demás pantallas y países son diseño, no están programados. Las tasas son de ejemplo y las confirma un contador de cada país.

Aprobadas y programadas en modo de prueba el 30 de diciembre de 2026: `Sellos.dc.html` (sellos y timbres), `Global.dc.html` (factura global) y `Corregir.dc.html` (cancelar, sustituir o nota de crédito).

`Adendas.dc.html` (datos extra que pide una empresa) se aprobó y programó el 30 de diciembre de 2026, como pestaña de Datos de facturación.

## Pago y datos del cliente

Carpeta `payment`, aprobada el 31 de diciembre de 2026. Los datos son de ejemplo.

- `Main.dc.html`, `Pedir.dc.html`, `Cobrar.dc.html` y `Regla.dc.html`: **la misma pestaña «Facturas»** en cuatro momentos. Lista a la izquierda, cuenta en el centro y factura a la derecha. El usuario pidió juntarlas para no dejar espacio muerto; la altura la marca la cuenta y la lista se desliza por dentro.
- `Cliente.dc.html`, `ClienteListo.dc.html` y `ClienteVencido.dc.html`: lo que ve el cliente en su celular.

- `VerPanel.dc.html`, `VerModal.dc.html` y `VerCelular.dc.html`: ver y preparar facturas sin salir de la lista. **Aprobada la A** el 31 de diciembre de 2026: panel a la derecha, que en el celular sube desde abajo. La B, una ventana al centro, quedó descartada.

Aprobado también: se factura desde el primer pago, y el enlace vence al facturar o al terminar el mes de la salida.

### El cliente pide su factura

Aprobada por el usuario el 31 de diciembre de 2026. Datos de ejemplo.

- `FacturaInicio.dc.html`: «Necesito factura» en el Inicio del portal del huésped.
- `FacturaConocido.dc.html`: a quien ya tiene factura se le ofrecen los mismos datos, con el RFC tapado salvo el final.
- `FacturaDatos.dc.html` y `FacturaListo.dc.html`: el formulario, con el nombre y el correo de la reserva, y la confirmación.
- `SolicitudRecibida.dc.html` y `SolicitudPedir.dc.html`: lo que ve recepción en Facturas, incluido quien sigue hospedado, y cómo pide los datos con un enlace.

### Datos extra con vista previa

Aprobada por el usuario el 31 de diciembre de 2026: `ExtraPdf.dc.html`, `ExtraXml.dc.html` (estilo consola, con la adenda aparte), `ExtraGrande.dc.html` y `ExtraCelular.dc.html`. El ejemplo de PDF personalizado y su botón los pidió después y no están en la maqueta. En el celular quedaron dos botones, «Datos» y «Vista previa», en vez de tres.

### Cambios de la solicitud

Cambios que pidió el usuario el mismo día: el enlace (`Cliente`, `ClienteListo` y `ClienteVencido`) usa **la misma vista que el portal**, sin PIN y sin nombre ni correo escritos; y al cliente **ya no se le pregunta para qué usará la factura**. El uso depende del régimen: AuraStay pone G03 si lo admite y S01 si no, y recepción puede cambiarlo.
