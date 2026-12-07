using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Ejecuta algo justo antes del primer <c>SaveChanges</c> del contexto, una sola vez.
/// </summary>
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
