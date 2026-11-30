using AuraStay.Web.Common.Ui;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El freno de los buscadores que filtran mientras se teclea.
/// </summary>
/// <remarks>
/// <para>
/// Se prueba aquí y no mirando la pantalla porque lo que hace es descartar
/// trabajo: en el navegador, un buscador con freno y uno sin freno se ven
/// exactamente igual. La diferencia está en cuántas veces se fue a buscar, y
/// eso solo se ve contando.
/// </para>
/// <para>
/// Los retardos son cortos a propósito, pero las esperas de comprobación van
/// holgadas: un temporizador de 40 ms no dispara a los 40 ms clavados, y una
/// prueba que lo diera por hecho fallaría un día de cada veinte en el
/// servidor de integración sin que nadie supiera por qué.
/// </para>
/// </remarks>
public class DebouncerTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(40);

    /// <summary>Lo bastante para que el retardo haya pasado de sobra.</summary>
    private static readonly TimeSpan WellPast = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Una ráfaga de teclas acaba en una sola búsqueda.
    /// </summary>
    /// <remarks>
    /// Es la razón de existir de la clase. «Camila» son seis pulsaciones y una
    /// consulta: las cinco primeras respuestas ya estarían obsoletas al
    /// llegar.
    /// </remarks>
    [Fact]
    public async Task A_burst_of_keystrokes_runs_once()
    {
        using var debouncer = new Debouncer(Delay);
        var runs = 0;

        foreach (var _ in "Camila")
        {
            debouncer.Debounce(() =>
            {
                Interlocked.Increment(ref runs);
                return Task.CompletedTask;
            });
        }

        await Task.Delay(WellPast);

        Assert.Equal(1, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Se ejecuta lo último que se escribió, no lo primero.
    /// </summary>
    /// <remarks>
    /// Quedarse con la primera llamada de la ráfaga buscaría «C» habiendo
    /// escrito «Camila», que es el fallo que convierte el freno en un error.
    /// </remarks>
    [Fact]
    public async Task The_last_value_of_the_burst_is_the_one_that_runs()
    {
        using var debouncer = new Debouncer(Delay);
        string? searched = null;

        foreach (var term in new[] { "C", "Ca", "Cam", "Camila" })
        {
            var current = term;
            debouncer.Debounce(() =>
            {
                searched = current;
                return Task.CompletedTask;
            });
        }

        await Task.Delay(WellPast);

        Assert.Equal("Camila", searched);
    }

    /// <summary>
    /// Dos pausas de escritura son dos búsquedas.
    /// </summary>
    /// <remarks>
    /// El freno descarta lo de la misma ráfaga, no lo que viene después.
    /// Quedarse callado tras la primera dejaría el buscador muerto al segundo
    /// término.
    /// </remarks>
    [Fact]
    public async Task Two_separate_pauses_run_twice()
    {
        using var debouncer = new Debouncer(Delay);
        var runs = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        await Task.Delay(WellPast);

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        await Task.Delay(WellPast);

        Assert.Equal(2, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Enter no espera, y de paso se lleva por delante lo pendiente.
    /// </summary>
    /// <remarks>
    /// Si no cancelara lo pendiente, pulsar Enter buscaría dos veces: una
    /// ahora y otra cuando venciera el reloj que ya no hacía falta.
    /// </remarks>
    [Fact]
    public async Task Flushing_runs_now_and_cancels_what_was_waiting()
    {
        using var debouncer = new Debouncer(Delay);
        var pending = 0;
        var flushed = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref pending);
            return Task.CompletedTask;
        });

        await debouncer.FlushAsync(() =>
        {
            Interlocked.Increment(ref flushed);
            return Task.CompletedTask;
        });

        // Ya corrió, sin esperar nada.
        Assert.Equal(1, Volatile.Read(ref flushed));

        await Task.Delay(WellPast);

        Assert.Equal(0, Volatile.Read(ref pending));
    }

    /// <summary>
    /// Soltar el campo con una tecla pendiente no dispara la búsqueda.
    /// </summary>
    /// <remarks>
    /// <b>Este es el que importa.</b> El componente se desecha al salir de la
    /// pantalla, y una búsqueda que vence después tocaría el estado de un
    /// componente que ya no existe. En Blazor Server eso no es un dato de más:
    /// es una excepción en el circuito del usuario.
    /// </remarks>
    [Fact]
    public async Task Disposing_cancels_the_pending_search()
    {
        var debouncer = new Debouncer(Delay);
        var runs = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        debouncer.Dispose();

        await Task.Delay(WellPast);

        Assert.Equal(0, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Desechado dos veces no se queja, y después ya no acepta trabajo.
    /// </summary>
    /// <remarks>
    /// Blazor puede llamar a <c>Dispose</c> más de una vez, y un componente
    /// que explote al cerrarse se lleva por delante la navegación.
    /// </remarks>
    [Fact]
    public async Task A_disposed_debouncer_is_inert()
    {
        var debouncer = new Debouncer(Delay);
        var runs = 0;

        debouncer.Dispose();
        debouncer.Dispose();

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        await Task.Delay(WellPast);

        Assert.Equal(0, Volatile.Read(ref runs));
    }
}
