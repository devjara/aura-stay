using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Properties.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Properties.Services;

/// <summary>
/// Los datos maestros de la propiedad, contra SQL Server.
/// </summary>
public sealed class PropertyService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly ILogger<PropertyService> _log;
    private readonly PrincipalAccessor _principal;
    private readonly AccessGrantCache _grants;
    private readonly PropertyModuleCache _modules;

    public PropertyService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, ILogger<PropertyService> log,
        PrincipalAccessor principal, AccessGrantCache grants, PropertyModuleCache modules)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _log = log;
        _principal = principal;
        _grants = grants;
        _modules = modules;
    }

    /// <summary>Qué puede tocar la sesión en esta pantalla.</summary>
    public async Task<(bool CanEdit, bool CanEditDiscount)> AccessAsync()
    {
        if (_principal.Current is not { } user) return (false, false);
        var grants = await _grants.ForAsync(user);
        var canEdit = grants.Allows(ModuleAccess.Properties, AccessLevel.Edit);
        return (canEdit, canEdit && grants.Allows(ModuleAccess.Pricing, AccessLevel.Edit));
    }

    /// <summary>
    /// La propiedad de la sesión, o <c>null</c> si no hay ninguna fijada.
    /// </summary>
    public async Task<PropertySettings?> GetAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (_tenant.PropertyId is not { } propertyId)
        {
            _log.LogWarning(
                "Sesion sin propiedad: no hay ajustes que mostrar en la pantalla de propiedad.");

            return null;
        }

        var row = await db.Properties
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == propertyId, ct);

        if (row is null)
        {
            _log.LogWarning(
                "La propiedad {PropertyId} de la sesion no existe en core.Properties.", propertyId);

            return null;
        }

        var contracted = await PropertyModuleCache.LoadAsync(db, propertyId, ct);
        var off = await PropertyModuleCache.LoadOffAsync(db, propertyId, ct);

        return new PropertySettings
        {
            Id = row.Id,
            Name = row.Name,
            Slug = row.Slug,
            ThemeKey = row.ThemeKey,
            OwnWebsite = off.Contains(ModuleAccess.Cms),
            WebsiteUrl = row.WebsiteUrl,
            WebsiteContracted = contracted.Contains(LicensedModules.Cms),

            Currency = row.DefaultCurrency.Trim(),
            Language = row.DefaultLanguage.Trim(),
            BookingCodes = new(row.BookingCodeLetters, row.BookingCodeWithYear),

            CheckInTime = row.CheckInTime,
            CheckOutTime = row.CheckOutTime,
            TaxRatePercent = row.TaxRatePercent,
            LodgingTaxMode = row.LodgingTaxMode,
            LodgingTaxPercent = row.LodgingTaxPercent,
            DepositPercent = row.DepositPercent,
            LongStayMinNights = row.LongStayMinNights,
            LongStayPercent = row.LongStayPercent,
            WhatsAppEnabled = row.WhatsAppEnabled,
            WhatsAppNumber = row.WhatsAppNumber,
            IsActive = row.IsActive
        };
    }

    /// <summary>
    /// Guarda los ajustes. Devuelve el error en castellano si no se pudo.
    /// </summary>
    public async Task<PropertyResult> SaveAsync(PropertyDraft draft, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (Validate(draft) is { } problem)
            return PropertyResult.Failed(problem);

        if (_tenant.PropertyId is not { } propertyId)
            return PropertyResult.Failed("La sesión no tiene una propiedad asignada.");

        var row = await db.Properties.FirstOrDefaultAsync(p => p.Id == propertyId, ct);

        if (row is null)
            return PropertyResult.Failed("La propiedad de la sesión ya no existe.");

        var slugTaken = await db.Properties
            .AnyAsync(p => p.Id != propertyId && p.Slug == draft.Slug, ct);

        if (slugTaken)
            return PropertyResult.Failed($"Ya hay otra propiedad con el identificador «{draft.Slug}».");

        var timesChanged = row.CheckInTime != draft.CheckInTime
                        || row.CheckOutTime != draft.CheckOutTime;

        var taxChanged = row.TaxRatePercent != draft.TaxRatePercent
                      || row.LodgingTaxMode != draft.LodgingTaxMode
                      || row.LodgingTaxPercent != draft.LodgingTaxPercent;
        var longStayChanged = row.LongStayMinNights != draft.LongStayMinNights
                           || row.LongStayPercent != draft.LongStayPercent;

        var codesChanged = row.BookingCodeLetters != draft.BookingCodes.Letters
                        || row.BookingCodeWithYear != draft.BookingCodes.WithYear;

        var (canEdit, canEditDiscount) = await AccessAsync();
        if (!canEdit)
            return PropertyResult.Failed("Tu perfil permite ver la propiedad, pero no cambiar sus ajustes.");
        if (longStayChanged && !canEditDiscount)
            return PropertyResult.Failed("El descuento por estancia larga es precio: cambiarlo pide Tarifas · editar.");

        row.Name = draft.Name;
        row.Slug = draft.Slug;
        row.ThemeKey = draft.ThemeKey;
        if (draft.OwnWebsite)
            row.WebsiteUrl = string.IsNullOrWhiteSpace(draft.WebsiteUrl) ? null : draft.WebsiteUrl.Trim();
        row.DefaultCurrency = draft.Currency;
        row.DefaultLanguage = draft.Language;
        row.BookingCodeLetters = draft.BookingCodes.Letters;
        row.BookingCodeWithYear = draft.BookingCodes.WithYear;
        row.CheckInTime = draft.CheckInTime;
        row.CheckOutTime = draft.CheckOutTime;
        row.TaxRatePercent = draft.TaxRatePercent;
        row.LodgingTaxMode = draft.LodgingTaxMode;
        row.LodgingTaxPercent = draft.LodgingTaxPercent;
        row.DepositPercent = draft.DepositPercent;
        row.LongStayMinNights = draft.LongStayMinNights;
        row.LongStayPercent = draft.LongStayPercent;
        row.WhatsAppEnabled = draft.WhatsAppEnabled;

        row.WhatsAppNumber = string.IsNullOrWhiteSpace(draft.WhatsAppNumber)
            ? null
            : draft.WhatsAppNumber;

        var websiteChanged = await SetOwnWebsiteAsync(db, propertyId, draft.OwnWebsite, ct);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudieron guardar los ajustes de la propiedad {PropertyId}.", propertyId);

            return PropertyResult.Failed(
                "No se pudieron guardar los ajustes. Puede que otro usuario acabe de cambiarlos.");
        }

        if (websiteChanged)
            _modules.Invalidate(propertyId);

        if (taxChanged)
            _log.LogInformation("Impuesto de la propiedad: {Tax}%. Impuesto de hospedaje: {Mode}, {LodgingTax}%.",
                draft.TaxRatePercent, draft.LodgingTaxMode, draft.LodgingTaxPercent);

        if (longStayChanged)
        {
            _log.LogInformation(
                "Descuento por estancia larga: {Percent}% desde {Nights} noches. Afecta a las altas siguientes.",
                draft.LongStayPercent, draft.LongStayMinNights);
        }

        if (codesChanged)
        {
            _log.LogInformation(
                "Nomenclatura de reservas: letras {Letters}, con año {WithYear}. Afecta a las altas siguientes.",
                draft.BookingCodes.Letters, draft.BookingCodes.WithYear);
        }

        if (timesChanged)
        {
            _log.LogInformation(
                "Horario de la casa: entrada {In}, salida {Out}. Afecta a las reservas sin hora pactada.",
                draft.CheckInTime, draft.CheckOutTime);
        }

        _log.LogInformation("Ajustes de la propiedad guardados: {Name}.", row.Name);

        return PropertyResult.Succeeded((await GetAsync(ct))!);
    }

    /// <summary>
    /// Apaga o enciende el CMS de la propiedad y lo deja en su bitácora. No borra páginas ni imágenes, ni toca el contrato.
    /// </summary>
    private async Task<bool> SetOwnWebsiteAsync(AppDbContext db, Guid propertyId, bool own, CancellationToken ct)
    {
        var key = ModulesInUse.KeyFor(ModuleAccess.Cms);
        var row = await db.PropertyModules.FirstOrDefaultAsync(m => m.PropertyId == propertyId && m.ModuleKey == key, ct);

        if ((row?.IsEnabled ?? true) != own)
            return false;

        if (row is null)
        {
            row = new PropertyModule { PropertyId = propertyId, ModuleKey = key };
            db.PropertyModules.Add(row);
        }

        row.IsEnabled = !own;

        var user = _principal.Current;
        db.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            ActorUserId = SessionUser.ReadId(user),
            ActorName = SessionUser.ReadFullName(user) ?? "Usuario",
            ActorRole = user?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "",
            Module = ModuleAccess.Cms,
            Action = own ? "Indicó que tiene su propia web: CMS apagado" : "Eligió la web de AuraStay: CMS disponible si está contratado",
            AtUtc = DateTime.UtcNow
        });

        return true;
    }

    /// <summary>
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
    private static string? Validate(PropertyDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Name))
            return "El nombre de la propiedad es obligatorio.";

        if (draft.Name.Length > 150)
            return "El nombre no puede pasar de 150 caracteres.";

        if (string.IsNullOrWhiteSpace(draft.Slug))
            return "El identificador en enlaces es obligatorio.";

        if (draft.Slug.Length > 100)
            return "El identificador no puede pasar de 100 caracteres.";

        if (!PropertyThemes.IsKnown(draft.ThemeKey))
            return "La plantilla web no es una de las cuatro pieles públicas.";

        if (draft.OwnWebsite && OwnWebsite.Problem(draft.WebsiteUrl) is { } websiteProblem)
            return $"Sitio web: {websiteProblem}";

        if (!PropertyCurrencies.IsKnown(draft.Currency))
            return "La moneda base no es una de las admitidas.";

        if (!PropertyLanguages.IsKnown(draft.Language))
            return "El idioma principal no es uno de los admitidos.";

        if (BookingCodeFormat.Problem(draft.BookingCodes.Letters) is { } codeProblem)
            return $"Código de reserva: {codeProblem}";

        if (draft.TaxRatePercent is < 0m or > 100m)
            return "El impuesto va entre 0 y 100.";

        if (LodgingTaxProblem(draft.LodgingTaxMode, draft.LodgingTaxPercent) is { } lodgingTaxProblem)
            return lodgingTaxProblem;

        if (draft.DepositPercent is < 0m or > 100m)
            return "El anticipo va entre 0 y 100.";

        if (draft.LongStayPercent is < 0m or > 50m)
            return "El descuento por estancia larga va entre 0 y 50 %. Con 0 queda apagado.";

        if (draft.LongStayMinNights is < 2 or > 365)
            return "La estancia larga empieza entre 2 y 365 noches.";

        if (draft.WhatsAppEnabled && !IsUsableWhatsApp(draft.WhatsAppNumber))
            return "Para activar WhatsApp hace falta un número de al menos 8 dígitos, con su código de país.";

        if (draft.WhatsAppNumber is { Length: > 30 })
            return "El número de WhatsApp no puede pasar de 30 caracteres.";

        return null;
    }

    /// <summary>Por qué no sirve el impuesto de hospedaje, o <c>null</c> si está bien.</summary>
    public static string? LodgingTaxProblem(LodgingTaxMode mode, decimal percent) => mode switch
    {
        LodgingTaxMode.None => percent == 0m ? null : "Si no cobras impuesto de hospedaje, su porcentaje es 0.",
        LodgingTaxMode.Included or LodgingTaxMode.Added => percent is > 0m and <= 100m ? null : "Escribe el porcentaje del impuesto de hospedaje, mayor que 0 y hasta 100.",
        _ => "Elige cómo cobras el impuesto de hospedaje."
    };

    private static bool IsUsableWhatsApp(string? number) =>
        !string.IsNullOrWhiteSpace(number) && number.Count(char.IsDigit) >= 8;
}

/// <summary>Lo que el formulario manda al servicio.</summary>
public sealed record PropertyDraft(
    string Name,
    string Slug,
    string ThemeKey,
    string Currency,
    string Language,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    decimal TaxRatePercent,
    decimal DepositPercent,
    bool WhatsAppEnabled,
    string? WhatsAppNumber,
    BookingCodeFormat BookingCodes,
    int LongStayMinNights = 7,
    decimal LongStayPercent = 8m,
    bool OwnWebsite = false,
    string? WebsiteUrl = null,
    LodgingTaxMode LodgingTaxMode = LodgingTaxMode.None,
    decimal LodgingTaxPercent = 0m);

/// <summary>Resultado de guardar: los ajustes, o por qué no pudo ser.</summary>
public sealed record PropertyResult(bool Ok, string? Error, PropertySettings? Settings)
{
    public static PropertyResult Succeeded(PropertySettings settings) => new(true, null, settings);

    public static PropertyResult Failed(string error) => new(false, error, null);
}
