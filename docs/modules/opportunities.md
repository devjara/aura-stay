# Oportunidades

Dice al dueño dónde puede ganar más y con qué precio. Nada cambia hasta que lo aprueba.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/opportunities` | [Opportunities.razor](../../src/AuraStay.Web/Features/Hospitality/Opportunities/Opportunities.razor) |

`ViewPricing` para verla y permiso de editar Tarifas para decidir.

## De dónde sale cada idea

| Tipo | Cuándo | Propuesta |
|---|---|---|
| Noche vacía | Libre en los próximos 8 días | 10 % menos; 20 % si empieza en 2 días o menos y son hasta 3 noches |
| Feria o festivo | Libre en los próximos 120 días | 25 % más con demanda alta; 10 % con media |
| Precio del mercado | Fin de semana de los próximos 30 días, medio lleno o más | El precio típico de la zona, si es al menos 5 % mayor |

- Ninguna idea sale del precio mínimo y máximo de la unidad. Sin ellos no se propone nada.
- Una fecha fuerte no se rebaja, salvo que falten 2 días o menos.
- Aprobar crea una regla de tarifa con prioridad 10. Deshacer la quita. Las reservas ya hechas conservan su precio.
- Los festivos son los de México y salen si la propiedad cobra en pesos. Ferias, conciertos y otros eventos se anotan a mano con «Anotar una fecha».
- El precio típico pide tres competidores con precio de los últimos 30 días.
- Con la clave del proveedor, los competidores se buscan por ubicación, y por nombre o tipo si se quiere. La ubicación es obligatoria y se recuerda. Su precio se lee solo cada 3 días. Sin ella, o si un alojamiento no publica precio, se escribe a mano.
- El precio que se lee es el de en medio de los viernes y sábados de los próximos 30 días, sin impuestos.
- «Ganado» suma las reservas que entraron este mes sobre noches aprobadas antes.

## Casos de uso

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Poner precio mínimo y máximo | Aparecen ideas para las noches libres |
| 2 | Aprobar una idea | La cotización de esas noches usa el precio nuevo |
| 3 | Deshacer | Vuelve el precio de antes y la idea reaparece |
| 4 | Aprobar una noche que se acaba de vender | No se aprueba y se avisa |
| 5 | Anotar una fecha | Salen ideas de subir precio en esas fechas |
| 6 | Buscar un competidor y elegirlo | Se agrega con su precio y desde ahí se actualiza solo |
