using Microsoft.Data.SqlClient;

namespace AuraStay.Web.Common.Persistence;

/// <summary>Distingue por qué SQL Server rechazó un guardado, aunque EF lo haya envuelto.</summary>
public static class SqlConflicts
{
    private static readonly int[] Duplicate = [2601, 2627];
    private const int Reference = 547;
    private const int Deadlock = 1205;

    /// <summary>Ya existe una fila con ese valor único.</summary>
    public static bool IsDuplicate(Exception exception) => Has(exception, Duplicate);

    /// <summary>Otra tabla todavía usa esa fila.</summary>
    public static bool IsReferenced(Exception exception) => Has(exception, Reference);

    /// <summary>Otra persona guardó lo mismo a la vez: valor repetido o interbloqueo.</summary>
    public static bool IsRace(Exception exception) => Has(exception, [.. Duplicate, Deadlock]);

    private static bool Has(Exception? exception, params int[] numbers)
    {
        for (; exception is not null; exception = exception.InnerException)
            if (exception is SqlException sql && numbers.Contains(sql.Number))
                return true;

        return false;
    }
}
