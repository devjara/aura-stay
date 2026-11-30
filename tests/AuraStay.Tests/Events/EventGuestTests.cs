using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Events.Leads.Models;
using Xunit;

namespace AuraStay.Tests.Events;

/// <summary>
/// La lógica pura de la lista de invitados de un evento privado: el recuento
/// por clase, lo que falta respecto de la estimación y las iniciales del
/// avatar.
/// </summary>
/// <remarks>
/// <para>
/// El alta, la edición y el borrado no se prueban aquí: viven en
/// <c>LeadService</c> contra SQL Server y piden una base, no un objeto en
/// memoria. Lo que sí vive en memoria es todo lo que la ficha <b>enseña</b>, y
/// eso es lo que está aquí.
/// </para>
/// <para>
/// Hay un motivo concreto para que estas pruebas existan: el recuento por
/// clase se deriva de la lista en vez de guardarse, y la última vez que este
/// proyecto guardó un contador aparte —<c>CurrentUses</c> de los cupones—
/// acabó con setenta y cuatro reservas apuntando a un cero. Estas pruebas son
/// las que dejan derivarlo tranquilo.
/// </para>
/// <para>
/// Las clases eran siete y ahora son dos, adulto y menor. Las pruebas que
/// vigilaban que las seis con sexo detrás tuvieran icono y color propios se
/// fueron con ellas; lo que queda vigilado es lo mismo de siempre, que ninguna
/// clase se quede sin icono, sin color o sin etiqueta.
/// </para>
/// </remarks>
public class EventGuestTests
{
    private static EventGuest Guest(
        string name = "Lucía Rivera",
        EventGuestKind kind = EventGuestKind.Minor,
        string? notes = null,
        int order = 1) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, kind, notes, order);

    private static GuestRoster Roster(int estimated, params EventGuestKind[] kinds) =>
        new([.. kinds.Select((k, i) => Guest($"Invitado {i}", k, order: i + 1))], estimated);

    // ───────────────────────── El recuento ─────────────────────────

    /// <summary>
    /// El resumen tiene que mantener su forma mientras se captura: si solo
    /// devolviera las clases con gente, aparecería un hueco de la nada al
    /// marcar al primer menor y el bloque bailaría.
    /// </summary>
    [Fact]
    public void The_breakdown_always_lists_every_kind_including_the_empty_ones()
    {
        var roster = Roster(10, EventGuestKind.Adult, EventGuestKind.Adult);

        Assert.Equal(GuestKindText.All.Length, roster.ByKind.Count);
        Assert.Equal(2, roster.ByKind.Single(x => x.Kind == EventGuestKind.Adult).Count);
        Assert.Equal(0, roster.ByKind.Single(x => x.Kind == EventGuestKind.Minor).Count);
    }

    /// <summary>
    /// Las dos clases se enseñan una sola vez cada una. Una categoría repetida
    /// en el orden de presentación contaría doble en el resumen sin que nada
    /// avisara, y una que faltara sería invisible en pantalla.
    /// </summary>
    [Fact]
    public void The_presentation_order_covers_each_kind_exactly_once()
    {
        Assert.Equal(
            Enum.GetValues<EventGuestKind>().Order(),
            GuestKindText.All.Order());

        Assert.Equal(GuestKindText.All.Length, GuestKindText.All.Distinct().Count());
    }

    /// <summary>
    /// Solo hay dos clases, y la pantalla se diseñó para dos: el resumen son
    /// dos mitades y el selector dos opciones. Si alguien añadiera una tercera
    /// al enum, esto falla antes de que el resumen se rompa en pantalla.
    /// </summary>
    [Fact]
    public void There_are_exactly_two_kinds()
    {
        Assert.Equal(2, GuestKindText.All.Length);
        Assert.Equal(2, Enum.GetValues<EventGuestKind>().Length);
    }

    /// <summary>
    /// El adulto va primero y es el valor por defecto del enum. Importan las
    /// dos cosas: el formulario abre en adulto para no obligar a elegir
    /// noventa veces, y una fila sin clase escrita tiene que salir adulta, no
    /// menor, porque suponerle a alguien un menú infantil es el error que se
    /// nota.
    /// </summary>
    [Fact]
    public void The_adult_kind_comes_first_and_is_the_default()
    {
        Assert.Equal(EventGuestKind.Adult, GuestKindText.All[0]);
        Assert.Equal(EventGuestKind.Adult, default(EventGuestKind));
    }

    /// <summary>
    /// Cuántos menús infantiles hay que pedir. Es el dato por el que se abre
    /// esta ficha, así que no puede contar de más ni de menos.
    /// </summary>
    [Fact]
    public void Only_minors_count_as_minors()
    {
        var roster = Roster(
            10,
            EventGuestKind.Minor,
            EventGuestKind.Minor,
            EventGuestKind.Adult,
            EventGuestKind.Adult,
            EventGuestKind.Adult);

        Assert.Equal(2, roster.Minors);
        Assert.Equal(3, roster.Adults);
    }

    /// <summary>
    /// Las dos cuentas suman la lista entera. Con dos clases no hay dónde
    /// esconder a nadie, y es justo por eso que conviene comprobarlo: un
    /// invitado que no cayera en ninguna de las dos desaparecería del resumen
    /// sin dejar hueco.
    /// </summary>
    [Fact]
    public void Adults_and_minors_add_up_to_the_whole_list()
    {
        var roster = Roster(
            10,
            EventGuestKind.Adult,
            EventGuestKind.Minor,
            EventGuestKind.Adult);

        Assert.Equal(roster.Captured, roster.Adults + roster.Minors);
        Assert.Equal(roster.Captured, roster.ByKind.Sum(x => x.Count));
    }

    // ───────────────── Lo que falta frente a la estimación ─────────────────

    /// <summary>
    /// «2 de 90 capturados» es la frase que resume la ficha entera.
    /// </summary>
    [Fact]
    public void The_progress_label_names_both_numbers()
    {
        var roster = Roster(90, EventGuestKind.Adult, EventGuestKind.Adult);

        Assert.Equal("2 de 90 capturados", roster.ProgressLabel);
        Assert.Equal(88, roster.Missing);
        Assert.False(roster.IsComplete);
    }

    /// <summary>
    /// Que lleguen más nombres de los estimados <b>no es un error</b>: la
    /// estimación salió del primer correo y la lista es la realidad. Si esto se
    /// tratara como fallo, el coordinador no podría apuntar al invitado que
    /// confirmó tarde.
    /// </summary>
    [Fact]
    public void More_guests_than_estimated_is_a_valid_state()
    {
        var roster = Roster(2, EventGuestKind.Adult, EventGuestKind.Adult, EventGuestKind.Minor);

        Assert.True(roster.HasExtra);
        Assert.True(roster.IsComplete);
        Assert.Equal(-1, roster.Missing);
    }

    /// <summary>
    /// La barra no se pasa de 100 aunque sobren invitados: una barra al 150 %
    /// se sale de su caja y el tema no la recorta.
    /// </summary>
    [Fact]
    public void The_progress_bar_is_capped_at_one_hundred()
    {
        var over = Roster(2, EventGuestKind.Adult, EventGuestKind.Adult, EventGuestKind.Minor);

        Assert.Equal(100, over.ProgressPercent);
        Assert.Equal(50, Roster(4, EventGuestKind.Adult, EventGuestKind.Minor).ProgressPercent);
    }

    /// <summary>
    /// Una estimación en cero no debe dividir por cero. No debería llegar
    /// —la tabla tiene un CHECK que exige al menos uno—, y aun así la vista no
    /// es el sitio donde descubrirlo.
    /// </summary>
    [Fact]
    public void A_zero_estimate_does_not_divide_by_zero()
    {
        Assert.Equal(0, Roster(0, EventGuestKind.Adult).ProgressPercent);
    }

    /// <summary>Una lista vacía es un estado legítimo, no un hueco.</summary>
    [Fact]
    public void An_empty_roster_counts_nothing()
    {
        Assert.Equal(0, GuestRoster.Empty.Captured);
        Assert.Equal(0, GuestRoster.Empty.Minors);
        Assert.Equal(0, GuestRoster.Empty.Adults);
        Assert.Equal(0, GuestRoster.Empty.ProgressPercent);
        Assert.All(GuestRoster.Empty.ByKind, x => Assert.Equal(0, x.Count));
    }

    // ───────────────────────── La presentación ─────────────────────────

    /// <summary>
    /// Cada clase tiene icono, color y las dos etiquetas. Un hueco aquí sale en
    /// pantalla como un círculo vacío, sin error ni warning que lo delate.
    /// </summary>
    [Theory]
    [InlineData(EventGuestKind.Adult)]
    [InlineData(EventGuestKind.Minor)]
    public void Every_kind_has_an_icon_a_colour_and_both_labels(EventGuestKind kind)
    {
        Assert.StartsWith("ti ti-", GuestKindText.Icon(kind));
        Assert.NotEmpty(GuestKindText.AvatarClass(kind));
        Assert.NotEmpty(GuestKindText.Label(kind));
        Assert.NotEmpty(GuestKindText.Plural(kind));
    }

    /// <summary>
    /// <c>bg-secondary</c> suena neutro y en este tema es naranja. La bitácora
    /// lo tiene anotado desde que pasó, y el neutro de verdad es
    /// <c>bg-light</c>.
    /// </summary>
    [Fact]
    public void No_kind_uses_the_secondary_colour_that_is_orange_in_this_theme()
    {
        Assert.All(
            GuestKindText.All,
            kind => Assert.DoesNotContain("bg-secondary", GuestKindText.AvatarClass(kind)));
    }

    /// <summary>
    /// Adulto y menor se distinguen por el color y, además, por la silueta.
    /// </summary>
    /// <remarks>
    /// Esto sale de un fallo que solo se vio mirando la pantalla: dos clases
    /// compartían <c>ti-user</c> y se separaban únicamente por el color, así
    /// que el resumen enseñaba dos círculos idénticos. Un color no es una
    /// categoría para quien no distingue ese par de tonos, y con solo dos
    /// cuentas en pantalla el parecido se nota más, no menos.
    /// </remarks>
    [Fact]
    public void The_two_kinds_differ_in_both_icon_and_colour()
    {
        Assert.NotEqual(
            GuestKindText.Icon(EventGuestKind.Adult),
            GuestKindText.Icon(EventGuestKind.Minor));

        Assert.NotEqual(
            GuestKindText.AvatarClass(EventGuestKind.Adult),
            GuestKindText.AvatarClass(EventGuestKind.Minor));
    }

    /// <summary>
    /// El singular y el plural son distintos, porque el resumen usa el plural
    /// con un número y el selector el singular.
    /// </summary>
    [Fact]
    public void Each_kind_reads_differently_in_singular_and_plural()
    {
        Assert.All(
            GuestKindText.All,
            kind => Assert.NotEqual(GuestKindText.Label(kind), GuestKindText.Plural(kind)));
    }

    /// <summary>
    /// Ninguna etiqueta vuelve a nombrar el sexo de nadie. Es el motivo por el
    /// que esta pantalla cambió, y es lo que se escapa el día que alguien
    /// añade una clase nueva con la mejor intención.
    /// </summary>
    [Fact]
    public void No_label_names_a_sex_or_a_family_role()
    {
        string[] forbidden =
        [
            "mujer", "hombre", "niña", "niño", "abuela", "abuelo",
            "señora", "señor", "dama", "caballero"
        ];

        var labels = GuestKindText.All
            .SelectMany(k => new[] { GuestKindText.Label(k), GuestKindText.Plural(k) })
            .Select(l => l.ToLowerInvariant());

        Assert.All(labels, label =>
            Assert.DoesNotContain(forbidden, word => label.Contains(word, StringComparison.Ordinal)));
    }

    /// <summary>Nombre y apellido dan dos letras.</summary>
    [Fact]
    public void Initials_take_the_first_and_last_name()
    {
        Assert.Equal("LR", Guest("Lucía Rivera").Initials);
        Assert.Equal("MD", Guest("Marc Olivier Dubois").Initials);
    }

    /// <summary>
    /// Un nombre suelto da una sola letra, y no revienta pidiendo la segunda
    /// palabra de un nombre que no la tiene.
    /// </summary>
    [Fact]
    public void A_single_word_name_gives_one_initial()
    {
        Assert.Equal("M", Guest("Madonna").Initials);
    }

    /// <summary>
    /// Los espacios de más no cuentan como palabras. Una lista pegada desde un
    /// correo los trae, y en la tabla de reservas ya dieron iniciales en
    /// blanco una vez.
    /// </summary>
    [Fact]
    public void Extra_spaces_do_not_become_initials()
    {
        Assert.Equal("LR", Guest("  Lucía   Rivera  ").Initials);
    }

    /// <summary>
    /// La nota es lo que hay que ver sin abrir nada: casi siempre es una
    /// alergia o una silla de ruedas.
    /// </summary>
    [Fact]
    public void A_blank_note_does_not_count_as_a_note()
    {
        Assert.True(Guest(notes: "Sin gluten").HasNotes);
        Assert.False(Guest(notes: null).HasNotes);
        Assert.False(Guest(notes: "   ").HasNotes);
    }
}
