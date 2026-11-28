using System.Security.Claims;
using AutoTechSeguridad.Negocio.DTOs;
using AutoTechSeguridad.Negocio.Interfaces;
using AutoTechSeguridad.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoTechSeguridad.Controllers;

/// <summary>
/// Controlador administrativo protegido estrictamente por rol Administrador en servidor.
/// </summary>
[Authorize(Roles = RolesSistema.Administrador)]
public class AdminController : Controller
{
    private readonly IUsuarioService _usuarioService;

    public AdminController(IUsuarioService usuarioService)
    {
        _usuarioService = usuarioService;
    }

    [HttpGet]
    public async Task<IActionResult> Usuarios(
        string? busqueda = null,
        string? rolFiltro = null,
        string? estadoFiltro = null,
        CancellationToken cancellationToken = default)
    {
        bool? habilitadoFiltro = estadoFiltro switch
        {
            "habilitado" => true,
            "deshabilitado" => false,
            _ => null
        };

        var usuarios = await _usuarioService.ListarUsuariosAsync(
            busqueda,
            rolFiltro,
            habilitadoFiltro,
            cancellationToken);

        var todos = string.IsNullOrWhiteSpace(busqueda) && string.IsNullOrWhiteSpace(rolFiltro) && !habilitadoFiltro.HasValue
            ? usuarios
            : await _usuarioService.ListarUsuariosAsync(null, null, null, cancellationToken);

        var vm = new GestionUsuariosViewModel
        {
            Busqueda = busqueda,
            RolFiltro = rolFiltro,
            EstadoFiltro = estadoFiltro,
            AdministradorActualId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
            TotalUsuarios = todos.Count,
            TotalHabilitados = todos.Count(u => u.EstaHabilitado),
            TotalAdministradoresActivos = todos.Count(u => u.Rol == RolesSistema.Administrador && u.EstaHabilitado),
            TotalBloqueadosTemporalmente = todos.Count(u => u.EstaBloqueadoTemporalmente),
            Usuarios = usuarios
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarRol(
        CambiarRolViewModel model,
        CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        if (!ModelState.IsValid)
        {
            TempData["MensajeError"] = "Solicitud de cambio de rol inválida.";
            return RedirectToAction(nameof(Usuarios));
        }

        var resultado = await _usuarioService.CambiarRolAsync(
            model.UsuarioId,
            model.NuevoRol,
            adminId,
            cancellationToken);

        TempData[resultado.Exitoso ? "MensajeExito" : "MensajeError"] = resultado.Mensaje;
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(
        CambiarEstadoViewModel model,
        CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        if (!ModelState.IsValid)
        {
            TempData["MensajeError"] = "Solicitud de cambio de estado inválida.";
            return RedirectToAction(nameof(Usuarios));
        }

        var resultado = await _usuarioService.CambiarEstadoCuentaAsync(
            model.UsuarioId,
            model.Habilitar,
            adminId,
            cancellationToken);

        TempData[resultado.Exitoso ? "MensajeExito" : "MensajeError"] = resultado.Mensaje;
        return RedirectToAction(nameof(Usuarios));
    }
}
