# Portal del huésped

Maqueta del 30 de diciembre de 2026. **Aprobada el mismo día** con un solo cambio, ya incluido: el fondo de la conversación con dibujos, al estilo de WhatsApp. Los nombres, precios y teléfonos son de ejemplo. También está en [claude.ai](https://claude.ai/artifact/4Yp2BhuT3WaAhoHtz7tPdD).

- `Entrada.dc.html`: la cabaña y el PIN.
- `Main.dc.html`: Inicio, con la salida, el pedido en curso, el Wi-Fi, qué pedir, la carta y los teléfonos.
- `Pedir.dc.html` y `Pedido.dc.html`: elegir y confirmar.
- `Chat.dc.html`: Recepción.
- `MesaInicio`, `Mesa`, `MesaLista` y `MesaCambiar`: reservar mesa. **Aprobada el 30 de diciembre de 2026** con un cambio: las horas llenas no se enseñan, en lugar de salir apagadas.

Las dos imágenes se cargan de claude.ai; en el proyecto son `images/cabins/cabin-porch.webp` e `images/aurastay/hospitality-chat-pattern.svg`.

## Diferencias con la maqueta

- Al llegar a 8 personas sale «¿Son más de 8? Pregunta a recepción», que abre la conversación con el mensaje empezado.
- «¿Qué necesitas?» sustituye a «Pide a tu cabaña»: también hay suites, y no todo se lleva a la unidad.
- Las categorías son las del negocio, con su color de Categorías. Sus nombres pueden ser largos, así que en Pedir se deslizan de lado.
- Los mensajes rápidos también se deslizan: el negocio puede poner varios y no deben tapar la conversación.
- Si el negocio subió su propia foto en Apariencia, la entrada la usa en lugar de la cabaña.
