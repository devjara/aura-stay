# Guía para crear variantes de las ilustraciones de AuraStay

Esta guía permite pedir más ilustraciones de la misma familia que las puertas de Reservas y las mesas de Restaurante. Son imágenes generadas e integradas en el rediseño del 11 de diciembre de 2026. Los textos siguientes son plantillas reutilizables; no son una transcripción de los prompts originales.

## Referencias que deben acompañar cada encargo

Usar una imagen existente de la familia como referencia visual, además de este documento. Al pedir una variante, conservar cámara, materiales, iluminación, proporciones y encuadre de esa referencia. Cambiar solamente lo indicado en el encargo.

- Puertas: [`src/AuraStay.Web/wwwroot/assets/images/rooms/`](../../src/AuraStay.Web/wwwroot/assets/images/rooms/).
- Mesas: [`src/AuraStay.Web/wwwroot/assets/images/restaurant/`](../../src/AuraStay.Web/wwwroot/assets/images/restaurant/).

## Dirección visual común

Ilustración de objeto en 3D con materiales realistas, aspecto cálido y artesanal, silueta limpia y detalle suficiente para una ficha grande. Madera clara, fibras naturales, tonos crema, cerámica marfil y vegetación verde. Iluminación de estudio suave, sombras de contacto discretas, sin contornos negros ni colores excesivamente saturados.

Un solo objeto o conjunto aislado y completo, sin habitación de fondo ni escena de restaurante. Fondo realmente transparente, con canal alfa; no dibujar un tablero de cuadros para simularlo. Evitar halos blancos y sombras rectangulares. El objeto debe seguir leyendo bien sobre blanco, crema y el fondo oscuro de AuraStay.

No incorporar nombres, números de habitación o mesa, letras, logotipos, etiquetas, estados, botones ni marcos de tarjeta. Esa información se dibuja en la interfaz y procede de los datos reales. La ilustración no debe sugerir que una reserva ocupa una mesa física asignada.

## Familia de puertas

Vista frontal, puerta completa y vertical, sin perspectiva lateral marcada. Referencia principal: `door-free.webp`. Puerta crema de paneles, marco fino de tono salvia, arco de piedra clara, manija de latón, lector discreto a la derecha, enredadera superior y maceta junto a la base. Conservar el umbral y todos los extremos de la vegetación dentro del lienzo.

Variantes actuales:

| Archivo | Estado que acompaña en la interfaz |
|---|---|
| `door-free.webp` | Disponible |
| `door-occupied.webp` | Ocupado |
| `door-arriving.webp` | Llegada |
| `door-departing.webp` | Salida |
| `door-maintenance.webp` | Mantenimiento |
| `door-blocked.webp` | Bloqueado |

Para una variante de estado, adjuntar también la puerta de ese estado y conservar sus diferencias visuales. Para una nueva categoría, mantener la lectura frontal y cambiar detalles de arquitectura o materiales de forma deliberada. El estado siempre conserva su etiqueta textual en la interfaz.

### Plantilla para pedir una puerta

> Usa `docs/design/illustration-guide.md` y la imagen adjunta `door-free.webp` como referencia. Genera una variante de esta misma puerta para [categoría o estado]. Conserva la vista frontal, el arco, la escala, la iluminación suave, los materiales naturales y el acabado 3D realista. Cambia únicamente [cambio concreto: material, moldura, vegetación o accesorio]. Objeto completo y aislado, margen transparente uniforme, sin recortes, fondo con alfa real. Sin texto, números, logotipos ni elementos de interfaz. Debe funcionar como miniatura y como ilustración grande, sobre fondos claros y oscuros. Entrega una imagen independiente.

Ejemplo: «Una puerta de categoría Suite, conservando el arco y la vista frontal; añadir una moldura de madera más trabajada y dos pequeños detalles de latón, sin convertirla en una fachada completa».

## Familia de cabañas · 27 de diciembre de 2026

Para el directorio de Reservas se aprobó mostrar la cabaña completa en lugar de una puerta aislada. La referencia está en [cabins/approved-proposal.png](cabins/approved-proposal.png) y las cinco variantes en `wwwroot/assets/images/cabins/`. Conservar cámara frontal, tejado completo, madera clara, fachada crema, vegetación, iluminación cálida y alfa real. Los nombres y estados siguen siendo texto de la interfaz. La arquitectura no cambia al pasar de disponible a ocupada.

Usar una de las cinco cabañas como referencia al ampliar esta familia; no sustituirla por una escena fotográfica, plano o dibujo CSS/SVG. El [README de cabañas](cabins/README.md) documenta la asignación, medidas, archivos y límites. Las puertas anteriores se conservan para los consumidores que todavía las usan.

## Familia de mesas

Madera clara, sillas de ratán o tejido natural, vajilla marfil, cubiertos metálicos, textiles neutros y un pequeño florero central con hojas. No incluir comida ni personas. Cada puesto debe tener una silla y una disposición coherente de vajilla; evitar sillas duplicadas, flotantes, fusionadas o cortadas.

| Referencia | Composición | Uso actual |
|---|---|---|
| `table-round.webp` | Mesa redonda con dos sillas | Grupos de hasta dos personas |
| `table-square.webp` | Mesa cuadrada con cuatro sillas, vista elevada de tres cuartos | Grupos de tres o cuatro |
| `table-long.webp` | Mesa rectangular con seis sillas, vista elevada próxima a cenital | Grupos de cinco o más |

La cámara no es idéntica entre las tres imágenes actuales. Para una variante, tomar como referencia el tipo de mesa correspondiente y conservar su ángulo. Para una nueva colección, acordar un único ángulo antes de generar toda la serie.

El número de sillas dibujadas representa una familia de tamaño; la cantidad real de comensales siempre se muestra como texto. Una imagen de seis sillas no limita las reservas a seis personas.

### Plantilla para pedir una mesa

> Usa `docs/design/illustration-guide.md` y la imagen adjunta `[table-round.webp / table-square.webp / table-long.webp]`. Genera una variante de la misma familia con mesa [forma] y exactamente [cantidad] sillas visibles y coherentes. Conserva la cámara de la referencia, la madera clara, el ratán, la vajilla marfil, los textiles neutros, la planta central y la iluminación suave. Cambia únicamente [cambio concreto]. Conjunto completo, aislado y centrado, fondo realmente transparente, sin personas, comida, texto, números, logotipos ni interfaz. Sin sillas adicionales, geometrías fusionadas ni elementos recortados. Entrega una imagen independiente.

Ejemplo: «Una mesa rectangular de ocho puestos, cuatro sillas a cada lado largo, sin sillas en las cabeceras; conservar el estilo y la cámara de `table-long.webp`».

## Cómo pedir varias variantes

> Crea [cantidad] variantes independientes de [puerta o mesa] siguiendo `docs/design/illustration-guide.md`. Usa como referencia [archivo existente]. Mantén cámara, iluminación, escala y materiales en toda la serie. Las únicas diferencias serán: [lista concreta]. Entrega un archivo por variante, sin collage, sin textos y con transparencia real. Primero muestra las variantes; integra en la interfaz solo las seleccionadas.

Conviene cambiar una característica por serie: madera, vegetación, tapizado o arquitectura. Si se cambia todo simultáneamente, deja de parecer la misma familia.

## Preparación de archivos para la web

1. Generar el original con transparencia y resolución suficiente para el detalle grande; conservarlo aparte del archivo optimizado.
2. Revisar visualmente geometría, puestos, bordes y sombra sobre fondo claro y oscuro. No aprobar solo por la vista sobre transparencia negra del visor.
3. Recortar el exceso de lienzo transparente sin cortar sombras ni hojas. Mantener proporción y escala consistentes entre variantes; nunca estirar el objeto.
4. Exportar WebP con alfa. Las mesas actuales usan lienzo de 720 × 720 px y calidad aproximada de 90; las puertas usan composición vertical. No imponer el lienzo cuadrado a una puerta.
5. Procurar un peso aproximado de 100–220 KB para mesas y comprobar la calidad real. Es una referencia, no un límite que justifique destruir el detalle o la transparencia.
6. Usar nombres en inglés y minúsculas, separados por guiones: `table-oval-eight.webp`, `door-suite-free.webp`. No sobrescribir una variante aprobada salvo que el encargo lo pida.
7. Guardar en `restaurant/` o `rooms/` según corresponda. Si una familia nueva no pertenece a ellas, crear una carpeta propia bajo `assets/images/`.
8. En la interfaz, conservar la proporción con `object-fit: contain`. Si la imagen acompaña información ya escrita, usar `alt=""`; si aporta información única, proporcionar una descripción útil.
9. Comprobar miniatura, ficha grande, móvil y tema oscuro antes de cerrar la integración. Documentar qué variante se usa para cada caso y cualquier diferencia frente a la propuesta.

## Criterio de aprobación

La nueva variante debe reconocerse como parte de AuraStay, conservar la cámara de su referencia, tener geometría coherente y transparencia limpia. Debe distinguirse a tamaño pequeño sin depender de texto incrustado. La apariencia decorativa nunca sustituye estados, capacidad, notas de dieta ni otras reglas operativas.

Decisiones de integración: [diseños del dashboard](dashboard-views/README.md).
