namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Unidades y fotos SVG locales para las pruebas de Objetos perdidos.</summary>
public static class LostPropertySamples
{
    public static readonly string[] Units = ["Suite Aura", "Habitación 204", "Cabaña Brisa", "Villa Palma", "Loft Marea"];

    public static readonly string[] Photos = [Photo(0), Photo(1), Photo(2)];

    public static string Photo(int index)
    {
        var drawing = index switch
        {
            0 => "<path d='M215 155c-85-80-120 100-30 90s150 40 70 75' fill='none' stroke='#fafafa' stroke-width='12'/><rect x='210' y='90' width='105' height='120' rx='22' fill='#fafbfc' stroke='#bac7c4' stroke-width='3'/><path d='M240 90V65m40 25V65' stroke='#a0adaa' stroke-width='12'/><rect x='242' y='180' width='40' height='9' rx='4' fill='#657b76'/>",
            1 => "<path d='M85 175L55 128m360 47 30-47M220 180q30-25 60 0' stroke='#4b3930' stroke-width='13' fill='none'/><path d='M85 160h135v50q-10 62-80 35-50-15-55-85m195 0h135q-5 70-55 85-70 27-80-35z' fill='#26433d' stroke='#a77c48' stroke-width='9'/><path d='m110 179 55 38m140-38 55 38' stroke='#5e8174' stroke-width='8'/>",
            _ => "<rect x='155' y='185' width='190' height='120' rx='48' fill='#f9fafb' stroke='#b9c8c4' stroke-width='3'/><path d='M155 225h190' stroke='#b9c8c4' stroke-width='3'/><g fill='#fafbfc' stroke='#aebfba' stroke-width='3'><rect x='180' y='86' width='32' height='80' rx='16' transform='rotate(-20 196 126)'/><rect x='288' y='86' width='32' height='80' rx='16' transform='rotate(20 304 126)'/></g>"
        };
        return "data:image/svg+xml," + Uri.EscapeDataString($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 500 360'><defs><radialGradient id='b'><stop stop-color='#f2f4ec'/><stop offset='1' stop-color='#d6e4dd'/></radialGradient></defs><rect width='500' height='360' fill='url(#b)'/><ellipse cx='250' cy='310' rx='155' ry='15' fill='#c1d1c8'/>{drawing}</svg>");
    }
}
