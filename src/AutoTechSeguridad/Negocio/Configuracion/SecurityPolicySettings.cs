namespace AutoTechSeguridad.Negocio.Configuracion;

/// <summary>
/// Parámetros centralizados de política de bloqueo, cookies y tokens de recuperación.
/// </summary>
public sealed class SecurityPolicySettings
{
    public const string SectionName = "SecurityPolicy";

    public int MaxFailedAccessAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 5;
    public int RememberMeDays { get; set; } = 7;
    public int SessionMinutes { get; set; } = 30;
    public int ResetTokenLifespanMinutes { get; set; } = 30;
}
