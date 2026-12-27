using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace AuraStay.Web.Features.Configuration.Appearance;

public partial class Appearance
{
    private const string LoginView = "login";
    private const string SampleQr = "AURASTAY-QR";

    private static readonly (string Key, string Label)[] BrandViews = [("system", "Sistema"), ("email", "Correo")];
    private static readonly (string Key, string Label)[] GuestViews = [("gate", "Entrada"), ("inside", "Adentro")];
    private static readonly (string Key, string Label)[] PrintViews = [("ticket", "Ticket"), ("menu", "Carta")];

    private static readonly (string Name, string Hex)[] Colors =
    [
        ("Verde azulado", BrandRules.AuraStayColor), ("Bosque", "#2E5A44"), ("Arena", "#8A6B48"),
        ("Grafito", "#1F2937"), ("Costa", "#1D5B79"), ("Terracota", "#B4533C")
    ];

    private readonly Dictionary<LogoVariant, PendingImage> _pending = [];
    private readonly HashSet<LogoVariant> _removed = [];
    private AppearanceDraft _draft = new();
    private BrandStudio? _studio;
    private BrandImage? _savedSquare;
    private LoadFailure? _failure;
    private string _brandView = "system", _guestView = "gate", _printView = "ticket";
    private string _newMessage = "", _qr = "";
    private string? _error;
    private bool _busy;

    private bool Locked => _busy || _studio?.CanEdit != true;
    private bool Dirty => _studio is not null && (_pending.Count > 0 || _removed.Count > 0
        || _draft.ValidColor != _studio.EffectiveColor || _draft.ToSettings() != _studio.Settings);

    private string PreviewColor => _draft.ValidColor ?? _studio?.EffectiveColor ?? BrandRules.AuraStayColor;
    private bool ColorReadable => _draft.ValidColor is { } color && BrandRules.IsReadable(color);
    private string ColorNote => _draft.ValidColor is null
        ? "Escribe un color como #0F766E."
        : ColorReadable ? "El texto blanco se lee bien sobre este color." : "Es un color claro: el texto blanco se leerá mal en los botones.";

    private string LogoUrl => ImageUrl(LogoVariant.Wide) ?? "/assets/images/brand-logos/desktop-logo.svg";
    private string SquareUrl => ImageUrl(LogoVariant.Square) ?? "/assets/images/brand-logos/toggle-logo.svg";
    private string CoverUrl => BrandDefaults.CoverUrl(_draft.Cover, ImageUrl(LogoVariant.Cover));

    private IEnumerable<(string Key, string Name, string Url)> Covers
    {
        get
        {
            yield return ("resort", "Alberca", BrandDefaults.Covers["resort"]);
            yield return ("forest", "Bosque", BrandDefaults.Covers["forest"]);
            yield return ("boutique", "Casa", BrandDefaults.Covers["boutique"]);

            if (ImageUrl(LogoVariant.Cover) is { } own)
                yield return (BrandDefaults.CustomCover, "Mi foto", own);
        }
    }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            await RefreshAsync();
            _draft = AppearanceDraft.From(_studio!);
            _failure = null;
        }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, "la apariencia");
        }
    }

    private async Task RefreshAsync()
    {
        _studio = await Store.GetAsync();
        _savedSquare = _studio.Square is not null && Tenant.PropertyId is { } id ? await BrandCache.SquareLogoAsync(id) : null;
        DrawQr();
    }

    private LogoInfo? Saved(LogoVariant variant) => variant switch
    {
        LogoVariant.Wide => _studio?.Wide,
        LogoVariant.Square => _studio?.Square,
        _ => _studio?.Cover
    };

    private string? ImageUrl(LogoVariant variant) =>
        _pending.TryGetValue(variant, out var image) ? image.PreviewUrl : _removed.Contains(variant) ? null : Saved(variant)?.Url;

    private bool HasImage(LogoVariant variant) => ImageUrl(variant) is not null;

    /// <summary>El QR de muestra, con el logo cuadrado que se está viendo.</summary>
    private void DrawQr()
    {
        var logo = _pending.TryGetValue(LogoVariant.Square, out var image)
            ? new BrandImage(image.ContentType, image.Bytes)
            : _removed.Contains(LogoVariant.Square) ? null : _savedSquare;

        _qr = BrandQr.Svg(SampleQr, "#000000", logo, logo is not null, "QR de muestra");
    }

    private void AddQuickMessage()
    {
        if (_draft.AddQuickMessage(_newMessage))
            _newMessage = "";
    }

    private void RemoveImage(LogoVariant variant)
    {
        _pending.Remove(variant);

        if (Saved(variant) is not null)
            _removed.Add(variant);

        DrawQr();
    }

    private void Discard()
    {
        _pending.Clear();
        _removed.Clear();
        _error = null;
        _newMessage = "";
        _draft = AppearanceDraft.From(_studio!);
        DrawQr();
    }

    private async Task PickAsync(LogoVariant variant, IBrowserFile file)
    {
        if (Locked)
            return;

        _busy = true;
        _error = null;

        try
        {
            var max = BrandingService.MaxBytes(variant);

            if (file.Size > max)
            {
                _error = $"La imagen pesa más de {max / BrandRules.MaxLogoBytes} MB. Redúcela antes de subirla.";
                return;
            }

            var bytes = await ReadAsync(file, max);

            if (BrandRules.DetectImageType(bytes) is not { } type)
            {
                _error = "Tiene que ser una imagen PNG, JPG o WebP.";
                return;
            }

            var (format, side) = variant == LogoVariant.Cover ? ("image/jpeg", 900) : ("image/png", 400);
            var small = await ReadAsync(await file.RequestImageFileAsync(format, side, side), max);

            _pending[variant] = new PendingImage(bytes, type, $"data:{format};base64,{Convert.ToBase64String(small)}");
            _removed.Remove(variant);

            if (variant == LogoVariant.Cover)
                _draft.Cover = BrandDefaults.CustomCover;

            DrawQr();
        }
        catch (Exception ex)
        {
            _error = Log.ReportAction(ex, "No se pudo leer la imagen. Vuelve a intentarlo.");
        }
        finally
        {
            _busy = false;
        }
    }

    private static async Task<byte[]> ReadAsync(IBrowserFile file, int max)
    {
        await using var stream = file.OpenReadStream(max);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    /// <summary>Primero las imágenes y al final el color y los textos. Si algo falla, lo que falta sigue en el borrador.</summary>
    private async Task SaveAsync()
    {
        if (Locked || !Dirty)
            return;

        _busy = true;
        _error = null;

        try
        {
            var logos = _pending.Keys.Concat(_removed).Any(v => v != LogoVariant.Cover);
            _error = await SaveImagesAsync() ?? await Store.SaveAsync(_draft.ColorToSave, _draft.ToSettings());
            await RefreshAsync();

            if (_error is not null)
                return;

            _draft = AppearanceDraft.From(_studio!);
            await Js.InvokeVoidAsync("interop.setCssVariable", "--primary-rgb", BrandRules.RgbTriplet(_studio!.EffectiveColor));
            Toasts.Success(logos ? "Cambios guardados. Recarga la página para ver el logo en el menú." : "Cambios guardados.");
        }
        catch (Exception ex)
        {
            _error = Log.ReportAction(ex, "No se pudieron guardar los cambios. Vuelve a intentarlo.");
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task<string?> SaveImagesAsync()
    {
        foreach (var variant in _removed.ToList())
        {
            if (await Store.RemoveLogoAsync(variant) is { } error)
                return error;

            _removed.Remove(variant);
        }

        foreach (var (variant, image) in _pending.ToList())
        {
            using var stream = new MemoryStream(image.Bytes);

            if (await Store.UploadLogoAsync(variant, stream) is { } error)
                return error;

            _pending.Remove(variant);
        }

        return null;
    }
}
