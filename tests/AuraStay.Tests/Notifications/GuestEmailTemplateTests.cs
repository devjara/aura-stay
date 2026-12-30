using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Properties.Models;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using AuraStay.Web.Features.Notifications.GuestEmails.Services;
using Xunit;

namespace AuraStay.Tests.Notifications;

/// <summary>Los correos al huésped ya redactados, sin base de datos.</summary>
public sealed class GuestEmailTemplateTests
{
    private static readonly GuestEmailProperty Property = new("Aura Cabañas", "https://img.test/logo.png",
        "https://img.test/photo.jpg", "https://img.test/scenes/", "5215512345678", CanReply: true, HasWifi: true, "es");

    private static readonly GuestEmailStay Stay = new("AUR-2027-0012", "Ana Torres", "Cabaña Marea", new(2027, 1, 14), new(2027, 1, 17),
        new(15, 0), new(12, 0), 2, 1, "MXN", 6000m, 3000m)
    { Payment = 1500m, DaysLeft = 3, Event = new(PrivateEventType.Wedding, null, new(2027, 6, 12), 80, "Valeria Sosa") };

    public static TheoryData<string, string> Every()
    {
        var data = new TheoryData<string, string>();
        foreach (var kind in GuestEmailKinds.All)
            foreach (var (language, _) in PropertyLanguages.All)
                data.Add(kind.Kind, language);
        return data;
    }

    /// <summary>Los seis correos salen en los cuatro idiomas, con su versión en texto.</summary>
    [Theory]
    [MemberData(nameof(Every))]
    public void Every_email_exists_in_every_language(string kind, string language)
    {
        var mail = Build(kind, language);

        Assert.Contains($"<html lang=\"{language}\">", mail.Html);
        Assert.Contains("Ana", mail.Text);
        Assert.DoesNotContain("Torres", mail.Html);
        Assert.InRange(mail.Subject.Length, 10, 200);

        if (language != "es")
            Assert.NotEqual(Build(kind, "es").Subject, mail.Subject);
    }

    /// <summary>El acuse de un evento dice qué se pidió y que la fecha todavía no está apartada; todos los tipos tienen nombre en cada idioma.</summary>
    [Fact]
    public void The_event_email_repeats_the_request_without_promising_the_date()
    {
        var text = Build(GuestEmailKinds.Event, "es").Text;
        Assert.Contains("12 de junio de 2027", text);
        Assert.Contains("Evento: Boda", text);
        Assert.Contains("Te atiende: Valeria Sosa", text);
        Assert.Contains("todavía no está apartada", text);

        var custom = GuestEmailTemplate.Build(GuestEmailKinds.Event, "en", Property,
            Stay with { Event = new(PrivateEventType.Other, "<b>Bautizo</b>", new(2027, 6, 12), 20, null) }, new());
        Assert.Contains("&lt;b&gt;Bautizo", custom.Html);
        Assert.DoesNotContain("Your contact", custom.Text);

        foreach (var (language, _) in PropertyLanguages.All)
            Assert.All(Enum.GetValues<PrivateEventType>(), type => Assert.NotEmpty(GuestEmailTexts.For(language).EventTypes[type]));
    }

    /// <summary>Un idioma que no está cae en español.</summary>
    [Fact]
    public void An_unknown_language_falls_back_to_spanish() =>
        Assert.Equal(Build(GuestEmailKinds.Confirmed, "es").Html, Build(GuestEmailKinds.Confirmed, "it").Html);

    /// <summary>Cada idioma escribe la hora y el importe a su manera.</summary>
    [Theory]
    [InlineData("es", "Desde las 15:00", "MXN 1,500.00")]
    [InlineData("en", "From 3:00 PM", "MXN 1,500.00")]
    [InlineData("de", "Ab 15:00 Uhr", "1.500,00 MXN")]
    public void Hours_and_amounts_follow_the_language(string language, string hour, string amount)
    {
        Assert.Contains(hour, Build(GuestEmailKinds.Confirmed, language).Text);
        Assert.Contains(amount, Build(GuestEmailKinds.Payment, language).Text);
    }

    /// <summary>El francés separa las horas con una hache.</summary>
    [Fact]
    public void French_hours_use_their_own_format() =>
        Assert.Contains("À partir de 15 h 00", Build(GuestEmailKinds.Confirmed, "fr").Text);

    /// <summary>Los importes solo van en el correo de pago.</summary>
    [Fact]
    public void Only_the_payment_email_shows_amounts()
    {
        foreach (var kind in GuestEmailKinds.All)
            Assert.Equal(kind.Kind == GuestEmailKinds.Payment, Build(kind.Kind, "es").Html.Contains("MXN"));
    }

    /// <summary>Un nombre o un mensaje con marcado se ve como texto.</summary>
    [Fact]
    public void Outside_text_is_escaped()
    {
        var mail = GuestEmailTemplate.Build(GuestEmailKinds.Confirmed, "es", Property with { Name = "<b>Hotel</b>" },
            Stay with { GuestName = "<script>x</script>" }, new("<img src=x>\nSegunda línea"));

        Assert.DoesNotContain("<script>", mail.Html);
        Assert.DoesNotContain("<b>Hotel", mail.Html);
        Assert.DoesNotContain("<img src=x>", mail.Html);
        Assert.Contains("<br>Segunda línea", mail.Html);
    }

    /// <summary>Sin dirección de respuesta no se invita a responder, y sin número no hay botón de WhatsApp.</summary>
    [Fact]
    public void Contact_lines_need_a_real_contact()
    {
        foreach (var kind in GuestEmailKinds.All)
        {
            var mail = GuestEmailTemplate.Build(kind.Kind, "es", Property with { CanReply = false, WhatsAppNumber = null }, Stay, new());
            Assert.DoesNotContain("responde a este correo", mail.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("wa.me", mail.Html);
        }

        Assert.Contains("https://wa.me/5215512345678", Build(GuestEmailKinds.Confirmed, "es").Html);
    }

    /// <summary>Los pasos del portal son opcionales, y el del Wi-Fi solo sale si hay red.</summary>
    [Fact]
    public void Portal_steps_depend_on_the_property()
    {
        Assert.Contains("Wi-Fi", Build(GuestEmailKinds.Arrival, "es").Text);
        Assert.DoesNotContain("Wi-Fi", GuestEmailTemplate.Build(GuestEmailKinds.Arrival, "es", Property with { HasWifi = false }, Stay, new()).Text);
        Assert.DoesNotContain("PIN", GuestEmailTemplate.Build(GuestEmailKinds.Arrival, "es", Property, Stay, new("", ShowSteps: false)).Text);
        Assert.DoesNotContain("PIN", Build(GuestEmailKinds.Confirmed, "es").Text);
    }

    /// <summary>Una imagen sin <c>https</c> no se pone: el cliente de correo no la podría cargar.</summary>
    [Fact]
    public void Images_need_a_safe_address()
    {
        var mail = GuestEmailTemplate.Build(GuestEmailKinds.Confirmed, "es",
            Property with { LogoUrl = "http://img.test/logo.png", PhotoUrl = "//evil.test/x.png", ScenesUrl = "http://img.test/scenes/" }, Stay, new());

        Assert.DoesNotContain("<img", mail.Html);
    }

    /// <summary>La portada propia reemplaza la escena, salvo en el pago y la cancelación.</summary>
    [Fact]
    public void The_own_cover_replaces_the_scene_except_in_payment_and_cancellation()
    {
        foreach (var kind in GuestEmailKinds.All.Select(k => k.Kind))
        {
            var scene = $"https://img.test/scenes/{GuestEmailTemplate.SceneOf(kind).File}";
            var keepsScene = kind is GuestEmailKinds.Payment or GuestEmailKinds.Cancelled;

            Assert.Equal(keepsScene, Build(kind, "es").Html.Contains(scene));
            Assert.Contains(scene, GuestEmailTemplate.Build(kind, "es", Property with { PhotoUrl = null }, Stay, new()).Html);
        }
    }

    /// <summary>En desarrollo la imagen sale de la propia máquina, sin <c>https</c>.</summary>
    [Fact]
    public void Images_from_the_own_machine_are_allowed() =>
        Assert.Contains("http://localhost:5152/assets/images/email/payment.png", GuestEmailTemplate.Build(GuestEmailKinds.Payment, "es",
            Property with { ScenesUrl = "http://localhost:5152" + GuestEmailTemplate.ScenesPath }, Stay, new()).Html);

    /// <summary>Todas las escenas existen en el panel y no pesan de más.</summary>
    [Fact]
    public void Every_scene_ships_with_the_panel()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "AuraStay.sln")))
            root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("No se encontró la solución.");

        foreach (var kind in GuestEmailKinds.All)
        {
            var file = new FileInfo(Path.Combine(root, "src", "AuraStay.Web", "wwwroot", "assets", "images", "email", GuestEmailTemplate.SceneOf(kind.Kind).File));
            Assert.True(file.Exists, file.Name);
            Assert.InRange(file.Length, 1_000, 150_000);
        }
    }

    /// <summary>Una cuenta pagada de más no enseña un pendiente negativo.</summary>
    [Fact]
    public void A_settled_booking_has_nothing_pending() =>
        Assert.Contains("Pendiente: MXN 0.00", GuestEmailTemplate.Build(GuestEmailKinds.Payment, "es", Property, Stay with { Paid = 6500m }, new()).Text);

    /// <summary>La hora de registro sale del propio id, no de la fecha que se eligió para el cobro.</summary>
    [Fact]
    public void The_registration_time_comes_from_the_id()
    {
        var at = new DateTimeOffset(2027, 1, 5, 10, 30, 0, TimeSpan.Zero);
        var picked = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.Equal(at.UtcDateTime, GuestEmailSender.RegisteredAt(Guid.CreateVersion7(at), picked));
        Assert.Equal(picked, GuestEmailSender.RegisteredAt(Guid.NewGuid(), picked));
    }

    /// <summary>La copia no comparte nada con el original, y borrar un mensaje lo deja como estaba.</summary>
    [Fact]
    public void The_draft_knows_when_it_changed()
    {
        var saved = new GuestEmailDraft();
        var draft = saved.Copy();
        Assert.True(draft.SameAs(saved));

        draft.SetMessage(GuestEmailKinds.Confirmed, "fr", "Bonjour");
        Assert.False(draft.SameAs(saved));
        draft.SetMessage(GuestEmailKinds.Confirmed, "fr", "  ");
        Assert.True(draft.SameAs(saved));

        draft.Enabled[GuestEmailKinds.Thanks] = true;
        Assert.False(draft.SameAs(saved));
    }

    /// <summary>La muestra del correo de llegada cae justo en los días elegidos.</summary>
    [Fact]
    public void The_arrival_sample_follows_the_chosen_days()
    {
        var sample = GuestEmailSettingsService.SampleFor(GuestEmailKinds.Arrival, Stay with { DaysLeft = 14 }, 2);

        Assert.Equal((2, new DateOnly(2027, 1, 2), 3), (sample.DaysLeft, sample.CheckIn, sample.Nights));
    }

    private static AuraStay.Web.Common.Email.EmailContent Build(string kind, string language) =>
        GuestEmailTemplate.Build(kind, language, Property, Stay, new());
}
