# Módulos contratados

Activa por propiedad los módulos que se venden aparte. Hoy, solo el **sitio
web (CMS)**: el equipo de una propiedad solo ve el CMS si tiene su web con
AuraStay.

## Ruta y acceso

| Ruta | Alcance |
|---|---|
| `/admin/modules` | Lista de propiedades con el interruptor del sitio web |

Solo SuperAdmin: el menú no la muestra a nadie más y la ruta exige el rol.
Es una decisión comercial, no de la propiedad, así que ni Admin la ve.

## Qué hace el interruptor

- **Sin contratar:** el CMS desaparece del menú, y sus rutas y acciones quedan
  denegadas incluso para Admin. El contenido no se borra.
- **Contratado:** quien tenga permiso de CMS en su perfil lo ve y lo usa.
- SuperAdmin ve el CMS siempre, para preparar el contenido antes de activarlo.
- Lo que el sitio público expone (precios, disponibilidad, imágenes) no depende
  de este interruptor; solo el editor.

Si el negocio eligió «Tengo mi propia web» en Propiedad, el CMS sigue apagado
aunque esté contratado, y la lista lo dice. Lo enciende el negocio desde ahí.

El cambio rige en menos de un minuto. Quien tenga sesión abierta ve el menú
actualizado al recargar la página. Cada cambio queda en la bitácora de la
propiedad: «Activó el sitio web (CMS)» o «Desactivó el sitio web (CMS)».

## Datos

Escribe `core.PropertyModules` con la clave `cms`. Si la propiedad es
anterior a esa tabla y no tiene la fila, la crea al activar.

## Casos de uso

1. SuperAdmin activa el sitio web de una propiedad: su Admin ve el CMS al recargar.
2. SuperAdmin lo desactiva: el CMS desaparece y la ruta queda denegada.
3. Un Admin abre `/admin/modules`: acceso denegado, y no aparece en su menú.
4. Una propiedad sin sitio web sigue usando Reservas y el resto sin cambios.

## Preparación de ambientes

La semilla y las instalaciones nuevas dejan `cms` desactivado. En dev y UAT,
el CMS deja de verse con este cambio hasta que SuperAdmin lo active aquí.

Ver [notas técnicas](../technical/modules/contracted-modules.md) y
[Common/Modules](../technical/common/modules.md).

[Volver al índice](README.md)
