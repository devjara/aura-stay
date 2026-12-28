# Tu zona: notas técnicas

Funcional: [zone](../../modules/zone.md). Maqueta: [zone-insights](../../design/zone-insights/README.md).

## `Models/SocialLink.cs`

- Solo acepta los dominios de las tres redes y rearma la dirección con las partes que reconoce. Lo que se pinta en el `iframe` nunca es el texto que alguien pegó.
- Un enlace corto (`vm.tiktok.com`, `fb.watch`, `/share/`) no dice qué publicación es sin salir a internet. Se guarda sin reproductor.
- Una publicación de Instagram en `/p/` puede ser foto o video y la dirección no lo dice: cuenta como foto.

## `ZonePostViewer.razor`

- Reproductores: `tiktok.com/player/v1/{id}`, `facebook.com/plugins/video.php` o `post.php` e `instagram.com/.../embed/`. Ninguno pide clave. El de Instagram es el marco que crea su propio código para insertar.
- Se carga al abrir la publicación, no antes: la red no se entera de quien solo mira la lista. Va con `sandbox`.
- No se guarda foto, video ni texto de la publicación. Meta solo permite usar lo que devuelve para mostrarla.

## `Services/ZoneService.cs`

- `OccupyingStatuses` es la lista de Reportes, para que las dos pantallas den la misma ocupación. Los bloqueos no cuentan como vendidos.
- Se divide entre las unidades activas de hoy, también al mirar atrás: no se guarda cuántas había.
- `Before` falta si la primera reserva es posterior al inicio del periodo comparado.

## Fechas

- Las tres pantallas usan `AppDatePicker`, nunca `type="date"`. Los límites van en `Min` y `Max`, así que una fecha imposible no se puede elegir; el servicio los vuelve a comprobar.
- Al mover el primer día de una feria, el último se mueve con él y conserva su duración.

## Competidores

`OpportunityService.SaveCompetitorsAsync` ya no borra y crea: actualiza cada registro, buscándolo por el identificador del proveedor o por su nombre. `ZonePosts.CompetitorId` apunta a él y queda en `NULL` si se quita.

`ZoneRival.From` arma las tarjetas. Las barras se miden contra el valor más alto de todos, el propio incluido. Sin publicaciones, los videos salen como «—» y no como cero.

## `Services/PlanRules.cs`

- La anticipación es la mediana, no el promedio: una sola reserva hecha con un año de antelación no mueve el plan. Pide 5 reservas como mínimo.
- El plan usa entre 10 y 90 días de anticipación, aunque la mediana salga de ese rango.
- «Libre» es una unidad sin reserva ni bloqueo en toda la fecha. El precio del texto es el de la noche más cara de la unidad libre más barata: nunca promete menos de lo que cuesta.

## `Services/WeekRules.cs`

- Una sugerencia por tipo y solo si hay datos: fecha fuerte con lugar, precio frente a la zona y noches flojas. El título cuenta las que salen, no siempre tres.
- El precio se considera parejo con menos de 5 % de diferencia. El consejo depende de la ocupación de ese fin de semana: desde 50 % se está vendiendo.
- Noches flojas: las dos seguidas con más unidades libres de las próximas dos semanas, con al menos la mitad libre y fuera de una fecha fuerte.
- No dependen del periodo elegido; se cargan una vez y al cambiar los competidores. Si fallan, la pantalla sigue sin ellas.

## Dibujos

- `ZoneTipCard` conserva la proporción de la maqueta (400 × 132), con un alto de 8.25 a 15 rem. Si no cabe, recorta el borde; nunca alarga el dibujo.
- La portada de «Lo que viene» muestra la escena completa en cualquier ancho: el suelo y las lomas se prolongan a los lados con `overflow: visible`.

## `Services/PlanService.cs`

- Las reservas de Booking y Airbnb no cuentan para la anticipación: su fecha de alta es la de la sincronización, no la de la reserva.
- `PostPlanMarks` guarda nombre y día porque los festivos se calculan. En una feria, `SaveLocalEventAsync` mueve sus marcas con ella.
- Las marcas de un festivo valen solo para ese año.

## Pendiente

- Leer hashtags y cuentas: pide un negocio verificado en Meta y la revisión de la aplicación. TikTok no da búsqueda pública para uso comercial.
- Emociones y preguntas: solo de publicaciones propias y páginas públicas de Facebook.

## Pruebas

`ZoneRulesTests` (enlaces, periodos y picos) y `ZoneSqlTests` (repetidos a la vez, competidores y seguidos). `PlanRulesTests` (días y anticipación), `PlanSqlTests` (marcas a la vez y feria que cambia de día), `WeekRulesTests` (sugerencias) y `ZoneRenderingTests`, que pinta las dos páginas enteras; su renderizador crea las páginas interactivas, que `HtmlRenderer` rechaza.
