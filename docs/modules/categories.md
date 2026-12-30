# Categorías y subcategorías

Un solo lugar para ordenar unidades, platillos, servicios, turnos del restaurante, insumos y objetos perdidos con los nombres que usa cada negocio.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/configuration/categories` | [src/AuraStay.Web/Features/Configuration/Categories/Categories.razor](../../src/AuraStay.Web/Features/Configuration/Categories/Categories.razor) |

`?catalog=` abre un catálogo: `units`, `dishes`, `services`, `supplies`, `lost-items` o `meal-services`. Entra quien pueda ver al menos uno de esos módulos.

| Catálogo | Para verlo | Para cambiarlo |
|---|---|---|
| Unidades | Unidades | Unidades · editar |
| Platillos | Restaurante | Restaurante · editar |
| Servicios del restaurante | Restaurante | Restaurante · editar |
| Servicios | Reservas | Tarifas · editar |
| Insumos | Insumos | Insumos · editar |
| Objetos perdidos | Objetos perdidos | Objetos perdidos · editar |

## Datos y reglas funcionales

`core.Categories` y `core.Subcategories`; `CategoryService`.

- Las subcategorías son opcionales y de un solo nivel. Los servicios del restaurante no las llevan.
- Nombre, color y orden son los mismos en formularios, filtros, reportes, carta pública y portal del huésped.
- Nada se queda sin categoría: para quitar una en uso se elige antes a cuál pasan sus artículos.
- Los pedidos y movimientos ya guardados conservan el nombre que tenían.
- «Alimentos», en los pedidos del huésped, es fijo: sale de las cartas de los restaurantes.

## Casos de uso

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Escribir un nombre en «Nueva categoría» y pulsar Enter | Sale al final de la lista, con el color siguiente, y en los formularios del módulo. El campo queda listo para otra. |
| 1b | «Editar» en una categoría | En la misma fila se cambian el nombre, el color y las subcategorías. |
| 2 | Repetir un nombre en el mismo catálogo | Se rechaza; en otro catálogo sí se admite. |
| 3 | «Ordenar» y mover con las flechas | Filtros, carta y portal lo siguen. |
| 4 | Quitar una categoría en uso | Pide a dónde pasan los artículos y los mueve. |
| 4b | Quitar un servicio del restaurante y pasarlo a otro que ese restaurante ya ofrece | Se rechaza y dice qué restaurante hay que corregir. |
| 5 | Entrar con un perfil de consulta | Se ven las categorías, sin controles para cambiarlas. |

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Configuration/CategoryRulesTests.cs](../../tests/AuraStay.Tests/Configuration/CategoryRulesTests.cs)
- [tests/AuraStay.Tests/Configuration/CategoryServiceSqlTests.cs](../../tests/AuraStay.Tests/Configuration/CategoryServiceSqlTests.cs)

## Áreas de atención · 29 de diciembre de 2026

Lista nueva en la sección Módulos: quién atiende cada servicio. No lleva subcategorías. Nació con las áreas que ya usaban los servicios. Un área en uso no se borra sin pasar antes sus servicios a otra.
