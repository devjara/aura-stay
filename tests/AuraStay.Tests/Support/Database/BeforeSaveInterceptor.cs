using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Ejecuta algo justo antes del primer <c>SaveChanges</c> del contexto, una sola vez.
/// </summary>
/// <remarks>
/// <para>
/// Es la forma de escribir una carrera sin depender de la suerte. Dos tareas
/// lanzadas a la vez casi nunca se cruzan donde importa; con esto, la otra
/// recepción hace su trabajo completo <b>después</b> de que esta leyó la fila y
/// <b>antes</b> de que la guarde, que es exactamente el hueco que el índice
/// único y el <c>RowVersion</c> tienen que cerrar.
/// </para>
/// <para>
/// Una sola vez porque los almacenes reintentan: el segundo guardado ya no es
/// la carrera, es la recuperación que se quiere ver.
/// </para>
/// </remarks>
public sealed class BeforeSaveInterceptor(Func<Task> action) : SaveChangesInterceptor
{
    private int _fired;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _fired, 1) == 0)
        {
            await action();
        }

        return result;
    }
}
