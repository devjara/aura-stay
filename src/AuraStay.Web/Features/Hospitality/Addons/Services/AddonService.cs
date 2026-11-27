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
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.Addons</c> lleva filtro global
/// por propiedad y por borrado lógico en <c>AppDbContext</c>, así que ninguna
/// lectura de este archivo nombra <c>PropertyId</c> ni <c>IsDeleted</c>. Al
/// escribir sí hace falta la propiedad, y sale de
/// <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Nace contra la base y no contra un mock</b>, como Cupones. La tabla
/// existe entera desde la migración inicial —nombre, descripción, precio,
/// <c>PricingType</c>, activo, borrado lógico— y el conversor del enum a
/// <c>per_stay</c>/<c>per_night</c>/<c>per_guest</c> también. Montar un mock
/// sería inventar un almacén paralelo de algo que ya está guardado.
/// </para>
/// <para>
/// <b>El tipo de cobro es el motivo de esta pantalla.</b> La columna estaba
/// poblada con <c>per_stay</c> en los cinco extras sembrados y no la leía
/// nadie: el mapeo de Reservaciones la descartaba y el motor de precios
/// llevaba su propia tabla escrita a mano. Mientras el reparto no se pueda
/// administrar, un desayuno por huésped y noche se cobra como un cargo único,
/// y la diferencia en una estancia larga es un factor de veinte.
/// </para>
/// </remarks>
public sealed class AddonService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<AddonService> _log;

    public AddonService(AppDbContext db, ITenantContext tenant, ILogger<AddonService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>
    /// Los servicios que pasan el filtro, los más vendidos del mes primero.
    /// </summary>
    /// <remarks>
    /// El filtrado se hace en memoria a propósito, igual que en Cupones: los
    /// predicados son los del modelo, y traducirlos a SQL significaría
    /// escribirlos dos veces. El día que discreparan, la tabla y el aviso de
    /// «ya no entra en el filtro» dirían cosas distintas de la misma fila. Un
    /// catálogo de extras son unas decenas de filas; cuando deje de serlo, la
    /// vuelta es paginar, no duplicar las reglas.
    /// </remarks>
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
    /// <remarks>
    /// <b>Dos consultas y no una por fila.</b> Las ventas viven en
    /// <c>core.BookingAddons</c> y se traen agrupadas de una vez: pedirlas por
    /// servicio sería un viaje a la base por cada fila de la tabla para pintar
    /// una columna. El orden lo pone el dinero del mes, que es la pregunta que
    /// trae quien abre esta pantalla —qué extras convierten—, con el nombre
    /// como desempate para que la lista no baile entre recargas cuando dos
    /// están a cero.
    /// </remarks>
    public async Task<IReadOnlyList<M.Addon>> AllAsync(CancellationToken ct = default)
    {
        var rows = await _db.Addons
            .AsNoTracking()
            .ToListAsync(ct);

        var sales = await SalesByAddonAsync(ct);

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
    /// <remarks>
    /// <para>
    /// <b>Qué cuenta como venta.</b> Solo las reservas confirmadas, alojadas o
    /// ya salidas. Es el mismo criterio con el que <c>CouponService</c> mide
    /// el ahorro del mes, y la consistencia entre las dos pantallas importa
    /// más que cualquiera de las dos opciones: una reserva pendiente puede no
    /// pagarse nunca, y un ingreso por extras que la incluyera prometería un
    /// dinero que todavía no entró.
    /// </para>
    /// <para>
    /// <b>Qué fecha manda.</b> La de creación de la reserva y no la de
    /// entrada, también como en Cupones: el extra se vende al reservar, y
    /// medirlo por la estancia pondría en marzo un traslado que se contrató en
    /// noviembre.
    /// </para>
    /// <para>
    /// <c>SalesEver</c> no lleva filtro de mes porque responde otra pregunta:
    /// si se puede borrar la ficha. Un extra vendido el año pasado sigue
    /// citado por esas reservas aunque este mes no haya movido nada.
    /// </para>
    /// </remarks>
    private async Task<Dictionary<Guid, AddonSales>> SalesByAddonAsync(CancellationToken ct)
    {
        var firstOfMonth = new DateTime(Today.Year, Today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonth = firstOfMonth.AddMonths(1);

        // El join es explícito porque BookingAddon no tiene navegación hacia
        // la reserva, solo la clave. El filtro global de Bookings sigue
        // actuando sobre el lado de la reserva, así que el aislamiento por
        // propiedad lo cubre esa mitad del join.
        var grouped = await (
            from line in _db.BookingAddons.AsNoTracking()
            join booking in _db.Bookings.AsNoTracking() on line.BookingId equals booking.Id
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
    /// <remarks>
    /// Se calculan sobre el catálogo entero, no sobre lo filtrado. El más
    /// vendido se decide por dinero y no por número de ventas: cuarenta cunas
    /// gratis no son el servicio estrella, y un KPI que las coronara mandaría
    /// a gerencia a promocionar lo que no deja margen.
    /// </remarks>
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
        var row = await _db.Addons.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return null;

        var sales = await SalesByAddonAsync(ct);

        return ToModel(row, sales.GetValueOrDefault(id));
    }

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Da de alta un servicio. Devuelve el error en castellano si no se pudo.
    /// </summary>
    /// <remarks>
    /// <b>El nombre repetido se avisa, no se rechaza.</b> No hay índice único
    /// en <c>core.Addons.Name</c> y no se añade uno aquí: «Masaje» de 50
    /// minutos y «Masaje» de 80 son dos fichas legítimas con el mismo nombre
    /// corto, y un índice las prohibiría el día que alguien las necesite. Lo
    /// que sí haría daño es crear un duplicado sin darse cuenta, y de eso
    /// avisa la pantalla antes de guardar.
    /// </remarks>
    public async Task<AddonResult> CreateAsync(AddonDraft draft, CancellationToken ct = default)
    {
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

        _db.Addons.Add(row);

        try
        {
            await _db.SaveChangesAsync(ct);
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
    /// <remarks>
    /// <para>
    /// <b>Aquí sí se puede cambiar el nombre</b>, al revés que el código de un
    /// cupón. Un cupón circula impreso y renombrarlo rompe los que ya están en
    /// la calle; el nombre de un extra es una etiqueta de catálogo, y
    /// corregirle una falta de ortografía no rompe nada: las ventas pasadas
    /// guardan su propio <c>AddonNameSnapshot</c>.
    /// </para>
    /// <para>
    /// <b>Y el precio también</b>, por lo mismo. Subir la cena de $1.800 a
    /// $2.000 no reescribe las 48 ya vendidas, que conservan
    /// <c>UnitPriceSnapshot</c>. Esa es justo la razón de que el snapshot
    /// exista.
    /// </para>
    /// </remarks>
    public async Task<AddonResult> UpdateAsync(
        Guid id,
        AddonDraft draft,
        CancellationToken ct = default)
    {
        if (Validate(draft) is { } problem)
            return AddonResult.Failed(problem);

        var row = await _db.Addons.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return AddonResult.Failed("El servicio ya no existe.");

        row.Name = draft.Name;
        row.Description = draft.Description;
        row.Price = draft.Price;
        row.PricingType = draft.PricingType;
        row.IsActive = draft.IsActive;

        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Servicio premium actualizado: {Name}.", row.Name);

        var sales = await SalesByAddonAsync(ct);

        return AddonResult.Succeeded(ToModel(row, sales.GetValueOrDefault(id)));
    }

    /// <summary>Prende o apaga desde la fila.</summary>
    /// <remarks>
    /// Apagar es la forma correcta de retirar un extra que ya se vendió: deja
    /// de ofrecerse y las reservas que lo contrataron siguen apuntando a una
    /// ficha que existe.
    /// </remarks>
    public async Task<M.Addon?> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        var row = await _db.Addons.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return null;

        row.IsActive = isActive;
        await _db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Servicio premium {Name} {Estado}.", row.Name, isActive ? "encendido" : "apagado");

        var sales = await SalesByAddonAsync(ct);

        return ToModel(row, sales.GetValueOrDefault(id));
    }

    /// <summary>
    /// Retira un servicio que nunca se contrató.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Borrado <b>lógico</b>: el filtro global de <c>AppDbContext</c> ya
    /// esconde las filas con <c>IsDeleted</c>, así que desaparece de todas las
    /// consultas sin que ninguna tenga que acordarse.
    /// </para>
    /// <para>
    /// Se niega si tiene ventas, y la pantalla ya deshabilita el botón en ese
    /// caso. La comprobación se repite aquí porque un botón deshabilitado no
    /// es una garantía: el servicio es el que responde de la regla. Y aquí hace
    /// más falta que en Cupones, porque <b>la base no la respalda</b>: el
    /// <c>DeleteBehavior.Restrict</c> de la FK solo actúa en un borrado
    /// físico, y este no lo es.
    /// </para>
    /// </remarks>
    public async Task<AddonResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _db.Addons.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (row is null)
            return AddonResult.Failed("El servicio ya no existe.");

        var soldEver = await _db.BookingAddons.CountAsync(l => l.AddonId == id, ct);

        if (soldEver > 0)
        {
            return AddonResult.Failed(
                $"«{row.Name}» ya fue contratado en {soldEver} "
                + $"{(soldEver == 1 ? "reserva" : "reservas")}. Desactívalo en su lugar.");
        }

        row.IsDeleted = true;
        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Servicio premium eliminado: {Name}.", row.Name);

        return AddonResult.Succeeded(ToModel(row, AddonSales.None));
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
    /// <b>El precio cero se acepta</b>, al revés que el valor de un cupón. Un
    /// cupón de cero no descuenta nada y solo puede ser un error; un extra de
    /// cero es una cortesía que sigue teniendo que aparecer en el checkout
    /// —la cuna del bebé es el caso real del catálogo— y que recepción tiene
    /// que poder añadir a la reserva. Lo que no se admite es un precio
    /// negativo, que sería un descuento disfrazado de servicio y escaparía a
    /// todo lo que vigila los descuentos.
    /// </para>
    /// </remarks>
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
/// <remarks>
/// No lleva ventas: son derivadas de <c>core.BookingAddons</c> y no se editan
/// desde la pantalla. Dejarlas en el borrador invitaría a que algún día se
/// pudiera inventar un histórico, que es el fallo que tuvo la semilla con
/// <c>CurrentUses</c> de los cupones.
/// </remarks>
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
