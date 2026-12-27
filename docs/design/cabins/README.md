# Cabañas del demo · diseño aprobado el 27 de diciembre de 2026

Referencia elegida por el usuario: [propuesta aprobada](approved-proposal.png). Se aplica al bloque de alojamientos de `/?vista=reservas`, conservando la tipografía, los botones, los permisos y los datos del producto.

## Ilustraciones

Cinco cabañas completas, de frente, con volumen 3D suave, fachadas crema, techo de teja, madera clara, vegetación y transparencia real. Sin textos ni estados incrustados.

| Archivo en `wwwroot/assets/images/cabins/` | Variante |
|---|---|
| `cabin-timber.webp` | Porche con vigas de madera y macetas |
| `cabin-pergola.webp` | Pérgola con vegetación y banco |
| `cabin-stone.webp` | Entrada con arco de piedra clara |
| `cabin-porch.webp` | Porche con dos sillas tejidas |
| `cabin-vine.webp` | Acceso con enredadera y acentos salvia |

Generadas individualmente desde la referencia aprobada. Copias web de 720 × 540 px con alfa, aproximadamente 85–110 KB por imagen; las cinco suman 476.256 bytes. Los originales de generación se conservan fuera de los assets publicados; las copias PNG de trabajo están en `%TEMP%/aurastay-cabins-originals`.

## Integración

`DashboardDoors` asigna las cinco variantes, en ciclo, al recorrido completo de unidades. Conserva la asignación por identificador durante la vida del componente: buscar, filtrar, paginar o cambiar de fecha no cambia su ilustración. No es una configuración persistida de arquitectura por unidad; al abrir de nuevo, el orden del catálogo determina la asignación inicial.

Las tarjetas usan tres columnas en escritorio y dos cuando la ficha pasa al interior de la cuadrícula. La ficha muestra la misma ilustración de la tarjeta. Se conservan categoría, huésped, personas, portal, reserva exacta y saldos; el selector de categoría se omite si solo hay una categoría. La paginación 8/16/24 permanece para catálogos de más de ocho alojamientos.

La maqueta representa cinco cabañas con ejemplos. La app sigue mostrando todos sus registros reales: en la revisión inicial había ocho alojamientos. No se borran, renombran ni crean unidades o reservas para copiar los datos de la maqueta. El detalle completo de unidad en `/inicio/unidad/{id}` conserva su diseño anterior; el cambio aprobado corresponde al directorio y su ficha de Reservas.

## Revisión

Host temporal del componente real: `http://localhost:5195`, con cinco y diecinueve unidades en memoria y controles de revisión. No conecta SQL ni ejecuta operaciones de negocio. Compilación aislada en `%TEMP%/aurastay-cabins-build`; capturas, comparación y comprobaciones en `%TEMP%/aurastay-cabins-qa`. La instancia de Visual Studio en 7201 no se reinicia ni se sustituye.
