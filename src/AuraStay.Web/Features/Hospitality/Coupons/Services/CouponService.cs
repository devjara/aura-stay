using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Coupons.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Coupons.Services;

/// <summary>
/// Cupones contra SQL Server.
/// </summary>
public sealed class CouponService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly IEditGuard _guard;
    private readonly ILogger<CouponService> _log;

    public CouponService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, ILogger<CouponService> log)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _guard = guard;
        _log = log;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Los cupones que pasan el filtro, los más nuevos de vigencia primero.
    /// </summary>
    public async Task<IReadOnlyList<PromoCode>> QueryAsync(
        CouponFilter filter,
        CancellationToken ct = default)
    {
        var all = await AllAsync(ct);

        return [.. all.Where(c => filter.Matches(c, Today))];
    }

    /// <summary>Todo el catálogo, sin filtro de estado.</summary>
    public async Task<IReadOnlyList<PromoCode>> AllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.PromoCodes
            .AsNoTracking()
            .OrderByDescending(p => p.ValidFrom)
            .ThenBy(p => p.Code)
            .Select(p => ToModel(p))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Los cuatro indicadores de la tira.
    /// </summary>
    public async Task<CouponKpis> CalculateKpisAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var all = await AllAsync(ct);

        return new CouponKpis(
            ActiveCount: all.Count(c => c.IsRedeemable(Today)),

            Redemptions: all.Where(c => c.IsActive).Sum(c => c.CurrentUses),

            AtRisk: all.Count(c => c.IsRedeemable(Today) && (c.IsRunningOut || c.IsExpiringSoon(Today))),

            SavingsThisMonth: await SavingsThisMonthAsync(db, ct));
    }

    /// <summary>
    /// Descuento concedido este mes con cupón.
    /// </summary>
    private async Task<decimal> SavingsThisMonthAsync(AppDbContext db, CancellationToken ct)
    {
        var firstOfMonth = new DateTime(Today.Year, Today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonth = firstOfMonth.AddMonths(1);

        return await db.Bookings
            .AsNoTracking()
            .Where(b => b.PromoCodeId != null
                     && b.CreatedAtUtc >= firstOfMonth
                     && b.CreatedAtUtc < nextMonth
                     && (b.Status == D.BookingStatus.Confirmed
                      || b.Status == D.BookingStatus.CheckedIn
                      || b.Status == D.BookingStatus.CheckedOut))
            .SumAsync(b => b.DiscountAmount, ct);
    }

    public async Task<PromoCode?> FindAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.PromoCodes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        return row is null ? null : ToModel(row);
    }

    /// <summary>
    /// Da de alta un cupón. Devuelve el error en castellano si no se pudo.
    /// </summary>
    public async Task<CouponResult> CreateAsync(CouponDraft draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return CouponResult.Failed(problem);

        if (await db.PromoCodes.AnyAsync(p => p.Code == draft.Code, ct))
            return CouponResult.Failed($"Ya existe un cupón con el código {draft.Code}.");

        var row = new E.PromoCode
        {
            Id = Guid.CreateVersion7(),
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            Code = draft.Code,
            DiscountType = draft.Type,
            DiscountValue = draft.Value,
            MinNights = draft.MinNights,
            ValidFrom = draft.ValidFrom,
            ValidTo = draft.ValidTo,
            MaxUses = draft.MaxUses,

            CurrentUses = 0,

            IsActive = draft.IsActive
        };

        db.PromoCodes.Add(row);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudo crear el cupón {Code}.", draft.Code);
            return CouponResult.Failed(
                $"No se pudo guardar el cupón {draft.Code}. Puede que otro usuario acabe de crearlo.");
        }

        _log.LogInformation(
            "Cupón creado: {Code} · {Type} {Value} · {From}–{To} · límite {Max}.",
            row.Code, row.DiscountType, row.DiscountValue,
            row.ValidFrom.ToString("yyyy-MM-dd"), row.ValidTo.ToString("yyyy-MM-dd"),
            row.MaxUses?.ToString() ?? "sin límite");

        return CouponResult.Succeeded(ToModel(row));
    }

    /// <summary>
    /// Guarda cambios en un cupón existente.
    /// </summary>
    public async Task<CouponResult> UpdateAsync(
        Guid id,
        CouponDraft draft,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return CouponResult.Failed(problem);

        var row = await db.PromoCodes.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (row is null)
            return CouponResult.Failed("El cupón ya no existe.");

        if (draft.MaxUses is { } max && max < row.CurrentUses)
        {
            return CouponResult.Failed(
                $"{row.Code} ya se canjeó {row.CurrentUses} "
                + $"{(row.CurrentUses == 1 ? "vez" : "veces")}: el límite no puede ser menor.");
        }

        row.DiscountType = draft.Type;
        row.DiscountValue = draft.Value;
        row.MinNights = draft.MinNights;
        row.ValidFrom = draft.ValidFrom;
        row.ValidTo = draft.ValidTo;
        row.MaxUses = draft.MaxUses;
        row.IsActive = draft.IsActive;

        await db.SaveChangesAsync(ct);

        _log.LogInformation("Cupón actualizado: {Code}.", row.Code);

        return CouponResult.Succeeded(ToModel(row));
    }

    /// <summary>Prende o apaga desde la fila.</summary>
    public async Task<PromoCode?> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.PromoCodes.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (row is null)
            return null;

        row.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Cupón {Code} {Estado}.", row.Code, isActive ? "encendido" : "apagado");

        return ToModel(row);
    }

    /// <summary>
    /// Retira un cupón que nunca se usó.
    /// </summary>
    public async Task<CouponResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.PromoCodes.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (row is null)
            return CouponResult.Failed("El cupón ya no existe.");

        if (row.CurrentUses > 0)
        {
            return CouponResult.Failed(
                $"{row.Code} ya fue redimido {row.CurrentUses} "
                + $"{(row.CurrentUses == 1 ? "vez" : "veces")}. Desactívalo en su lugar.");
        }

        row.IsDeleted = true;
        await db.SaveChangesAsync(ct);

        _log.LogInformation("Cupón eliminado: {Code}.", row.Code);

        return CouponResult.Succeeded(ToModel(row));
    }

    /// <summary>
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
    private static string? Validate(CouponDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Code))
            return "El código es obligatorio.";

        if (draft.Value <= 0m)
            return "El descuento tiene que ser mayor que cero.";

        if (draft.Type == D.DiscountType.Percentage && draft.Value > 100m)
            return "Un descuento en porcentaje no puede pasar del 100%.";

        if (draft.ValidTo < draft.ValidFrom)
            return "La fecha final no puede ser anterior a la inicial.";

        if (draft.MinNights < 1)
            return "El mínimo de noches es al menos 1.";

        if (draft.MaxUses is { } max && max < 1)
            return "El límite de usos tiene que ser al menos 1, o déjalo ilimitado.";

        return null;
    }

    private static PromoCode ToModel(E.PromoCode row) => new()
    {
        Id = row.Id,
        Code = row.Code,
        Type = row.DiscountType,
        Value = row.DiscountValue,
        MinNights = row.MinNights,
        ValidFrom = row.ValidFrom,
        ValidTo = row.ValidTo,
        MaxUses = row.MaxUses,
        CurrentUses = row.CurrentUses,
        IsActive = row.IsActive
    };
}

/// <summary>Lo que el formulario manda al servicio.</summary>
public sealed record CouponDraft(
    string Code,
    D.DiscountType Type,
    decimal Value,
    int MinNights,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    int? MaxUses,
    bool IsActive);

/// <summary>Resultado de una escritura: el cupón, o por qué no pudo ser.</summary>
public sealed record CouponResult(bool Ok, string? Error, PromoCode? Coupon)
{
    public static CouponResult Succeeded(PromoCode coupon) => new(true, null, coupon);

    public static CouponResult Failed(string error) => new(false, error, null);
}
