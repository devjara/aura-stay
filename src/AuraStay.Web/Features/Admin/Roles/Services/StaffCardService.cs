using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Lee la ficha de acceso de una persona: su acceso y su dinero, nada de recursos humanos.
/// </summary>
public sealed class StaffCardService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    TimeProvider clock)
{
    public const int CutsShown = 5;

    public const string NotAllowedMessage = "Tu perfil no permite ver la ficha de otras personas.";

    /// <summary>
    /// La ficha de una persona. La propia la ve siempre; la de otra persona, quien puede ver Usuarios y roles.
    /// </summary>
    public async Task<StaffCard> GetAsync(Guid userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = tenant.PropertyId ?? throw new InvalidOperationException("Selecciona una propiedad antes de abrir una ficha.");
        var mine = principal.Current is { } current ? await grants.ForAsync(current) : UserGrants.None;
        var self = session.Id == userId;

        if (!self && !mine.Allows(ModuleAccess.Users, AccessLevel.View))
            throw new InvalidOperationException(NotAllowedMessage);

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.PropertyId == propertyId && u.Id != SystemIds.SystemUser && u.Role != UserRole.SuperAdmin)
            .Select(u => new
            {
                u.Id, u.FullName, u.Email, u.AccessRoleId, u.IsActive, u.LastLoginAtUtc, HasPin = u.PinHash != null, PinLocked = u.PinLockedAtUtc != null, u.CashFloat, u.Role,
                RoleName = u.AccessRole != null ? u.AccessRole.Name : null,
                RoleColor = u.AccessRole != null ? u.AccessRole.Color : null,
                RoleIsSystem = u.AccessRole != null && u.AccessRole.IsSystem
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Esa persona ya no está en el equipo de la propiedad.");

        var allAccess = user.Role == UserRole.Admin || user.RoleIsSystem;
        var exceptions = await ExceptionsAsync(db, propertyId, userId, ct);
        var modules = allAccess ? [] : await ModulesAsync(db, user.AccessRoleId, exceptions, ct);

        var person = new StaffCardPerson(user.Id, user.FullName, user.Email ?? "", user.AccessRoleId ?? Guid.Empty,
            user.IsActive, user.LastLoginAtUtc is null, user.HasPin, Utc(user.LastLoginAtUtc)) { PinLocked = user.PinLocked };

        var cash = await CashAsync(db, propertyId, userId, user.CashFloat, ct);

        return new StaffCard(
            person,
            IsSelf: self,
            CanGrant: !self && !allAccess && mine.Allows(ModuleAccess.Users, AccessLevel.Critical),
            CanEditAccount: mine.Allows(ModuleAccess.Users, AccessLevel.Edit),
            CanSetFloat: !self && mine.Allows(ModuleAccess.Payments, AccessLevel.Critical),
            AllAccess: allAccess,
            RoleName: user.RoleName ?? "Sin perfil",
            RoleColor: user.RoleColor ?? "secondary",
            Modules: modules,
            Exceptions: exceptions,
            Money: await MoneyAsync(db, propertyId, userId, ct),
            Cash: cash,
            Today: await TodayAsync(db, propertyId, userId, ct));
    }

    private async Task<IReadOnlyList<AccessExceptionRow>> ExceptionsAsync(AppDbContext db, Guid propertyId, Guid userId, CancellationToken ct) =>
        await db.UserAccessExceptions.AsNoTracking()
            .Where(x => x.UserId == userId && x.PropertyId == propertyId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new AccessExceptionRow(x.Module, x.CanView, x.CanEdit, x.CanCritical, x.Reason,
                x.GrantedByName, x.CreatedAtUtc, x.ExpiresAtUtc))
            .ToListAsync(ct);

    private async Task<IReadOnlyList<StaffCardModule>> ModulesAsync(AppDbContext db, Guid? roleId, IReadOnlyList<AccessExceptionRow> exceptions,
        CancellationToken ct)
    {
        var profile = roleId is { } id
            ? await db.AccessRoleGrants.AsNoTracking()
                .Where(g => g.RoleId == id)
                .ToDictionaryAsync(g => g.Module, g => (g.CanView, g.CanEdit, g.CanCritical), ct)
            : [];

        return StaffCardRules.Modules(profile, exceptions, clock.GetUtcNow().UtcDateTime);
    }

    private async Task<StaffCardCash> CashAsync(AppDbContext db, Guid propertyId, Guid userId, decimal? ownFloat, CancellationToken ct)
    {
        var settings = await db.PropertyCashSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PropertyId == propertyId)
            .Select(s => (decimal?)s.DefaultFloat)
            .FirstOrDefaultAsync(ct);

        var cuts = await db.CashCuts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.Shift!.OpenedByUserId == userId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(CutsShown)
            .Select(c => new { c.Id, c.Code, c.Type, c.CreatedAtUtc, c.CountedCash, c.ExpectedCash, c.IsFlagged, c.ReviewedByName, c.ReviewNote })
            .ToListAsync(ct);

        return new StaffCardCash(ownFloat, settings ?? new Common.Persistence.Entities.PropertyCashSettings { PropertyId = propertyId }.DefaultFloat,
        [
            .. cuts.Select(c => new StaffCardCut(c.Id, c.Code, c.Type == CashCutType.Final, Local(c.CreatedAtUtc),
                c.CountedCash - c.ExpectedCash, c.IsFlagged, c.ReviewedByName, c.ReviewNote))
        ]);
    }

    private async Task<StaffCardMoney> MoneyAsync(AppDbContext db, Guid propertyId, Guid userId, CancellationToken ct)
    {
        var (dayStart, dayEnd) = Today();
        var monthStart = MonthStart();

        var charges = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.RecordedByUserId == userId && p.PaidAtUtc >= dayStart && p.PaidAtUtc < dayEnd
                && p.PaymentType != PaymentType.Refund && p.PaymentType != PaymentType.Tip
                && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded))
            .Select(p => new { p.Provider, p.Amount })
            .ToListAsync(ct);

        var open = await db.CashShifts.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PropertyId == propertyId && s.OpenedByUserId == userId && s.Status == CashShiftStatus.Open)
            .Select(s => (DateTime?)s.OpenedAtUtc)
            .FirstOrDefaultAsync(ct);

        var month = await db.CashCuts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.Type == CashCutType.Final && c.Shift!.OpenedByUserId == userId && c.CreatedAtUtc >= monthStart)
            .Select(c => new { Difference = c.CountedCash - c.ExpectedCash, c.IsFlagged })
            .ToListAsync(ct);

        var refunds = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.RecordedByUserId == userId && p.PaymentType == PaymentType.Refund && p.PaidAtUtc >= monthStart)
            .Select(p => p.ApprovedByUserId)
            .ToListAsync(ct);

        var approverIds = refunds.OfType<Guid>().Distinct().ToList();
        var approvers = await db.Users.AsNoTracking()
            .Where(u => approverIds.Contains(u.Id))
            .OrderBy(u => u.FullName)
            .Select(u => u.FullName)
            .ToListAsync(ct);

        return new StaffCardMoney(
            charges.Sum(c => c.Amount), charges.Count, charges.Where(c => c.Provider == PaymentProvider.Cash).Sum(c => c.Amount),
            open is not null, open is { } at ? Local(at) : null,
            month.Sum(c => c.Difference), month.Count(c => c.IsFlagged),
            refunds.Count, approvers);
    }

    private async Task<IReadOnlyList<StaffCardActivity>> TodayAsync(AppDbContext db, Guid propertyId, Guid userId, CancellationToken ct)
    {
        var (dayStart, dayEnd) = Today();

        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.RecordedByUserId == userId && p.PaidAtUtc >= dayStart && p.PaidAtUtc < dayEnd)
            .Select(p => new
            {
                p.PaidAtUtc, p.PaymentType, p.Provider, p.Amount, p.Status,
                Booking = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == p.BookingId).Select(b => b.BookingCode).FirstOrDefault()
            })
            .ToListAsync(ct);

        var shifts = await db.CashShifts.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PropertyId == propertyId && s.OpenedByUserId == userId && s.OpenedAtUtc >= dayStart && s.OpenedAtUtc < dayEnd)
            .Select(s => new { s.OpenedAtUtc, s.OpeningFloat })
            .ToListAsync(ct);

        var cuts = await db.CashCuts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.Shift!.OpenedByUserId == userId && c.CreatedAtUtc >= dayStart && c.CreatedAtUtc < dayEnd)
            .Select(c => new { c.CreatedAtUtc, c.Code, c.Type, c.CountedCash })
            .ToListAsync(ct);

        var outflows = await db.CashOutflows.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.PropertyId == propertyId && o.RegisteredByUserId == userId && o.AtUtc >= dayStart && o.AtUtc < dayEnd)
            .Select(o => new { o.AtUtc, o.Concept, o.Amount })
            .ToListAsync(ct);

        IEnumerable<StaffCardActivity> rows =
        [
            .. payments.Select(p => new StaffCardActivity(Local(p.PaidAtUtc),
                StaffCardRules.PaymentText(p.PaymentType, p.Provider, p.Status, p.Booking),
                p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount,
                p.PaymentType == PaymentType.Refund ? "danger" : p.Status == PaymentStatus.Failed ? "secondary" : "success")),
            .. shifts.Select(s => new StaffCardActivity(Local(s.OpenedAtUtc), "Abrió su caja", s.OpeningFloat, "info")),
            .. cuts.Select(c => new StaffCardActivity(Local(c.CreatedAtUtc),
                c.Type == CashCutType.Final ? $"Cerró su caja · {c.Code}" : $"Corte parcial · {c.Code}", c.CountedCash, "primary")),
            .. outflows.Select(o => new StaffCardActivity(Local(o.AtUtc), $"Salida de caja · {o.Concept}", -o.Amount, "warning"))
        ];

        return [.. rows.OrderByDescending(r => r.At)];
    }

    private (DateTime From, DateTime To) Today()
    {
        var zone = clock.LocalTimeZone;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, zone));
        return (TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), zone),
            TimeZoneInfo.ConvertTimeToUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue), zone));
    }

    private DateTime MonthStart()
    {
        var zone = clock.LocalTimeZone;
        var now = TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, zone);
        return TimeZoneInfo.ConvertTimeToUtc(new DateTime(now.Year, now.Month, 1), zone);
    }

    private DateTimeOffset Local(DateTime utc)
    {
        var value = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(value), clock.LocalTimeZone);
    }

    private static DateTime? Utc(DateTime? value) =>
        value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}
