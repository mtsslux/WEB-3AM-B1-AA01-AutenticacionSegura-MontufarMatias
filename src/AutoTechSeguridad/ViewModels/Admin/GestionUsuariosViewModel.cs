using System.ComponentModel.DataAnnotations;
using AutoTechSeguridad.Negocio.DTOs;

namespace AutoTechSeguridad.ViewModels.Admin;

public class GestionUsuariosViewModel
{
    public string? Busqueda { get; set; }
    public string? RolFiltro { get; set; }
    public string? EstadoFiltro { get; set; }
    public string AdministradorActualId { get; set; } = string.Empty;

    public int TotalUsuarios { get; set; }
    public int TotalHabilitados { get; set; }
    public int TotalAdministradoresActivos { get; set; }
    public int TotalBloqueadosTemporalmente { get; set; }

    public IReadOnlyList<UsuarioResumenDto> Usuarios { get; set; } = [];
}

public class CambiarRolViewModel
{
    [Required]
    public string UsuarioId { get; set; } = string.Empty;

    [Required]
    public string NuevoRol { get; set; } = string.Empty;
}

public class CambiarEstadoViewModel
{
    [Required]
    public string UsuarioId { get; set; } = string.Empty;

    public bool Habilitar { get; set; }
}
