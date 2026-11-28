namespace AutoTechSeguridad.Negocio.Interfaces;

/// <summary>
/// Contrato de infraestructura para envío real de correos electrónicos.
/// </summary>
public interface IEmailService
{
    bool EstaConfiguradoCorrectamente();

    Task EnviarCorreoRecuperacionAsync(
        string correoDestino,
        string nombreDestino,
        string enlaceRecuperacion,
        int minutosVigencia,
        CancellationToken cancellationToken = default);
}
