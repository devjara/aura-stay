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

## Competidores

`OpportunityService.SaveCompetitorsAsync` ya no borra y crea: actualiza cada registro, buscándolo por el identificador del proveedor o por su nombre. `ZonePosts.CompetitorId` apunta a él y queda en `NULL` si se quita.

## Pendiente

- Leer hashtags y cuentas: pide un negocio verificado en Meta y la revisión de la aplicación. TikTok no da búsqueda pública para uso comercial.
- Emociones y preguntas: solo de publicaciones propias y páginas públicas de Facebook.

## Pruebas

`ZoneRulesTests` (enlaces, periodos y picos) y `ZoneSqlTests` (repetidos a la vez, competidores y seguidos).
