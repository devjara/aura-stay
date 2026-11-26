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
    public void Sin_fallos_se_puede_intentar()
    {
        var (throttle, _) = Build();

        Assert.False(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void Al_quinto_fallo_de_la_cuenta_se_bloquea()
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
    public void El_bloqueo_se_suelta_al_pasar_el_minuto()
    {
        var (throttle, clock) = Build();

        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure(Email, Address);

        Assert.True(throttle.Check(Email, Address).Blocked);

        clock.Advance(TimeSpan.FromSeconds(61));

        Assert.False(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void Los_fallos_viejos_caducan_y_no_suman()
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
    public void Entrar_bien_limpia_el_cubo_de_la_cuenta()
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
    public void Entrar_bien_NO_limpia_el_cubo_de_la_direccion()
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
    public void Un_companero_no_bloquea_a_los_demas_de_la_misma_IP()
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
    public void Muchos_correos_distintos_desde_una_IP_acaban_bloqueando_la_IP()
    {
        var (throttle, _) = Build();

        // El cubo de la cuenta no frena un barrido que cambia de correo en
        // cada intento; el de la dirección sí.
        for (var i = 0; i < LoginThrottle.AddressAttempts; i++)
            throttle.RegisterFailure($"intento{i}@aurastay.test", Address);

        Assert.True(throttle.Check("nuevo@aurastay.test", Address).Blocked);
    }

    [Fact]
    public void El_cubo_de_la_cuenta_no_distingue_mayusculas_ni_espacios()
    {
        var (throttle, _) = Build();

        // Si no, probar "Recepcion@…" y " recepcion@… " serían cubos
        // separados y el límite se multiplicaría por cada variante.
        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure("  RECEPCION@AuraStay.test ", Address);

        Assert.True(throttle.Check(Email, Address).Blocked);
    }

    [Fact]
    public void Sin_direccion_conocida_sigue_frenando_por_cuenta()
    {
        var (throttle, _) = Build();

        for (var i = 0; i < LoginThrottle.AccountAttempts; i++)
            throttle.RegisterFailure(Email, null);

        Assert.True(throttle.Check(Email, null).Blocked);
    }

    [Fact]
    public void Dos_direcciones_distintas_no_comparten_cubo()
    {
        var (throttle, _) = Build();

        for (var i = 0; i < LoginThrottle.AddressAttempts; i++)
            throttle.RegisterFailure($"intento{i}@aurastay.test", Address);

        Assert.True(throttle.Check("nuevo@aurastay.test", Address).Blocked);
        Assert.False(throttle.Check("nuevo@aurastay.test", "198.51.100.4").Blocked);
    }
}
