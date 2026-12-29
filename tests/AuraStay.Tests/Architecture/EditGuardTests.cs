using System.Reflection;
using AuraStay.Tests.Support;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui;
using AuraStay.Web.Common.Ui.Toasts;
using AuraStay.Web.Features.Devices.Registry.Services;
using AuraStay.Web.Features.Events.Agenda.Services;
using AuraStay.Web.Features.Events.Leads.Services;
using AuraStay.Web.Features.Hospitality.Addons.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Cleaning.Services;
using AuraStay.Web.Features.Hospitality.Coupons.Services;
using AuraStay.Web.Features.Hospitality.IcalSync.Services;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using AuraStay.Web.Features.Hospitality.Zone.Services;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using AuraStay.Web.Features.Luggage.Storage.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Notifications.Email.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Architecture;

/// <summary>
/// Quien solo puede ver no guarda nada: cada método que escribe lo rechaza antes de tocar la base.
/// </summary>
public sealed class EditGuardTests
{
    private static readonly string[] WritePrefixes =
        ["Save", "Create", "Update", "Delete", "Set", "Transition", "Register", "Duplicate", "Assign", "Add", "Remove", "Release", "Change",
         "Notify", "Claim", "Dispose", "Verify", "Unverify", "Deliver", "Sync", "RetryFailed", "Regenerate", "Connect", "CheckDomain", "Start", "Finish", "Reopen", "Undo"];

    private static readonly string[] OwnAlerts = ["SetReadAsync", "MarkAllReadAsync"];

    public static TheoryData<Type, string> Writes()
    {
        Type[] services =
        [
            typeof(HardwareService), typeof(AgendaService), typeof(LeadService), typeof(EventPlanService), typeof(AddonService), typeof(BookingService), typeof(CleaningService), typeof(CouponService),
            typeof(IcalSyncService), typeof(RateRuleService), typeof(OpportunityService), typeof(ZoneService), typeof(PlanService), typeof(LostPropertyService), typeof(LuggageService), typeof(NotificationCenterService), typeof(PropertyEmailService)
        ];

        var data = new TheoryData<Type, string>();
        foreach (var service in services)
            foreach (var method in service.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                if (typeof(Task).IsAssignableFrom(method.ReturnType) && !OwnAlerts.Contains(method.Name)
                    && WritePrefixes.Any(p => method.Name.StartsWith(p, StringComparison.Ordinal)))
                    data.Add(service, method.Name);
        return data;
    }

    /// <summary>
    /// Sin permiso de editar, el método se detiene aunque no haya base detrás.
    /// </summary>
    [Theory]
    [MemberData(nameof(Writes))]
    public async Task A_viewer_cannot_write(Type service, string method)
    {
        var target = Build(service);
        var info = service.GetMethods().Single(m => m.Name == method && m.DeclaringType == service);
        var arguments = info.GetParameters()
            .Select(p => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();

        await Assert.ThrowsAsync<EditDeniedException>(() => (Task)info.Invoke(target, arguments)!);
    }

    /// <summary>
    /// La pantalla avisa antes de abrir el formulario, y con permiso no dice nada.
    /// </summary>
    [Fact]
    public async Task The_gate_warns_only_without_permission()
    {
        using var toasts = new ToastService(TimeProvider.System);

        Assert.True(await new EditGate(TestGuard.Allow, toasts).CheckAsync(ModuleAccess.Bookings));
        Assert.Empty(toasts.Items);

        Assert.False(await new EditGate(TestGuard.Deny, toasts).CheckAsync(ModuleAccess.Bookings));
        Assert.Equal(EditDeniedException.Text, Assert.Single(toasts.Items).Text);
    }

    private static object Build(Type service)
    {
        var constructor = service.GetConstructors().Single();
        var arguments = constructor.GetParameters().Select(p =>
            p.ParameterType == typeof(IEditGuard) ? TestGuard.Deny
            : p.ParameterType == typeof(IDataProtectionProvider) ? new EphemeralDataProtectionProvider()
            : p.ParameterType == typeof(IOptions<AuraStay.Web.Common.Email.EmailOptions>) ? (object)Options.Create(new AuraStay.Web.Common.Email.EmailOptions())
            : null).ToArray();
        return constructor.Invoke(arguments);
    }
}
