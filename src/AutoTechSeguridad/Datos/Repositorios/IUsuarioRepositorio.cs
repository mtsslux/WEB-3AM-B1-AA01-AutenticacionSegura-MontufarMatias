using AutoTechSeguridad.Datos.Entidades;

namespace AutoTechSeguridad.Datos.Repositorios;

/// <summary>
/// Proyección de datos de usuario junto con su rol asignado.
/// </summary>
public sealed record UsuarioConRolRegistro(
    ApplicationUser Usuario,
    string Rol);

/// <summary>
/// Contrato de acceso a datos para consultas de usuarios y roles.
/// </summary>
public interface IUsuarioRepositorio
{
    Task<IReadOnlyList<UsuarioConRolRegistro>> ListarUsuariosConRolAsync(
        string? busqueda,
        string? rolFiltro,
        bool? habilitadoFiltro,
        CancellationToken cancellationToken = default);

    Task<int> ContarAdministradoresActivosAsync(
        string? excluirUsuarioId = null,
        CancellationToken cancellationToken = default);
}
