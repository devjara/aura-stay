namespace AuraStay.Web.Common.Ui;

/// <summary>
/// Fase visual de un overlay de Bootstrap (offcanvas o modal).
/// </summary>
public enum OverlayPhase
{
    /// <summary>Desmontado: no hay nada en el DOM.</summary>
    Hidden,

    /// <summary>Montado en estado cerrado. Es el fotograma del que arranca la transición.</summary>
    Entering,

    /// <summary>Abierto del todo.</summary>
    Open,

    /// <summary>Volviendo al estado cerrado, todavía montado.</summary>
    Leaving
}

/// <summary>
/// Secuencia las cuatro fases de un overlay para que Bootstrap pueda animarlo.
///
/// El truco está en que una transición CSS necesita un estado de partida que el
/// navegador haya pintado. Si el nodo entra en el DOM ya con <c>.show</c> no hay
/// nada desde donde animar y el panel aparece de golpe. Por eso montamos primero
/// en <see cref="OverlayPhase.Entering"/> (sin clase de estado) y solo en el
/// siguiente fotograma pasamos a <see cref="OverlayPhase.Open"/>.
///
/// Al cerrar hacemos lo inverso: <see cref="OverlayPhase.Leaving"/> devuelve el
/// estado cerrado y esperamos a que acabe la transición antes de desmontar, o el
/// nodo desaparecería a mitad de la animación.
///
/// No usamos el JS de Bootstrap: mueve nodos y añade backdrops por su cuenta, y
/// eso pelea con el diffing de Blazor.
/// </summary>
/// <param name="refresh">
/// Normalmente <c>() =&gt; InvokeAsync(StateHasChanged)</c>. Las esperas continúan
/// fuera del contexto de sincronización del circuito, así que el redibujado tiene
/// que volver a él.
/// </param>
public sealed class OverlayAnimator(Func<Task> refresh)
{
    /// <summary>Duración de la transición del offcanvas y del modal en el tema.</summary>
    private const int TransitionMs = 300;

    /// <summary>Un fotograma a 60 Hz: lo justo para que se pinte el estado cerrado.</summary>
    private const int FrameMs = 16;

    private bool _pendingEnter;

    public OverlayPhase Phase { get; private set; } = OverlayPhase.Hidden;

    /// <summary>Hay algo que renderizar (abierto, abriéndose o cerrándose).</summary>
    public bool IsMounted => Phase is not OverlayPhase.Hidden;

    /// <summary>Clase de estado del offcanvas.</summary>
    /// <remarks>
    /// Bootstrap distingue <c>show</c> de <c>hiding</c>: la regla
    /// <c>.offcanvas.show:not(.hiding)</c> es la que quita el <c>translate</c>,
    /// y <c>.hiding</c> mantiene la visibilidad mientras el panel sale.
    /// </remarks>
    public string OffcanvasClass => Phase switch
    {
        OverlayPhase.Open => "show",
        OverlayPhase.Leaving => "hiding",
        _ => string.Empty
    };

    /// <summary>Clase de estado del modal: le basta <c>show</c> sobre <c>fade</c>.</summary>
    public string ModalClass => Phase is OverlayPhase.Open ? "show" : string.Empty;

    /// <summary>El backdrop va con <c>fade</c>, así que solo necesita <c>show</c>.</summary>
    public string BackdropClass => Phase is OverlayPhase.Open ? "show" : string.Empty;

    /// <summary>
    /// Pide la apertura. Se llama desde <c>OnParametersSet</c>; la animación la
    /// dispara <see cref="RunPendingAsync"/> en el render siguiente.
    /// </summary>
    public void RequestOpen()
    {
        if (Phase is OverlayPhase.Hidden)
        {
            Phase = OverlayPhase.Entering;
            _pendingEnter = true;
        }
    }

    /// <summary>Se llama desde <c>OnAfterRenderAsync</c>.</summary>
    public async Task RunPendingAsync()
    {
        if (!_pendingEnter)
            return;

        _pendingEnter = false;

        await Task.Delay(FrameMs);
        Phase = OverlayPhase.Open;
        await refresh();
    }

    /// <summary>
    /// Cierra con animación y no vuelve hasta que el overlay está desmontado,
    /// para que quien llama pueda limpiar su estado justo después.
    /// </summary>
    public async Task LeaveAsync()
    {
        if (Phase is OverlayPhase.Hidden)
            return;

        _pendingEnter = false;
        Phase = OverlayPhase.Leaving;
        await refresh();

        await Task.Delay(TransitionMs);
        Phase = OverlayPhase.Hidden;
        await refresh();
    }
}
