using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Admin;

/// <summary>
/// «Mi actividad» contra SQL Server: cada quien ve lo suyo y nada de lo ajeno.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class MyActivitySqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string Mark = "MIACT";

    public Task InitializeAsync() => CleanAsync();
    public Task DisposeAsync() => CleanAsync();

    [Fact]
    public async Task Goals_and_tips_are_only_your_own()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        await SeedGoalAsync(SeedIds.Reception, "La mía", today);
        await SeedGoalAsync(SeedIds.Management, "La de gerencia", today);
        await SeedTipsAsync(today, (SeedIds.Reception, 320m), (SeedIds.Management, 480m));

        var data = await Service(SeedIds.Reception).GetAsync();

        Assert.Equal("La mía", Assert.Single(data.Goals, g => g.Title.StartsWith("La ")).Title);
        Assert.Equal(320m, data.Tips.MonthTotal);
        Assert.Equal(320m, Assert.Single(data.Tips.Last).Amount);
    }

    /// <summary>
    /// Un conteo es un solo renglón, aunque haya ajustado varios insumos, y lo de otra persona no aparece.
    /// </summary>
    [Fact]
    public async Task Stock_work_shows_once_and_only_for_who_did_it()
    {
        var before = (await Service(SeedIds.Reception).GetAsync()).CountsThisMonth;
        await using (var db = database.CreateContext())
        {
            var item = new E.SupplyItem
            {
                Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Name = Mark, Sku = Mark, CategoryId = SupplyTags.Cleaning.Id,
                CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
            };
            db.SupplyItems.Add(item);
            db.SupplyCounts.Add(new E.SupplyCount
            {
                Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Code = $"{Mark}-1", CommandId = Guid.NewGuid(),
                CounterUserId = SeedIds.Reception, CounterName = "Recepción", RecordedByUserId = SeedIds.Reception,
                RecordedByName = "Recepción", CreatedAtUtc = DateTime.UtcNow
            });
            db.SupplyMovements.AddRange(
                Movement(item, SeedIds.Reception, StockMovementType.Count, $"{Mark}-1"),
                Movement(item, SeedIds.Reception, StockMovementType.Exit, ""),
                Movement(item, SeedIds.Management, StockMovementType.Entry, ""));
            await db.SaveChangesAsync();
        }

        var data = await Service(SeedIds.Reception).GetAsync();
        var mine = data.Events.Where(e => e.Reference.Contains(Mark)).ToList();

        Assert.Equal(before + 1, data.CountsThisMonth);
        Assert.Equal([MyActivityKind.Supplies, MyActivityKind.Counts], mine.Select(e => e.Kind).Order());
        Assert.Contains(mine, e => e is { What: "Registraste una salida" } && e.Reference == $"{Mark} · 3");
    }

    /// <summary>Recibir y entregar son dos registros, cada uno de quien lo hizo. Un folio sin autor no es de nadie.</summary>
    [Fact]
    public async Task Luggage_shows_who_received_it_and_who_handed_it_over()
    {
        await using (var db = database.CreateContext())
        {
            var rack = await db.StorageRacks.IgnoreQueryFilters().Where(r => r.PropertyId == SeedIds.Property).Select(r => r.Id).FirstAsync();
            db.LuggageTickets.AddRange(
                Ticket(rack, "1", SeedIds.Reception, SeedIds.Management, "Se quedó una bolsa", verified: 1, pieces: 2),
                Ticket(rack, "2", SeedIds.Reception, null, null, verified: 0, pieces: 1),
                Ticket(rack, "3", null, null, null, verified: 0, pieces: 1));
            await db.SaveChangesAsync();
        }

        var receiver = await LuggageOfAsync(SeedIds.Reception);
        var deliverer = await LuggageOfAsync(SeedIds.Management);

        Assert.Equal([$"Recibiste equipaje|{Mark}-1 · 2 piezas", $"Recibiste equipaje|{Mark}-2 · 1 pieza"], receiver);
        Assert.Equal([$"Entregaste equipaje incompleto|{Mark}-1 · 1 de 2 piezas"], deliverer);
    }

    private async Task<IReadOnlyList<string>> LuggageOfAsync(Guid user) =>
        [.. (await Service(user).GetAsync()).Events
            .Where(e => e.Kind == MyActivityKind.Luggage && e.Reference.StartsWith(Mark))
            .Select(e => $"{e.What}|{e.Reference}").Order(StringComparer.Ordinal)];

    private static E.LuggageTicket Ticket(Guid rack, string number, Guid? receivedBy, Guid? deliveredBy, string? reason, int verified, int pieces) => new()
    {
        Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Code = $"{Mark}-{number}", GuestName = Mark, StorageRackId = rack,
        ReceivedAtUtc = DateTime.UtcNow, ReceivedByUserId = receivedBy,
        DeliveredAtUtc = deliveredBy is null ? null : DateTime.UtcNow.AddSeconds(1), DeliveredByUserId = deliveredBy, PartialReason = reason,
        Pieces = [.. Enumerable.Range(1, pieces).Select(n => new E.LuggagePiece
        {
            Id = Guid.CreateVersion7(), Tag = $"{Mark}{number}{n}", VerifiedAtUtc = n <= verified ? DateTime.UtcNow : null
        })]
    };

    /// <summary>
    /// Un corte con bandera pide su motivo hasta que lo tiene. Lo de más de siete días ya no sale en la lista.
    /// </summary>
    [Fact]
    public async Task A_flagged_cut_waits_for_its_reason()
    {
        var shift = await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Reception);
        await using (var db = database.CreateContext())
        {
            db.CashCuts.AddRange(Cut(shift, "1", 0, ""), Cut(shift, "2", 0, "Faltó un vale"), Cut(shift, "3", 9, ""));
            await db.SaveChangesAsync();
        }

        var data = await Service(SeedIds.Reception).GetAsync();

        Assert.Equal([$"{Mark}-1", $"{Mark}-3"], data.PendingCuts.Select(c => c.Code));
        Assert.Equal(-120m, data.PendingCuts[0].Difference);
        Assert.Contains(data.Events, e => e.Reference.Contains($"{Mark}-1") && e.Amount == -120m);
        Assert.DoesNotContain(data.Events, e => e.Reference.Contains($"{Mark}-3"));
        Assert.DoesNotContain((await Service(SeedIds.Management).GetAsync()).PendingCuts, c => c.Code.StartsWith(Mark));
    }

    /// <summary>Autorizar y revisar es trabajo de quien lo hace, no de quien lo pidió.</summary>
    [Fact]
    public async Task Approvals_and_reviews_belong_to_who_gave_them()
    {
        var before = await Service(SeedIds.Management).GetAsync();
        var shift = await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Reception);
        await using (var db = database.CreateContext())
        {
            var cut = Cut(shift, "4", 0, "Faltó un vale");
            cut.ReviewedByUserId = SeedIds.Management;
            cut.ReviewedByName = "Gerencia";
            cut.ReviewedAtUtc = DateTime.UtcNow;
            db.CashCuts.Add(cut);
            db.CashOutflows.Add(new E.CashOutflow
            {
                Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, CashShiftId = shift, CommandId = Guid.NewGuid(), Concept = Mark, Amount = 900m,
                RegisteredByUserId = SeedIds.Reception, RegisteredByName = "Recepción", ApprovedByUserId = SeedIds.Management, AtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var manager = await Service(SeedIds.Management).GetAsync();
        var requester = await Service(SeedIds.Reception).GetAsync();

        Assert.Equal(before.ApprovalsThisMonth + 1, manager.ApprovalsThisMonth);
        Assert.Equal(before.ReviewsThisMonth + 1, manager.ReviewsThisMonth);
        Assert.Equal(2, manager.Events.Count(e => e.Kind == MyActivityKind.Approvals && e.Reference.Contains(Mark)));
        Assert.DoesNotContain(requester.Events, e => e.Kind == MyActivityKind.Approvals && e.Reference.Contains(Mark));
    }

    /// <summary>La ficha trae solo el día elegido, y solo a quien ve Usuarios. Un día que no ha llegado se lee como hoy.</summary>
    [Fact]
    public async Task Someone_elses_activity_needs_permission_and_is_read_day_by_day()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var shift = await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Reception);
        await using (var db = database.CreateContext())
        {
            db.CashCuts.AddRange(Cut(shift, "5", 0, "Faltó un vale"), Cut(shift, "6", 20, "Faltó un vale"));
            await db.SaveChangesAsync();
        }

        DateTime created;
        await using (var db = database.CreateContext())
        {
            var account = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == SeedIds.Reception);
            created = account.CreatedAtUtc;
            account.CreatedAtUtc = DateTime.UtcNow.AddDays(-30);
            await db.SaveChangesAsync();
        }

        var seen = await Service(SeedIds.Management).GetForAsync(SeedIds.Reception);
        var oldest = await Service(SeedIds.Management).GetForAsync(SeedIds.Reception, new DateOnly(1900, 1, 1));
        var past = await Service(SeedIds.Management).GetForAsync(SeedIds.Reception, today.AddDays(-20));

        await using (var db = database.CreateContext())
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == SeedIds.Reception).ExecuteUpdateAsync(s => s.SetProperty(u => u.CreatedAtUtc, created));

        Assert.Equal(today.AddDays(-30), oldest.Day);
        Assert.Equal(oldest.Since, oldest.Day);

        Assert.Contains(seen.Events, e => e.What == "Hizo un corte parcial" && e.Reference.Contains($"{Mark}-5"));
        Assert.DoesNotContain(seen.Events, e => e.Reference.Contains($"{Mark}-6"));
        Assert.Contains(past.Events, e => e.Reference.Contains($"{Mark}-6"));
        Assert.All(past.Events, e => Assert.Equal(past.Day, e.Day));
        Assert.Equal(today, (await Service(SeedIds.Management).GetForAsync(SeedIds.Reception, today.AddDays(3))).Day);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(SeedIds.Reception).GetForAsync(SeedIds.Management));
    }

    private static E.CashCut Cut(Guid shift, string number, int daysAgo, string notes) => new()
    {
        Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, CashShiftId = shift, Code = $"{Mark}-{number}", CommandId = Guid.NewGuid(),
        Type = CashCutType.Partial, ExpectedCash = 620m, CountedCash = 500m, IsFlagged = true, Notes = notes,
        CountedByUserId = SeedIds.Reception, CountedByName = "Recepción", RecordedByUserId = SeedIds.Reception, RecordedByName = "Recepción",
        ReceivedByUserId = SeedIds.Management, ReceivedByName = "Gerencia", CreatedAtUtc = DateTime.UtcNow.AddDays(-daysAgo)
    };

    private static E.SupplyMovement Movement(E.SupplyItem item, Guid staff, StockMovementType type, string reference) => new()
    {
        Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, SupplyItemId = item.Id, Type = type, AtUtc = DateTime.UtcNow,
        Before = 5, After = type == StockMovementType.Entry ? 8 : 2, Reference = reference, StaffUserId = staff, StaffName = "Alguien", ItemName = Mark, ItemSku = Mark
    };

    private async Task SeedGoalAsync(Guid user, string title, DateOnly today)
    {
        var first = new DateOnly(today.Year, today.Month, 1);
        await using var db = database.CreateContext();
        db.StaffGoals.Add(new E.StaffGoal
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, UserId = user, Title = title, Origin = GoalOrigin.Custom,
            Unit = "#", Target = 10, StartDate = first, EndDate = first.AddMonths(1).AddDays(-1),
            CreatedByUserId = SeedIds.Management, UpdatedByUserId = SeedIds.Management, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private async Task SeedTipsAsync(DateOnly day, params (Guid User, decimal Amount)[] shares)
    {
        var shift = await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Management);
        await using var db = database.CreateContext();
        var outflow = new E.CashOutflow
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, CashShiftId = shift, CommandId = Guid.NewGuid(), Concept = Mark,
            Amount = shares.Sum(s => s.Amount), RegisteredByUserId = SeedIds.Management, RegisteredByName = "Gerencia", AtUtc = DateTime.UtcNow
        };
        db.CashOutflows.Add(outflow);
        db.TipPayouts.Add(new E.TipPayout
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, CommandId = Guid.NewGuid(), ServiceDate = day, Total = outflow.Amount,
            CashOutflowId = outflow.Id, RegisteredByUserId = SeedIds.Management, CreatedAtUtc = DateTime.UtcNow,
            Shares = [.. shares.Select(s => new E.TipPayoutShare { UserId = s.User, Name = "Alguien", Amount = s.Amount })]
        });
        await db.SaveChangesAsync();
    }

    private async Task CleanAsync()
    {
        await using (var db = database.CreateContext())
        {
            var outflows = db.CashOutflows.IgnoreQueryFilters().Where(o => o.Concept == Mark);
            await db.TipPayouts.IgnoreQueryFilters().Where(t => outflows.Any(o => o.Id == t.CashOutflowId)).ExecuteDeleteAsync();
            await outflows.ExecuteDeleteAsync();
            await db.CashCuts.IgnoreQueryFilters().Where(c => c.Code.StartsWith(Mark)).ExecuteDeleteAsync();
            await db.LuggageTickets.IgnoreQueryFilters().Where(t => t.GuestName == Mark).ExecuteDeleteAsync();
            await db.SupplyMovements.IgnoreQueryFilters().Where(m => m.ItemSku == Mark).ExecuteDeleteAsync();
            await db.SupplyCounts.IgnoreQueryFilters().Where(c => c.Code.StartsWith(Mark)).ExecuteDeleteAsync();
            await db.SupplyItems.IgnoreQueryFilters().Where(i => i.Sku == Mark).ExecuteDeleteAsync();
            await db.StaffGoals.IgnoreQueryFilters().Where(g => g.Title == "La mía" || g.Title == "La de gerencia").ExecuteDeleteAsync();
        }

        await TestCashBoxes.CloseAllAsync(database);
    }

    private MyActivityService Service(Guid actor)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, actor.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Staff))
        ], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>();
        var factory = new SqlContextFactory(database);
        var session = new SessionUser(principal);

        return new MyActivityService(factory, new Tenant(), session,
            new StaffCardService(factory, new Tenant(), session, principal, new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance), TimeProvider.System),
            new StaffGoalStore(factory), TimeProvider.System);
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
