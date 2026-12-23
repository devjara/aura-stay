using AuraStay.Web.Features.Notifications.Center.Services;

namespace AuraStay.Tests.Support;

/// <summary>Apunta los avisos al equipo en vez de emitirlos.</summary>
public sealed class RecordedStaffAlerts : IStaffAlerts
{
    public List<StaffAlert> Raised { get; } = [];

    public Task RaiseAsync(Guid propertyId, StaffAlert alert, CancellationToken ct = default)
    {
        Raised.Add(alert);
        return Task.CompletedTask;
    }
}
