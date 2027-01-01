# Propiedad y configuración

Mantener los datos del alojamiento y sus políticas de moneda, impuesto, anticipo, horarios, contacto y descuento por estancia larga.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/properties` | [src/AuraStay.Web/Features/Hospitality/Properties/Properties.razor](../../src/AuraStay.Web/Features/Hospitality/Properties/Properties.razor) |

`ViewProperties`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.Properties; PropertyService expone los ajustes de la propiedad de la sesión.

Edición general requiere Propiedad · editar; el descuento requiere también Tarifas · editar. No sustituye un alta de múltiples propiedades desde esta pantalla.

La tarjeta «Vista previa en vivo» reacciona mientras se escribe y distingue
ajustes guardados de cambios pendientes. Incluye una miniatura web con cuatro
atmósferas de plantilla, dirección copiable y burbuja WhatsApp; no publica un sitio.
La línea de 24 horas muestra salida, entrada y limpieza, con advertencia si la
ventana es inferior a dos horas o no existe.

El bloque «Código de reserva» de Identidad fija cómo se numeran las reservas
nuevas: de 2 a 5 letras o números, con año (`CAB-2026-0001`, vuelve a empezar
cada año) o sin él (`CAB-0001`). «Generar» saca las letras del nombre. La vista
previa enseña el siguiente código. Las reservas existentes conservan el suyo, y
no se admiten las letras que ya usa el sistema: EQ, OP, SRV, CHK, CNT y TAG.

El bloque «Sitio web» dice quién hace la web del negocio:

- **La hace AuraStay:** se elige la plantilla y el equipo edita en el CMS. Hace
  falta que SuperAdmin la tenga activa en [Módulos contratados](contracted-modules.md);
  si no, la pantalla lo avisa.
- **Tengo mi propia web:** se apaga el CMS y no se piden plantilla ni miniatura.
  Lo demás sigue igual: Agenda, portal del huésped, carta con QR, reservas y pagos.
  No borra páginas ni imágenes, y se puede volver atrás.

Las reservas de una web ajena no llegan solas: se registran a mano o por iCal.
«Identificador en enlaces» se conserva porque lo usa el portal del huésped.

El simulador compara tres noches con el mínimo configurado de estancia larga,
a una tarifa de ejemplo de 2,000 por noche. Usa el motor real de reservas para
descuento e impuesto sobre hospedaje neto, y muestra anticipo y saldo restante.
Si tres noches cumplen el mínimo configurado, también reciben el descuento.
Adapta el formato a MXN, USD o EUR sin convertir importes. No guarda cotizaciones.
El pie desplegable explica qué cambia para reservas nuevas y existentes.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Editar datos del alojamiento | Los valores válidos se guardan y recargan desde SQL. |
| 2 | Modificar horarios de entrada y salida | Se conserva la política de la casa y se distingue de un horario pactado en una reserva. |
| 3 | Cambiar descuento de estancia larga | Se requiere además permiso de edición de Tarifas, por afectar el precio. |
| 4 | Habilitar contacto WhatsApp | Solo un número utilizable produce el enlace correspondiente. |
| 5 | Cambiar las letras del código de reserva | La siguiente reserva sale con el código de la vista previa; las anteriores no cambian. |
| 6 | Elegir «Tengo mi propia web» y luego «La hace AuraStay» | El CMS sale del menú y vuelve al recargar, con su contenido. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Cambiar políticas de ejemplo y contrastar su efecto en la cotización; restaurarlas después. |
| UAT | Configurar las políticas reales del negocio antes de crear las reservas de aceptación. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Properties/PropertySettingsTests.cs](../../tests/AuraStay.Tests/Properties/PropertySettingsTests.cs)
- [tests/AuraStay.Tests/Bookings/StayTimeTests.cs](../../tests/AuraStay.Tests/Bookings/StayTimeTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Impuesto de hospedaje

Cada negocio decide: no se cobra, va incluido en el precio o se suma, con el porcentaje que toque. Se cambia en [Facturación](invoicing.md) › Datos › Impuestos, junto con el IVA; en Propiedad queda un renglón con enlace.

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Properties](../../src/AuraStay.Web/Features/Hospitality/Properties)
- [src/AuraStay.Web/Features/Hospitality/Properties/Services/PropertyService.cs](../../src/AuraStay.Web/Features/Hospitality/Properties/Services/PropertyService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/properties.md)

[Volver al índice](README.md)
