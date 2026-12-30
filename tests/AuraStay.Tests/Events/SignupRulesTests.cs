using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Events.Agenda.Models;
using Xunit;

namespace AuraStay.Tests.Events;

/// <summary>
/// Quién puede ir a una actividad: hospedado o con anticipo, y dentro de su estancia.
/// </summary>
public sealed class SignupRulesTests
{
    private static readonly DateOnly Arrival = new(2033, 5, 10);
    private static readonly DateOnly Departure = new(2033, 5, 13);

    private static SignupStay Stay(BookingStatus status = BookingStatus.Confirmed, bool deposit = true) =>
        new(Guid.NewGuid(), "AUR-1", "Familia Soto", "Cabaña Marea", Arrival, Departure, new(15, 0), new(12, 0), 4, status, deposit);

    private static ActivitySlot Slot(DateOnly date, int start = 17, int? end = 18) => new(date, new(start, 0), end is { } hour ? new TimeOnly(hour, 0) : null);

    [Theory]
    [InlineData(BookingStatus.CheckedIn, false, true)]
    [InlineData(BookingStatus.Confirmed, true, true)]
    [InlineData(BookingStatus.Pending, true, true)]
    [InlineData(BookingStatus.Confirmed, false, false)]
    [InlineData(BookingStatus.Pending, false, false)]
    [InlineData(BookingStatus.Cancelled, true, false)]
    [InlineData(BookingStatus.CheckedOut, true, false)]
    public void Only_guests_in_house_or_with_a_deposit_can_join(BookingStatus status, bool deposit, bool allowed) =>
        Assert.Equal(allowed, SignupRules.Problem(Stay(status, deposit), Slot(Arrival.AddDays(1))) is null);

    /// <summary>El día de llegada cuenta desde su hora, y el de salida hasta la suya.</summary>
    [Fact]
    public void The_activity_fits_inside_the_stay()
    {
        Assert.NotNull(SignupRules.Problem(Stay(), Slot(Arrival.AddDays(-1))));
        Assert.NotNull(SignupRules.Problem(Stay(), Slot(Departure.AddDays(1))));

        Assert.Contains("15:00", SignupRules.Problem(Stay(), Slot(Arrival, 10, 11)));
        Assert.Null(SignupRules.Problem(Stay(BookingStatus.CheckedIn), Slot(Arrival, 10, 11)));
        Assert.Null(SignupRules.Problem(Stay(), Slot(Arrival, 15, 16)));

        Assert.Null(SignupRules.Problem(Stay(), Slot(Departure, 11, 12)));
        Assert.Contains("12:00", SignupRules.Problem(Stay(), Slot(Departure, 11, 13)));
    }

    [Theory]
    [InlineData(9, 10, 10, 11, false)]
    [InlineData(9, 11, 10, 12, true)]
    [InlineData(10, 12, 9, 11, true)]
    [InlineData(9, 0, 9, 10, true)]
    [InlineData(9, 0, 10, 11, false)]
    public void Two_activities_overlap_by_their_hours(int start, int end, int otherStart, int otherEnd, bool expected) =>
        Assert.Equal(expected, SignupRules.Overlap(new(start, 0), end == 0 ? null : new TimeOnly(end, 0), new(otherStart, 0), new TimeOnly(otherEnd, 0)));

    /// <summary>No van más personas que las de la reserva, ni las que ya están en otra cosa, ni las que no caben.</summary>
    [Fact]
    public void People_are_limited_by_the_booking_the_hour_and_the_room()
    {
        Assert.Null(SignupRules.PeopleProblem(4, Stay(), 0, null));
        Assert.Contains("4 personas", SignupRules.PeopleProblem(5, Stay(), 0, null));
        Assert.Contains("quedan 2 personas", SignupRules.PeopleProblem(3, Stay(), 2, null));
        Assert.Contains("queda 1 lugar", SignupRules.PeopleProblem(2, Stay(), 0, 1));
        Assert.NotNull(SignupRules.PeopleProblem(0, Stay(), 0, null));
    }

    [Fact]
    public void An_activity_is_checked_before_saving()
    {
        var today = new DateOnly(2033, 5, 1);
        var draft = new ActivityDraft(null, "Yoga", null, today, new(9, 0), new(10, 0), null, 20, true, ActivityDraft.NoRepeat);

        Assert.Null(AgendaRules.Problem(draft, today));
        Assert.NotNull(AgendaRules.Problem(draft with { Title = " " }, today));
        Assert.NotNull(AgendaRules.Problem(draft with { EndTime = new TimeOnly(9, 0) }, today));
        Assert.NotNull(AgendaRules.Problem(draft with { Capacity = 0 }, today));
        Assert.NotNull(AgendaRules.Problem(draft with { Date = today.AddDays(-1) }, today));
        Assert.Null(AgendaRules.Problem(draft with { Id = Guid.NewGuid(), Date = today.AddDays(-1) }, today));
    }
}
