using Microsoft.AspNetCore.Components.Forms;
using AuraStay.Web.Common.Ui.Empty;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;

namespace AuraStay.Web.Features.Configuration.Appearance;

public partial class Appearance
{
    private BrandStudioDraft _draft = new();
    private BrandStudio? _studio;
    private BrandImage? _squareImage;
    [Inject] private BrandingCache BrandCache { get; set; } = default!;
    [Inject] private AuraStay.Web.Common.Persistence.ITenantContext BrandTenant { get; set; } = default!;
    private const string PreviewPayload = "AURASTAY-QR";
    private string QrPreview => BrandQr.Svg(PreviewPayload,
        BrandQr.ModuleColor(PreviewColor, _draft.QrUseBrandColor, QrMedium.Screen),
        _draft.QrShowLogo ? _squareImage : null, false, "QR de muestra: AURASTAY-QR");
    private ElementReference _previewElement;
    private string _previewChannel = "admin", _contactTab = "login";
    private string BubbleColor { get => _draft.NeutralBubbles ? "neutral" : "primary"; set => _draft.NeutralBubbles = value == "neutral"; }
    private string LiveLogo => PreviewUrl(LogoVariant.Wide) ?? _brand?.Wide?.Url ?? "/assets/images/brand-logos/desktop-logo.svg";
    private string MonochromeLogo => _draft.AutoMonochrome ? _brand?.Square?.Url ?? LiveLogo : _draft.MonochromeLogo ?? LiveLogo;
    private static readonly (string Name, string ShortName, string Color)[] Presets =
    [
        ("AuraStay Teal", "AuraStay", "#0F766E"), ("Bosque Cabañas", "Bosque", "#2E5A44"),
        ("Arena Boutique", "Arena", "#9A7B56"), ("Obsidiana", "Obsidiana", "#1F2937"),
        ("Costa Azul", "Costa", "#1D5B79"), ("Terracota", "Terracota", "#B4533C")
    ];
    private static readonly (int Value, string Label)[] Radii = [(2, "Arquitectónico"), (8, "Suave"), (14, "Redondeado")];
    private static readonly (string Key, string Label, string Icon)[] ContactTabs = [("login", "Pantalla de Login", "ri-login-box-line"), ("guest", "Portal del Huésped", "ri-smartphone-line"), ("ticket", "Tickets Térmicos", "ri-receipt-line")];
    private static readonly (string Label, string Url)[] Covers = [("Resort / Playa", "/assets/images/aurastay/auth-resort.webp"), ("Cabañas / Bosque", "/assets/images/aurastay/brand-forest.svg"), ("Boutique / Arquitectura", "/assets/images/aurastay/brand-boutique.svg")];
    private void OnNativeColor(ChangeEventArgs args) => _color = args.Value?.ToString() ?? _color;
    private void SetPreviewChannel(string channel) => _previewChannel = channel;
    private void SetTicketWidth(int width) { if (!_busy && _brand?.CanEdit == true) _draft.TicketWidth = width; }
    private void SetContactTab(string tab) { _contactTab = tab; _previewChannel = tab; }
    private void SampleAction() => Toasts.Success("Esta muestra permite revisar tu marca. Los botones operativos se usan en la pantalla correspondiente.");
    private async Task SaveTouchpoints()
    {
        if (_busy || _brand?.CanEdit != true) return;
        await ChangeAsync(async () =>
        {
            var error = await Store.SaveStudioAsync(_draft.ToSettings());
            if (error is not null) return error;
            _studio = await Store.GetStudioAsync();
            _draft = BrandStudioDraft.FromStudio(_studio);
            await Js.InvokeVoidAsync("interop.setCssVariable", "--brand-radius", $"{_draft.Radius}px");
            await Js.InvokeVoidAsync("interop.setCssVariable", "--brand-font-heading", _draft.TitleFont);
            await Js.InvokeVoidAsync("interop.setCssVariable", "--brand-font-body", _draft.BodyFont);
            return null;
        }, "Ajustes de marca guardados para el negocio.");
    }
    private void SelectCover(string url)
    {
        if (_busy || _brand?.CanEdit != true) return;
        _draft.CoverKey = BrandDefaults.Covers.First(x => x.Value == url).Key;
        _draft.Cover = url;
    }
    private void SelectCustomCover()
    {
        if (_busy || _brand?.CanEdit != true || _studio?.Cover is null) return;
        _draft.CoverKey = BrandDefaults.CustomCover;
        _draft.Cover = _studio.Cover.Url;
    }
    private async Task ShowContactPreviewAsync()
    {
        _previewChannel = _contactTab;
        await _previewElement.FocusAsync();
    }
    private async Task SelectMonochromeAsync(InputFileChangeEventArgs args)
    {
        await UploadAssetAsync(LogoVariant.Monochrome, args.File);
    }
    private async Task SelectCoverAsync(InputFileChangeEventArgs args)
    {
        await UploadAssetAsync(LogoVariant.Cover, args.File);
        _previewChannel = "login";
    }
    private async Task UploadAssetAsync(LogoVariant variant, IBrowserFile file)
    {
        if (_busy || _brand?.CanEdit != true) return;
        var limit = variant == LogoVariant.Cover ? BrandDefaults.MaxCoverBytes : BrandRules.MaxLogoBytes;
        if (file.Size > limit) { _error = $"La imagen supera el límite de {limit / BrandRules.MaxLogoBytes} MB."; return; }
        await ChangeAsync(async () =>
        {
            await using var stream = file.OpenReadStream(limit + 1);
            var error = await Store.UploadLogoAsync(variant, stream);
            if (error is null) await RefreshAssetAsync(variant);
            return error;
        }, "Imagen guardada para el negocio.");
    }
    private async Task RemoveAssetAsync(LogoVariant variant)
    {
        if (_busy || _brand?.CanEdit != true) return;
        await ChangeAsync(async () =>
        {
            var error = await Store.RemoveLogoAsync(variant);
            if (error is null) await RefreshAssetAsync(variant);
            return error;
        }, "Imagen retirada del negocio.");
    }
    private async Task RefreshAssetAsync(LogoVariant variant)
    {
        _studio = await Store.GetStudioAsync();
        if (variant == LogoVariant.Cover)
        {
            _draft.CoverKey = _studio.Settings.LoginCover;
            _draft.Cover = BrandDefaults.CoverUrl(_draft.CoverKey, _studio.Cover?.Url);
        }
        else
        {
            _draft.AutoMonochrome = _studio.Settings.AutoMonochrome;
            _draft.MonochromeLogo = _studio.Monochrome?.Url;
        }
    }
    private Branding? _brand;
    private string _color = BrandRules.AuraStayColor;
    private string? _error;
    private LoadFailure? _failure;
    private bool _busy;
    private readonly Dictionary<LogoVariant, (byte[] Bytes, string Preview)> _pendingLogos = [];
    private string? PreviewUrl(LogoVariant variant) => _pendingLogos.TryGetValue(variant, out var logo) ? logo.Preview : null;
    private void CancelLogo(LogoVariant variant) { if (!_busy) _pendingLogos.Remove(variant); }
    private bool ColorValid => !string.IsNullOrWhiteSpace(_color) && BrandRules.TryNormalizeColor(_color, out _);
    private string PreviewColor => ColorValid && BrandRules.TryNormalizeColor(_color, out var color) ? color! : _brand?.EffectiveColor ?? BrandRules.AuraStayColor;

    protected override Task OnInitializedAsync() => LoadAsync();
    private async Task LoadAsync()
    {
        if (_busy) return;
        _busy = true; _error = null;
        try
        {
            var brand = await Store.GetAsync();
            var studio = await Store.GetStudioAsync();
            _brand = brand; _studio = studio; _color = brand.EffectiveColor;
            _draft = BrandStudioDraft.FromStudio(studio);
            if (BrandTenant.PropertyId is { } id) _squareImage = await BrandCache.ImageAsync(id, LogoVariant.Square);
            _failure = null;
        }
        catch (Exception ex) { _failure = Log.ReportLoad(ex, "la apariencia"); }
        finally { _busy = false; }
    }
    private void UseReadableColor() => _color = BrandRules.ReadableShade(PreviewColor);
    private async Task SaveColorAsync(bool restore)
    {
        if (_busy || _brand?.CanEdit != true || (!restore && !ColorValid)) return;
        await ChangeAsync(async () =>
        {
            var error = await Store.SaveColorAsync(restore ? "" : _color);
            if (error is not null) return error;
            _brand = await Store.GetAsync(); _color = _brand.EffectiveColor;
            await Js.InvokeVoidAsync("interop.setCssVariable", "--primary-rgb", BrandRules.RgbTriplet(_color));
            return null;
        }, "Color guardado para el negocio.");
    }
    private async Task UploadAsync((LogoVariant Variant, IBrowserFile File) upload)
    {
        if (_busy || _brand?.CanEdit != true) return;
        _busy = true; _error = null;
        _pendingLogos.Remove(upload.Variant);
        try
        {
            if (upload.File.Size > BrandRules.MaxLogoBytes) { _error = "El logo pesa más de 1 MB. Redúcelo antes de subirlo."; return; }
            await using var stream = upload.File.OpenReadStream(BrandRules.MaxLogoBytes + 1);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            if (bytes.Length > BrandRules.MaxLogoBytes) { _error = "El logo pesa más de 1 MB. Redúcelo antes de subirlo."; return; }
            if (BrandRules.DetectImageType(bytes) is not { } type) { _error = "El logo tiene que ser una imagen PNG, JPG o WebP."; return; }
            _pendingLogos[upload.Variant] = (bytes, $"data:{type};base64,{Convert.ToBase64String(bytes)}");
        }
        catch (Exception ex) { _error = Log.ReportAction(ex, "No se pudo leer el archivo. Vuelve a intentarlo."); }
        finally { _busy = false; }
    }
    private async Task SaveLogoAsync(LogoVariant variant)
    {
        if (_busy || _brand?.CanEdit != true || !_pendingLogos.TryGetValue(variant, out var logo)) return;
        await ChangeAsync(async () =>
        {
            using var stream = new MemoryStream(logo.Bytes);
            var error = await Store.UploadLogoAsync(variant, stream);
            if (error is null) _pendingLogos.Remove(variant);
            return error;
        }, "Logo guardado. Recarga la página para verlo también en el menú y la cabecera.");
    }
    private async Task RemoveAsync(LogoVariant variant)
    {
        if (_busy || _brand?.CanEdit != true) return;
        await ChangeAsync(async () =>
        {
            var error = await Store.RemoveLogoAsync(variant);
            if (error is null) _pendingLogos.Remove(variant);
            return error;
        }, "Logo quitado. Recarga la página para actualizar el menú y la cabecera.");
    }
    private async Task ChangeAsync(Func<Task<string?>> action, string notice)
    {
        _busy = true; _error = null;
        try
        {
            _error = await action();
            if (_error is null)
            {
                _brand = await Store.GetAsync();
                if (BrandTenant.PropertyId is { } id) _squareImage = await BrandCache.ImageAsync(id, LogoVariant.Square);
                Toasts.Success(notice);
            }
        }
        catch (Exception ex) { _error = Log.ReportAction(ex, "No se pudo completar el cambio. Vuelve a intentarlo."); }
        finally { _busy = false; }
    }
}
