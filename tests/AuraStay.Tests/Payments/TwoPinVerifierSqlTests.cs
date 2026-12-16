using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Payments;

/// <summary>
/// La autorización con dos PIN contra SQL Server: los fallos se cuentan por persona y al quinto seguido el PIN se bloquea.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class TwoPinVerifierSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string RequesterPin = "1234";
    private const string ApproverPin = "9876";

    private static readonly PasswordHasher<E.User> Hasher = new();
    private readonly Guid _requester = Guid.CreateVersion7();
    private readonly Guid _approver = Guid.CreateVersion7();

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        db.Users.Add(Person(_requester, RequesterPin));
        db.Users.Add(Person(_approver, ApproverPin));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == _requester || u.Id == _approver).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Con los dos PIN bien, la autorización vale y nadie suma fallos.
    /// </summary>
    [Fact]
    public async Task Both_right_pins_approve()
    {
        Assert.Null(await CheckAsync(RequesterPin, ApproverPin));
        Assert.Equal((0, false), await StateAsync(_requester));
    }

    /// <summary>
    /// Cuatro fallos avisan; el quinto bloquea, y después ni el PIN correcto entra.
    /// </summary>
    [Fact]
    public async Task Five_wrong_pins_in_a_row_lock_the_pin()
    {
        for (var i = 1; i <= 4; i++)
            Assert.StartsWith(TwoPinApproval.WrongOwnPinMessage, await CheckAsync("0000", ApproverPin));

        Assert.Equal(TwoPinApproval.OwnLockedMessage, await CheckAsync("0000", ApproverPin));
        Assert.Equal((5, true), await StateAsync(_requester));

        Assert.Equal(TwoPinApproval.OwnLockedMessage, await CheckAsync(RequesterPin, ApproverPin));
    }

    /// <summary>
    /// Un acierto pone la cuenta en cero: los fallos que cuentan son los seguidos.
    /// </summary>
    [Fact]
    public async Task A_right_pin_resets_the_count()
    {
        await CheckAsync("0000", ApproverPin);
        await CheckAsync("0000", ApproverPin);
        Assert.Equal((2, false), await StateAsync(_requester));

        Assert.Null(await CheckAsync(RequesterPin, ApproverPin));
        Assert.Equal((0, false), await StateAsync(_requester));
    }

    /// <summary>
    /// El fallo cuenta para el dueño del PIN equivocado, no para quien está frente a la pantalla.
    /// </summary>
    [Fact]
    public async Task A_wrong_approver_pin_counts_for_the_approver()
    {
        Assert.StartsWith(TwoPinApproval.WrongApproverPinMessage, await CheckAsync(RequesterPin, "0000"));

        Assert.Equal((0, false), await StateAsync(_requester));
        Assert.Equal((1, false), await StateAsync(_approver));
    }

    /// <summary>
    /// Con el PIN de quien autoriza bloqueado, la autorización no pasa aunque teclee bien.
    /// </summary>
    [Fact]
    public async Task A_locked_approver_cannot_approve()
    {
        await using (var db = database.CreateContext())
        {
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == _approver)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.PinLockedAtUtc, DateTime.UtcNow).SetProperty(u => u.FailedPinAttempts, 5));
        }

        Assert.Equal(TwoPinApproval.ApproverLockedMessage, await CheckAsync(RequesterPin, ApproverPin));
    }

    private async Task<string?> CheckAsync(string requesterPin, string approverPin)
    {
        await using var db = database.CreateContext();
        var verifier = new TwoPinVerifier(new SqlContextFactory(database), null!, Hasher, TimeProvider.System, NullLogger<TwoPinVerifier>.Instance);

        return await verifier.CheckAsync(SeedIds.Property, _requester, requesterPin, _approver, UserGrants.Everything,
            approverPin, "probar");
    }

    private async Task<(int Failures, bool Locked)> StateAsync(Guid id)
    {
        await using var db = database.CreateContext();
        var user = await db.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == id);
        return (user.FailedPinAttempts, user.PinLockedAtUtc is not null);
    }

    private static E.User Person(Guid id, string pin)
    {
        var name = $"pin-{id:N}@test.local";

        var user = new E.User
        {
            Id = id,
            PropertyId = SeedIds.Property,
            FullName = $"PIN {id.ToString()[..8]}",
            Role = UserRole.Staff,
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = name,
            NormalizedEmail = name.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true
        };

        user.PinHash = Hasher.HashPassword(user, pin);
        return user;
    }
}
