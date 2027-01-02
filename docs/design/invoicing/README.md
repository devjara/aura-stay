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

### Impuestos en Facturación

Propuesta del 31 de diciembre de 2026, pendiente de aprobación. El usuario pidió juntar lo de impuestos en un solo lugar y que se respete lo que dicta Hacienda.

- `ImpuestosCiudad.dc.html`: la pestaña, con la tasa del estado ya puesta y su ley.
- `ImpuestosFrontera.dc.html`: IVA de 8 % con el aviso del SAT, y un estado cuya tasa no está confirmada.
- `ImpuestosRestaurante.dc.html`: un negocio sin hospedaje; desaparecen el impuesto de hospedaje y las plataformas.
- `ImpuestosPropiedad.dc.html`: el renglón que queda en Propiedad, sin campos.
- `ImpuestosCelular.dc.html`: la pestaña en el celular.

Segunda versión, del mismo día, con lo que preguntó el usuario: qué vende el negocio, alimentos incluidos en el precio de la noche, anticipo por porcentaje y reservas de plataformas. Por plataforma bastan dos datos: cómo se cobra, que ya dice quién factura, y quién paga el impuesto de hospedaje.

Tercera versión: el usuario pidió los logos de las plataformas y tarjetas más atractivas, menos burocráticas. Una tarjeta por plataforma. Los logos de Airbnb, Booking y Expedia salen de Simple Icons y son marcas de sus dueños.

Cuarta versión: al usuario le gustaron las tarjetas de plataformas y pidió quitar las ilustraciones del resto, porque los impuestos se toman con seriedad. Quedan iconos de línea, tasas en grande y botones.

Si los alimentos quedan fuera del impuesto de hospedaje depende de la ley de cada estado. El impuesto de las bebidas alcohólicas (IEPS) está sin revisar y no sale en la maqueta. La tasa de la Ciudad de México es un ejemplo sacado de fuentes secundarias. Antes de programar hay que cotejar cada estado con su ley de 2027.

### Cambios de la solicitud

Cambios que pidió el usuario el mismo día: el enlace (`Cliente`, `ClienteListo` y `ClienteVencido`) usa **la misma vista que el portal**, sin PIN y sin nombre ni correo escritos; y al cliente **ya no se le pregunta para qué usará la factura**. El uso depende del régimen: AuraStay pone G03 si lo admite y S01 si no, y recepción puede cambiarlo.

### Estados al timbrar

Carpeta `stamping`, aprobada y programada el 1 de enero de 2027: https://claude.ai/artifact/CuK1qKkv9A99wTyFYC6aYV. Datos de ejemplo.

- `Main.dc.html`: lista para timbrar; el botón pasa por «Timbrando» hasta «Timbrada».
- `Timbrada.dc.html`: folio fiscal, QR y archivos. Ya no se edita: se cancela o se sustituye.
- `Rechazada.dc.html` y `Celular.dc.html`: el motivo en palabras claras y el dato por corregir ahí mismo.
- `Espera.dc.html`: el proveedor no responde; se reintenta sola.

«Preparada» pasa de verde a azul, porque el verde queda para la timbrada. El usuario pidió homologar las tarjetas: usan `KpiCard`. Desvío: «Cancelar o sustituir» se llama «Corregir» y solo deja registrar un reembolso, hasta que se pueda cancelar con el proveedor.

### Cancelar una factura timbrada

Carpeta `cancel`, aprobada y programada el 1 de enero de 2027: https://claude.ai/artifact/KXPv6JeggohWLczg4MUFsF. Datos de ejemplo.

- `Main.dc.html` y `Celular.dc.html`: qué pasó, qué va a pasar y si el cliente tiene que aceptar.
- `Esperando.dc.html` y `CelularEspera.dc.html`: la cancelación pedida; la factura sigue vigente.
- `NoAcepto.dc.html`: el cliente la rechazó.
- `Cancelada.dc.html`: confirmada por el SAT, con su acuse.
- `NotaViva.dc.html`: tiene una nota de crédito viva y no se puede cancelar todavía.

La cancelación gustó; el usuario pidió mejorar el **Historial** y ahora es una línea de tiempo, de la familia de `StaffTimeline`: un icono con color por tipo de paso, quién y cuándo, el paso actual con un anillo y, si se espera algo, el siguiente en línea punteada con su fecha límite. Guarda todos los pasos, también los rechazos y las segundas solicitudes.
