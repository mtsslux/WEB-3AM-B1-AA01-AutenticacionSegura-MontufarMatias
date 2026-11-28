using AutoTechSeguridad.Negocio.DTOs;

namespace AutoTechSeguridad.Negocio.Interfaces;

/// <summary>
/// Servicios de autenticación, registro, recuperación de cuenta y gestión de cookies.
/// </summary>
public interface IAuthService
{
    Task<OperacionResultado> RegistrarClienteAsync(
        RegistroDto dto,
        CancellationToken cancellationToken = default);

    Task<OperacionResultado<LoginResultadoDto>> IniciarSesionAsync(
        LoginDto dto,
        CancellationToken cancellationToken = default);

    Task CerrarSesionAsync();

    Task<OperacionResultado> SolicitarRecuperacionContrasenaAsync(
        OlvideContrasenaDto dto,
        Func<string, string, string> generarUrlCallback,
        CancellationToken cancellationToken = default);

    Task<OperacionResultado> RestablecerContrasenaAsync(
        RestablecerContrasenaDto dto,
        CancellationToken cancellationToken = default);
}
