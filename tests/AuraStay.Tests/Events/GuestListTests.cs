using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Events.Leads.Models;
using Xunit;

namespace AuraStay.Tests.Events;

/// <summary>Lo que se entiende de una lista de invitados pegada y lo que exige una solicitud, sin base de datos.</summary>
public sealed class GuestListTests
{
    /// <summary>Un renglón trae el nombre, la compañía, la nota y si es menor, venga de un mensaje o de Excel.</summary>
    [Theory]
    [InlineData("Ana López", "Ana López", false, null, 0, 0)]
    [InlineData("1. Ana López +1", "Ana López", false, null, 1, 0)]
    [InlineData("- Carlos Ruiz +1 +2 menores", "Carlos Ruiz", false, null, 1, 2)]
    [InlineData("Carlos Ruiz + 2 niños, vegetariano", "Carlos Ruiz", false, "vegetariano", 0, 2)]
    [InlineData("Mateo Pérez, menor", "Mateo Pérez", true, null, 0, 0)]
    [InlineData("Eva   Ríos\tadulta\t+1 adulto\tsilla de ruedas", "Eva Ríos", false, "silla de ruedas", 1, 0)]
    public void A_line_says_who_comes_and_with_whom(string line, string name, bool minor, string? notes, int adults, int minors)
    {
        var guest = Assert.Single(GuestList.Read(line, []).Guests);

        Assert.Equal(new GuestDraft(name, minor ? EventGuestKind.Minor : EventGuestKind.Adult, notes, adults, minors), guest);
    }

    /// <summary>Quien ya está en la lista, o viene dos veces, no se repite aunque cambien los acentos.</summary>
    [Fact]
    public void Repeated_names_are_left_out()
    {
        var list = GuestList.Read("Ana Lopez\nCarlos\n\ncarlos \nLuis +1 menor", ["Ana López"]);

        Assert.Equal(["Carlos", "Luis"], list.Guests.Select(g => g.Name));
        Assert.Equal(["Ana Lopez", "carlos"], list.Repeated);
        Assert.Equal((3, 1), (list.People, list.Minors));
    }

    /// <summary>Lo que no se entiende se dice, en vez de guardarse a medias.</summary>
    [Fact]
    public void Lines_that_make_no_sense_are_reported()
    {
        Assert.Equal(4, GuestList.Read("+2\n12345\nMateo, menor, +1\nAna +25", []).Problems.Count);
        Assert.Contains("hasta 500", Assert.Single(GuestList.Read(string.Join('\n', Enumerable.Range(1, 501).Select(n => $"Persona {n}")), []).Problems));
        Assert.Equal(GuestList.Empty, GuestList.Read("  \n ", []));
    }

    /// <summary>«Otro evento» exige decir cuál; los demás tipos, no.</summary>
    [Fact]
    public void Another_event_has_to_be_named()
    {
        var draft = new InquiryDraft(null, "Ana", PrivateEventType.Other, new(2033, 1, 1), 10, "Ana", "ana@correo.test", null, null, false, null, 0, 0m);

        Assert.Equal("Escribe qué evento es.", LeadRules.Problem(draft));
        Assert.Null(LeadRules.Problem(draft with { CustomTypeName = "Bautizo" }));
        Assert.Null(LeadRules.Problem(draft with { EventType = PrivateEventType.Wedding }));
        Assert.Equal("Bautizo", EventTypeText.Describe(PrivateEventType.Other, "Bautizo"));
        Assert.Equal("Otro evento", EventTypeText.Describe(PrivateEventType.Other, null));
        Assert.Equal("Boda", EventTypeText.Describe(PrivateEventType.Wedding, "Bautizo"));
    }

    /// <summary>Correo y teléfono se revisan de verdad, no solo que haya una arroba.</summary>
    [Theory]
    [InlineData("ana@correo.test", null, true)]
    [InlineData("ana@correo.test", "+52 998 114 2208", true)]
    [InlineData("ana@correo", null, false)]
    [InlineData("ana correo.test", null, false)]
    [InlineData("", null, false)]
    [InlineData("ana@correo.test", "12345", false)]
    public void Contact_details_are_checked(string email, string? phone, bool valid) =>
        Assert.Equal(valid, LeadRules.EmailProblem(email) is null && LeadRules.PhoneProblem(phone) is null);
}
