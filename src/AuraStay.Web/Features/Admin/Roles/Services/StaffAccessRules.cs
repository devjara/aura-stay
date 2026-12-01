using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Las reglas de Usuarios y roles que comparten el mock y el servicio sobre SQL.
/// </summary>
public static partial class StaffAccessRules
{
    /// <summary>Validado y normalizado. El PIN vacío significa «no cambiarlo».</summary>
    public static StaffMemberRow NormalizeMember(StaffMemberRow draft)
    {
        var clean = draft with
        {
            Name = InputSanitizer.PersonName(draft.Name, 100) ?? "",
            Email = draft.Email.Trim().ToLowerInvariant(),
            Phone = InputSanitizer.Text(draft.Phone, 30)?.Trim() ?? "",
            Pin = draft.Pin.Trim()
        };

        if (clean.Name.Length == 0 || !IsEmail(clean.Email))
            throw new InvalidOperationException("Escribe un nombre y un correo electrónico válido.");

        if (clean.Phone.Length > 0 && (!PhonePattern().IsMatch(clean.Phone) || InputSanitizer.Digits(clean.Phone).Length is < 7 or > 15))
            throw new InvalidOperationException("Indica un teléfono válido de 7 a 15 dígitos o deja el campo vacío.");

        if (clean.Pin.Length > 0 && !PinPattern().IsMatch(clean.Pin))
            throw new InvalidOperationException("El PIN rápido debe contener exactamente 4 dígitos.");

        return clean;
    }

    public static RoleProfileCard NormalizeRole(RoleProfileCard draft)
    {
        var clean = draft.Copy() with
        {
            Name = InputSanitizer.Text(draft.Name, 70)?.Trim() ?? "",
            Description = InputSanitizer.Text(draft.Description, 180)?.Trim() ?? ""
        };

        if (clean.Name.Length == 0 || clean.Description.Length == 0 || !AccessCatalog.Colors.Any(x => x.Key == clean.Color))
            throw new InvalidOperationException("Completa nombre, descripción y color del rol.");

        return clean;
    }

    /// <summary>La matriz completa: todos los módulos, sin duplicados, y Ver antes que lo demás.</summary>
    public static void ValidatePermissions(IReadOnlyList<ModuleGrantRow> permissions)
    {
        var keys = AccessCatalog.Modules.Select(m => m.Key).ToHashSet();

        if (permissions.Count != keys.Count || permissions.Select(x => x.Module).Distinct().Count() != keys.Count || permissions.Any(x => !keys.Contains(x.Module)))
            throw new InvalidOperationException("La matriz debe incluir todos los módulos, sin duplicados.");

        if (permissions.Any(x => !x.View && (x.Edit || x.Critical)))
            throw new InvalidOperationException("Habilita Ver antes de conceder edición o acciones críticas.");
    }

    /// <summary>
    /// Quién no se puede suspender, degradar ni borrar.
    /// </summary>
    /// <remarks>
    /// El mock tenía un «propietario» fijo. Aquí la regla es la que de verdad
    /// importa: <b>nadie se quita el acceso a sí mismo</b>, y <b>la propiedad no
    /// se queda sin ningún administrador activo</b>. Lo segundo dejaría la
    /// pantalla de Usuarios cerrada para todos.
    /// </remarks>
    public static bool IsProtected(bool isCurrent, bool isAdmin, bool isActive, int activeAdmins) =>
        isCurrent || (isAdmin && isActive && activeAdmins <= 1);

    /// <summary>
    /// Una contraseña temporal que cumple <see cref="PasswordPolicy"/>: <c>kT7m-Qp3x-R9vw-Hc4n</c>.
    /// </summary>
    /// <remarks>
    /// Sin caracteres que se confundan al dictarla (0/O, 1/l/I). Se enseña una
    /// sola vez a quien la genera, que se la entrega a la persona: no hay
    /// emisor de correo para mandarla.
    /// </remarks>
    public static string TemporaryPassword()
    {
        const string alphabet = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        while (true)
        {
            var groups = Enumerable.Range(0, 4)
                .Select(_ => new string([.. Enumerable.Range(0, 4).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)])]));
            var password = string.Join('-', groups);

            if (PasswordPolicy.IsAcceptable(password, out _) && password.Any(char.IsDigit) && password.Any(char.IsUpper) && password.Any(char.IsLower))
                return password;
        }
    }

    public static string GeneratePin() => RandomNumberGenerator.GetInt32(0, 10000).ToString("0000");

    private static bool IsEmail(string email) =>
        new EmailAddressAttribute().IsValid(email)
        && MailAddress.TryCreate(email, out var parsed)
        && parsed.Address == email
        && parsed.Host.Contains('.');

    [GeneratedRegex("^\\+?[0-9 ()-]{7,30}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex("^[0-9]{4}$")]
    private static partial Regex PinPattern();
}
