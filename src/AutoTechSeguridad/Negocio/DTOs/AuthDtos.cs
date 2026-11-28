namespace AutoTechSeguridad.Negocio.DTOs;

public sealed record RegistroDto(
    string NombreCompleto,
    string Email,
    string Password);

public sealed record LoginDto(
    string Email,
    string Password,
    bool Recordarme);

public sealed record LoginResultadoDto(
    string UsuarioId,
    string NombreCompleto,
    string Email,
    string Rol,
    bool Recordarme,
    DateTimeOffset ExpiraEnUtc);

public sealed record OlvideContrasenaDto(
    string Email);

public sealed record RestablecerContrasenaDto(
    string Email,
    string Token,
    string NuevaContrasena);

public sealed record PerfilDto(
    string UsuarioId,
    string NombreCompleto,
    string Email,
    string Rol,
    bool EstaHabilitado,
    DateTime FechaRegistroUtc,
    int IntentosFallidosActuales,
    DateTimeOffset? FinBloqueoUtc);

public sealed record ActualizarPerfilDto(
    string NombreCompleto);

public sealed record CambiarContrasenaDto(
    string ContrasenaActual,
    string NuevaContrasena);

public sealed record UsuarioResumenDto(
    string UsuarioId,
    string NombreCompleto,
    string Email,
    string Rol,
    bool EstaHabilitado,
    DateTime FechaRegistroUtc,
    bool EstaBloqueadoTemporalmente,
    DateTimeOffset? FinBloqueoUtc,
    int IntentosFallidos);
