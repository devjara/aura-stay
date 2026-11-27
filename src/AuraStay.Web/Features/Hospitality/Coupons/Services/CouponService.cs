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
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.PromoCodes</c> lleva filtro
/// global por propiedad y por borrado lógico en <c>AppDbContext</c>, así que
/// ninguna lectura de este archivo nombra <c>PropertyId</c> ni
/// <c>IsDeleted</c>. Al escribir sí hace falta la propiedad, y sale de
/// <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Nace ya contra la base y no contra un mock</b>, al revés que Reglas de
/// tarifa o Disponibilidad. No es incoherencia: aquellas pantallas manejan
/// datos que el modelo relacional todavía no tenía, mientras que aquí la tabla
/// existe con todas sus columnas desde la migración inicial. Montar un mock
/// sería inventar un almacén paralelo de algo que ya está guardado, y luego
/// migrarlo.
/// </para>
/// </remarks>
public sealed class CouponService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<CouponService> _log;

    public CouponService(AppDbContext db, ITenantContext tenant, ILogger<CouponService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>
    /// Los cupones que pasan el filtro, los más nuevos de vigencia primero.
    /// </summary>
    /// <remarks>
    /// El filtrado se hace en memoria a propósito. Los predicados de estado
    /// —canjeable, agotado, por vencer— son los derivados de
    /// <see cref="PromoCode"/>, y traducirlos a SQL significaría escribirlos
    /// dos veces: la versión del modelo y la versión de la consulta. El día
    /// que discreparan, la tabla y el aviso de «ya no entra en el filtro»
    /// dirían cosas distintas sobre la misma fila. Un catálogo de cupones son
    /// decenas de filas, no millones; cuando deje de serlo, la vuelta es poner
    /// paginación, no duplicar las reglas.
    /// </remarks>
    public async Task<IReadOnlyList<PromoCode>> QueryAsync(
        CouponFilter filter,
        CancellationToken ct = default)
    {
        var all = await AllAsync(ct);

        return [.. all.Where(c => filter.Matches(c, Today))];
    }

    /// <summary>Todo el catálogo, sin filtro de estado.</summary>
    public async Task<IReadOnlyList<PromoCode>> AllAsync(CancellationToken ct = default) =>
        await _db.PromoCodes
            .AsNoTracking()
            .OrderByDescending(p => p.ValidFrom)
            .ThenBy(p => p.Code)
            .Select(p => ToModel(p))
            .ToListAsync(ct);

    /// <summary>
    /// Los cuatro indicadores de la tira.
    /// </summary>
    /// <remarks>
    /// Se calculan sobre el catálogo entero, no sobre lo filtrado. El ahorro
    /// del mes es la única cifra que no sale de esta tabla: vive en las
    /// reservas, que es donde el descuento se concedió de verdad.
    /// </remarks>
    public async Task<CouponKpis> CalculateKpisAsync(CancellationToken ct = default)
    {
        var all = await AllAsync(ct);

        return new CouponKpis(
            ActiveCount: all.Count(c => c.IsRedeemable(Today)),

            // Solo de los activos: los canjes de una campaña ya retirada son
            // historia, y sumarlos haría que el número nunca bajara.
            Redemptions: all.Where(c => c.IsActive).Sum(c => c.CurrentUses),

            AtRisk: all.Count(c => c.IsRedeemable(Today) && (c.IsRunningOut || c.IsExpiringSoon(Today))),

            SavingsThisMonth: await SavingsThisMonthAsync(ct));
    }

    /// <summary>
    /// Descuento concedido este mes con cupón.
    /// </summary>
    /// <remarks>
    /// Se cuentan las reservas <b>confirmadas o ya alojadas</b> y se exige
    /// <c>PromoCodeId</c>: <c>DiscountAmount</c> también recoge el descuento
    /// por estancia larga, que no lo otorgó ningún cupón. Sumar todo haría que
    /// este KPI se atribuyera un ahorro que las campañas no dieron.
    ///
    /// La fecha que manda es la de creación de la reserva y no la de entrada:
    /// el ahorro se concede al reservar, y medirlo por la estancia pondría en
    /// diciembre un cupón que se canjeó en septiembre.
    /// </remarks>
    private async Task<decimal> SavingsThisMonthAsync(CancellationToken ct)
    {
        var firstOfMonth = new DateTime(Today.Year, Today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonth = firstOfMonth.AddMonths(1);

        return await _db.Bookings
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
        var row = await _db.PromoCodes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        return row is null ? null : ToModel(row);
    }

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Da de alta un cupón. Devuelve el error en castellano si no se pudo.
    /// </summary>
    /// <remarks>
    /// El código único por propiedad lo garantiza un índice, no esta
    /// comprobación: entre el <c>SELECT</c> y el <c>INSERT</c> cabe otro
    /// usuario. Se mira antes de todas formas para poder dar un mensaje que se
    /// entienda en vez de una violación de índice, y se vuelve a mirar al
    /// capturar el fallo de la base.
    /// </remarks>
    public async Task<CouponResult> CreateAsync(CouponDraft draft, CancellationToken ct = default)
    {
        if (Validate(draft) is { } problem)
            return CouponResult.Failed(problem);

        if (await _db.PromoCodes.AnyAsync(p => p.Code == draft.Code, ct))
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

            // Un cupón nace sin canjear. No se toma del borrador aunque el
            // registro lo lleve: el contador lo mantiene el alta de reservas
            // al redimir, y dejar que la pantalla lo escribiera permitiría
            // inventar un histórico.
            CurrentUses = 0,

            IsActive = draft.IsActive
        };

        _db.PromoCodes.Add(row);

        try
        {
            await _db.SaveChangesAsync(ct);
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
    /// <remarks>
    /// <b>El código no se cambia.</b> Está impreso en anuncios y pegado en
    /// conversaciones; renombrarlo rompería los que ya circulan sin dejar
    /// rastro de que existieron. Para cambiarlo está duplicar y apagar el
    /// viejo, que deja los dos.
    ///
    /// <b>El límite de usos no puede bajar de lo ya canjeado</b>, y no por
    /// gusto: la restricción <c>CK_PromoCodes_Uses</c> lo rechazaría con un
    /// error de base que nadie entendería.
    /// </remarks>
    public async Task<CouponResult> UpdateAsync(
        Guid id,
        CouponDraft draft,
        CancellationToken ct = default)
    {
        if (Validate(draft) is { } problem)
            return CouponResult.Failed(problem);

        var row = await _db.PromoCodes.FirstOrDefaultAsync(p => p.Id == id, ct);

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

        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Cupón actualizado: {Code}.", row.Code);

        return CouponResult.Succeeded(ToModel(row));
    }

    /// <summary>Prende o apaga desde la fila.</summary>
    public async Task<PromoCode?> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        var row = await _db.PromoCodes.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (row is null)
            return null;

        row.IsActive = isActive;
        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Cupón {Code} {Estado}.", row.Code, isActive ? "encendido" : "apagado");

        return ToModel(row);
    }

    /// <summary>
    /// Retira un cupón que nunca se usó.
    /// </summary>
    /// <remarks>
    /// Borrado <b>lógico</b>: el filtro global de <c>AppDbContext</c> ya
    /// esconde las filas con <c>IsDeleted</c>, así que desaparece de todas las
    /// consultas sin que ninguna tenga que acordarse.
    ///
    /// Se niega si tiene canjes, y la pantalla ya deshabilita el botón en ese
    /// caso. La comprobación se repite aquí porque un botón deshabilitado no
    /// es una garantía: el servicio es el que responde de la regla.
    /// </remarks>
    public async Task<CouponResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _db.PromoCodes.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (row is null)
            return CouponResult.Failed("El cupón ya no existe.");

        if (row.CurrentUses > 0)
        {
            return CouponResult.Failed(
                $"{row.Code} ya fue redimido {row.CurrentUses} "
                + $"{(row.CurrentUses == 1 ? "vez" : "veces")}. Desactívalo en su lugar.");
        }

        row.IsDeleted = true;
        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Cupón eliminado: {Code}.", row.Code);

        return CouponResult.Succeeded(ToModel(row));
    }

    // ───────────────────────── Apoyo ─────────────────────────

    /// <summary>
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
    /// <remarks>
    /// Repite lo que el formulario ya valida, y debe hacerlo: el formulario
    /// evita el viaje, pero las dos restricciones de la tabla
    /// —<c>CK_PromoCodes_Span</c> y <c>CK_PromoCodes_Uses</c>— las hace
    /// cumplir la base, y llegar hasta ella para que las rechace daría un
    /// error ilegible en vez de una frase.
    /// </remarks>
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
/// <remarks>
/// No lleva <c>CurrentUses</c>: el contador no es editable desde la pantalla,
/// y dejarlo en el borrador invitaría a que algún día lo fuera.
/// </remarks>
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
