using System.Globalization;
using System.Text;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Empty;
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
public sealed class UnitService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly ILogger<UnitService> _log;
    private readonly PrincipalAccessor _principal;
    private readonly AccessGrantCache _grants;

    public UnitService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, ILogger<UnitService> log,
        PrincipalAccessor principal, AccessGrantCache grants)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _log = log;
        _principal = principal;
        _grants = grants;
    }

    /// <summary>
    /// Elige a mano la puerta de una categoría para el panel de inicio; <c>null</c> la devuelve a la regla del precio. Pide editar Unidades.
    /// </summary>
    public async Task SetDoorStyleAsync(Guid categoryId, Features.Dashboard.Models.DoorStyle? style, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (_principal.Current is not { } user || !(await _grants.ForAsync(user)).Allows(ModuleAccess.Units, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil no permite editar las categorías de unidades.");

        if (style is { } chosen && !Enum.IsDefined(chosen))
            throw new InvalidOperationException("Esa puerta no existe.");

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId && c.Catalog == D.CategoryCatalog.Units, ct)
            ?? throw new InvalidOperationException("La categoría no existe o no pertenece a esta propiedad.");

        category.DoorStyle = style;
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Puerta de la categoría {CategoryId}: {Style}.", categoryId, style?.ToString() ?? "según precio");
    }

    /// <summary>
    /// Todo el inventario con su categoría, galería, amenidades e historial.
    /// </summary>
    public async Task<IReadOnlyList<M.StayUnit>> AllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .Include(u => u.Subcategory)
            .Include(u => u.Images)
            .Include(u => u.Amenities)
                .ThenInclude(ua => ua.Amenity)
            .AsSplitQuery()
            .ToListAsync(ct);

        var bookings = await BookingsByUnitAsync(db, ct);

        return
        [
            .. rows
                .Select(row => ToModel(row, bookings.GetValueOrDefault(row.Id)))
                .OrderBy(u => u.Category.SortOrder)
                .ThenBy(u => u.Category.Name, StringComparer.CurrentCulture)
                .ThenBy(u => u.Category.SubcategoryOrder)
                .ThenBy(u => u.Name, StringComparer.CurrentCulture)
        ];
    }

    /// <summary>Las unidades que pasan el filtro.</summary>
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
    private async Task<Dictionary<Guid, int>> BookingsByUnitAsync(AppDbContext db, CancellationToken ct)
    {
        var grouped = await db.Bookings
            .AsNoTracking()
            .GroupBy(b => b.UnitId)
            .Select(g => new { UnitId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return grouped.ToDictionary(x => x.UnitId, x => x.Count);
    }

    /// <summary>
    /// Los cuatro indicadores de la tira, sobre el inventario entero.
    /// </summary>
    public async Task<UnitKpis> CalculateKpisAsync(CancellationToken ct = default) =>
        UnitKpis.From(await AllAsync(ct));

    /// <summary>Las categorías del catálogo, en su orden de siempre.</summary>
    public async Task<IReadOnlyList<UnitCategoryRef>> CategoriesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Categories
            .AsNoTracking()
            .Include(c => c.Subcategories)
            .Where(c => c.Catalog == D.CategoryCatalog.Units)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

        return [.. rows.Select(c => new UnitCategoryRef(CategoryLookup.ToOption(c), c.DoorStyle))];
    }

    /// <summary>
    /// El catálogo entero de amenidades de la propiedad.
    /// </summary>
    public async Task<IReadOnlyList<M.UnitAmenityRef>> AmenityCatalogAsync(
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Amenities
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
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .Include(u => u.Subcategory)
            .Include(u => u.Images)
            .Include(u => u.Amenities)
                .ThenInclude(ua => ua.Amenity)
            .AsSplitQuery()
            .FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return null;

        var bookings = await BookingsByUnitAsync(db, ct);

        return ToModel(row, bookings.GetValueOrDefault(id));
    }

    /// <summary>
    /// Da de alta una unidad con su galería y sus amenidades, de una vez.
    /// </summary>
    public async Task<UnitResult> CreateAsync(UnitDraft draft, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return UnitResult.Failed(problem);

        if (await SlugTakenAsync(db, draft.Slug, excluding: null, ct))
            return UnitResult.Failed($"Ya hay una unidad con el identificador «{draft.Slug}».");

        if (await CategoryProblemAsync(db, _tenant.PropertyId ?? Guid.Empty, draft, ct) is { } wrongCategory)
            return UnitResult.Failed(wrongCategory);

        var id = Guid.CreateVersion7();

        var row = new E.Unit
        {
            Id = id,
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            UnitCategoryId = draft.CategoryId,
            SubcategoryId = draft.SubcategoryId,
            Name = draft.Name.Trim(),
            Slug = draft.Slug.Trim(),
            Description = Blank(draft.Description),
            BasePrice = draft.BasePrice,
            MaxAdults = draft.MaxAdults,
            MaxChildren = draft.MaxChildren,
            AreaSqm = draft.AreaSqm,
            Status = draft.Status
        };

        db.Units.Add(row);
        db.UnitImages.AddRange(BuildImages(id, draft.Photos));
        db.UnitAmenities.AddRange(BuildAmenities(id, draft.AmenityIds));

        try
        {
            await db.SaveChangesAsync(ct);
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
    public async Task<UnitResult> UpdateAsync(
        Guid id,
        UnitDraft draft,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return UnitResult.Failed(problem);

        var row = await db.Units
            .Include(u => u.Images)
            .Include(u => u.Amenities)
            .AsSplitQuery()
            .FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return UnitResult.Failed("La unidad ya no existe.");

        if (await SlugTakenAsync(db, draft.Slug, excluding: id, ct))
            return UnitResult.Failed($"Ya hay otra unidad con el identificador «{draft.Slug}».");

        if (await CategoryProblemAsync(db, row.PropertyId, draft, ct) is { } wrongCategory)
            return UnitResult.Failed(wrongCategory);

        row.UnitCategoryId = draft.CategoryId;
        row.SubcategoryId = draft.SubcategoryId;
        row.Name = draft.Name.Trim();
        row.Slug = draft.Slug.Trim();
        row.Description = Blank(draft.Description);
        row.BasePrice = draft.BasePrice;
        row.MaxAdults = draft.MaxAdults;
        row.MaxChildren = draft.MaxChildren;
        row.AreaSqm = draft.AreaSqm;
        row.Status = draft.Status;

        db.UnitImages.RemoveRange(row.Images);
        db.UnitAmenities.RemoveRange(row.Amenities);
        db.UnitImages.AddRange(BuildImages(id, draft.Photos));
        db.UnitAmenities.AddRange(BuildAmenities(id, draft.AmenityIds));

        try
        {
            await db.SaveChangesAsync(ct);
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
    public async Task<M.StayUnit?> SetStatusAsync(
        Guid id,
        D.UnitStatus status,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.Units.FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return null;

        row.Status = status;
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Unidad {Name} pasa a {Estado}.", row.Name, status);

        return await FindAsync(id, ct);
    }

    /// <summary>
    /// Copia una unidad entera, con su galería y sus amenidades.
    /// </summary>
    public async Task<UnitResult> DuplicateAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var source = await FindAsync(id, ct);

        if (source is null)
            return UnitResult.Failed("La unidad ya no existe.");

        var name = await UniqueNameAsync(db, source.Name, ct);

        var draft = new UnitDraft
        {
            Name = name,
            Slug = Slugify(name),
            Description = source.Description,
            CategoryId = source.Category.Id,
            SubcategoryId = source.Category.SubcategoryId,
            BasePrice = source.BasePrice,
            MaxAdults = source.MaxAdults,
            MaxChildren = source.MaxChildren,
            AreaSqm = source.AreaSqm,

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
    public async Task<UnitResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.Units.FirstOrDefaultAsync(u => u.Id == id, ct);

        if (row is null)
            return UnitResult.Failed("La unidad ya no existe.");

        var bookings = await db.Bookings.CountAsync(b => b.UnitId == id, ct);

        if (bookings > 0)
        {
            return UnitResult.Failed(
                $"«{row.Name}» tiene {bookings} {(bookings == 1 ? "reserva" : "reservas")} "
                + "en su historial. Márcala como inactiva en su lugar.");
        }

        var rules = await db.RateRules.CountAsync(r => r.UnitId == id, ct);
        var blocks = await db.ManualBlocks.CountAsync(b => b.UnitId == id, ct);

        var events = await db.InquiryUnits.CountAsync(x => x.UnitId == id && x.Inquiry!.Status != D.InquiryStatus.Discarded, ct);

        if (rules + blocks + events > 0)
        {
            var parts = new List<string>(3);

            if (events > 0)
                parts.Add($"{events} {(events == 1 ? "evento privado" : "eventos privados")}");

            if (rules > 0)
                parts.Add($"{rules} {(rules == 1 ? "regla de tarifa" : "reglas de tarifa")}");

            if (blocks > 0)
                parts.Add($"{blocks} {(blocks == 1 ? "bloqueo" : "bloqueos")}");

            return UnitResult.Failed(
                $"«{row.Name}» todavía tiene {string.Join(" y ", parts)}. "
                + "Quítalos primero o márcala como inactiva.");
        }

        row.IsDeleted = true;
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Unidad eliminada: {Name} ({Slug}).", row.Name, row.Slug);

        return UnitResult.Succeeded(null);
    }

    /// <summary>
    /// Añade una amenidad al catálogo de la propiedad.
    /// </summary>
    public async Task<AmenityResult> CreateAmenityAsync(
        string name,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var clean = name?.Trim() ?? "";

        if (clean.Length < 2)
            return AmenityResult.Failed("El nombre de la amenidad necesita al menos 2 caracteres.");

        if (clean.Length > 80)
            return AmenityResult.Failed("El nombre de la amenidad no puede pasar de 80 caracteres.");

        var existing = await db.Amenities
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

            IconKey = null
        };

        db.Amenities.Add(row);
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Amenidad añadida al catálogo: {Name}.", row.Name);

        return AmenityResult.Succeeded(new M.UnitAmenityRef
        {
            Id = row.Id,
            Name = row.Name,
            IconKey = row.IconKey
        });
    }

    /// <summary>
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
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

    private async Task<bool> SlugTakenAsync(AppDbContext db, string slug, Guid? excluding, CancellationToken ct)
    {
        var clean = slug.Trim();

        return await db.Units
            .AsNoTracking()
            .AnyAsync(u => u.Slug == clean && (excluding == null || u.Id != excluding), ct);
    }

    /// <summary>
    /// «Cabaña Marea (copia)», y «(copia 2)» si aquella ya existe.
    /// </summary>
    private async Task<string> UniqueNameAsync(AppDbContext db, string original, CancellationToken ct)
    {
        var taken = await db.Units.AsNoTracking().Select(u => u.Name).ToListAsync(ct);
        var names = taken.ToHashSet(StringComparer.CurrentCultureIgnoreCase);

        var candidate = $"{original} (copia)";

        for (var n = 2; names.Contains(candidate) && n < 100; n++)
            candidate = $"{original} (copia {n})";

        return candidate.Length <= 150 ? candidate : candidate[..150];
    }

    private static string? Blank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Las filas de galería, renumeradas y con una sola portada.
    /// </summary>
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
    private static List<E.UnitAmenity> BuildAmenities(Guid unitId, IReadOnlyList<Guid> amenityIds) =>
    [
        .. amenityIds
            .Distinct()
            .Select(amenityId => new E.UnitAmenity { UnitId = unitId, AmenityId = amenityId })
    ];

    /// <summary>
    /// Pasa un nombre a identificador de URL.
    /// </summary>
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

    /// <summary>Por qué no sirve la categoría elegida, o nada si es de este catálogo.</summary>
    private static async Task<string?> CategoryProblemAsync(AppDbContext db, Guid propertyId, UnitDraft draft, CancellationToken ct)
    {
        try
        {
            await CategoryLookup.ResolveAsync(db, D.CategoryCatalog.Units, propertyId, draft.CategoryId, draft.SubcategoryId, ct);
            return null;
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            return ex.Message;
        }
    }

    private static M.StayUnit ToModel(E.Unit row, int bookingsEver) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Slug = row.Slug,
        Description = row.Description,
        Category = CategoryLookup.Tag(row.Category, row.Subcategory),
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

/// <summary>Una categoría del catálogo. <c>DoorStyle</c> vacío = la puerta se deduce del precio.</summary>
public sealed record UnitCategoryRef(D.CategoryOption Option, Features.Dashboard.Models.DoorStyle? DoorStyle = null)
{
    public Guid Id => Option.Id;

    public string Name => Option.Name;
}

/// <summary>Una foto tal y como la edita el modal, antes de ser fila.</summary>
public sealed record UnitPhotoDraft
{
    public required string Url { get; init; }

    public string? AltText { get; init; }

    public bool IsCover { get; init; }
}

/// <summary>Lo que el formulario manda al servicio: las tres pestañas juntas.</summary>
public sealed record UnitDraft
{
    public required string Name { get; init; }

    public required string Slug { get; init; }

    public string? Description { get; init; }

    public required Guid CategoryId { get; init; }

    public Guid? SubcategoryId { get; init; }

    public required decimal BasePrice { get; init; }

    public required int MaxAdults { get; init; }

    public required int MaxChildren { get; init; }

    public int? AreaSqm { get; init; }

    public required D.UnitStatus Status { get; init; }

    public IReadOnlyList<UnitPhotoDraft> Photos { get; init; } = [];

    public IReadOnlyList<Guid> AmenityIds { get; init; } = [];
}

/// <summary>Resultado de una escritura: la unidad, o por qué no pudo ser.</summary>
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
