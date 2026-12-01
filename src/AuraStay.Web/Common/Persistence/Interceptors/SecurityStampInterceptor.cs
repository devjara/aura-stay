using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AuraStay.Web.Common.Persistence.Interceptors;

/// <summary>
/// Rota el sello de seguridad cuando cambia algo que debe cerrar las sesiones
/// abiertas de ese usuario.
/// </summary>
/// <remarks>
/// <para>
/// El sello viaja en la cookie y el validador de Identity lo recomprueba cada
/// pocos minutos: si el de la base ya no coincide, la sesión muere. Eso
/// convierte «desactivar a alguien» en «echarlo del panel», que es lo que no
/// pasaba antes: hasta ahora <c>IsActive</c> solo se miraba al entrar, y una
/// cookie deslizante en el equipo de recepción podía durar indefinidamente.
/// </para>
/// <para>
/// <b>Va en un interceptor y no en los sitios que escriben.</b> Que una
/// pantalla de administración futura se acuerde de rotar el sello es
/// precisamente lo que no hay que confiar a la memoria de nadie: el día que se
/// olvide, el despido no tendrá efecto y no habrá ningún error que lo delate.
/// Aquí ocurre dentro del mismo <c>SaveChanges</c>, así que el cambio y la
/// invalidación son la misma transacción.
/// </para>
/// <para>
/// <b>Límite conocido:</b> <c>ExecuteUpdateAsync</c> no pasa por el rastreador
/// de cambios y por tanto <b>no dispara esto</b>. Es la contrapartida de usar
/// el rastreador como fuente de verdad. Por eso <c>--set-password</c> dejó de
/// usar <c>ExecuteUpdate</c> y va por <c>UserManager</c>: quien escriba sobre
/// <see cref="User"/> en lote tiene que rotar el sello a mano, y está anotado
/// en la bitácora.
/// </para>
/// </remarks>
public sealed class SecurityStampInterceptor(ILogger<SecurityStampInterceptor> log)
    : SaveChangesInterceptor
{
    /// <summary>
    /// Cambiar cualquiera de estas cierra las sesiones abiertas.
    /// </summary>
    /// <remarks>
    /// <c>PropertyId</c> y <c>Role</c> están por el mismo motivo que
    /// <c>IsActive</c>: los dos viajan como claims y deciden qué datos ve la
    /// sesión. Mover a alguien de propiedad sin rotar el sello lo dejaría
    /// mirando el hotel anterior hasta que cerrara el navegador.
    ///
    /// <c>PasswordHash</c> entra para el caso en que alguien lo escriba
    /// directamente por EF; cuando lo cambia <c>UserManager</c> el sello ya
    /// viene rotado y la comprobación de abajo lo respeta.
    /// </remarks>
    private static readonly string[] Watched =
    [
        nameof(User.IsActive),
        nameof(User.Role),
        nameof(User.PropertyId),
        nameof(User.PasswordHash),

        // Cambiar de perfil cambia lo que la sesión puede abrir. Los permisos
        // se leen de la base y no de la cookie, pero el menú y las pantallas
        // abiertas se pintaron con el perfil anterior: mejor empezar de cero.
        nameof(User.AccessRoleId)
    ];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Rotate(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Rotate(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>
    /// Rota el sello de los usuarios modificados. Devuelve cuántos.
    /// </summary>
    /// <remarks>
    /// Es público para poder probarlo: el rastreador de cambios funciona sin
    /// conexión a ninguna base, así que llamando aquí directamente se
    /// comprueba la regla —y sobre todo el caso de
    /// <c>Context.Update(user)</c>— sin levantar un servidor.
    /// </remarks>
    public int Rotate(DbContext? context)
    {
        if (context is null)
        {
            return 0;
        }

        var rotated = 0;

        foreach (var entry in context.ChangeTracker.Entries<User>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            // Si quien llama ya rotó el sello —Identity lo hace al cambiar la
            // contraseña— no se vuelve a tocar: dos rotaciones no son más
            // seguras que una, y pisar la suya oculta lo que hizo.
            if (Changed(entry.Property(nameof(User.SecurityStamp))))
            {
                continue;
            }

            if (!Watched.Any(property => Changed(entry.Property(property))))
            {
                continue;
            }

            entry.Entity.SecurityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant();
            rotated++;

            log.LogWarning(
                "Sello de seguridad rotado para el usuario {UserId}: sus sesiones abiertas se cerraran.",
                entry.Entity.Id);
        }

        return rotated;
    }

    /// <summary>
    /// Si el valor de verdad es otro, y no solo si EF lo marcó como modificado.
    /// </summary>
    /// <remarks>
    /// <b>La distinción no es un detalle:</b> el almacén de Identity actualiza
    /// con <c>Context.Update(user)</c>, que marca la entidad <i>entera</i> como
    /// modificada. Con <c>IsModified</c> a secas, cada intento fallido de
    /// contraseña —que solo incrementa el contador— parecería un cambio de
    /// rol, de propiedad y de estado a la vez, y le cerraría al usuario sus
    /// otras sesiones por equivocarse al teclear.
    /// </remarks>
    private static bool Changed(PropertyEntry property) =>
        property.IsModified && !Equals(property.OriginalValue, property.CurrentValue);
}
