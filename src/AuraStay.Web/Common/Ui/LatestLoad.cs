namespace AuraStay.Web.Common.Ui;

/// <summary>
/// Numera las cargas de una pantalla para que solo la última llegue a pintarse, aunque una anterior termine después.
/// </summary>
public sealed class LatestLoad
{
    private int _latest;

    /// <summary>Empieza una carga nueva: las que estuvieran en marcha dejan de ser la última.</summary>
    public Ticket Begin() => new(this, Interlocked.Increment(ref _latest));

    /// <summary>
    /// Carga y entrega el resultado a <paramref name="apply"/> solo si sigue siendo la última. Devuelve si lo entregó.
    /// </summary>
    public async Task<bool> RunAsync<T>(Func<Task<T>> load, Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(apply);

        var ticket = Begin();
        T value;

        try
        {
            value = await load();
        }
        catch (Exception) when (!ticket.IsCurrent)
        {
            return false;
        }

        if (!ticket.IsCurrent)
            return false;

        apply(value);
        return true;
    }

    /// <summary>
    /// Una carga de varios pasos: <paramref name="work"/> mira <see cref="Ticket.IsCurrent"/> antes de cada asignación.
    /// </summary>
    public async Task RunAsync(Func<Ticket, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        var ticket = Begin();

        try
        {
            await work(ticket);
        }
        catch (Exception) when (!ticket.IsCurrent)
        {
        }
    }

    private bool IsLatest(int number) => Volatile.Read(ref _latest) == number;

    /// <summary>Una carga concreta: sabe si todavía es la última que se pidió.</summary>
    public readonly struct Ticket
    {
        private readonly LatestLoad _owner;
        private readonly int _number;

        internal Ticket(LatestLoad owner, int number)
        {
            _owner = owner;
            _number = number;
        }

        /// <summary>Si nadie ha pedido otra carga desde esta.</summary>
        public bool IsCurrent => _owner is not null && _owner.IsLatest(_number);
    }
}
