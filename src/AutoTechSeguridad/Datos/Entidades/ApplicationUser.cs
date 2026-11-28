using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace AutoTechSeguridad.Datos.Entidades;

/// <summary>
/// Entidad de usuario del sistema AutoTech Pro basada en ASP.NET Core Identity.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(120)]
    public string NombreCompleto { get; set; } = string.Empty;

    public DateTime FechaRegistroUtc { get; set; } = DateTime.UtcNow;

    public bool EstaHabilitado { get; set; } = true;
}
