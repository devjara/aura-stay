using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;

namespace AuraStay.Web.Features.Configuration.Appearance;

public partial class Appearance
{
    private readonly BrandStudioDraft _draft = new();
    private ElementReference _previewElement;
    private string _previewChannel = "admin", _contactTab = "login";
    private string BubbleColor { get => _draft.NeutralBubbles ? "neutral" : "primary"; set => _draft.NeutralBubbles = value == "neutral"; }
    private string LiveLogo => PreviewUrl(LogoVariant.Wide) ?? _brand?.Wide?.Url ?? "/assets/images/brand-logos/desktop-logo.svg";
    private string MonochromeLogo => _draft.AutoMonochrome ? LiveLogo : _draft.MonochromeLogo ?? LiveLogo;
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
    private void SetTicketWidth(int width) => _draft.TicketWidth = width;
    private void SetContactTab(string tab) { _contactTab = tab; _previewChannel = tab; }
    private void SampleAction() => _notice = "Esta muestra permite revisar tu marca. Los botones operativos se usan en la pantalla correspondiente.";
    private void SaveTouchpoints()
    {
        if (_busy || _brand?.CanEdit != true) return;
        _notice = "Puntos de contacto guardados en esta vista. Se conservan mientras permanezcas aquí; todavía no se publican en los canales reales.";
    }
    private async Task ShowContactPreviewAsync()
    {
        _previewChannel = _contactTab;
        await _previewElement.FocusAsync();
    }
    private async Task SelectMonochromeAsync(InputFileChangeEventArgs args)
    {
        var url = await ReadLocalImageAsync(args.File, BrandRules.MaxLogoBytes, true);
        if (url is not null) _draft.MonochromeLogo = url;
    }
    private async Task SelectCoverAsync(InputFileChangeEventArgs args)
    {
        var url = await ReadLocalImageAsync(args.File, 4 * BrandRules.MaxLogoBytes, false);
        if (url is not null) { _draft.Cover = url; _previewChannel = "login"; }
    }
    private async Task<string?> ReadLocalImageAsync(IBrowserFile file, int limit, bool pngOnly)
    {
        if (_busy || _brand?.CanEdit != true) return null;
        _busy = true; _error = null; _notice = null;
        try
        {
            if (file.Size > limit) { _error = $"La imagen supera el límite de {limit / BrandRules.MaxLogoBytes} MB."; return null; }
            await using var stream = file.OpenReadStream(limit + 1);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            var type = BrandRules.DetectImageType(bytes);
            if (bytes.Length > limit || type is null || (pngOnly && type != "image/png"))
            { _error = pngOnly ? "La versión monocromática debe ser una imagen PNG de hasta 1 MB." : "La portada debe ser una imagen PNG, JPG o WebP de hasta 4 MB."; return null; }
            return $"data:{type};base64,{Convert.ToBase64String(bytes)}";
        }
        catch (Exception) { _error = "No se pudo leer la imagen. Vuelve a seleccionarla."; return null; }
        finally { _busy = false; }
    }
    private Branding? _brand;
    private string _color = BrandRules.AuraStayColor;
    private string? _error, _notice;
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
        try { _brand = await Store.GetAsync(); _color = _brand.EffectiveColor; }
        catch (Exception) { _error = "No se pudo cargar la apariencia. Vuelve a intentarlo."; }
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
        _busy = true; _error = null; _notice = null;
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
        catch (Exception) { _error = "No se pudo leer el archivo. Vuelve a intentarlo."; }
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
        _busy = true; _error = null; _notice = null;
        try
        {
            _error = await action();
            if (_error is null) { _brand = await Store.GetAsync(); _notice = notice; }
        }
        catch (Exception) { _error = "No se pudo completar el cambio. Vuelve a intentarlo."; }
        finally { _busy = false; }
    }
}
