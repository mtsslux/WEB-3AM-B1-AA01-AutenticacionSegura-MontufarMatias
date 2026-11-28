using AutoTechSeguridad.Negocio.DTOs;

namespace AutoTechSeguridad.Negocio.Interfaces;

/// <summary>
/// Servicios de gestión de perfil personal y administración controlada de usuarios y roles.
/// </summary>
public interface IUsuarioService
{
    Task<OperacionResultado<PerfilDto>> ObtenerPerfilPorIdAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<OperacionResultado> ActualizarPerfilAsync(
        string userId,
        ActualizarPerfilDto dto,
        CancellationToken cancellationToken = default);

    Task<OperacionResultado> CambiarContrasenaAsync(
        string userId,
        CambiarContrasenaDto dto,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UsuarioResumenDto>> ListarUsuariosAsync(
        string? busqueda,
        string? rolFiltro,
        bool? habilitadoFiltro,
        CancellationToken cancellationToken = default);

    Task<OperacionResultado> CambiarRolAsync(
        string usuarioObjetivoId,
        string nuevoRol,
        string administradorActualId,
        CancellationToken cancellationToken = default);

    Task<OperacionResultado> CambiarEstadoCuentaAsync(
        string usuarioObjetivoId,
        bool habilitar,
        string administradorActualId,
        CancellationToken cancellationToken = default);
}
