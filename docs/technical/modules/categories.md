# Categorías y subcategorías · notas técnicas

Funcional: [categories](../../modules/categories.md). Maqueta aprobada el 26 de diciembre de 2026: https://claude.ai/artifact/5aPoMUnqBqDn5YktkxAtKf.

## Decisiones

- **Una tabla para los cinco catálogos.** `core.Categories` lleva `Catalog` (`units`, `dishes`, `services`, `supplies`, `lost_items`). Cada artículo guarda `CategoryId` y, si acaso, `SubcategoryId`. La base no puede comprobar que la categoría sea del catálogo correcto: lo hace `CategoryLookup.ResolveAsync`, y todo servicio que guarda una categoría pasa por ahí.
- **El historial es texto.** Los movimientos de almacén y las líneas de pedido guardan el nombre y el color que tenía la categoría, no su id. Renombrarla o quitarla no reescribe lo que ya pasó.
- **«Alimentos» no es una categoría.** En los pedidos del huésped sale de las cartas de los restaurantes. Vive en `CareFood.Category`, con id vacío y siempre primero.
- **Color.** Seis tonos pastel con tinta oscura, en variables CSS (`--category-tint`, `--category-ink`) de `aurastay.css`, con su par para el tema oscuro. Se guarda el nombre del tono, nunca un hexadecimal.

## Código

### [CategoryLookup.cs](../../../src/AuraStay.Web/Common/Persistence/CategoryLookup.cs)

Está en `Common` porque lo usan cinco módulos. `ResolveAsync` quita los filtros globales y compara la propiedad a mano: así vale también para el portal, que no tiene sesión.

### [CategoryService.cs](../../../src/AuraStay.Web/Features/Configuration/Categories/Services/CategoryService.cs)

- `CardsAsync`: `Uses` cuenta lo que se ve y `MustMove` incluye las unidades dadas de baja. Siguen apuntando a su categoría, así que también hay que pasarlas.
- `RemoveAsync`: pasa los artículos y borra en la misma transacción. La clave ajena es `Restrict`: si alguien guarda un artículo en ese momento, el borrado falla y no queda nada a medias.
- `SaveAsync`: quitar una subcategoría deja sus artículos en la categoría (`SET NULL`).

### [ModuleAccess.cs](../../../src/AuraStay.Web/Common/Security/ModuleAccess.cs)

`categories` no es una fila de la matriz de permisos. `Openers` dice qué módulos abren la pantalla: basta con uno. Dentro, cada catálogo pide el suyo, y editar los servicios pide *Tarifas · editar*, igual que el catálogo de servicios.

### [Common/Ui/Categories](../../../src/AuraStay.Web/Common/Ui/Categories)

`CategoryPills` filtra, `CategoryChip` pinta y `CategoryFields` elige en los formularios. La subcategoría solo aparece si la categoría tiene alguna. El enlace de `CategoryFields` abre otra pestaña para no perder lo escrito en el formulario.

### Migración `CatalogCategories`

El andamiaje de EF borraba `core.UnitCategories` y las columnas de texto antes de copiar nada, así que está escrita a mano: crea las tablas, copia las categorías de unidades con su id, da de alta en cada propiedad existente las listas que antes eran fijas, traduce los códigos y solo entonces borra lo viejo. El SQL va en `EXEC` para que el script idempotente compile aunque las columnas ya no existan. Un negocio nuevo empieza sin categorías.

`Down` devuelve los códigos. Las categorías que no existían antes pasan a un valor por defecto (`main_courses`, `assistance`, `maintenance`, `other`), y las subcategorías se pierden.

## Pruebas

- `CategoryRulesTests`: nombres, orden, filtro y permisos que abren la pantalla.
- `CategoryServiceSqlTests`: cada prueba marca lo que crea y lo quita al terminar.
- `SeedCategories` da ids fijos a las categorías de la base de pruebas; `DishTags`, `ServiceTags`, `SupplyTags` y `LostTags` son las etiquetas que usan los demás tests.
