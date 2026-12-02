# Chat interno de Atención al huésped — decisiones

> **Portal móvil actualizado (apartado 52 de la bitácora):** el chat y el
> acceso siguen siendo reales; la presentación usa `GuestLayout` y los
> pedidos del portal se comparten temporalmente con recepción mediante
> `GuestOrderService`/`GuestOrderMemoryStore`. No se registran cargos en Pagos.
> El detalle vigente y los pendientes están al final de este documento.

Rama: `feature/guest-care-chat`. Este documento **no lleva código**: recoge lo
que se decidió antes de escribirlo, para que la implementación no lo vuelva a
discutir. Nace de un borrador del usuario trabajado con Gemini y revisado con
Claude el 1 de diciembre de 2026.

La pantalla ya existe sobre mock (`Features/Services/GuestCare/`, apartado 45
de la bitácora). Lo que falta es el backend y el tiempo real.

---

## 1. Principios

1. **SignalR dentro del mismo ejecutable.** Mismo proceso, puerto y despliegue
   que Blazor y las Minimal APIs. Funciona igual en la nube que en la intranet
   (`http://aura.local`). Sin Node.js ni Socket.IO.
2. **Sin WhatsApp para la operación interna.** No hay riesgo de baneo, ni costo
   por conversación, ni dependencia de internet o de señal celular.
3. **Chat interno con reglas de uso.** Es el canal hotel ↔ huésped durante la
   estancia, y sus reglas piden no compartir datos sensibles: tarjetas,
   contraseñas, identificaciones. **Aun así, el hilo es un dato personal**:
   va ligado a una reserva con nombre y el huésped escribe lo que quiere. Por
   eso el histórico nunca queda en texto plano al alcance de cualquiera.
4. **Una sola base operativa por defecto.** Es la misma decisión del traspaso
   de Local Offline. Una segunda base solo entra si una prueba de carga la
   justifica (sección 4).

---

## 2. Almacenamiento por etapas

| Etapa | Dónde vive | Formato |
|---|---|---|
| Estancia activa (`checked_in`) | SQL Server | Un mensaje por fila, en tiempo real |
| Al check-out + periodo de gracia | SQL Server, tabla de histórico | El hilo completo como JSON comprimido, una fila por estancia |
| Exportación | Disco | Texto o PDF, a petición («Exportar conversación») |
| Retención, pasados N meses | Disco cifrado o R2/S3 | Opcional; después se borra de la base |

- **El paso a histórico es una sola transacción**: se escribe el hilo
  comprimido y se borran las filas sueltas, o no ocurre nada. Nunca queda a
  medias.
- **El histórico se consulta desde la reserva.** Una queja o un objeto perdido
  una semana después se resuelve sin buscar archivos.
- **Se respalda con todo lo demás**, en el mismo respaldo de SQL.
- **El disco no es almacén.** El texto plano solo existe como exportación que
  alguien pidió. La retención a disco va cifrada.
- **Los adjuntos** (fotos) van a `IFileStorageService`, nunca a la base. Son lo
  único que pesa de verdad.
- **Periodo de gracia** configurable (`ArchiveGraceHoursAfterCheckout`, 24 h
  por defecto).
- **Meses de retención:** por definir según la política de privacidad (ley de
  protección de datos personales).

---

## 3. `IChatMessageStore`

- Interfaz desde el primer día. Sirve para probar el código sin base y deja
  la puerta abierta a otro motor **sin tocar Blazor ni SignalR**.
- **Una sola implementación al arrancar: SQL Server**, para todos los tamaños
  de cliente (cabañas, moteles, hoteles y resorts).
- Se descartan en esta etapa LiteDB, que sería una segunda base sin transacción
  común, y el patrón caliente/frío con `.json.gz` como almacén principal.

---

## 4. MongoDB: condicionado a una prueba de carga

**Por qué no entra de inicio.** El volumen de un chat de hotel es bajo:
decenas de mensajes por segundo en el pico de un resort de 500 habitaciones,
contra miles de inserciones por segundo que admite SQL Server en una tabla
donde solo se agregan filas. Además, cada mensaje es una fila nueva y no
bloquea reservas ni pedidos. El cuello de botella del tiempo real es SignalR
(conexiones y reparto), no la base.

**Cómo se decide.**

1. Prueba de carga que simule el pico de un resort grande. Cifra de partida:
   500 huéspedes escribiendo a la vez.
2. Umbral de aceptación: el tiempo de guardar un mensaje y entregarlo al otro
   extremo. Propuesta: **p95 < 200 ms**, a confirmar.
3. Si SQL no lo cumple, se activa la implementación MongoDB **solo para ese
   tamaño de cliente**, con los datos de la prueba como respaldo.

**Condiciones si Mongo entra.**

1. Pedidos, cargos al folio y reservas **siguen en SQL**. El chat solo guarda
   referencias a ellos (ids).
2. **Outbox** para lo que cruza las dos bases. El ejemplo es un pedido que
   nace en el chat: así el mensaje no puede existir sin su pedido, ni el pedido
   sin su mensaje.
3. Las dos implementaciones pasan la misma batería de pruebas de
   `IChatMessageStore`.

---

## 5. Seguridad y aislamiento

- **Acceso del huésped por PIN temporal:**
  - se guarda con hash, nunca en claro;
  - límite de intentos con bloqueo temporal;
  - regenerarlo invalida el anterior al instante;
  - el check-out revoca el acceso.
- **Grupos de SignalR por estancia y por propiedad**, comprobados en el
  servidor al unirse y en cada envío. Nunca se confía en el id que mande el
  cliente.
- **Las notas internas del personal** no salen nunca en la conversación del
  huésped, ni en el histórico que se le exporte.
- **Autor de cada mensaje** tomado de la sesión: el usuario del personal o la
  estancia del huésped.
- **Contra abuso:** límite de mensajes por minuto, tamaño máximo de mensaje y
  de adjunto, y tipos de archivo permitidos.

### Cómo quedó implementado (bitácora, apartados 50 y 51)

- **PIN:** hash de Identity. Cada intento se reserva con un `UPDATE` atómico
  antes de verificar; a los 5 fallos, 15 minutos de bloqueo por estancia.
  Además, 30 intentos por conexión cada 15 minutos, sumando todas las
  unidades. El PIN caduca con el check-out o a la hora de salida, lo que
  llegue antes.
- **Mensajes:** 1000 caracteres; 10 por minuto y 60 por hora por estancia;
  un envío a la vez por conversación, así que el límite no se salta en
  paralelo.
- **Basura** (`ChatContentFilter`, heurísticas locales sin internet): se
  rechazan vacíos, sin contenido, tecleo al azar, repetitivos, más de un
  enlace y repetidos en 10 minutos. Tres seguidos dan 5 minutos de pausa.
  Ante la duda, pasa.
- **Cifrado:**
  - el token del portal y la cookie del personal van con Data Protection;
  - las claves persisten en `DataProtection:KeysPath`, cifradas con DPAPI en
    Windows;
  - los mensajes no se cifran con esas claves, para no perder el historial si
    se pierden;
  - el cifrado en reposo de la base es de SQL Server (TDE);
  - en tránsito hace falta HTTPS en la LAN, que sigue pendiente.
- **Errores:** el detalle de las excepciones solo se muestra en desarrollo,
  porque el hub admite circuitos anónimos.
- **Aún sin adjuntos:** cuando lleguen, tamaño máximo y lista de tipos
  permitidos.

---

## 6. Entrega fiable

- **Primero se guarda y después se envía** por SignalR. Si el envío falla, el
  mensaje no se pierde.
- **Al reconectar**, el cliente pide lo que se perdió desde el último mensaje
  que vio.
- **Idempotencia:** el cliente genera el id de cada mensaje, y un reintento no
  lo duplica.
- **Leídos**, por conversación y por lado (huésped o personal).

---

## 7. Despliegue y escalado

- **Un solo servidor** (Mini-PC o una instancia en la nube): SignalR tal cual.
- **Varias instancias en la nube:** hace falta un *backplane* (Redis o Azure
  SignalR). Es la pieza que escala el tiempo real, no la base.
- **Red local sin HTTPS:** en `http://aura.local` el celular del huésped no
  permite notificaciones push ni instalar el portal como app. Decidir si habrá
  certificado local.

---

## 8. Avisos al personal

Un mensaje nuevo tiene que verse aunque nadie esté en la pantalla del chat:
contador en la barra superior del panel y aviso sonoro opcional. Reutilizar la
campana de notificaciones existente en vez de crear otra.

---

## 9. Pendiente de decidir

- [x] El portal del huésped es Blazor, en el mismo proyecto: `/guest/{unidad}`
      (bitácora, apartado 50).
- [ ] Umbral final de la prueba de carga (propuesta: p95 < 200 ms con 500
      huéspedes simultáneos).
- [ ] Meses de retención del histórico y destino (disco cifrado o R2/S3).
- [ ] Certificado HTTPS en la red local.
- [ ] Texto definitivo de las reglas de uso. Hoy el portal avisa de no
      compartir tarjetas, contraseñas ni documentos de identidad.
- [ ] Cómo se registra el cargo al folio de un pedido que nace en el chat: no
      es un pago ni debe duplicar los extras de la reserva (ver el traspaso).

---

## 10. Portal móvil y pedidos temporales — entrega de Codex

`GuestPortal.razor` y su código separado conservan acceso, mensajes SQL y
suscripción de Claude. Se agrega `GuestLayout`, tres estados por vigencia
real, dos pestañas, autoscroll, rechazos inline, directorio informativo y
confirmación de servicios. El JS solo opera el DOM y observa la reconexión
nativa de Blazor; no transporta chat ni comprueba identidad.

`GuestPortalService.HasActiveStayAsync` resuelve si se ofrece el PIN;
`GetStayAsync` obtiene la reserva para pedidos, tras validar el token.
`BookingService` emite invalidación tras abandonar `checked_in`; la hora
de salida y la reconexión también revalidan la sesión.

Los pedidos nuevos del portal usan `GuestOrderService` y
`GuestOrderMemoryStore`, compartidos con el panel e identificados por la
propiedad y el `BookingId` reales. Los comandos son idempotentes; precios
y entrega se validan en servidor. Cada avance de recepción se publica por
el repartidor existente y actualiza la tarjeta del huésped. No son mensajes
SQL inventados: el hilo intercala tarjetas temporales con mensajes reales.
La entrega no crea cargos ni pagos; el importe sigue pendiente de confirmar
al folio. La persistencia y el asiento correspondiente siguen por decidir.

Pruebas y límites en `aurastayprogress.md`, apartado 52, y en la sección
«Portal móvil: entrega de Codex» de `frontendhandoff.md`. Extensiones iniciales
configurables y retención del almacén de pedidos quedan pendientes. El
archivado de mensajes y sus reglas de privacidad permanecen en backend.
