# AuraStay — convenciones del proyecto

## Idioma: el código en inglés, la prosa en castellano

**Regla estricta, sin excepciones.** Es el estándar de la industria y en este
repositorio no se discute cada vez.

### En inglés, siempre

Todo lo que es un **identificador**, sin importar dónde viva:

- Métodos, **incluidos los nombres de los métodos de prueba**
- Clases, interfaces, enumeraciones y sus miembros
- Propiedades, campos, variables locales y parámetros
- Nombres de migración de EF Core
- Nombres de fichero, carpetas y rutas
- Ids de elementos HTML, clases CSS propias y claves de JavaScript

### En castellano, siempre

Todo lo que es **prosa**, es decir, lo que alguien lee como texto:

- Los `<summary>`
- Los mensajes de la interfaz, etiquetas, avisos y textos de error al usuario
- Los mensajes de log
- Esta documentación, la de `docs/` y la bitácora

## En el código solo va el `<summary>`

Desde el 6 de diciembre de 2026, **el único comentario permitido en el código
es el `<summary>`**. Nada de `<remarks>`, `<param>`, `<returns>`, `//`, `/* */`,
`@* *@` ni `<!-- -->`.

El porqué de una decisión, las advertencias y los detalles van al `.md` que le
corresponde en [`docs/technical/`](docs/technical/README.md): el del módulo
(`docs/technical/modules/<módulo>.md`), el de `Common`
(`docs/technical/common/<carpeta>.md`) o el de la aplicación
(`docs/technical/app/`). Se pone bajo el archivo y el miembro al que se
refiere. Las notas de las pruebas van en la sección **Pruebas** del documento
de su módulo.

Comprobación (sin resultados es lo correcto):

```bash
grep -rnE --exclude-dir=obj --exclude-dir=bin --exclude-dir=Migrations --include=*.cs --include=*.razor -e '^[[:space:]]*//[^/]' -e '<(remarks|param |returns|exception)' -e '@[*]' -e '<!--' src tests
```

### El caso que más se escapa

Los **nombres de los métodos de prueba**. Un test se llama como la frase que
describe lo que comprueba, así que es tentador escribirla en castellano. No se
hace:

```csharp
// ❌ Prohibido
[Fact]
public void Un_telefono_que_no_sirve_no_produce_enlace() { }

// ✅ Correcto: el nombre en inglés, y la explicación en castellano arriba
/// <summary>
/// Más vale un botón apagado que uno que marca a un desconocido.
/// </summary>
[Fact]
public void An_unusable_phone_produces_no_link() { }
```

Si la frase en inglés pierde el matiz, **el matiz va en el `<summary>`**, que
para eso está y es donde sí se lee en castellano.

### Cómo comprobarlo antes de dar algo por terminado

```bash
grep -rnE "(public|private|internal|protected)( static)?( async)? [A-Za-z<>?,\[\] ]+ [A-Za-z_]*(_(de|la|el|los|las|un|una|que|no|se|con|en|del|por)_|[áéíóúñ])" src tests --include=*.cs --include=*.razor | grep -v obj
```

Sin resultados es lo correcto.

---

## Compilar con la aplicación levantada

`AuraStay.Web` corriendo bloquea el `.exe` **y el `.dll`**, y la compilación
siguiente falla con `MSB3027`/`MSB3021`.

- Para iterar con la app levantada: `dotnet build src/AuraStay.Web/AuraStay.Web.csproj -t:Compile`
  (compila Razor y C# sin copiar a `bin/`).
- Para `dotnet test` **hay que detenerla**: necesita el `.dll` en su sitio.

## Ediciones in-place prohibidas

Nada de `sed -i` ni `perl -0pi` sobre ficheros del repositorio: un `perl -0pi`
mal construido vació el `README.md` entero. Se escribe a un temporal, se
comprueba que no esté vacío y se mueve encima.

## Antes de dar algo por pendiente

Abrir [`staydatabase.md`](staydatabase.md) y mirar la tabla. Seis veces ya la
base sabía más de lo que las pantallas enseñaban, y lo que faltaba no era un
módulo sino una pantalla que escribiera una columna que ya existía.

## Dónde está lo demás

- [`aurastayprogress.md`](aurastayprogress.md) — bitácora por sesiones: qué se
  hizo, qué se decidió y por qué, y qué quedó pendiente.
- [`README.md`](README.md) — referencia técnica de cada pieza.
- [`staydatabase.md`](staydatabase.md) — el modelo relacional.
