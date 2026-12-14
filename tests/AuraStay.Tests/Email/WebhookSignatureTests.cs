using AuraStay.Web.Common.Email;
using Xunit;

namespace AuraStay.Tests.Email;

/// <summary>
/// La firma de los avisos de Resend: solo se aceptan los suyos, recientes y sin tocar.
/// </summary>
public sealed class WebhookSignatureTests
{
    private const string Secret = "whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw";
    private const string Id = "msg_2Lh9";
    private const string Body = "{\"type\":\"email.delivered\",\"data\":{\"email_id\":\"abc\"}}";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Stamp = Now.ToUnixTimeSeconds().ToString();

    [Fact]
    public void A_signed_notice_is_accepted() =>
        Assert.True(WebhookSignature.IsValid(Secret, Id, Stamp, WebhookSignature.Sign(Secret, Id, Stamp, Body), Body, Now));

    /// <summary>Svix puede mandar varias firmas separadas por espacio, si se rotó el secreto.</summary>
    [Fact]
    public void Any_of_several_signatures_is_enough() =>
        Assert.True(WebhookSignature.IsValid(Secret, Id, Stamp, "v1,AAAA " + WebhookSignature.Sign(Secret, Id, Stamp, Body), Body, Now));

    [Fact]
    public void A_changed_body_is_rejected() =>
        Assert.False(WebhookSignature.IsValid(Secret, Id, Stamp, WebhookSignature.Sign(Secret, Id, Stamp, Body), Body.Replace("delivered", "bounced"), Now));

    /// <summary>Un aviso viejo se rechaza aunque la firma sea buena: así no se puede repetir uno capturado.</summary>
    [Fact]
    public void An_old_notice_is_rejected() =>
        Assert.False(WebhookSignature.IsValid(Secret, Id, Stamp, WebhookSignature.Sign(Secret, Id, Stamp, Body), Body, Now.AddMinutes(6)));

    /// <summary>Sin secreto configurado no se acepta nada.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("whsec_no-es-base64!")]
    public void Without_a_usable_secret_nothing_passes(string? secret) =>
        Assert.False(WebhookSignature.IsValid(secret, Id, Stamp, WebhookSignature.Sign(Secret, Id, Stamp, Body), Body, Now));
}
