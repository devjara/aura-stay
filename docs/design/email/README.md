# Correo del alojamiento · propuesta visual

> **Diseño vigente de los correos · 28 de diciembre de 2026:** «Postal», elegido entre [tres propuestas](https://claude.ai/artifact/HzUM6qfg91c2YgwnfV198J). Lo de abajo es anterior; del 26 de diciembre solo sigue vigente la disposición del panel.

> **Diseño anterior · Codex · 26 de diciembre de 2026:** [Correos al huésped, propuesta aprobada](guest-emails-proposal.html). Aprobada tras conservar las fuentes actuales y reemplazar las fotografías del demo por el [placeholder neutro generado](assets/email-placeholder.jpg). Aplicada a `GuestEmailsPanel` y `GuestEmailTemplate`: misma distribución, marcos de computadora/teléfono, tipografía existente, fechas y mensaje propio más claros. La aplicación respeta la portada propia de Apariencia; el placeholder es el respaldo. La maqueta es independiente, contiene datos de ejemplo y no envía mensajes.

> **26 de diciembre de 2026:** los correos al huésped ya están programados con otra maqueta aprobada, [«Correos al huésped»](https://claude.ai/artifact/64Xs37prwjuMviR3SFPUUR). Lo que hacen está en [notifications.md](../../technical/modules/notifications.md). El **historial** también está hecho, a partir de esta propuesta.

Abrir [email-preview.html](email-preview.html) para revisar confirmación, recordatorio e historial. Es una propuesta independiente, con datos de ejemplo, filtros locales, teclado y variantes clara/oscura. No envía correos ni consulta la base. No se publican estos datos de ejemplo en el panel.

La configuración real de remitente y dominio vive en Configuración › Avisos, pestaña «Correo del alojamiento» (`/configuration/notifications`), conectada al contrato existente `PropertyEmailService`. Permite nombre del remitente, respuesta, dirección con dominio propio, alta/comprobación del dominio y retirada con confirmación. El estado de envío procede de `SendsForReal`; sin proveedor configurado se puede preparar el remitente, pero no conectar ni comprobar dominios. Usa consulta/edición de Notificaciones.

## Datos que debe entregar el backend para continuar

- **Confirmación:** destinatario y nombre del huésped, marca de la propiedad, folio, estado confirmado, unidad, ocupación, fechas locales y enlace seguro al portal. Definir el evento de confirmación y evitar duplicados al editar. La propuesta omite importes que podrían cambiar después del envío.
- **Recordatorio:** los mismos datos, indicaciones de llegada configuradas y política del momento de envío por propiedad. Excluir canceladas, considerar la zona horaria y evitar recordatorios repetidos. La propuesta no fija un plazo que el usuario todavía no ha decidido.
- **Historial:** consulta paginada y filtrada por propiedad, con destinatario, asunto/tipo, referencia de reserva cuando exista, fecha y estado real del proveedor, más el motivo de fallo apto para mostrar. Distinguir enviado, entregado, en cola y rebotado. No exponer cuerpos con enlaces de acceso ni credenciales. La propuesta no ofrece reenvíos.

Los diseños no sustituyen las plantillas actuales de invitación, recuperación o avisos al equipo. La activación de Resend y DNS sigue la [lista de configuración existente](../../setup/email-resend-checklist.md). No se crearon dominios ni se enviaron correos durante la revisión de frontend.
