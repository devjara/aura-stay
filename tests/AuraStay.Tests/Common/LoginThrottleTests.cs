using AuraStay.Web.Common.Security;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Common;

public class LoginThrottleTests
{
    private const string Email = "recepcion@aurastay.test";
    private const string Address = "203.0.113.7";

    private static (LoginThrottle Throttle, FakeTimeProvider Clock) Build()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        return (new LoginThrottle(clock), clock);
    }

    [Fact]
    public void With_no_failures_an_attempt_is_allowed()
    {
        var (throttle, _) = Build();

        Assert.False(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void The_fifth_account_failure_locks_it()
    {
        var (throttle, _) = Build();

        for (var i = 0; i < LoginThrottle.AccountAttempts - 1; i++)
        {
            throttle.RegisterFailure(Email, Address);
            Assert.False(throttle.Check(Email, Address).Blocked);
        }

        throttle.RegisterFailure(Email, Address);

        var verdict = throttle.Check(Email, Address);

        Assert.True(verdict.Blocked);
        Assert.True(verdict.RetryAfter > TimeSpan.Zero);
        Assert.True(verdict.RetryAfter <= TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void The_lock_releases_once_the_minute_passes()
    {
        var (throttle, clock) = Build();

        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure(Email, Address);

        Assert.True(throttle.Check(Email, Address).Blocked);

        clock.Advance(TimeSpan.FromSeconds(61));

        Assert.False(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void Old_failures_expire_and_stop_counting()
    {
        var (throttle, clock) = Build();

        // Cuatro fallos, luego una pausa larga: la ventana los olvida, así
        // que el quinto no debe bloquear nada.
        for (var i = 0; i < LoginThrottle.AccountAttempts - 1; i++)
            throttle.RegisterFailure(Email, Address);

        clock.Advance(TimeSpan.FromMinutes(6));

        throttle.RegisterFailure(Email, Address);

        Assert.False(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void A_successful_login_clears_the_account_bucket()
    {
        var (throttle, _) = Build();

        for (var i = 0; i < LoginThrottle.AccountAttempts - 1; i++)
            throttle.RegisterFailure(Email, Address);

        throttle.RegisterSuccess(Email);

        // Vuelve a tener los cinco intentos completos.
        for (var i = 0; i < LoginThrottle.AccountAttempts - 1; i++)
        {
            throttle.RegisterFailure(Email, Address);
            Assert.False(throttle.Check(Email, Address).Blocked);
        }
    }

    [Fact]
    public void A_successful_login_does_NOT_clear_the_address_bucket()
    {
        var (throttle, _) = Build();

        // Si un acceso correcto reiniciara el contador de la IP, a quien
        // tenga una cuenta cualquiera le bastaría intercalar un acceso bueno
        // cada pocos intentos para probar contraseñas de los demás sin
        // límite. Este test es el que impide volver a escribirlo así.
        for (var i = 0; i < LoginThrottle.AddressAttempts; i++)
            throttle.RegisterFailure($"victima{i}@aurastay.test", Address);

        throttle.RegisterSuccess("propia@aurastay.test");

        Assert.True(throttle.Check("otra@aurastay.test", Address).Blocked);
    }

    [Fact]
    public void One_colleague_does_not_lock_out_the_others_on_the_same_IP()
    {
        var (throttle, _) = Build();

        // Todo el personal del hotel sale por una sola IP pública. Cinco
        // fallos de recepción no pueden dejar a gerencia fuera.
        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure(Email, Address);

        Assert.True(throttle.Check(Email, Address).Blocked);
        Assert.False(throttle.Check("gerencia@aurastay.test", Address).Blocked);
    }

    [Fact]
    public void Many_different_emails_from_one_IP_end_up_locking_the_IP()
    {
        var (throttle, _) = Build();

        // El cubo de la cuenta no frena un barrido que cambia de correo en
        // cada intento; el de la dirección sí.
        for (var i = 0; i < LoginThrottle.AddressAttempts; i++)
            throttle.RegisterFailure($"intento{i}@aurastay.test", Address);

        Assert.True(throttle.Check("nuevo@aurastay.test", Address).Blocked);
    }

    [Fact]
    public void The_account_bucket_ignores_case_and_whitespace()
    {
        var (throttle, _) = Build();

        // Si no, probar "Recepcion@…" y " recepcion@… " serían cubos
        // separados y el límite se multiplicaría por cada variante.
        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure("  RECEPCION@AuraStay.test ", Address);

        Assert.True(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void With_no_known_address_it_still_throttles_by_account()
    {
        var (throttle, _) = Build();

        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure(Email, null);

        Assert.True(throttle.Check(Email, null).Blocked);
    }

    [Fact]
    public void Two_different_addresses_do_not_share_a_bucket()
    {
        var (throttle, _) = Build();

        for (var i = 0; i < LoginThrottle.AddressAttempts; i++)
            throttle.RegisterFailure($"intento{i}@aurastay.test", Address);

        Assert.True(throttle.Check("nuevo@aurastay.test", Address).Blocked);
        Assert.False(throttle.Check("nuevo@aurastay.test", "198.51.100.4").Blocked);
    }
}
