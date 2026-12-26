using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>Los rechazos de SQL Server se distinguen con errores de verdad, no simulados.</summary>
[Collection(SqlCollection.Name)]
public sealed class SqlConflictsSqlTests(SqlTestDatabase database)
{
    /// <summary>Un valor repetido se reconoce aunque EF lo haya envuelto.</summary>
    [Fact]
    public async Task A_repeated_value_is_recognised_through_the_wrapping()
    {
        var error = await FailAsync("DECLARE @t TABLE (Id int PRIMARY KEY); INSERT @t VALUES (1), (1);");
        var wrapped = new InvalidOperationException("envuelta", new DbUpdateException("envuelta", error));

        Assert.True(SqlConflicts.IsDuplicate(wrapped));
        Assert.True(SqlConflicts.IsRace(wrapped));
        Assert.False(SqlConflicts.IsReferenced(wrapped));
    }

    /// <summary>Una tabla que no existe no es culpa de otra persona.</summary>
    [Fact]
    public async Task A_missing_table_is_not_a_conflict()
    {
        var error = await FailAsync("SELECT * FROM core.DoesNotExist;");

        Assert.False(SqlConflicts.IsRace(error));
        Assert.False(SqlConflicts.IsReferenced(error));
    }

    /// <summary>Una propiedad con datos no se puede borrar: otras tablas la usan.</summary>
    [Fact]
    public async Task A_row_in_use_is_recognised()
    {
        var error = await FailAsync("BEGIN TRAN; DELETE FROM core.Properties; ROLLBACK;");

        Assert.True(SqlConflicts.IsReferenced(error));
        Assert.False(SqlConflicts.IsRace(error));
    }

    private async Task<Exception> FailAsync(string sql)
    {
        await using var db = database.CreateContext();
        var error = await Record.ExceptionAsync(() => db.Database.ExecuteSqlRawAsync(sql));
        Assert.NotNull(error);
        return error;
    }
}
