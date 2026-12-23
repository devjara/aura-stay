using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Addons.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;
using M = AuraStay.Web.Features.Hospitality.Addons.Models;

namespace AuraStay.Web.Features.Hospitality.Addons.Services;

/// <summary>
/// Servicios premium contra SQL Server.
/// </summary>
public sealed class AddonService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly IEditGuard _guard;
    private readonly ILogger<AddonService> _log;

    public AddonService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, ILogger<AddonService> log)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _guard = guard;
        _log = log;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Los servicios que pasan el filtro, los más vendidos del mes primero.
    /// </summary>
    public async Task<IReadOnlyList<M.Addon>> QueryAsync(
        AddonFilter filter,
        CancellationToken ct = default)
    {
        var all = await AllAsync(ct);

        return [.. all.Where(filter.Matches)];
    }

    /// <summary>
    /// Todo el catálogo con sus ventas, sin filtro de estado.
    /// </summary>
    public async Task<IReadOnlyList<M.Addon>> AllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Addons
            .AsNoTracking()
            .ToListAsync(ct);

        var sales = await SalesByAddonAsync(db, ct);

        return
        [
            .. rows
                .Select(row => ToModel(row, sales.GetValueOrDefault(row.Id)))
                .OrderByDescending(a => a.RevenueThisMonth)
                .ThenByDescending(a => a.SalesThisMonth)
                .ThenBy(a => a.Name, StringComparer.CurrentCulture)
        ];
    }

    /// <summary>
    /// Ventas por servicio: las del mes y las de siempre, en una consulta.
    /// </summary>
    private async Task<Dictionary<Guid, AddonSales>> SalesByAddonAsync(AppDbContext db, CancellationToken ct)
    {
        var firstOfMonth = new DateTime(Today.Year, Today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonth = firstOfMonth.AddMonths(1);

        var grouped = await (
            from line in db.BookingAddons.AsNoTracking()
            join booking in db.Bookings.AsNoTracking() on line.BookingId equals booking.Id
            where booking.Status == D.BookingStatus.Confirmed
               || booking.Status == D.BookingStatus.CheckedIn
               || booking.Status == D.BookingStatus.CheckedOut
            group new { line, booking } by line.AddonId into g
            select new
            {
                AddonId = g.Key,
                SalesEver = g.Count(),
                SalesThisMonth = g.Count(x =>
                    x.booking.CreatedAtUtc >= firstOfMonth && x.booking.CreatedAtUtc < nextMonth),
                RevenueThisMonth = g.Sum(x =>
                    x.booking.CreatedAtUtc >= firstOfMonth && x.booking.CreatedAtUtc < nextMonth
                        ? x.line.LineTotal
                        : 0m)
            })
            .ToListAsync(ct);

        return grouped.ToDictionary(
            x => x.AddonId,
            x => new AddonSales(x.SalesThisMonth, x.RevenueThisMonth, x.SalesEver));
    }

    /// <summary>
    /// Los cuatro indicadores de la tira.
    /// </summary>
    public async Task<AddonKpis> CalculateKpisAsync(CancellationToken ct = default)
    {
        var all = await AllAsync(ct);

        var top = all
            .Where(a => a.SalesThisMonth > 0)
            .OrderByDescending(a => a.RevenueThisMonth)
            .ThenByDescending(a => a.SalesThisMonth)
            .FirstOrDefault();

        return new AddonKpis(
            ActiveCount: all.Count(a => a.IsActive),
            SalesThisMonth: all.Sum(a => a.SalesThisMonth),
            RevenueThisMonth: all.Sum(a => a.RevenueThisMonth),
            TopSeller: top is null
                ? null
                : new TopAddon(top.Name, top.SalesThisMonth, top.RevenueThisMonth));
    }

    public async Task<M.Addon?> FindAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.Addons.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return null;

        var sales = await SalesByAddonAsync(db, ct);

        return ToModel(row, sales.GetValueOrDefault(id));
    }

    /// <summary>
    /// Da de alta un servicio. Devuelve el error en castellano si no se pudo.
    /// </summary>
    public async Task<AddonResult> CreateAsync(AddonDraft draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return AddonResult.Failed(problem);

        var row = new E.Addon
        {
            Id = Guid.CreateVersion7(),
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            Name = draft.Name,
            Description = draft.Description,
            Price = draft.Price,
            PricingType = draft.PricingType,
            IsActive = draft.IsActive
        };

        db.Addons.Add(row);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudo crear el servicio premium {Name}.", draft.Name);
            return AddonResult.Failed($"No se pudo guardar «{draft.Name}». Inténtalo de nuevo.");
        }

        _log.LogInformation(
            "Servicio premium creado: {Name} · {Price} {Pricing} · {Estado}.",
            row.Name, row.Price, row.PricingType, row.IsActive ? "activo" : "inactivo");

        return AddonResult.Succeeded(ToModel(row, AddonSales.None));
    }

    /// <summary>
    /// Guarda cambios en un servicio existente.
    /// </summary>
    public async Task<AddonResult> UpdateAsync(
        Guid id,
        AddonDraft draft,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return AddonResult.Failed(problem);

        var row = await db.Addons.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return AddonResult.Failed("El servicio ya no existe.");

        row.Name = draft.Name;
        row.Description = draft.Description;
        row.Price = draft.Price;
        row.PricingType = draft.PricingType;
        row.IsActive = draft.IsActive;

        await db.SaveChangesAsync(ct);

        _log.LogInformation("Servicio premium actualizado: {Name}.", row.Name);

        var sales = await SalesByAddonAsync(db, ct);

        return AddonResult.Succeeded(ToModel(row, sales.GetValueOrDefault(id)));
    }

    /// <summary>Prende o apaga desde la fila.</summary>
    public async Task<M.Addon?> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.Addons.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return null;

        row.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Servicio premium {Name} {Estado}.", row.Name, isActive ? "encendido" : "apagado");

        var sales = await SalesByAddonAsync(db, ct);

        return ToModel(row, sales.GetValueOrDefault(id));
    }

    /// <summary>
    /// Retira un servicio que nunca se contrató.
    /// </summary>
    public async Task<AddonResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.Addons.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return AddonResult.Failed("El servicio ya no existe.");

        var soldEver = await db.BookingAddons.CountAsync(l => l.AddonId == id, ct);

        if (soldEver > 0)
        {
            return AddonResult.Failed(
                $"«{row.Name}» ya fue contratado en {soldEver} "
                + $"{(soldEver == 1 ? "reserva" : "reservas")}. Desactívalo en su lugar.");
        }

        row.IsDeleted = true;
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Servicio premium eliminado: {Name}.", row.Name);

        return AddonResult.Succeeded(ToModel(row, AddonSales.None));
    }

    /// <summary>
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
    private static string? Validate(AddonDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Name))
            return "El nombre del servicio es obligatorio.";

        if (draft.Name.Trim().Length < 3)
            return "El nombre necesita al menos 3 caracteres.";

        if (draft.Price < 0m)
            return "El precio no puede ser negativo. Déjalo en cero si es una cortesía.";

        if (draft.Price > 1_000_000m)
            return "El precio no puede pasar de $1,000,000.";

        if (!Enum.IsDefined(draft.PricingType))
            return "El tipo de cobro no es válido.";

        return null;
    }

    private static M.Addon ToModel(E.Addon row, AddonSales sales) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Description = row.Description,
        Price = row.Price,
        PricingType = row.PricingType,
        IsActive = row.IsActive,
        SalesThisMonth = sales.ThisMonth,
        RevenueThisMonth = sales.RevenueThisMonth,
        SalesEver = sales.Ever
    };
}

/// <summary>Las ventas de un servicio, tal y como salen de la consulta agrupada.</summary>
internal readonly record struct AddonSales(int ThisMonth, decimal RevenueThisMonth, int Ever)
{
    public static readonly AddonSales None = new(0, 0m, 0);
}

/// <summary>Lo que el formulario manda al servicio.</summary>
public sealed record AddonDraft(
    string Name,
    string? Description,
    decimal Price,
    D.AddonPricingType PricingType,
    bool IsActive);

/// <summary>Resultado de una escritura: el servicio, o por qué no pudo ser.</summary>
public sealed record AddonResult(bool Ok, string? Error, M.Addon? Addon)
{
    public static AddonResult Succeeded(M.Addon addon) => new(true, null, addon);

    public static AddonResult Failed(string error) => new(false, error, null);
}
