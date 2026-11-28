using System.Net;
using AutoTechSeguridad.Negocio.Configuracion;
using AutoTechSeguridad.Negocio.Interfaces;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AutoTechSeguridad.Infraestructura.Correo;

/// <summary>
/// Implementación real de envío de correo mediante SMTP (Gmail/STARTTLS) con MailKit.
/// Lee credenciales únicamente desde configuración segura (User Secrets / Variables de entorno).
/// </summary>
public class GmailSmtpEmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<GmailSmtpEmailService> _logger;

    public GmailSmtpEmailService(
        IOptions<EmailSettings> settings,
        ILogger<GmailSmtpEmailService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public bool EstaConfiguradoCorrectamente()
    {
        return !string.IsNullOrWhiteSpace(_settings.SmtpHost)
               && _settings.SmtpPort > 0
               && !string.IsNullOrWhiteSpace(_settings.SenderEmail)
               && !string.IsNullOrWhiteSpace(_settings.Username)
               && !string.IsNullOrWhiteSpace(_settings.Password);
    }

    public async Task EnviarCorreoRecuperacionAsync(
        string correoDestino,
        string nombreDestino,
        string enlaceRecuperacion,
        int minutosVigencia,
        CancellationToken cancellationToken = default)
    {
        if (!EstaConfiguradoCorrectamente())
        {
            throw new InvalidOperationException(
                "EmailSettings no está configurado. Define SenderEmail, Username y Password en User Secrets.");
        }

        var mensaje = new MimeMessage();
        mensaje.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderEmail));
        mensaje.To.Add(new MailboxAddress(nombreDestino, correoDestino));
        mensaje.Subject = "AutoTech Pro | Recuperación segura de contraseña";

        var nombreHtml = WebUtility.HtmlEncode(nombreDestino);
        var enlaceHtml = WebUtility.HtmlEncode(enlaceRecuperacion);

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = $@"
<!DOCTYPE html>
<html lang=""es"">
<body style=""margin:0;padding:0;background-color:#0f172a;font-family:Arial,Helvetica,sans-serif;color:#e2e8f0;"">
  <table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""padding:32px 16px;"">
    <tr>
      <td align=""center"">
        <table role=""presentation"" width=""600"" cellspacing=""0"" cellpadding=""0"" style=""background:#111827;border:1px solid #334155;border-radius:12px;overflow:hidden;"">
          <tr>
            <td style=""background:linear-gradient(135deg,#090d16,#1e293b);padding:24px 32px;border-bottom:2px solid #f59e0b;"">
              <div style=""font-size:20px;font-weight:bold;color:#ffffff;letter-spacing:0.5px;"">AUTOTECH <span style=""color:#f59e0b;"">PRO</span></div>
              <div style=""font-size:12px;color:#94a3b8;margin-top:4px;"">Módulo de Identidad y Seguridad Automotriz</div>
            </td>
          </tr>
          <tr>
            <td style=""padding:32px;"">
              <h1 style=""margin:0 0 16px;font-size:20px;color:#f8fafc;"">Solicitud de restablecimiento de contraseña</h1>
              <p style=""margin:0 0 16px;font-size:14px;line-height:1.6;color:#cbd5e1;"">
                Hola <strong>{nombreHtml}</strong>, recibimos una solicitud para restablecer la contraseña de acceso a tu cuenta en <strong>AutoTech Pro</strong>.
              </p>
              <p style=""margin:0 0 24px;font-size:14px;line-height:1.6;color:#cbd5e1;"">
                Haz clic en el siguiente botón para definir una nueva contraseña segura. Este enlace es de un solo uso y expirará en <strong>{minutosVigencia} minutos</strong>:
              </p>
              <table role=""presentation"" cellspacing=""0"" cellpadding=""0"" style=""margin:0 0 24px;"">
                <tr>
                  <td style=""background:#2563eb;border-radius:8px;"">
                    <a href=""{enlaceHtml}"" style=""display:inline-block;padding:12px 24px;color:#ffffff;text-decoration:none;font-weight:bold;font-size:14px;"">
                      Restablecer mi contraseña
                    </a>
                  </td>
                </tr>
              </table>
              <p style=""margin:0 0 8px;font-size:12px;color:#94a3b8;"">
                Si el botón no funciona, copia y pega este enlace en tu navegador:
              </p>
              <p style=""margin:0 0 20px;font-size:11px;word-break:break-all;color:#60a5fa;"">
                {enlaceHtml}
              </p>
              <hr style=""border:none;border-top:1px solid #334155;margin:20px 0;"">
              <p style=""margin:0;font-size:12px;color:#94a3b8;line-height:1.5;"">
                Si no solicitaste este cambio, ignora este mensaje. Tu contraseña actual no ha sido modificada y el token expirará automáticamente.
              </p>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>",
            TextBody =
                $"Hola {nombreDestino},\n\n" +
                $"Recibimos una solicitud para restablecer tu contraseña en AutoTech Pro.\n" +
                $"Usa este enlace de un solo uso (válido por {minutosVigencia} minutos):\n" +
                $"{enlaceRecuperacion}\n\n" +
                $"Si no solicitaste este cambio, ignora este correo."
        };

        mensaje.Body = bodyBuilder.ToMessageBody();

        using var cliente = new SmtpClient();
        var secureSocketOption = _settings.SmtpPort == 465
            ? SecureSocketOptions.SslOnConnect
            : _settings.UseStartTls
                ? SecureSocketOptions.StartTls
                : SecureSocketOptions.Auto;

        await cliente.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, secureSocketOption, cancellationToken);
        await cliente.AuthenticateAsync(_settings.Username, _settings.Password, cancellationToken);
        await cliente.SendAsync(new SendRequest(mensaje), cancellationToken);
        await cliente.DisconnectAsync(true, cancellationToken);

        _logger.LogInformation("Correo de recuperación enviado via SMTP ({Host}:{Port}).", _settings.SmtpHost, _settings.SmtpPort);
    }
}
