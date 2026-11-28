using System.ComponentModel.DataAnnotations;

namespace AutoTechSeguridad.ViewModels.Perfil;

public class PerfilViewModel
{
    public string UsuarioId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public bool EstaHabilitado { get; set; }
    public DateTime FechaRegistroUtc { get; set; }
    public string TipoSesion { get; set; } = "Cookie de sesión";
    public string ExpiraEnTexto { get; set; } = string.Empty;

    public ActualizarDatosViewModel DatosPersonales { get; set; } = new();
    public CambiarContrasenaFormViewModel CambioContrasena { get; set; } = new();
}

public class ActualizarDatosViewModel
{
    [Required(ErrorMessage = "El nombre completo es obligatorio.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    [Display(Name = "Nombre completo")]
    public string NombreCompleto { get; set; } = string.Empty;
}

public class CambiarContrasenaFormViewModel
{
    [Required(ErrorMessage = "Debes ingresar tu contraseña actual.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña actual")]
    public string ContrasenaActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debes ingresar una nueva contraseña.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La nueva contraseña debe tener al menos 8 caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Nueva contraseña")]
    public string NuevaContrasena { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debes confirmar la nueva contraseña.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NuevaContrasena), ErrorMessage = "La confirmación no coincide con la nueva contraseña.")]
    [Display(Name = "Confirmar nueva contraseña")]
    public string ConfirmarContrasena { get; set; } = string.Empty;
}
