namespace AutoTechSeguridad.Negocio.Configuracion;

/// <summary>
/// Configuración tipada para envío real de correos electrónicos (sin credenciales en appsettings).
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "EmailSettings";

    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;
    public string SenderName { get; set; } = "AutoTech Pro | Seguridad";
    public string SenderEmail { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? PublicBaseUrl { get; set; }
}
