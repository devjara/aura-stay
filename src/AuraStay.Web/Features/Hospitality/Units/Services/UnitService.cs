using System.Globalization;
using System.Text;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Units.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;
using M = AuraStay.Web.Features.Hospitality.Units.Models;

namespace AuraStay.Web.Features.Hospitality.Units.Services;

/// <summary>
/// Inventario de unidades alojables contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.Units</c>,
/// <c>core.UnitCategories</c> y <c>core.Amenities</c> llevan filtro global por
/// propiedad y por borrado lógico en <c>AppDbContext</c>, y
/// <c>core.UnitAmenities</c> lo hereda navegando a su unidad. Por eso ninguna
/// lectura de este archivo nombra <c>PropertyId</c> ni <c>IsDeleted</c>. Al
/// escribir sí hace falta la propiedad, y sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Nace contra la base y no contra un mock</b>, como Cupones, Extras y
/// Propiedad. Las cinco tablas existen enteras desde la migración inicial
/// —portada, orden, texto alternativo, clave de icono, estado, m², borrado
/// lógico y <c>RowVersion</c>— y las ocho unidades están sembradas. Montar un
/// mock sería un almacén paralelo de algo ya guardado.
/// </para>
/// <para>
/// <b>Lo que esta pantalla destapa.</b> La semilla escribía las unidades con
/// lo justo para cotizar —nombre, categoría, tarifa y capacidad— y dejaba en
/// blanco m², descripción, fotos y amenidades, con las ocho en
/// <c>Active</c>. No era una limitación del esquema: las columnas y las dos
/// tablas hijas estaban desde el principio. Es el mismo patrón que tenía
/// <c>core.Addons</c> con su tipo de cobro.
/// </para>
/// </remarks>
public sealed class UnitService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<UnitService> _log;

    public UnitService(AppDbContext db, ITenantContext tenant, ILogger<UnitService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>
    /// Todo el inventario con su categoría, galería, amenidades e historial.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Dos consultas y no una por fila.</b> Las unidades vienen con sus
    /// hijas en un <c>Include</c>, y el recuento de reservas sale de una
    /// agrupación aparte. Pedir el historial unidad por unidad sería un viaje
    /// a la base por cada tarjeta de la rejilla para decidir si un botón va
    /// deshabilitado.
    /// </para>
    /// <para>
    /// El orden lo pone la categoría y luego el nombre, y no la tarifa: el
    /// inventario se lee por tipo de alojamiento —«enséñame las cabañas»— y
    /// ordenarlo por precio mezclaría suites con villas en cada recarga.
    /// </para>
    /// </remarks>
    public async Task<IReadOnlyList<M.StayUnit>> AllAsync(CancellationToken ct = default)
    {
        var rows = await _db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .Include(u => u.Images)
            .Include(u => u.Amenities)
                .ThenInclude(ua => ua.Amenity)
            .ToListAsync(ct);

        var bookings = await BookingsByUnitAsync(ct);

        return
        [
            .. rows
                .Select(row => ToModel(row, bookings.GetValueOrDefault(row.Id)))
                .OrderBy(u => u.CategoryName, StringComparer.CurrentCulture)
                .ThenBy(u => u.Name, StringComparer.CurrentCulture)
        ];
    }

    /// <summary>Las unidades que pasan el filtro.</summary>
    /// <remarks>
    /// El filtrado se hace en memoria a propósito, igual que en Cupones y
    /// Extras: los predicados son los del modelo, y traducirlos a SQL
    /// significaría escribirlos dos veces. Un inventario de hotel son decenas
    /// de filas; cuando deje de serlo, la vuelta es paginar, no duplicar las
    /// reglas.
    /// </remarks>
    public async Task<IReadOnlyList<M.StayUnit>> QueryAsync(
        UnitFilter filter,
        CancellationToken ct = default)
    {
        var all = await AllAsync(ct);

        return [.. all.Where(filter.Matches)];
    }

    /// <summary>
    /// Reservas por unidad, de toda la historia.
    /// </summary>
    /// <remarks>
    /// <b>Sin filtrar por estado, al revés que las ventas de un extra.</b> Ahí
    /// se mide dinero que entró y una reserva cancelada no cuenta; aquí se
    /// responde si la fila está citada por otra, y una cancelada la cita
    /// igual: su <c>UnitId</c> sigue apuntando a esta unidad y seguirá
    /// haciéndolo cuando alguien audite el año.
    /// </remarks>
    private async Task<Dictionary<Guid, int>> BookingsByUnitAsync(CancellationToken ct)
    {
        var grouped = await _db.Bookings
            .AsNoTracking()
            .GroupBy(b => b.UnitId)
            .Select(g => new { UnitId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return grouped.ToDictionary(x => x.UnitId, x => x.Count);
    }

    /// <summary>
    /// Los cuatro indicadores de la tira, sobre el inventario entero.
    /// </summary>
    /// <remarks>
    /// La cuenta la hace <see cref="UnitKpis.From"/> y no este método: la
    /// página ya tiene la lista leída y llama ahí directamente para no repetir
    /// la consulta en cada recarga. Esto es el atajo para quien tenga el
    /// servicio y no la lista.
    /// </remarks>
    public async Task<UnitKpis> CalculateKpisAsync(CancellationToken ct = default) =>
        UnitKpis.From(await AllAsync(ct));

    /// <summary>Las categorías del catálogo, en su orden de siempre.</summary>
    public async Task<IReadOnlyList<UnitCategoryRef>> CategoriesAsync(CancellationToken ct = default)
    {
        var rows = await _db.UnitCategories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

        return [.. rows.Select(c => new UnitCategoryRef(c.Id, c.Name))];
    }

    /// <summary>
    /// El catálogo entero de amenidades de la propiedad.
    /// </summary>
    /// <remarks>
    /// Es el catálogo y no las de una unidad: la pestaña de amenidades pinta
    /// la rejilla completa con las de la unidad encendidas, que es lo que
    /// convierte «añadir una amenidad» en un clic y no en escribir un nombre
    /// que ya existe con otra ortografía.
    /// </remarks>
    public async Task<IReadOnlyList<M.UnitAmenityRef>> AmenityCatalogAsync(
        CancellationToken ct = default)
    {
        var rows = await _db.Amenities
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .ToListAsync(ct);

        return [.. rows.Select(a => new M.UnitAmenityRef
        {
            Id = a.Id,
            Name = a.Name,
            IconKey = a.IconKey
        })];
    }

    public async Task<M.StayUnit?> FindAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .Include(u => u.Images)
            .Include(u => u.Amenities)
                .ThenInclude(ua => ua.Amenity)
            .FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return null;

        var bookings = await BookingsByUnitAsync(ct);

        return ToModel(row, bookings.GetValueOrDefault(id));
    }

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Da de alta una unidad con su galería y sus amenidades, de una vez.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Las tres pestañas se guardan juntas.</b> El id se genera aquí
    /// —<c>ValueGeneratedNever</c> en toda la base— así que las fotos y las
    /// amenidades de una unidad que todavía no existe pueden colgar de él
    /// desde el principio. La alternativa, guardar la ficha y luego sus hijas,
    /// dejaría una unidad a medias si el segundo paso falla, y obligaría a
    /// que «Descartar» tuviera que deshacer algo ya escrito.
    /// </para>
    /// <para>
    /// El slug se comprueba antes de intentar el <c>INSERT</c> porque hay
    /// índice único en <c>(PropertyId, Slug)</c> y una violación de índice
    /// llega como <c>DbUpdateException</c>, que no se puede traducir a una
    /// frase sin leer el número de error del motor. Es la misma precaución que
    /// toma <c>PropertyService</c>.
    /// </para>
    /// </remarks>
    public async Task<UnitResult> CreateAsync(UnitDraft draft, CancellationToken ct = default)
    {
        if (Validate(draft) is { } problem)
            return UnitResult.Failed(problem);

        if (await SlugTakenAsync(draft.Slug, excluding: null, ct))
            return UnitResult.Failed($"Ya hay una unidad con el identificador «{draft.Slug}».");

        var id = Guid.CreateVersion7();

        var row = new E.Unit
        {
            Id = id,
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            UnitCategoryId = draft.CategoryId,
            Name = draft.Name.Trim(),
            Slug = draft.Slug.Trim(),
            Description = Blank(draft.Description),
            BasePrice = draft.BasePrice,
            MaxAdults = draft.MaxAdults,
            MaxChildren = draft.MaxChildren,
            AreaSqm = draft.AreaSqm,
            Status = draft.Status
        };

        _db.Units.Add(row);
        _db.UnitImages.AddRange(BuildImages(id, draft.Photos));
        _db.UnitAmenities.AddRange(BuildAmenities(id, draft.AmenityIds));

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudo crear la unidad {Name}.", draft.Name);
            return UnitResult.Failed($"No se pudo guardar «{draft.Name}». Inténtalo de nuevo.");
        }

        _log.LogInformation(
            "Unidad creada: {Name} ({Slug}) · {Price} · {Adults}+{Children} plazas · "
            + "{Photos} fotos · {Amenities} amenidades · {Estado}.",
            row.Name, row.Slug, row.BasePrice, row.MaxAdults, row.MaxChildren,
            draft.Photos.Count, draft.AmenityIds.Count, row.Status);

        return UnitResult.Succeeded((await FindAsync(id, ct))!);
    }

    /// <summary>
    /// Guarda la ficha, la galería y las amenidades de una unidad existente.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>El slug se puede cambiar, y conviene saber qué rompe.</b> Al revés
    /// que el código de un cupón, que circula impreso, el slug solo vive en la
    /// URL de la web pública: cambiarlo deja en 404 los enlaces antiguos a esa
    /// unidad. No se impide —una unidad renombrada debe poder corregirlo— pero
    /// la pantalla lo avisa antes de guardar.
    /// </para>
    /// <para>
    /// <b>Las hijas se reemplazan, no se mezclan.</b> Las fotos y las
    /// amenidades se borran y se vuelven a escribir desde el borrador. Es lo
    /// correcto porque el borrador es el estado completo que el formulario
    /// enseña: intentar casar cuáles cambiaron obligaría a comparar por
    /// contenido —dos fotos con la misma URL y distinto orden— y a resolver
    /// empates que no tienen respuesta buena. Las filas de <c>UnitImages</c>
    /// no las cita nadie más, así que reescribirlas no arrastra nada.
    /// </para>
    /// </remarks>
    public async Task<UnitResult> UpdateAsync(
        Guid id,
        UnitDraft draft,
        CancellationToken ct = default)
    {
        if (Validate(draft) is { } problem)
            return UnitResult.Failed(problem);

        var row = await _db.Units
            .Include(u => u.Images)
            .Include(u => u.Amenities)
            .FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return UnitResult.Failed("La unidad ya no existe.");

        if (await SlugTakenAsync(draft.Slug, excluding: id, ct))
            return UnitResult.Failed($"Ya hay otra unidad con el identificador «{draft.Slug}».");

        row.UnitCategoryId = draft.CategoryId;
        row.Name = draft.Name.Trim();
        row.Slug = draft.Slug.Trim();
        row.Description = Blank(draft.Description);
        row.BasePrice = draft.BasePrice;
        row.MaxAdults = draft.MaxAdults;
        row.MaxChildren = draft.MaxChildren;
        row.AreaSqm = draft.AreaSqm;
        row.Status = draft.Status;

        _db.UnitImages.RemoveRange(row.Images);
        _db.UnitAmenities.RemoveRange(row.Amenities);
        _db.UnitImages.AddRange(BuildImages(id, draft.Photos));
        _db.UnitAmenities.AddRange(BuildAmenities(id, draft.AmenityIds));

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudo actualizar la unidad {Name}.", draft.Name);
            return UnitResult.Failed($"No se pudo guardar «{draft.Name}». Inténtalo de nuevo.");
        }

        _log.LogInformation(
            "Unidad actualizada: {Name} ({Slug}) · {Photos} fotos · {Amenities} amenidades.",
            row.Name, row.Slug, draft.Photos.Count, draft.AmenityIds.Count);

        return UnitResult.Succeeded((await FindAsync(id, ct))!);
    }

    /// <summary>Cambia el estado desde la fila o la tarjeta.</summary>
    /// <remarks>
    /// Es la forma correcta de retirar una unidad que ya se vendió: deja de
    /// ofrecerse y las reservas que la citan siguen apuntando a una ficha que
    /// existe. Los tres estados viven en el mismo método porque el menú de la
    /// fila los ofrece juntos; separarlos daría tres métodos idénticos salvo
    /// por la constante.
    /// </remarks>
    public async Task<M.StayUnit?> SetStatusAsync(
        Guid id,
        D.UnitStatus status,
        CancellationToken ct = default)
    {
        var row = await _db.Units.FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return null;

        row.Status = status;
        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Unidad {Name} pasa a {Estado}.", row.Name, status);

        return await FindAsync(id, ct);
    }

    /// <summary>
    /// Copia una unidad entera, con su galería y sus amenidades.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nace inactiva, y es deliberado.</b> Un hotel duplica una unidad para
    /// dar de alta la de al lado —«Cabaña Coral» a partir de «Cabaña Marea»—
    /// y lo primero que hace después es cambiarle el nombre y las fotos. Si la
    /// copia naciera activa, entre el duplicado y la corrección habría una
    /// unidad vendible llamada «Cabaña Marea (copia)», visible en el motor de
    /// reservas y en la web.
    /// </para>
    /// <para>
    /// El nombre y el slug llevan sufijo porque el slug tiene índice único: sin
    /// él el <c>INSERT</c> fallaría, y con un sufijo numérico que buscara el
    /// primer hueco libre el usuario no sabría cuál de las dos acaba de crear.
    /// </para>
    /// </remarks>
    public async Task<UnitResult> DuplicateAsync(Guid id, CancellationToken ct = default)
    {
        var source = await FindAsync(id, ct);

        if (source is null)
            return UnitResult.Failed("La unidad ya no existe.");

        var name = await UniqueNameAsync(source.Name, ct);

        var draft = new UnitDraft
        {
            Name = name,
            Slug = Slugify(name),
            Description = source.Description,
            CategoryId = source.CategoryId,
            BasePrice = source.BasePrice,
            MaxAdults = source.MaxAdults,
            MaxChildren = source.MaxChildren,
            AreaSqm = source.AreaSqm,

            // Inactiva: ver el remark. La copia no se vende hasta que alguien
            // la revisa.
            Status = D.UnitStatus.Inactive,

            Photos =
            [
                .. source.Photos.Select(p => new UnitPhotoDraft
                {
                    Url = p.Url,
                    AltText = p.AltText,
                    IsCover = p.IsCover
                })
            ],

            AmenityIds = [.. source.Amenities.Select(a => a.Id)]
        };

        return await CreateAsync(draft, ct);
    }

    /// <summary>
    /// Retira del inventario una unidad que nunca se usó.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Borrado <b>lógico</b>: el filtro global de <c>AppDbContext</c> ya
    /// esconde las filas con <c>IsDeleted</c>, así que desaparece de todas las
    /// consultas sin que ninguna tenga que acordarse.
    /// </para>
    /// <para>
    /// <b>Se comprueban tres tablas y no una.</b> Las reservas son la obvia,
    /// pero una unidad también la citan sus reglas de tarifa y sus bloqueos
    /// manuales, y esas dos no las ve quien mira el historial de reservas. Una
    /// unidad sin ninguna reserva puede tener una temporada alta configurada:
    /// esconderla dejaría esa regla apuntando a algo que ninguna pantalla
    /// vuelve a enseñar, y el día que se reactivara volvería con una tarifa
    /// que nadie recuerda haber puesto.
    /// </para>
    /// </remarks>
    public async Task<UnitResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _db.Units.FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return UnitResult.Failed("La unidad ya no existe.");

        var bookings = await _db.Bookings.CountAsync(b => b.UnitId == id, ct);

        if (bookings > 0)
        {
            return UnitResult.Failed(
                $"«{row.Name}» tiene {bookings} {(bookings == 1 ? "reserva" : "reservas")} "
                + "en su historial. Márcala como inactiva en su lugar.");
        }

        var rules = await _db.RateRules.CountAsync(r => r.UnitId == id, ct);
        var blocks = await _db.ManualBlocks.CountAsync(b => b.UnitId == id, ct);

        if (rules + blocks > 0)
        {
            var parts = new List<string>(2);

            if (rules > 0)
                parts.Add($"{rules} {(rules == 1 ? "regla de tarifa" : "reglas de tarifa")}");

            if (blocks > 0)
                parts.Add($"{blocks} {(blocks == 1 ? "bloqueo" : "bloqueos")}");

            return UnitResult.Failed(
                $"«{row.Name}» todavía tiene {string.Join(" y ", parts)}. "
                + "Quítalos primero o márcala como inactiva.");
        }

        row.IsDeleted = true;
        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Unidad eliminada: {Name} ({Slug}).", row.Name, row.Slug);

        return UnitResult.Succeeded(null);
    }

    /// <summary>
    /// Añade una amenidad al catálogo de la propiedad.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Se escribe al momento y no viaja en el borrador de la unidad</b>, al
    /// revés que las fotos. Una amenidad es del catálogo compartido: crearla
    /// aquí la deja disponible para las otras siete unidades, y meterla en el
    /// borrador significaría que descartar los cambios de esta unidad borrara
    /// una entrada del catálogo que quizá ya usa otra.
    /// </para>
    /// <para>
    /// El duplicado se rechaza sin distinguir mayúsculas. No hay índice único
    /// en <c>core.Amenities.Name</c> —no se añade uno desde una pantalla— pero
    /// «Wi-Fi» y «wi-fi» como dos chips distintos convertirían la rejilla en
    /// una lista de erratas en pocas semanas.
    /// </para>
    /// </remarks>
    public async Task<AmenityResult> CreateAmenityAsync(
        string name,
        CancellationToken ct = default)
    {
        var clean = name?.Trim() ?? "";

        if (clean.Length < 2)
            return AmenityResult.Failed("El nombre de la amenidad necesita al menos 2 caracteres.");

        if (clean.Length > 80)
            return AmenityResult.Failed("El nombre de la amenidad no puede pasar de 80 caracteres.");

        var existing = await _db.Amenities
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Name.ToLower() == clean.ToLower(), ct);

        if (existing is not null)
        {
            return AmenityResult.Failed(
                $"«{existing.Name}» ya está en el catálogo. Búscala en la rejilla.");
        }

        var row = new E.Amenity
        {
            Id = Guid.CreateVersion7(),
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            Name = clean,

            // Sin clave: el icono se adivina del nombre. Pedirla al crear
            // convertiría un campo en dos y la mayoría acertaría sola.
            IconKey = null
        };

        _db.Amenities.Add(row);
        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Amenidad añadida al catálogo: {Name}.", row.Name);

        return AmenityResult.Succeeded(new M.UnitAmenityRef
        {
            Id = row.Id,
            Name = row.Name,
            IconKey = row.IconKey
        });
    }

    // ───────────────────────── Apoyo ─────────────────────────

    /// <summary>
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Repite lo que el formulario ya valida, y debe hacerlo: el formulario
    /// evita el viaje, pero el servicio es quien responde de la regla.
    /// </para>
    /// <para>
    /// Los topes salen de las columnas, no de una opinión: <c>Name</c> y
    /// <c>Slug</c> son <c>NVARCHAR(150)</c>, <c>Description</c> es
    /// <c>NVARCHAR(1500)</c> y <c>BasePrice</c> es <c>decimal(12,2)</c>. La
    /// capacidad la respalda además un <c>CHECK</c> en la base
    /// —<c>MaxAdults &gt;= 1 AND MaxChildren &gt;= 0</c>— y el precio otro
    /// —<c>BasePrice &gt;= 0</c>—: validarlos aquí convierte una violación de
    /// restricción en una frase.
    /// </para>
    /// </remarks>
    private static string? Validate(UnitDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Name))
            return "El nombre de la unidad es obligatorio.";

        if (draft.Name.Trim().Length < 3)
            return "El nombre necesita al menos 3 caracteres.";

        if (draft.Name.Trim().Length > 150)
            return "El nombre no puede pasar de 150 caracteres.";

        if (string.IsNullOrWhiteSpace(draft.Slug))
            return "El identificador web es obligatorio.";

        if (draft.Slug.Trim().Length > 150)
            return "El identificador web no puede pasar de 150 caracteres.";

        if (draft.CategoryId == Guid.Empty)
            return "Elige una categoría para la unidad.";

        if (draft.BasePrice < 0m)
            return "La tarifa base no puede ser negativa.";

        if (draft.BasePrice > 9_999_999m)
            return "La tarifa base no cabe en la columna: el tope es $9,999,999.";

        if (draft.MaxAdults is < 1 or > 30)
            return "Los adultos van entre 1 y 30.";

        if (draft.MaxChildren is < 0 or > 20)
            return "Los menores van entre 0 y 20.";

        if (draft.AreaSqm is { } area && area is < 1 or > 10_000)
            return "El área va entre 1 y 10,000 m². Déjala vacía si no se conoce.";

        if (draft.Description is { Length: > 1500 })
            return "La descripción no puede pasar de 1,500 caracteres.";

        if (draft.Photos.Any(p => string.IsNullOrWhiteSpace(p.Url)))
            return "Hay una foto sin dirección. Quítala o complétala.";

        if (draft.Photos.Any(p => p.Url.Length > 500))
            return "Una de las direcciones de foto pasa de 500 caracteres.";

        if (draft.Photos.Any(p => p.AltText is { Length: > 150 }))
            return "Un texto alternativo pasa de 150 caracteres.";

        return null;
    }

    private async Task<bool> SlugTakenAsync(string slug, Guid? excluding, CancellationToken ct)
    {
        var clean = slug.Trim();

        return await _db.Units
            .AsNoTracking()
            .AnyAsync(u => u.Slug == clean && (excluding == null || u.Id != excluding), ct);
    }

    /// <summary>
    /// «Cabaña Marea (copia)», y «(copia 2)» si aquella ya existe.
    /// </summary>
    /// <remarks>
    /// Se busca el primer hueco libre en vez de pegar un número al azar para
    /// que duplicar dos veces seguidas dé «(copia)» y «(copia 2)» y no dos
    /// nombres que haya que leer enteros para distinguir.
    /// </remarks>
    private async Task<string> UniqueNameAsync(string original, CancellationToken ct)
    {
        var taken = await _db.Units.AsNoTracking().Select(u => u.Name).ToListAsync(ct);
        var names = taken.ToHashSet(StringComparer.CurrentCultureIgnoreCase);

        var candidate = $"{original} (copia)";

        for (var n = 2; names.Contains(candidate) && n < 100; n++)
            candidate = $"{original} (copia {n})";

        // El tope de la columna manda sobre la estética del sufijo.
        return candidate.Length <= 150 ? candidate : candidate[..150];
    }

    private static string? Blank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Las filas de galería, renumeradas y con una sola portada.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>El orden se reescribe aquí y no se confía al borrador.</b> Mover una
    /// foto en el modal deja huecos en la numeración —0, 1, 3— y eso ordena
    /// bien pero hace ilegible cualquier consulta a mano. Se guarda 0..n.
    /// </para>
    /// <para>
    /// <b>Y la portada se fuerza a una.</b> El modal ya solo deja marcar una,
    /// pero nada en la base lo impide: no hay índice filtrado sobre
    /// <c>IsCover</c>. Si llegaran dos, la galería pública elegiría una al
    /// azar según el plan de ejecución. Si no llega ninguna y hay fotos, la
    /// primera pasa a serlo.
    /// </para>
    /// </remarks>
    private static List<E.UnitImage> BuildImages(
        Guid unitId,
        IReadOnlyList<UnitPhotoDraft> photos)
    {
        var coverIndex = photos.ToList().FindIndex(p => p.IsCover);

        if (coverIndex < 0 && photos.Count > 0)
            coverIndex = 0;

        return
        [
            .. photos.Select((p, index) => new E.UnitImage
            {
                Id = Guid.CreateVersion7(),
                UnitId = unitId,
                ImageUrl = p.Url.Trim(),
                AltText = Blank(p.AltText),
                IsCover = index == coverIndex,
                SortOrder = index
            })
        ];
    }

    /// <summary>Las filas de unión, sin repetidos.</summary>
    /// <remarks>
    /// El <c>Distinct</c> no es defensivo de más: la clave primaria de
    /// <c>core.UnitAmenities</c> es <c>(UnitId, AmenityId)</c>, así que un id
    /// repetido en el borrador no da un aviso, da una violación de clave
    /// primaria al guardar.
    /// </remarks>
    private static List<E.UnitAmenity> BuildAmenities(Guid unitId, IReadOnlyList<Guid> amenityIds) =>
    [
        .. amenityIds
            .Distinct()
            .Select(amenityId => new E.UnitAmenity { UnitId = unitId, AmenityId = amenityId })
    ];

    /// <summary>
    /// Pasa un nombre a identificador de URL.
    /// </summary>
    /// <remarks>
    /// Misma implementación que <c>Properties.razor</c>: quita los acentos por
    /// descomposición Unicode en vez de con una tabla de reemplazos, porque
    /// «Cabañas» tiene que dar <c>cabanas</c> y una tabla escrita a mano se
    /// queda corta en cuanto aparece una diéresis.
    /// </remarks>
    public static string Slugify(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        var normalized = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsAsciiLetterOrDigit(ch))
                builder.Append(ch);
            else if (builder.Length > 0 && builder[^1] != '-')
                builder.Append('-');
        }

        var slug = builder.ToString().Trim('-');

        return slug.Length <= 150 ? slug : slug[..150].TrimEnd('-');
    }

    private static M.StayUnit ToModel(E.Unit row, int bookingsEver) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Slug = row.Slug,
        Description = row.Description,
        CategoryId = row.UnitCategoryId,
        CategoryName = row.Category?.Name ?? "Sin categoría",
        BasePrice = row.BasePrice,
        MaxAdults = row.MaxAdults,
        MaxChildren = row.MaxChildren,
        AreaSqm = row.AreaSqm,
        Status = row.Status,

        Photos =
        [
            .. row.Images
                .OrderBy(i => i.SortOrder)
                .Select(i => new M.UnitPhoto
                {
                    Id = i.Id,
                    Url = i.ImageUrl,
                    AltText = i.AltText,
                    IsCover = i.IsCover,
                    SortOrder = i.SortOrder
                })
        ],

        Amenities =
        [
            .. row.Amenities
                .Where(ua => ua.Amenity is not null)
                .Select(ua => new M.UnitAmenityRef
                {
                    Id = ua.Amenity!.Id,
                    Name = ua.Amenity.Name,
                    IconKey = ua.Amenity.IconKey
                })
                .OrderBy(a => a.Name, StringComparer.CurrentCulture)
        ],

        BookingsEver = bookingsEver
    };
}

/// <summary>Una categoría del catálogo, lo justo para un desplegable.</summary>
public readonly record struct UnitCategoryRef(Guid Id, string Name);

/// <summary>Una foto tal y como la edita el modal, antes de ser fila.</summary>
/// <remarks>
/// Sin <c>SortOrder</c>: el orden es la posición en la lista, y llevarlo
/// además como campo daría dos verdades que se contradicen en cuanto alguien
/// reordene sin renumerar.
/// </remarks>
public sealed record UnitPhotoDraft
{
    public required string Url { get; init; }

    public string? AltText { get; init; }

    public bool IsCover { get; init; }
}

/// <summary>Lo que el formulario manda al servicio: las tres pestañas juntas.</summary>
/// <remarks>
/// No lleva <c>Id</c> ni historial de reservas: el primero lo pone el servicio
/// y el segundo es derivado de <c>core.Bookings</c>. Dejarlos aquí invitaría a
/// que algún día se pudiera inventar un historial, que es el fallo que tuvo la
/// semilla con <c>CurrentUses</c> de los cupones.
/// </remarks>
public sealed record UnitDraft
{
    public required string Name { get; init; }

    public required string Slug { get; init; }

    public string? Description { get; init; }

    public required Guid CategoryId { get; init; }

    public required decimal BasePrice { get; init; }

    public required int MaxAdults { get; init; }

    public required int MaxChildren { get; init; }

    public int? AreaSqm { get; init; }

    public required D.UnitStatus Status { get; init; }

    public IReadOnlyList<UnitPhotoDraft> Photos { get; init; } = [];

    public IReadOnlyList<Guid> AmenityIds { get; init; } = [];
}

/// <summary>Resultado de una escritura: la unidad, o por qué no pudo ser.</summary>
/// <remarks>
/// <c>Unit</c> es <c>null</c> en un borrado correcto: la fila ya no se puede
/// leer porque el filtro global la esconde, y devolver la copia en memoria
/// invitaría a pintarla.
/// </remarks>
public sealed record UnitResult(bool Ok, string? Error, M.StayUnit? Unit)
{
    public static UnitResult Succeeded(M.StayUnit? unit) => new(true, null, unit);

    public static UnitResult Failed(string error) => new(false, error, null);
}

/// <summary>Resultado de añadir una amenidad al catálogo.</summary>
public sealed record AmenityResult(bool Ok, string? Error, M.UnitAmenityRef? Amenity)
{
    public static AmenityResult Succeeded(M.UnitAmenityRef amenity) => new(true, null, amenity);

    public static AmenityResult Failed(string error) => new(false, error, null);
}
