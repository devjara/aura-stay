# Catálogo de servicios del huésped · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/service-catalog.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

**Desde el 26 de diciembre de 2026 el color lo elige el negocio** en Configuración › Categorías; los tonos fijos de abajo quedan como historial. Ver [categories](categories.md).

### ServiceCatalog y ServiceCategoryCard · presentación · 16 de diciembre de 2026

**Color por categoría (entrega 138, sustituye el arena de la 137 en este componente):** cada categoría tiene un tono pastel y su tinta oscura, los mismos del panel de inicio: Spa lila, Asistencia agua y Mantenimiento durazno. Viven en las variables `--cat-tone` y `--cat-ink` de `ServiceCategoryCard.razor.css`, con tintas más claras en el tema oscuro. El tono solo identifica la categoría: cabecera, icono, contador, botón «Agregar servicio» y el punto de «Atiende». Las tarjetas son blancas para que se lea el contenido. El verde (`--cat-ok-tone`) solo dice «Disponible»; «En pausa» va en gris con el borde punteado. «Sin cargo» va en gris para no competir con los precios. Maqueta aprobada (opción A): https://claude.ai/artifact/RYC8WtQE2iqdc1onhsi8CM.

**Referencia de la entrega 137:** el fondo exacto de `.uc-card` en Unidades, `color-mix(in srgb, #bfa777 10%, var(--custom-white))`, ya no se usa en las tarjetas del catálogo. Los indicadores mantienen la superficie pastel compartida, como los KPI de Unidades. El foco de campos hereda los estilos nativos de `.form-control`, `.form-select` y `.form-check-input`, igual que Reservas; se retira el contorno adicional de 3 px en inputs, selects y textarea. La regla local de foco visible solo se aplica a botones. El criterio completo para continuar el diseño está en `aurastayprogress.md`, entrega 137.

**Ajuste posterior de densidad (entrega 136):** se compactan cabecera, barra de búsqueda, rejilla y tarjetas. Se retira la etiqueta repetida «Para el huésped»; precio de 24 px y su aclaración comparten línea cuando caben, y «Atiende: área» sustituye la etiqueta en dos líneas. Márgenes de contenido de .4–.65 rem y padding de tarjeta de .85–.9 rem, conservando descripción completa y texto de 14 px. Sin alturas fijas ni recorte de contenido. Esta medida de precio sustituye los 26 px de la primera iteración descrita a continuación.

Los tres indicadores, las cabeceras de categoría y las tarjetas de servicio usan la superficie y los iconos pastel compartidos (`--tariff-card-*`), sin degradados ni colores de fondo distintos por categoría. El nombre y la descripción se leen completos; esta última conserva saltos de línea. Texto de 14 px, nombre de 16 px, precio de 26 px y área responsable con etiqueta propia. Estado disponible/en pausa y switch mantienen sus enlaces y permisos; se conserva el borde discontinuo de los servicios en pausa. Las búsquedas, paginación y confirmación de eliminación mantienen su comportamiento.

El modal de alta/edición llega hasta 1040 px y se organiza en Información del servicio (nombre, categoría, descripción) y Precio y atención (importe, área, disponibilidad). Se apila desde 768 px; cuerpo desplazable y pie visible. Ayudas enlazadas a precio, descripción y disponibilidad. Los cambios son markup y CSS aislado; los bloques `@code` de ambos componentes son idénticos a HEAD, sin modificar servicios ni contratos. `required`, límites, pasos de precio, `inert`, bloqueo durante guardado y validación del servidor se conservan.

### [`Features/Services/Catalog/ServiceCatalog.razor`](../../../src/AuraStay.Web/Features/Services/Catalog/ServiceCatalog.razor)

En `<PageTitle>Catálogo de servicios · AuraStay</PageTitle>`:

Catálogo de servicios (Features/Services/Catalog).

Lo que el huésped puede pedir aparte de la comida: spa, asistencia y
mantenimiento. Atención al huésped y el portal lo leen junto con la carta
del restaurante. Hasta el 4 de diciembre de 2026 era una proyección de los
extras de reserva y de una lista fija en el código.

El formulario usa un modal animado; el catálogo conserva los contratos y
permisos del servicio SQL.

### [`Features/Services/Catalog/Services/ServiceCatalogService.cs`](../../../src/AuraStay.Web/Features/Services/Catalog/Services/ServiceCatalogService.cs)

#### `ServiceCatalogService`


Spa, asistencia y mantenimiento: lo que el huésped pide desde el portal o recepción levanta por teléfono. Los alimentos siguen saliendo de la carta.

**Permisos en el servidor.** Verlo pide `Reservaciones · ver`, el mismo de Atención al huésped. Cambiarlo pide `Tarifas · editar`, porque son precios y los fija quien fija los de los extras.

Cambiar un precio no toca pedidos ya hechos: cada línea guarda copia del nombre y del precio del momento.

#### `ServiceCatalogService.ActiveForAsync()`


Lo usa el portal del huésped, que no tiene sesión del personal: la propiedad es explícita y la consulta ignora el filtro global. **Solo lectura**, y solo lo activo.

#### `ServiceCatalogService.SaveChangesAsync()`

## Pruebas

### [`tests/Services/ServiceCatalogSqlTests.cs`](../../../tests/AuraStay.Tests/Services/ServiceCatalogSqlTests.cs)

#### `ServiceCatalogSqlTests`


Cada prueba usa nombres únicos: la base es compartida y la semilla del catálogo la leen otras pruebas.

#### `ServiceCatalogSqlTests.NewItem()`

#### `ServiceCatalogSqlTests.Catalog()`


Síncrono a propósito: HttpContextAccessor guarda el contexto en un
AsyncLocal, y fijado dentro de un método async no le llega a quien llama.

## Servicio recién guardado · 29 de diciembre de 2026

### `ServiceCategoryCard.Reveal`

La tarjeta enseña tres servicios por página y el nuevo queda al final: parecía que no se había guardado. Ahora salta a la página donde quedó.

## Área y reglas · 29 de diciembre de 2026

- `ServiceCatalogRules` concentra las reglas; las usan el formulario y `SaveAsync`.
- `AreaId` apunta a `core.Categories` y `Area` guarda el nombre: los pedidos lo copian. `CategoryService` actualiza los dos al renombrar o pasar servicios a otra área.
- La columna admite nulo para que una versión anterior de la aplicación pueda seguir escribiendo durante un despliegue; el servicio nunca guarda sin área.
