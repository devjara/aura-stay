using System.Net;
using System.Reflection;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Admin.Roles;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Hospitality.Payments;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>Los formularios conservan el conteo a ciegas y entregan la autorización al contrato existente.</summary>
public sealed class CashFrontendTests
{
    private static readonly CashApprover Supervisor = new(Guid.NewGuid(), "Gerencia");
    private static readonly CashAuditStamp Owner = new("owner", "Mariana", DateTimeOffset.Now);
    private static CashShiftRow Shift => new(Guid.NewGuid(), "CAJA-1", Owner, 100, 1234, 56, [], [new(CashBankMethod.Transfer, 987, 987)]);

    [Theory]
    [InlineData(499.99, false)]
    [InlineData(500, false)]
    [InlineData(500.01, true)]
    public async Task Only_outflows_above_the_limit_request_approval(double amount, bool expected)
    {
        await using var host = new RenderHost();
        var root = await host.Render<CashOperationModal>(new()
        {
            ["IsOutflow"] = true, ["SuggestedAmount"] = (decimal)amount,
            ["OutflowLimit"] = 500m, ["Approvers"] = new[] { Supervisor }
        });
        Assert.Equal(expected, root.Contains("outflow-own-pin"));
    }

    [Fact]
    public async Task An_opening_float_above_the_outflow_limit_needs_no_approval()
    {
        await using var host = new RenderHost();
        var html = await host.Render<CashOperationModal>(new() { ["SuggestedAmount"] = 1000m, ["OutflowLimit"] = 500m });
        Assert.DoesNotContain("outflow-own-pin", html);
    }

    [Fact]
    public async Task A_large_outflow_without_an_approver_cannot_be_submitted()
    {
        await using var host = new RenderHost();
        var called = false;
        var html = await host.Render<CashOperationModal>(new()
        {
            ["IsOutflow"] = true, ["SuggestedAmount"] = 501m, ["OutflowLimit"] = 500m,
            ["OnSubmit"] = EventCallback.Factory.Create<(decimal, string, CashApproval?)>(this, _ => called = true)
        });
        await host.Invoke(host.Get<CashOperationModal>(), "SubmitAsync");
        Assert.Contains("No hay otra persona", html);
        Assert.False(called);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Outflow_attempts_send_both_pins_and_clear_them_even_on_failure(bool fail)
    {
        await using var host = new RenderHost();
        CashApproval? received = null;
        await host.Render<CashOperationModal>(new()
        {
            ["IsOutflow"] = true, ["SuggestedAmount"] = 501m, ["OutflowLimit"] = 500m,
            ["Approvers"] = new[] { Supervisor },
            ["OnSubmit"] = EventCallback.Factory.Create<(decimal Amount, string Concept, CashApproval? Approval)>(this, value =>
            {
                received = value.Approval;
                if (fail) throw new InvalidOperationException("Intento rechazado");
            })
        });
        var fields = host.Get<CashApprovalFields>();
        Set(host.Get<CashOperationModal>(), "_concept", "Compra de gas");
        Set(fields, "_approverId", (Guid?)Supervisor.Id);
        Set(fields, "_requesterPin", "1234");
        await host.Invoke(host.Get<CashOperationModal>(), "SubmitAsync");
        Assert.Null(received);
        Set(fields, "_approverPin", "5678");
        if (fail) await Assert.ThrowsAsync<InvalidOperationException>(() => host.Invoke(host.Get<CashOperationModal>(), "SubmitAsync"));
        else await host.Invoke(host.Get<CashOperationModal>(), "SubmitAsync");
        Assert.Equal(new CashApproval(Supervisor.Id, "1234", "5678"), received);
        Assert.Equal("", fields.Capture().RequesterPin);
        Assert.Equal("", fields.Capture().ApproverPin);
    }

    [Fact]
    public async Task A_blind_box_never_renders_receipts_refunds_or_expected_cash()
    {
        await using var host = new RenderHost();
        var html = await host.Render<CashShiftPanel>(new() { ["Snapshot"] = new CashShiftSnapshot(Shift with { IsBlind = true }, [], []) });
        Assert.Contains("Lo esperado se ve al guardar tu corte", html);
        Assert.DoesNotContain("Cobros en efectivo", html);
        Assert.DoesNotContain("Reembolsos", html);
        Assert.DoesNotContain("Efectivo esperado", html);
        Assert.DoesNotContain(CashDisplay.Money(1234), html);
    }

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    public async Task Unlock_requires_a_locked_pin_edit_access_and_another_person(bool locked, bool edit, bool self, bool visible)
    {
        await using var host = new RenderHost();
        var card = Card(locked, edit, self);
        var html = await host.Render<StaffCardView>(new()
        {
            ["Data"] = Activity(card), ["OnUnlockPin"] = EventCallback.Factory.Create(this, () => { })
        });
        Assert.Equal(visible, html.Contains(">Desbloquear PIN</button>"));
        Assert.Equal(locked, html.Contains(">PIN bloqueado</strong>"));
    }

    [Fact]
    public async Task A_card_without_actions_does_not_show_write_buttons()
    {
        await using var host = new RenderHost();
        var html = await host.Render<StaffCardView>(new() { ["Data"] = Activity(Card(true, true, false) with { CanGrant = true }) });
        Assert.DoesNotContain(">Editar cuenta</button>", html);
        Assert.DoesNotContain(">Agregar excepción</button>", html);
        Assert.DoesNotContain(">Desbloquear PIN</button>", html);
    }

    private static StaffCard Card(bool locked, bool edit, bool self) => new(
        new StaffCardPerson(Guid.NewGuid(), "Mariana", "mariana@example.test", Guid.NewGuid(), true, false, true, null) { PinLocked = locked },
        self, false, edit, false, "Recepción", "primary", [], [], new(false, null), new(null, 0, []));

    private static StaffSheet Activity(StaffCard card) => new(card, new(2026, 12, 25), new(2026, 12, 1), new(2026, 12, 25), []);

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(-1, false, true)]
    [InlineData(-1, true, false)]
    public async Task Payment_dates_request_approval_only_for_a_past_date_without_critical_access(int days, bool critical, bool required)
    {
        await using var host = new RenderHost();
        PaymentDraft? received = null;
        var booking = new PayableBooking { Id = Guid.NewGuid(), Code = "RES-1", GuestName = "Ana", UnitName = "Mar", Total = 100, Paid = 0 };
        await host.Render<RegisterPaymentModal>(new()
        {
            ["IsOpen"] = true, ["Bookings"] = new[] { booking }, ["CanBackdateAlone"] = critical,
            ["Approvers"] = new[] { Supervisor },
            ["OnSubmit"] = new Func<PaymentDraft, Task<string?>>(draft => { received = draft; return Task.FromResult<string?>("Revisa el PIN"); })
        });
        var modal = host.Get<RegisterPaymentModal>();
        var form = modal.GetType().GetField("_form", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(modal)!;
        form.GetType().GetProperty("BookingId")!.SetValue(form, booking.Id);
        form.GetType().GetProperty("Amount")!.SetValue(form, (decimal?)50m);
        form.GetType().GetProperty("PaidOn")!.SetValue(form, DateOnly.FromDateTime(DateTime.Now).AddDays(days));
        await host.Refresh(modal);
        if (required)
        {
            var fields = host.Get<CashApprovalFields>();
            Set(fields, "_approverId", (Guid?)Supervisor.Id);
            Set(fields, "_requesterPin", "1234");
            Set(fields, "_approverPin", "5678");
        }
        await host.Invoke(modal, "SubmitAsync");
        Assert.NotNull(received);
        Assert.Equal(required ? Supervisor.Id : (Guid?)null, received.ApproverId);
        Assert.Equal(required ? "1234" : "", received.RequesterPin);
        Assert.Equal(required ? "5678" : "", received.ApproverPin);
        if (required)
        {
            Assert.Equal("", host.Get<CashApprovalFields>().Capture().RequesterPin);
            Assert.Equal("", host.Get<CashApprovalFields>().Capture().ApproverPin);
        }
    }

    private static void Set(object component, string name, object value) => component.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(component, value);

    [Fact]
    public async Task Refund_attempts_use_the_shared_authorization_and_clear_pins_after_rejection()
    {
        await using var host = new RenderHost();
        RefundDraft? received = null;
        var movement = new PaymentMovement
        {
            Id = Guid.NewGuid(), BookingId = Guid.NewGuid(), BookingCode = "RES-1", GuestName = "Ana", UnitName = "Mar",
            Provider = AuraStay.Web.Common.Domain.PaymentProvider.Cash, Concept = AuraStay.Web.Common.Domain.PaymentType.Balance,
            Status = AuraStay.Web.Common.Domain.PaymentStatus.Succeeded, Amount = 100, PaidAtUtc = DateTime.UtcNow, PaidAtLocal = DateTime.Now
        };
        await host.Render<RefundModal>(new()
        {
            ["IsOpen"] = true, ["Target"] = RefundTarget.Of(movement), ["Refundable"] = 100m, ["Approvers"] = new[] { Supervisor },
            ["OnSubmit"] = new Func<RefundDraft, Task<string?>>(draft => { received = draft; return Task.FromResult<string?>("Quedan 2 intentos antes de bloquearlo"); })
        });
        var fields = host.Get<CashApprovalFields>();
        Set(fields, "_approverId", (Guid?)Supervisor.Id);
        Set(fields, "_requesterPin", "1234");
        Set(fields, "_approverPin", "5678");
        await host.Invoke(host.Get<RefundModal>(), "SubmitAsync");
        Assert.NotNull(received);
        Assert.Equal(Supervisor.Id, received.ApproverId);
        Assert.Equal("1234", received.RequesterPin);
        Assert.Equal("5678", received.ApproverPin);
        Assert.Equal("", fields.Capture().RequesterPin);
        Assert.Equal("", fields.Capture().ApproverPin);
    }

    /// <summary>Si se teclea más de lo que queda, se avisa y no se devuelve otra cifra.</summary>
    [Fact]
    public async Task A_refund_over_the_limit_is_refused_instead_of_trimmed()
    {
        await using var host = new RenderHost();
        var sent = new List<decimal>();
        var target = new RefundTarget(Guid.NewGuid(), 100m, "MXN", AuraStay.Web.Common.Domain.PaymentProvider.Transfer, "Evento", "Boda", "el evento");
        await host.Render<RefundModal>(new()
        {
            ["IsOpen"] = true, ["Target"] = target, ["Refundable"] = 60m, ["Approvers"] = new[] { Supervisor },
            ["OnSubmit"] = new Func<RefundDraft, Task<string?>>(draft => { sent.Add(draft.Amount); return Task.FromResult<string?>(null); })
        });
        var modal = host.Get<RefundModal>();

        await host.Change(modal, "OnAmountChanged", "70");
        await host.Invoke(modal, "SubmitAsync");
        Assert.Empty(sent);

        await host.Change(modal, "OnAmountChanged", "60");
        await host.Invoke(modal, "SubmitAsync");
        Assert.Equal([60m], sent);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task A_saved_cut_shows_the_result_and_only_its_owner_can_explain(bool canExplain, bool expected)
    {
        await using var host = new RenderHost();
        var cut = new CashCutRow(Guid.NewGuid(), Guid.NewGuid(), "CORTE-1", CashCutKind.Final, Shift,
            [new(100, true, 1)], [], Owner, null, Owner, 0, "", "Sesión");
        var html = await host.Render<CashCutDetailModal>(new()
        {
            ["Cut"] = cut, ["CanExplain"] = canExplain, ["OnExplain"] = EventCallback.Factory.Create<string>(this, _ => { })
        });
        Assert.Contains("Contaste", html);
        Assert.Contains("Se esperaba", html);
        Assert.Equal(expected, html.Contains("cash-explanation"));
    }

    [Fact]
    public async Task Box_calendar_accepts_only_current_month_through_today_even_when_callback_is_invoked_directly()
    {
        await using var host = new RenderHost();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var first = new DateOnly(today.Year, today.Month, 1);
        var received = new List<DateOnly>();
        await host.Render<CashBoxesToday>(new()
        {
            ["Day"] = new CashBoxDay(first.AddDays(-1), 100, []), ["Rules"] = new CashRules(100, 500, 0),
            ["OnDayChanged"] = EventCallback.Factory.Create<DateOnly>(this, day => received.Add(day))
        });
        var picker = host.Get<AuraStay.Web.Common.Ui.Forms.AppDatePicker>();
        Assert.Equal(first, picker.Min);
        Assert.Equal(today, picker.Max);
        var boxes = host.Get<CashBoxesToday>();
        foreach (var invalid in new[] { first.AddDays(-1), first.AddMonths(-6), today.AddDays(1) })
        {
            await host.Invoke(boxes, "ChangeDayAsync", invalid);
            await picker.SelectAsync(invalid.ToString("yyyy-MM-dd"));
        }
        Assert.Empty(received);
        await host.Invoke(boxes, "ChangeDayAsync", first);
        await host.Invoke(boxes, "ChangeDayAsync", today);
        Assert.Equal(new[] { first, today }, received);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cut_history_and_detail_keep_flag_frozen_limit_and_review_without_allowing_another_explanation(bool reviewed)
    {
        var cut = new CashCutRow(Guid.NewGuid(), Guid.NewGuid(), "CORTE-1", CashCutKind.Final,
            Shift with { FloatSource = CashFloatSource.Hotel }, [new(100, true, 1)], [], Owner, null, Owner, 0, "", "Sesión")
        {
            IsFlagged = true, DiscrepancyLimit = 25,
            ReviewedBy = reviewed ? new("manager", "Gerente", Owner.At) : null,
            ReviewNote = reviewed ? "Diferencia verificada <correctamente>" : null
        };
        foreach (var detail in new[] { false, true })
        {
            await using var host = new RenderHost();
            var html = detail
                ? await host.Render<CashCutDetailModal>(new() { ["Cut"] = cut, ["CanExplain"] = true, ["OnExplain"] = EventCallback.Factory.Create<string>(this, _ => { }) })
                : await host.Render<CashShiftPanel>(new() { ["Snapshot"] = new CashShiftSnapshot(null, [cut], []) });
            Assert.Contains("Bandera roja", html);
            Assert.Contains(CashDisplay.Money(25), html);
            Assert.Equal(!reviewed, html.Contains("Pendiente de revisión de gerencia"));
            Assert.Equal(reviewed, html.Contains("Gerente"));
            if (reviewed)
            {
                Assert.Contains(Owner.At.ToString("dd/MM/yyyy HH:mm"), html);
                Assert.Contains("Diferencia verificada", html);
            }
            if (detail)
            {
                Assert.Contains("El fondo del hotel", html);
                Assert.Equal(!reviewed, html.Contains("cash-explanation"));
            }
        }
    }

    [Fact]
    public async Task Historical_nulls_do_not_invent_a_limit_review_or_float_source()
    {
        await using var host = new RenderHost();
        var cut = new CashCutRow(Guid.NewGuid(), Guid.NewGuid(), "CORTE-ANTERIOR", CashCutKind.Final,
            Shift, [], [], Owner, null, Owner, 0, "", "Sesión");
        var html = await host.Render<CashCutDetailModal>(new() { ["Cut"] = cut });
        Assert.DoesNotContain("Tope al guardar", html);
        Assert.DoesNotContain("Bandera roja", html);
        Assert.DoesNotContain("Revisó", html);
        Assert.DoesNotContain("El fondo del hotel", html);
        Assert.DoesNotContain("Su fondo propio", html);
        Assert.DoesNotContain("Escrito al abrir", html);
    }

    [Theory]
    [InlineData(CashFloatSource.Personal, "Su fondo propio")]
    [InlineData(CashFloatSource.Hotel, "El fondo del hotel")]
    [InlineData(CashFloatSource.Manual, "Escrito al abrir")]
    public async Task Blind_shift_shows_the_saved_float_source_without_revealing_expected(CashFloatSource source, string label)
    {
        await using var host = new RenderHost();
        var html = await host.Render<CashShiftPanel>(new() { ["Snapshot"] = new CashShiftSnapshot(Shift with { IsBlind = true, FloatSource = source }, [], []) });
        Assert.Contains(label, html);
        Assert.Contains("Lo esperado se ve al guardar tu corte", html);
        Assert.DoesNotContain("Cobros en efectivo", html);
        Assert.DoesNotContain(CashDisplay.Money(1234), html);
    }

    /// <summary>
    /// Lo escrito no se recorta en silencio: se avisa y no se puede guardar.
    /// </summary>
    [Theory]
    [InlineData("100", true)]
    [InlineData("99.50", true)]
    [InlineData("100.01", false)]
    [InlineData("1.234", false)]
    [InlineData("0", false)]
    [InlineData("abc", false)]
    public async Task An_amount_over_the_balance_never_reaches_the_service(string typed, bool accepted)
    {
        await using var host = new RenderHost();
        var sent = 0;
        var booking = new PayableBooking { Id = Guid.NewGuid(), Code = "RES-1", GuestName = "Ana", UnitName = "Mar", Total = 150, Paid = 50 };
        await host.Render<RegisterPaymentModal>(new()
        {
            ["IsOpen"] = true, ["Bookings"] = new[] { booking },
            ["OnSubmit"] = new Func<PaymentDraft, Task<string?>>(_ => { sent++; return Task.FromResult<string?>(null); })
        });
        var modal = host.Get<RegisterPaymentModal>();
        await host.Change(modal, "OnBookingChanged", booking.Id.ToString());
        await host.Change(modal, "OnAmountInput", typed);
        await host.Refresh(modal);
        await host.Invoke(modal, "SubmitAsync");
        Assert.Equal(accepted ? 1 : 0, sent);
    }

    [Fact]
    public void The_booking_day_is_the_local_day()
    {
        var local = new DateTime(2026, 12, 20, 23, 30, 0, DateTimeKind.Local);
        Assert.Equal(new DateOnly(2026, 12, 20), PaymentService.BookedOn(local.ToUniversalTime()));
    }

    /// <summary>
    /// El cierre Z entrega dinero: sin quién lo recibe no se confirma. El corte X no lo pide. En ninguno puede quedar más fondo que lo contado.
    /// </summary>
    [Theory]
    [InlineData(CashCutKind.Final, "", 0, 0)]
    [InlineData(CashCutKind.Final, "luis", 0, 1)]
    [InlineData(CashCutKind.Final, "luis", 1000, 0)]
    [InlineData(CashCutKind.Partial, "", 0, 1)]
    public async Task A_cut_without_receiver_or_enough_cash_is_not_submitted(CashCutKind kind, string receiver, int retained, int expected)
    {
        await using var host = new RenderHost();
        var sent = 0;
        var modal = new CashCutCloseModal
        {
            Draft = new CashCutDraft { Kind = kind, ReceiverId = receiver, RetainedFloat = retained },
            OnSubmit = EventCallback.Factory.Create<CashCutDraft>(this, () => { sent++; })
        };
        typeof(CashCutCloseModal).GetField("_section", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(modal, 2);
        await host.Invoke(modal, "SubmitAsync");
        Assert.Equal(expected, sent);
    }

    private sealed class RenderHost : IAsyncDisposable, IComponentActivator
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;
        private readonly List<IComponent> _components = [];

        public RenderHost()
        {
            _services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(this)
                .AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
            _renderer = new(_services, _services.GetRequiredService<ILoggerFactory>());
        }

        public IComponent CreateInstance(Type type)
        {
            var instance = (IComponent)Activator.CreateInstance(type)!;
            _components.Add(instance);
            return instance;
        }

        public T Get<T>() where T : IComponent => _components.OfType<T>().Last();

        public Task Refresh(object component) => _renderer.Dispatcher.InvokeAsync(() =>
            typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(component, null));

        public Task Invoke(object component, string method, params object[] args) => _renderer.Dispatcher.InvokeAsync(() =>
            (Task)component.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(component, args)!);

        public Task Change(object component, string method, string value) => _renderer.Dispatcher.InvokeAsync(() =>
            component.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(component, [new ChangeEventArgs { Value = value }]));

        public Task<string> Render<T>(Dictionary<string, object?> parameters) where T : IComponent => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await _renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });

        public async ValueTask DisposeAsync() { await _renderer.DisposeAsync(); await _services.DisposeAsync(); }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => ValueTask.FromResult(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args) => ValueTask.FromResult(default(T)!);
    }
}
