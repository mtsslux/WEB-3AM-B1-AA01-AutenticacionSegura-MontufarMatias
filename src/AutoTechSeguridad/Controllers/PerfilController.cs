using System.Globalization;
using System.Security.Claims;
using AutoTechSeguridad.Negocio.DTOs;
using AutoTechSeguridad.Negocio.Interfaces;
using AutoTechSeguridad.ViewModels.Perfil;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoTechSeguridad.Controllers;

/// <summary>
/// Área personal protegida para cualquier usuario autenticado (Cliente o Administrador).
/// Un usuario solo puede consultar y modificar su propio perfil y contraseña.
/// </summary>
[Authorize]
public class PerfilController : Controller
{
    private readonly IUsuarioService _usuarioService;

    public PerfilController(IUsuarioService usuarioService)
    {
        _usuarioService = usuarioService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = ObtenerUsuarioActualId();
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var resultado = await _usuarioService.ObtenerPerfilPorIdAsync(userId, cancellationToken);
        if (!resultado.Exitoso || resultado.Datos is null)
        {
            return Challenge();
        }

        return View(ConstruirPerfilViewModel(resultado.Datos));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ActualizarDatos(
        [Bind(Prefix = "DatosPersonales")] ActualizarDatosViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = ObtenerUsuarioActualId();
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            var perfilActual = await _usuarioService.ObtenerPerfilPorIdAsync(userId, cancellationToken);
            if (!perfilActual.Exitoso || perfilActual.Datos is null) return Challenge();
            var vm = ConstruirPerfilViewModel(perfilActual.Datos);
            vm.DatosPersonales = model;
            return View(nameof(Index), vm);
        }

        var resultado = await _usuarioService.ActualizarPerfilAsync(
            userId,
            new ActualizarPerfilDto(model.NombreCompleto),
            cancellationToken);

        if (!resultado.Exitoso)
        {
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
            var perfilActual = await _usuarioService.ObtenerPerfilPorIdAsync(userId, cancellationToken);
            if (!perfilActual.Exitoso || perfilActual.Datos is null) return Challenge();
            var vm = ConstruirPerfilViewModel(perfilActual.Datos);
            vm.DatosPersonales = model;
            return View(nameof(Index), vm);
        }

        TempData["MensajeExito"] = resultado.Mensaje;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarContrasena(
        [Bind(Prefix = "CambioContrasena")] CambiarContrasenaFormViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = ObtenerUsuarioActualId();
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            var perfilActual = await _usuarioService.ObtenerPerfilPorIdAsync(userId, cancellationToken);
            if (!perfilActual.Exitoso || perfilActual.Datos is null) return Challenge();
            var vm = ConstruirPerfilViewModel(perfilActual.Datos);
            return View(nameof(Index), vm);
        }

        var resultado = await _usuarioService.CambiarContrasenaAsync(
            userId,
            new CambiarContrasenaDto(model.ContrasenaActual, model.NuevaContrasena),
            cancellationToken);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            var perfilActual = await _usuarioService.ObtenerPerfilPorIdAsync(userId, cancellationToken);
            if (!perfilActual.Exitoso || perfilActual.Datos is null) return Challenge();
            var vm = ConstruirPerfilViewModel(perfilActual.Datos);
            return View(nameof(Index), vm);
        }

        TempData["MensajeExito"] = resultado.Mensaje;
        return RedirectToAction(nameof(Index));
    }

    private string? ObtenerUsuarioActualId()
        => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private PerfilViewModel ConstruirPerfilViewModel(PerfilDto dto)
    {
        var tipoSesion = User.FindFirstValue("TipoSesion") ?? "Cookie de sesión";
        var expiraRaw = User.FindFirstValue("ExpiraEnUtc");
        var expiraTexto = "Al cerrar navegador / expiración de sesión";

        if (DateTimeOffset.TryParse(expiraRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiraUtc))
        {
            expiraTexto = expiraUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
        }

        return new PerfilViewModel
        {
            UsuarioId = dto.UsuarioId,
            Email = dto.Email,
            Rol = dto.Rol,
            EstaHabilitado = dto.EstaHabilitado,
            FechaRegistroUtc = dto.FechaRegistroUtc,
            TipoSesion = tipoSesion,
            ExpiraEnTexto = expiraTexto,
            DatosPersonales = new ActualizarDatosViewModel
            {
                NombreCompleto = dto.NombreCompleto
            }
        };
    }
}
