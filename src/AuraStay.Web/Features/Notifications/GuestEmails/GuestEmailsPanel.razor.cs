using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Hospitality.Properties.Models;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using AuraStay.Web.Features.Notifications.GuestEmails.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace AuraStay.Web.Features.Notifications.GuestEmails;

public partial class GuestEmailsPanel
{
    private const string ModulePath = "./Features/Notifications/GuestEmails/GuestEmailsPanel.razor.js";

    private static readonly Dictionary<string, string> Hints = new()
    {
        ["es"] = "Por ejemplo: hay estacionamiento junto a la entrada.",
        ["en"] = "For example: parking is next to the entrance.",
        ["fr"] = "Par exemple : le parking est à côté de l’entrée.",
        ["de"] = "Zum Beispiel: Der Parkplatz ist neben dem Eingang."
    };

    private GuestEmailStudio? _studio;
    private GuestEmailDraft _draft = new();
    private EmailContent _preview = new("", "", "");
    private LoadFailure? _failure;
    private string _kind = GuestEmailKinds.Confirmed, _language = "es";
    private string? _error;
    private bool _busy;
    private ElementReference _wide, _narrow;
    private IJSObjectReference? _module;

    private bool Locked => _busy || _studio?.CanEdit != true;
    private bool Dirty => _studio is not null && !_draft.SameAs(_studio.Saved);
    private GuestEmailDefinition Current => GuestEmailKinds.All.First(k => k.Kind == _kind);
    private string LanguageName => PropertyLanguages.LabelFor(_language).ToLowerInvariant();
    private string Hint => Hints.GetValueOrDefault(_language, "");

    private string MessageState
    {
        get
        {
            var missing = PropertyLanguages.All.Where(l => _draft.MessageOf(_kind, l.Code).Length == 0).Select(l => l.Label.ToLowerInvariant()).ToArray();
            if (missing.Length == PropertyLanguages.All.Count)
                return "Opcional. Lo demás ya está traducido.";

            return missing.Length switch
            {
                0 => "Escrito en los cuatro idiomas.",
                1 => $"Falta en {missing[0]}. En ese idioma el correo sale sin tu mensaje.",
                _ => $"Falta en {string.Join(", ", missing[..^1])} y {missing[^1]}. En esos idiomas el correo sale sin tu mensaje."
            };
        }
    }

    private static string DaysLabel(int days) => days == 1 ? "1 día antes" : $"{days} días antes";

    private string When(GuestEmailDefinition item) =>
        item.Kind == GuestEmailKinds.Arrival ? $"{DaysLabel(_draft.DaysBefore)} de la llegada" : item.When;

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            _studio = await Store.GetAsync();
            _draft = _studio.Saved.Copy();
            _language = PropertyLanguages.IsKnown(_studio.Property.Language) ? _studio.Property.Language : "es";
            _failure = null;
            Redraw();
        }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, "los correos al huésped");
        }
    }

    /// <summary>La vista previa sale de la misma plantilla que el correo real.</summary>
    private void Redraw()
    {
        if (_studio is null)
            return;

        _preview = GuestEmailTemplate.Build(_kind, _language, _studio.Property,
            GuestEmailSettingsService.SampleFor(_kind, _studio.Sample, _draft.DaysBefore),
            new(_draft.MessageOf(_kind, _language), _draft.ShowSteps));
    }

    protected override bool ShouldRender()
    {
        Redraw();
        return true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_studio is null || _module is not null)
            return;

        try
        {
            _module = await Js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            await _module.InvokeVoidAsync("fit", _wide);
            await _module.InvokeVoidAsync("fit", _narrow, false);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException)
        {
            Log.LogWarning(ex, "La vista previa de los correos no pudo ajustar su altura.");
        }
    }

    private void Discard()
    {
        _error = null;
        _draft = _studio!.Saved.Copy();
    }

    private Task SaveAsync() => RunAsync(async () =>
    {
        await Store.SaveAsync(_draft);
        _studio = await Store.GetAsync();
        _draft = _studio.Saved.Copy();
        Toasts.Success("Correos guardados.");
    }, "No se pudieron guardar los correos. Vuelve a intentarlo.");

    private Task SendTestAsync() => RunAsync(async () =>
    {
        var address = await Store.SendTestAsync(_kind, _language, _draft);
        if (_studio!.SendsForReal)
            Toasts.Success($"Prueba en camino a {address}.");
        else if (_studio.TestInboxUrl is not null)
            Toasts.Success("Prueba en camino al buzón de pruebas. Tarda unos segundos.");
        else
            Toasts.Success("La prueba quedó registrada, pero no llegará: el envío de correos aún no está activado.");
    }, "No se pudo enviar la prueba. Vuelve a intentarlo.");

    private async Task RunAsync(Func<Task> action, string fallback)
    {
        if (Locked)
            return;

        _busy = true;
        _error = null;

        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _error = Log.ReportAction(ex, fallback);
        }
        finally
        {
            _busy = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null)
            return;

        try
        {
            await _module.InvokeVoidAsync("release", _wide);
            await _module.InvokeVoidAsync("release", _narrow);
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }
}
