using System.ComponentModel.DataAnnotations;
using AuraStay.Web.Common.Input;

namespace AuraStay.Web.Common.Validation;

/// <summary>
/// Teléfono nacional a 10 dígitos.
/// </summary>
/// <remarks>
/// Valida sobre el número ya saneado, así que da igual que llegue como
/// "55 1234 5678", "(55) 1234-5678" o "+52 55 1234 5678": los tres son el
/// mismo teléfono. Lo que rechaza es que no haya diez dígitos.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class PhoneNumberAttribute : ValidationAttribute
{
    /// <summary>
    /// Nombre de la propiedad hermana que guarda el ISO del país. Si no se
    /// indica, o no existe, se valida contra <see cref="PhoneCountries.Default"/>.
    /// </summary>
    public string? CountryProperty { get; init; }

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        // Vacío lo decide [Required]; este atributo solo opina del formato.
        if (value is not string number || string.IsNullOrWhiteSpace(number))
            return ValidationResult.Success;

        var country = ResolveCountry(context);

        if (InputSanitizer.IsCompletePhone(number, country))
            return ValidationResult.Success;

        // MemberName viene vacío cuando se valida el atributo suelto (en un test,
        // por ejemplo); ValidationResult acepta la lista vacía sin problema.
        string[] members = context?.MemberName is { } member ? [member] : [];

        return new ValidationResult(
            ErrorMessage ?? $"El teléfono de {country.Name} lleva {country.DigitsHint}.",
            members);
    }

    /// <remarks>
    /// <paramref name="context"/> llega nulo si alguien invoca el
    /// <c>IsValid(object)</c> público en lugar de validar el objeto entero.
    /// En ese caso no hay propiedad hermana que consultar y se usa el país por
    /// defecto, que es lo razonable: validar algo es mejor que reventar.
    /// </remarks>
    private PhoneCountry ResolveCountry(ValidationContext? context)
    {
        if (CountryProperty is null || context?.ObjectInstance is null)
            return PhoneCountries.Default;

        var property = context.ObjectType.GetProperty(CountryProperty);
        var iso = property?.GetValue(context.ObjectInstance) as string;

        return PhoneCountries.Find(iso);
    }
}

/// <summary>
/// Nombre de persona: letras, espacios y la puntuación habitual de los nombres.
/// </summary>
/// <remarks>
/// Compara el valor con su versión saneada en vez de usar una expresión
/// regular propia. Así la regla vive en un solo sitio
/// (<see cref="InputSanitizer.PersonName"/>) y no puede desincronizarse con lo
/// que el campo deja teclear.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class PersonNameAttribute : ValidationAttribute
{
    public PersonNameAttribute()
        : base("Usa solo letras, espacios, guiones o apóstrofos.")
    {
    }

    /// <summary>Mínimo de caracteres para dar un nombre por bueno.</summary>
    public int MinLength { get; init; } = 2;

    public int MaxLength { get; init; } = 80;

    public override bool IsValid(object? value)
    {
        if (value is null || (value is string blank && string.IsNullOrWhiteSpace(blank)))
            return true;

        var raw = (value as string)?.Trim();
        var cleaned = InputSanitizer.PersonName(raw, MaxLength);

        return cleaned is not null
            && cleaned.Length >= MinLength
            && string.Equals(cleaned, raw, StringComparison.Ordinal);
    }
}

/// <summary>
/// Correo electrónico. Más estricto que <see cref="EmailAddressAttribute"/>,
/// que da por bueno cosas como "a@b" o un dominio sin punto.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class EmailAttribute : ValidationAttribute
{
    public EmailAttribute()
        : base("Escribe un correo válido, por ejemplo nombre@dominio.com.")
    {
    }

    public override bool IsValid(object? value)
    {
        if (value is null || (value is string blank && string.IsNullOrWhiteSpace(blank)))
            return true;

        var raw = (value as string)?.Trim();
        var email = InputSanitizer.Email(raw);

        if (email is null || email.Length > InputSanitizer.EmailMaxLength)
            return false;

        // Si sanear cambió algo más que las mayúsculas, el valor traía símbolos
        // fuera de la lista blanca o arrobas de más. No lo damos por bueno en
        // silencio: avisamos, igual que hace PersonName.
        if (!string.Equals(email, raw?.ToLowerInvariant(), StringComparison.Ordinal))
            return false;

        var at = email.IndexOf('@');

        // Una sola arroba, con algo antes y un dominio con punto detrás.
        if (at <= 0 || at != email.LastIndexOf('@') || at == email.Length - 1)
            return false;

        var domain = email[(at + 1)..];
        var dot = domain.LastIndexOf('.');

        return dot > 0
            && dot < domain.Length - 1
            && domain.Length - dot - 1 >= 2        // TLD de dos letras o más
            && !domain.Contains("..", StringComparison.Ordinal)
            && !email[..at].Contains("..", StringComparison.Ordinal);
    }
}
