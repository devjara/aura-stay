using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Properties.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Properties.Services;

/// <summary>
/// Los datos maestros de la propiedad, contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento tampoco está aquí</b>, pero por un motivo distinto al de
/// las otras pantallas: <c>core.Properties</c> es la raíz del aislamiento, no
/// una tabla aislada por él, así que no lleva filtro global. Lo que acota la
/// lectura es <see cref="ITenantContext.PropertyId"/>, que se nombra
/// explícitamente en las dos consultas de este archivo. Sin propiedad en la
/// sesión no se lee ni se escribe nada: un SuperAdmin tendría que elegir
/// cuál, y esa pantalla no existe todavía.
/// </para>
/// <para>
/// No hay alta ni borrado a propósito. Crear una propiedad es montar un hotel
/// entero —semilla, usuarios, unidades, piel pública— y no un formulario de
/// ajustes; dejarlo aquí pondría el botón de borrar el negocio al lado del de
/// cambiar la hora de salida.
/// </para>
/// </remarks>
public sealed class PropertyService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<PropertyService> _log;
    private readonly PrincipalAccessor _principal;
    private readonly AccessGrantCache _grants;

    public PropertyService(AppDbContext db, ITenantContext tenant, ILogger<PropertyService> log,
        PrincipalAccessor principal, AccessGrantCache grants)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
        _principal = principal;
        _grants = grants;
    }

    /// <summary>Qué puede tocar la sesión en esta pantalla.</summary>
    /// <returns>
    /// <c>CanEdit</c>: guardar ajustes (Inventario · editar).
    /// <c>CanEditDiscount</c>: además, el descuento por estancia larga (Tarifas · editar), que es precio.
    /// </returns>
    public async Task<(bool CanEdit, bool CanEditDiscount)> AccessAsync()
    {
        if (_principal.Current is not { } user) return (false, false);
        var grants = await _grants.ForAsync(user);
        var canEdit = grants.Allows(ModuleAccess.Units, AccessLevel.Edit);
        return (canEdit, canEdit && grants.Allows(ModuleAccess.Pricing, AccessLevel.Edit));
    }

    /// <summary>
    /// La propiedad de la sesión, o <c>null</c> si no hay ninguna fijada.
    /// </summary>
    /// <remarks>
    /// Devuelve <c>null</c> en vez de inventar valores por defecto. Es lo
    /// contrario de lo que hace <c>BookingService</c>, y a propósito: allí un
    /// impuesto supuesto deja la pantalla funcionando con un aviso en el log,
    /// mientras que aquí los valores por defecto se enseñarían <b>dentro de un
    /// formulario</b>, y guardarlos escribiría un dato inventado encima del
    /// real.
    /// </remarks>
    public async Task<PropertySettings?> GetAsync(CancellationToken ct = default)
    {
        if (_tenant.PropertyId is not { } propertyId)
        {
            _log.LogWarning(
                "Sesion sin propiedad: no hay ajustes que mostrar en la pantalla de propiedad.");

            return null;
        }

        var row = await _db.Properties
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == propertyId, ct);

        if (row is null)
        {
            _log.LogWarning(
                "La propiedad {PropertyId} de la sesion no existe en core.Properties.", propertyId);

            return null;
        }

        return new PropertySettings
        {
            Id = row.Id,
            Name = row.Name,
            Slug = row.Slug,
            ThemeKey = row.ThemeKey,

            // La columna es CHAR(3)/CHAR(2) de longitud fija, así que SQL
            // Server devuelve el valor rellenado con espacios si alguna vez se
            // escribió corto. Se recortan aquí y no en la vista: un "MX " no
            // casaría con ninguna opción del select y el desplegable saldría
            // en blanco sin decir por qué.
            Currency = row.DefaultCurrency.Trim(),
            Language = row.DefaultLanguage.Trim(),

            CheckInTime = row.CheckInTime,
            CheckOutTime = row.CheckOutTime,
            TaxRatePercent = row.TaxRatePercent,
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
    /// <remarks>
    /// <para>
    /// <b>Lo que se guarda aquí cambia dinero en las reservas siguientes</b>
    /// —el impuesto y el anticipo— pero <b>no</b> toca las ya escritas:
    /// <c>core.Bookings</c> guarda su propio <c>TaxAmount</c> y su
    /// <c>TotalAmount</c>, que son el importe que se cobró. Es la misma razón
    /// por la que un extra vendido conserva su <c>UnitPriceSnapshot</c>.
    /// </para>
    /// <para>
    /// Con el horario pasa lo mismo al revés, y también es lo correcto: las
    /// reservas vivas que <b>no</b> pactaron hora se mueven con la política
    /// nueva, porque heredan la de la casa, y las que sí la pactaron se quedan
    /// como están. Esa distinción es justo para lo que
    /// <c>Bookings.CheckInTime</c> es anulable.
    /// </para>
    /// </remarks>
    public async Task<PropertyResult> SaveAsync(PropertyDraft draft, CancellationToken ct = default)
    {
        if (Validate(draft) is { } problem)
            return PropertyResult.Failed(problem);

        if (_tenant.PropertyId is not { } propertyId)
            return PropertyResult.Failed("La sesión no tiene una propiedad asignada.");

        var row = await _db.Properties.FirstOrDefaultAsync(p => p.Id == propertyId, ct);

        if (row is null)
            return PropertyResult.Failed("La propiedad de la sesión ya no existe.");

        // El slug es único en la base. Se mira antes para dar una frase en vez
        // de una violación de índice, y se vuelve a mirar al capturar el fallo
        // de la base: entre el SELECT y el UPDATE cabe otro usuario.
        var slugTaken = await _db.Properties
            .AnyAsync(p => p.Id != propertyId && p.Slug == draft.Slug, ct);

        if (slugTaken)
            return PropertyResult.Failed($"Ya hay otra propiedad con el identificador «{draft.Slug}».");

        var timesChanged = row.CheckInTime != draft.CheckInTime
                        || row.CheckOutTime != draft.CheckOutTime;

        var taxChanged = row.TaxRatePercent != draft.TaxRatePercent;
        var longStayChanged = row.LongStayMinNights != draft.LongStayMinNights
                           || row.LongStayPercent != draft.LongStayPercent;

        // Se comprueba aquí y no solo en la pantalla: el formulario apagado no
        // impide que alguien mande el circuito con otros valores.
        var (canEdit, canEditDiscount) = await AccessAsync();
        if (!canEdit)
            return PropertyResult.Failed("Tu perfil permite ver la propiedad, pero no cambiar sus ajustes.");
        if (longStayChanged && !canEditDiscount)
            return PropertyResult.Failed("El descuento por estancia larga es precio: cambiarlo pide Tarifas · editar.");

        row.Name = draft.Name;
        row.Slug = draft.Slug;
        row.ThemeKey = draft.ThemeKey;
        row.DefaultCurrency = draft.Currency;
        row.DefaultLanguage = draft.Language;
        row.CheckInTime = draft.CheckInTime;
        row.CheckOutTime = draft.CheckOutTime;
        row.TaxRatePercent = draft.TaxRatePercent;
        row.DepositPercent = draft.DepositPercent;
        row.LongStayMinNights = draft.LongStayMinNights;
        row.LongStayPercent = draft.LongStayPercent;
        row.WhatsAppEnabled = draft.WhatsAppEnabled;

        // Un switch apagado no borra el número. Volver a encenderlo tendría
        // que obligar a teclearlo otra vez, y lo normal es apagarlo una
        // temporada, no cambiar de teléfono.
        row.WhatsAppNumber = string.IsNullOrWhiteSpace(draft.WhatsAppNumber)
            ? null
            : draft.WhatsAppNumber;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudieron guardar los ajustes de la propiedad {PropertyId}.", propertyId);

            return PropertyResult.Failed(
                "No se pudieron guardar los ajustes. Puede que otro usuario acabe de cambiarlos.");
        }

        // Estos dos se registran aparte porque cambian lo que se cobra y lo
        // que recepción le dice al huésped por teléfono. Si mañana una reserva
        // sale con otro impuesto, esta línea del log es la que lo explica.
        if (taxChanged)
            _log.LogInformation("Impuesto de la propiedad: {Tax}%.", draft.TaxRatePercent);

        if (longStayChanged)
        {
            _log.LogInformation(
                "Descuento por estancia larga: {Percent}% desde {Nights} noches. Afecta a las altas siguientes.",
                draft.LongStayPercent, draft.LongStayMinNights);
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
    /// Lo que impide guardar, o <c>null</c> si todo está en orden.
    /// </summary>
    /// <remarks>
    /// Los topes repiten los de la tabla a propósito: <c>Name</c> son 150
    /// caracteres, <c>Slug</c> 100, <c>ThemeKey</c> 50 y los dos porcentajes
    /// son <c>decimal(5,2)</c>, que no admite tres dígitos enteros. Llegar a
    /// la base para que los rechace daría un error ilegible en vez de una
    /// frase.
    /// </remarks>
    private static string? Validate(PropertyDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Name))
            return "El nombre de la propiedad es obligatorio.";

        if (draft.Name.Length > 150)
            return "El nombre no puede pasar de 150 caracteres.";

        if (string.IsNullOrWhiteSpace(draft.Slug))
            return "El identificador en URL es obligatorio.";

        if (draft.Slug.Length > 100)
            return "El identificador no puede pasar de 100 caracteres.";

        if (!PropertyThemes.IsKnown(draft.ThemeKey))
            return "La plantilla web no es una de las cuatro pieles públicas.";

        if (!PropertyCurrencies.IsKnown(draft.Currency))
            return "La moneda base no es una de las admitidas.";

        if (!PropertyLanguages.IsKnown(draft.Language))
            return "El idioma principal no es uno de los admitidos.";

        if (draft.TaxRatePercent is < 0m or > 100m)
            return "El impuesto va entre 0 y 100.";

        if (draft.DepositPercent is < 0m or > 100m)
            return "El anticipo va entre 0 y 100.";

        if (draft.LongStayPercent is < 0m or > 50m)
            return "El descuento por estancia larga va entre 0 y 50 %. Con 0 queda apagado.";

        if (draft.LongStayMinNights is < 2 or > 365)
            return "La estancia larga empieza entre 2 y 365 noches.";

        // El switch encendido sin número deja a las cuatro pieles públicas con
        // un botón de WhatsApp que no lleva a ningún sitio, y ahí no hay nadie
        // mirando el log.
        if (draft.WhatsAppEnabled && !IsUsableWhatsApp(draft.WhatsAppNumber))
            return "Para activar WhatsApp hace falta un número de al menos 8 dígitos, con su código de país.";

        if (draft.WhatsAppNumber is { Length: > 30 })
            return "El número de WhatsApp no puede pasar de 30 caracteres.";

        return null;
    }

    private static bool IsUsableWhatsApp(string? number) =>
        !string.IsNullOrWhiteSpace(number) && number.Count(char.IsDigit) >= 8;
}

/// <summary>Lo que el formulario manda al servicio.</summary>
/// <remarks>
/// No lleva <c>Id</c> ni <c>IsActive</c>. El identificador sale de la sesión,
/// no del formulario —si viniera del cliente, esta pantalla sería la forma de
/// editar la propiedad de otro hotel—, y desactivar la propiedad entera
/// apagaría el panel desde dentro.
/// </remarks>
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
    int LongStayMinNights = 7,
    decimal LongStayPercent = 8m);

/// <summary>Resultado de guardar: los ajustes, o por qué no pudo ser.</summary>
public sealed record PropertyResult(bool Ok, string? Error, PropertySettings? Settings)
{
    public static PropertyResult Succeeded(PropertySettings settings) => new(true, null, settings);

    public static PropertyResult Failed(string error) => new(false, error, null);
}
