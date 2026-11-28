using AutoTechSeguridad.Datos.Entidades;
using AutoTechSeguridad.Datos.Repositorios;
using AutoTechSeguridad.Negocio.DTOs;
using AutoTechSeguridad.Negocio.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace AutoTechSeguridad.Negocio.Servicios;

/// <summary>
/// Implementación de la capa de negocio para perfil personal y administración segura de usuarios.
/// </summary>
public class UsuarioService : IUsuarioService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IUsuarioRepositorio _usuarioRepositorio;
    private readonly ILogger<UsuarioService> _logger;

    public UsuarioService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IUsuarioRepositorio usuarioRepositorio,
        ILogger<UsuarioService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _usuarioRepositorio = usuarioRepositorio;
        _logger = logger;
    }

    public async Task<OperacionResultado<PerfilDto>> ObtenerPerfilPorIdAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _userManager.FindByIdAsync(userId);
        if (usuario is null)
        {
            return OperacionResultado<PerfilDto>.Fallido("Usuario no encontrado.", "UserNotFound");
        }

        var roles = await _userManager.GetRolesAsync(usuario);
        var rol = roles.Contains(RolesSistema.Administrador)
            ? RolesSistema.Administrador
            : roles.FirstOrDefault() ?? RolesSistema.Cliente;

        return OperacionResultado<PerfilDto>.Exito(new PerfilDto(
            usuario.Id,
            usuario.NombreCompleto,
            usuario.Email ?? string.Empty,
            rol,
            usuario.EstaHabilitado,
            usuario.FechaRegistroUtc,
            usuario.AccessFailedCount,
            usuario.LockoutEnd));
    }

    public async Task<OperacionResultado> ActualizarPerfilAsync(
        string userId,
        ActualizarPerfilDto dto,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _userManager.FindByIdAsync(userId);
        if (usuario is null)
        {
            return OperacionResultado.Fallido("Usuario no encontrado.", "UserNotFound");
        }

        usuario.NombreCompleto = dto.NombreCompleto.Trim();
        var resultado = await _userManager.UpdateAsync(usuario);
        if (!resultado.Succeeded)
        {
            var errores = IdentityErrorTranslator.Traducir(resultado.Errors);
            return OperacionResultado.Fallido(errores.First(), "ValidationError", errores);
        }

        await _signInManager.RefreshSignInAsync(usuario);
        return OperacionResultado.Exito("Datos de perfil actualizados correctamente.");
    }

    public async Task<OperacionResultado> CambiarContrasenaAsync(
        string userId,
        CambiarContrasenaDto dto,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _userManager.FindByIdAsync(userId);
        if (usuario is null)
        {
            return OperacionResultado.Fallido("Usuario no encontrado.", "UserNotFound");
        }

        if (dto.ContrasenaActual == dto.NuevaContrasena)
        {
            return OperacionResultado.Fallido(
                "La nueva contraseña debe ser diferente a tu contraseña actual.",
                "SamePassword");
        }

        var resultado = await _userManager.ChangePasswordAsync(
            usuario,
            dto.ContrasenaActual,
            dto.NuevaContrasena);

        if (!resultado.Succeeded)
        {
            var errores = IdentityErrorTranslator.Traducir(resultado.Errors);
            var codigo = resultado.Errors.Any(e => e.Code == "PasswordMismatch")
                ? "PasswordMismatch"
                : "ValidationError";
            return OperacionResultado.Fallido(errores.First(), codigo, errores);
        }

        await _signInManager.RefreshSignInAsync(usuario);
        _logger.LogInformation("Contraseña actualizada desde perfil por usuario {UserId}.", usuario.Id);
        return OperacionResultado.Exito("Tu contraseña ha sido actualizada correctamente.");
    }

    public async Task<IReadOnlyList<UsuarioResumenDto>> ListarUsuariosAsync(
        string? busqueda,
        string? rolFiltro,
        bool? habilitadoFiltro,
        CancellationToken cancellationToken = default)
    {
        var registros = await _usuarioRepositorio.ListarUsuariosConRolAsync(
            busqueda,
            rolFiltro,
            habilitadoFiltro,
            cancellationToken);

        var ahoraUtc = DateTimeOffset.UtcNow;

        return registros
            .Select(r => new UsuarioResumenDto(
                r.Usuario.Id,
                r.Usuario.NombreCompleto,
                r.Usuario.Email ?? string.Empty,
                r.Rol,
                r.Usuario.EstaHabilitado,
                r.Usuario.FechaRegistroUtc,
                r.Usuario.LockoutEnd.HasValue && r.Usuario.LockoutEnd.Value > ahoraUtc,
                r.Usuario.LockoutEnd,
                r.Usuario.AccessFailedCount))
            .ToList();
    }

    public async Task<OperacionResultado> CambiarRolAsync(
        string usuarioObjetivoId,
        string nuevoRol,
        string administradorActualId,
        CancellationToken cancellationToken = default)
    {
        if (nuevoRol is not (RolesSistema.Cliente or RolesSistema.Administrador))
        {
            return OperacionResultado.Fallido("El rol especificado no es válido en el sistema.", "InvalidRole");
        }

        var usuario = await _userManager.FindByIdAsync(usuarioObjetivoId);
        if (usuario is null)
        {
            return OperacionResultado.Fallido("El usuario seleccionado no existe.", "UserNotFound");
        }

        var rolesActuales = await _userManager.GetRolesAsync(usuario);
        if (rolesActuales.Contains(nuevoRol) && rolesActuales.Count == 1)
        {
            return OperacionResultado.Exito($"El usuario ya posee el rol {nuevoRol}.");
        }

        // Protección crítica: impedir dejar al sistema sin ningún Administrador activo.
        var esAdminActualmente = rolesActuales.Contains(RolesSistema.Administrador);
        if (esAdminActualmente && nuevoRol == RolesSistema.Cliente && usuario.EstaHabilitado)
        {
            var otrosAdminsActivos = await _usuarioRepositorio.ContarAdministradoresActivosAsync(
                usuario.Id,
                cancellationToken);

            if (otrosAdminsActivos == 0)
            {
                return OperacionResultado.Fallido(
                    "Operación rechazada: no es posible quitar privilegios al último Administrador activo del sistema.",
                    "LastAdminProtected");
            }
        }

        if (rolesActuales.Count > 0)
        {
            var remover = await _userManager.RemoveFromRolesAsync(usuario, rolesActuales);
            if (!remover.Succeeded)
            {
                var errores = IdentityErrorTranslator.Traducir(remover.Errors);
                return OperacionResultado.Fallido(errores.First(), "RoleUpdateFailed", errores);
            }
        }

        var agregar = await _userManager.AddToRoleAsync(usuario, nuevoRol);
        if (!agregar.Succeeded)
        {
            var errores = IdentityErrorTranslator.Traducir(agregar.Errors);
            return OperacionResultado.Fallido(errores.First(), "RoleUpdateFailed", errores);
        }

        // Invalida el SecurityStamp para que los nuevos permisos se apliquen de inmediato en sesiones activas.
        await _userManager.UpdateSecurityStampAsync(usuario);

        if (usuario.Id == administradorActualId)
        {
            await _signInManager.RefreshSignInAsync(usuario);
        }

        _logger.LogInformation(
            "Rol de usuario {TargetUserId} actualizado a {NuevoRol} por admin {AdminId}.",
            usuario.Id,
            nuevoRol,
            administradorActualId);

        return OperacionResultado.Exito($"Rol de {usuario.NombreCompleto} actualizado a {nuevoRol}.");
    }

    public async Task<OperacionResultado> CambiarEstadoCuentaAsync(
        string usuarioObjetivoId,
        bool habilitar,
        string administradorActualId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _userManager.FindByIdAsync(usuarioObjetivoId);
        if (usuario is null)
        {
            return OperacionResultado.Fallido("El usuario seleccionado no existe.", "UserNotFound");
        }

        if (!habilitar && usuario.Id == administradorActualId)
        {
            return OperacionResultado.Fallido(
                "Operación rechazada: no puedes deshabilitar tu propia cuenta de administrador mientras estás en sesión.",
                "SelfDisableForbidden");
        }

        if (!habilitar && await _userManager.IsInRoleAsync(usuario, RolesSistema.Administrador))
        {
            var otrosAdminsActivos = await _usuarioRepositorio.ContarAdministradoresActivosAsync(
                usuario.Id,
                cancellationToken);

            if (otrosAdminsActivos == 0)
            {
                return OperacionResultado.Fallido(
                    "Operación rechazada: no es posible deshabilitar al último Administrador activo del sistema.",
                    "LastAdminProtected");
            }
        }

        usuario.EstaHabilitado = habilitar;
        var resultado = await _userManager.UpdateAsync(usuario);
        if (!resultado.Succeeded)
        {
            var errores = IdentityErrorTranslator.Traducir(resultado.Errors);
            return OperacionResultado.Fallido(errores.First(), "StateUpdateFailed", errores);
        }

        if (habilitar)
        {
            await _userManager.SetLockoutEndDateAsync(usuario, null);
            await _userManager.ResetAccessFailedCountAsync(usuario);
        }
        else
        {
            // Al deshabilitar, rotamos SecurityStamp para invalidar cookies activas del usuario.
            await _userManager.UpdateSecurityStampAsync(usuario);
        }

        var estadoTexto = habilitar ? "habilitada" : "deshabilitada";
        _logger.LogInformation(
            "Cuenta {TargetUserId} {Estado} por admin {AdminId}.",
            usuario.Id,
            estadoTexto,
            administradorActualId);

        return OperacionResultado.Exito($"La cuenta de {usuario.NombreCompleto} ha sido {estadoTexto}.");
    }
}
