# AuraStay — Infraestructura y decisiones técnicas

**Última actualización:** 28 de diciembre de 2026.

Qué va aquí y qué no:

| Documento | Para qué |
|---|---|
| **Este** | Servidores, contenedores, capacidad, protección del servicio: qué se decidió, por qué y qué falta |
| [`aurastayprogress.md`](aurastayprogress.md) | Bitácora: qué se hizo en cada sesión |
| [`docs/docker.md`](docs/docker.md) | Guía de uso: comandos e instalación paso a paso |
| [`docs/cicd.md`](docs/cicd.md) | GitHub Actions, versiones y despliegue a DEV y UAT |

Cada tema dice su estado: **Decidido**, **Hecho**, **Sin probar** o **Por decidir**. Aquí no se escriben contraseñas, claves ni direcciones IP reales.

## 1. Un contenedor por cliente

**Decidido y escrito. Sin probar en conjunto** (apartado 184 de la bitácora).

- **Una sola base de código y una sola imagen.** Con una copia por cliente, cada error habría que arreglarlo tantas veces como clientes.
- **Lo que cambia entre clientes es configuración:** marca, textos, módulos encendidos, dominio, versión y recursos.
- **Un solo SQL Server** con una base y un usuario por cliente. SQL Server pide unos 2 GB; uno por cliente multiplicaría ese gasto.
- **Un solo proceso por cliente.** El chat reparte los mensajes en memoria: dos contenedores del mismo cliente no se verían entre sí.

**Aislamiento y dominios** (27 de diciembre de 2026):

- **Un tenant es un contenedor, una base y un subdominio.** Varias propiedades en una instalación, solo si son del mismo dueño.
- **Recomendado:** `<cliente>.stay.auralaps.com`, con un registro comodín `*.stay`. El demo, `demo.stay.auralaps.com`; n8n, `n8n.auralaps.com`. Un cliente puede usar después su propio dominio.
- Los certificados se publican en registros abiertos: el subdominio no debe llevar nada que haya que ocultar.

Falta para que «personalizado» sea completo: sacar a configuración los textos fijos, como «Tus cabañas» del panel.

## 2. Máquinas

| Máquina | Uso | Estado |
|---|---|---|
| Equipo de desarrollo | Programar. DEV y UAT corren aquí como servicios de Windows | En uso |
| Computadora vieja: 8 GB de RAM, 1 TB de disco, 4 núcleos por confirmar | Pruebas nuestras | Vacía. Falta instalar Ubuntu Server 24.04 |
| Hetzner | Demos por internet y clientes reales | Falta saber el modelo |

- **Ningún cliente que pague va en la computadora vieja:** un corte de luz o de internet lo dejaría sin recepción.
- **Procesador Intel o AMD de 64 bits.** SQL Server no corre en ARM, así que los planes CAX de Hetzner no sirven.
- **Ubicación:** para clientes en México, mejor Estados Unidos que Europa. En Blazor Server cada clic viaja al servidor.

## 3. Capacidad

**Estimada, no medida.** Se corrige con la primera prueba real.

| Memoria del servidor | Clientes de 512 MB |
|---|---|
| 4 GB | 1 o 2 |
| 8 GB | Hasta 6 |
| 16 GB | Cerca de 20 por memoria; la CPU o SQL Server pueden pedir más antes |

- Lo primero que se agota es la memoria. Las fotos van a Cloudinary y no ocupan disco.
- SQL Server Express admite 50 GB por base y unos 1,4 GB de memoria para datos, compartidos entre todos.
- **Crecer en Hetzner Cloud:** *Rescale* de CPU y RAM sin ampliar el disco, para poder volver a bajar. El disco, con un *Volume*. Ninguno de los dos se puede reducir después. Confirmar en su panel.
- Pasada cierta cantidad, un segundo servidor es mejor que uno enorme: si uno falla, no caen todos.

## 4. Respaldos

**Escrito. Sin probar contra SQL Server.**

- Uno cada noche por cliente, conservados 14 días. Si alguno falla, no se borra ninguno anterior.
- `update` respalda antes de migrar.
- **Por decidir:** dónde se guarda la copia fuera del servidor. Sin ella, perder la máquina es perder los datos. Hace falta antes del primer cliente real.
- **Pendiente:** ensayar una restauración completa.

## 5. Si un cliente no paga

**Decidido en su versión sencilla. Falta el aviso en el panel.**

- Un aviso con los días que quedan para pagar.
- Un interruptor nuestro, a mano: `aurastay.sh stop <cliente>` y `start`. Sin etapas automáticas.
- Nunca se borran ni se retienen los datos.
- Va escrito en el contrato; conviene que lo revise un abogado.

## 6. Reserva directa y automatizaciones

**Propuesto, sin empezar.** El objetivo comercial es que el huésped que llegó por Airbnb, Booking o Expedia vuelva a reservar directo.

1. Página de reserva con disponibilidad real.
2. Pago en línea.
3. Cupón para volver, aviso de reserva sin terminar y ofertas para noches vacías. Antes, revisar las reglas de cada plataforma sobre contactar a sus huéspedes.
4. Reporte de lo ahorrado en comisiones.

## 7. n8n

**Conexión probada con el n8n real el 28 de diciembre de 2026: un `ping` firmado desde DEV respondió 200. Falta ver el primer resumen del día.**

- **AuraStay decide y n8n entrega.** Precios, permisos y límites viven en AuraStay. Si n8n se cae, el hotel sigue trabajando.
- **Un solo n8n nuestro, sin acceso para los clientes.** Su licencia prohíbe revenderlo o cobrar por entrar en él. Falta confirmar nuestro caso con ellos.
- **Flujos:** siete creados. Publicados «Avisos», «Tu negocio en un mensaje» y «Noches vacías»; los otros cuatro, sin publicar. Los correos, apagados en todos (apartado 196 de la bitácora).
- **Hace falta para ofrecer algo a un huésped:** guardar si aceptó recibir ofertas. Hoy no existe ese dato.

## 8. Correo

- **Hoy, en DEV:** buzón de pruebas con Mailpit en Docker, con un tope de 96 MB. Guarda los correos y no se los entrega a nadie.
- **Con el primer cliente real:** Resend. Basta poner su clave; el buzón deja de usarse solo.
- **n8n no usa este buzón:** está en internet y no alcanza el equipo de desarrollo. Sus correos siguen apagados.

## 9. Pendientes, en orden

**Van al final, por decisión del usuario (28 de diciembre de 2026):** primero, los pendientes de producto del apartado 194 de la bitácora.

1. Crear los registros DNS e instalar el demo en Hetzner.
2. Instalar Ubuntu Server en la computadora vieja y confirmar su procesador.
3. Primera prueba completa: levantar, entrar, reservar, respaldar, restaurar y actualizar. Medir el consumo.
4. Aviso de días para pagar y página de «servicio en pausa».
5. Datos de ejemplo para el demo de cabañas.
6. Confirmar el modelo de Hetzner y llevar ahí el demo, con dominio.
7. Copia de los respaldos fuera del servidor.
8. Publicar la imagen desde GitHub Actions, para no pasarla a mano.
9. **Antes de cargar el sello de un hotel real en Linux:** cifrar las claves de Data Protection (certificado o volumen cifrado) y conservarlas entre actualizaciones. Su copia va separada de la copia de la base: juntas abren el sello.
