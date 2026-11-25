using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace AuraStay.Web.Common.Ui.Forms;

/// <summary>
/// Base de los campos de texto saneados.
///
/// Combina dos capas que hacen cosas distintas a propósito:
///
/// <list type="bullet">
///   <item>
///     <description>
///     <b>Servidor</b> — <see cref="Sanitize"/> corre en
///     <see cref="TryParseValueFromString"/>, o sea cada vez que el valor
///     vuelve del navegador. Es la autoridad y no se puede saltar.
///     </description>
///   </item>
///   <item>
///     <description>
///     <b>Navegador</b> — <c>input-guard.js</c> filtra mientras se teclea para
///     que el usuario no vea entrar lo que después se va a borrar. Es solo
///     comodidad: si el JS falla o lo desactivan, el servidor sigue limpiando.
///     </description>
///   </item>
/// </list>
///
/// Hereda de <see cref="InputBase{TValue}"/> para entrar en <c>EditForm</c> con
/// todo lo que eso da: <c>@bind-Value</c>, <c>ValidationMessage</c> y las clases
/// <c>modified</c>/<c>valid</c>/<c>invalid</c> en <see cref="InputBase{TValue}.CssClass"/>.
/// </summary>
public abstract class SanitizedInputBase : InputBase<string?>, IAsyncDisposable
{
    private IJSObjectReference? _module;
    private ElementReference _element;
    private string? _attachedSignature;

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    [Parameter]
    public string? Placeholder { get; set; }

    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Texto accesible cuando el campo no lleva <c>&lt;label&gt;</c> visible.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Recoge el valor del DOM y lo pasa por <see cref="Sanitize"/>.</summary>
    protected void HandleChange(ChangeEventArgs e) =>
        CurrentValueAsString = e.Value?.ToString();

    /// <summary>Limpieza que aplica este campo. Se ejecuta en el servidor.</summary>
    protected abstract string? Sanitize(string? raw);

    /// <summary>Clave del filtro equivalente en <c>input-guard.js</c>.</summary>
    protected abstract string GuardKind { get; }

    /// <summary>Tope de caracteres; 0 = sin tope. Se aplica en ambas capas.</summary>
    protected virtual int MaxLength => 0;

    /// <summary><c>type</c> del input.</summary>
    protected virtual string InputType => "text";

    /// <summary>Teclado que pide el móvil (<c>inputmode</c>).</summary>
    protected virtual string? InputMode => null;

    /// <summary>Pista de autocompletado del navegador.</summary>
    protected virtual string? AutoComplete => null;

    protected ElementReference Element
    {
        get => _element;
        set => _element = value;
    }

    protected override bool TryParseValueFromString(
        string? value,
        [MaybeNullWhen(false)] out string? result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        // Sanear no falla nunca: corrige y sigue. Si lo que queda no sirve, lo
        // dirá la validación, que es la que sabe qué exige cada campo.
        result = Sanitize(value);
        validationErrorMessage = null;
        return true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Disabled)
            return;

        // El filtro puede cambiar en caliente: al elegir otro país, el teléfono
        // pasa a admitir otro número de dígitos. Se reengancha solo si cambió.
        var signature = $"{GuardKind}:{MaxLength}";
        if (_attachedSignature == signature)
            return;

        try
        {
            _module ??= await JS.InvokeAsync<IJSObjectReference>("import", "./js/input-guard.js");
            await _module.InvokeVoidAsync("attach", _element, GuardKind, MaxLength);
            _attachedSignature = signature;
        }
        catch (JSDisconnectedException)
        {
            // El circuito se cerró mientras montábamos el campo. No hay nada
            // que hacer y tampoco nada que reportar.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null)
            return;

        try
        {
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // Circuito ya cerrado: el módulo se fue con la página.
        }

        GC.SuppressFinalize(this);
    }
}
