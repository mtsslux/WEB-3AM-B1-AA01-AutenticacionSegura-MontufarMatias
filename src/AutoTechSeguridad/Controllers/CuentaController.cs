using AutoTechSeguridad.Negocio.Configuracion;
using AutoTechSeguridad.Negocio.DTOs;
using AutoTechSeguridad.Negocio.Interfaces;
using AutoTechSeguridad.ViewModels.Cuenta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AutoTechSeguridad.Controllers;

/// <summary>
/// Controlador delgado de Presentación para registro, login, logout, recuperación y acceso denegado.
/// Toda lógica de negocio y persistencia se delega a IAuthService.
/// </summary>
public class CuentaController : Controller
{
    private readonly IAuthService _authService;
    private readonly EmailSettings _emailSettings;
    private readonly SecurityPolicySettings _securityPolicy;

    public CuentaController(
        IAuthService authService,
        IOptions<EmailSettings> emailSettings,
        IOptions<SecurityPolicySettings> securityPolicy)
    {
        _authService = authService;
        _emailSettings = emailSettings.Value;
        _securityPolicy = securityPolicy.Value;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Registro()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Perfil");
        }

        return View(new RegistroViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registro(RegistroViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _authService.RegistrarClienteAsync(
            new RegistroDto(model.NombreCompleto, model.Email, model.Password),
            cancellationToken);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return View(model);
        }

        TempData["MensajeExito"] = resultado.Mensaje;
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Perfil");
        }

        ViewData["ReturnUrl"] = returnUrl;
        ViewData["RememberMeDays"] = _securityPolicy.RememberMeDays;
        ViewData["SessionMinutes"] = _securityPolicy.SessionMinutes;
        return View(new LoginViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginViewModel model,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        ViewData["ReturnUrl"] = returnUrl;
        ViewData["RememberMeDays"] = _securityPolicy.RememberMeDays;
        ViewData["SessionMinutes"] = _securityPolicy.SessionMinutes;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _authService.IniciarSesionAsync(
            new LoginDto(model.Email, model.Password, model.Recordarme),
            cancellationToken);

        if (!resultado.Exitoso)
        {
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
            return View(model);
        }

        TempData["MensajeExito"] = $"Bienvenido, {resultado.Datos!.NombreCompleto} ({resultado.Datos.Rol}).";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Perfil");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _authService.CerrarSesionAsync();
        TempData["MensajeInfo"] = "Has cerrado sesión de forma segura y la cookie de autenticación fue invalidada.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult OlvideContrasena()
    {
        ViewData["TokenMinutes"] = _securityPolicy.ResetTokenLifespanMinutes;
        return View(new OlvideContrasenaViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> OlvideContrasena(
        OlvideContrasenaViewModel model,
        CancellationToken cancellationToken)
    {
        ViewData["TokenMinutes"] = _securityPolicy.ResetTokenLifespanMinutes;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _authService.SolicitarRecuperacionContrasenaAsync(
            new OlvideContrasenaDto(model.Email),
            (email, token) => ConstruirEnlaceRecuperacion(email, token),
            cancellationToken);

        if (!resultado.Exitoso)
        {
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
            return View(model);
        }

        TempData["MensajeInfo"] = resultado.Mensaje;
        return RedirectToAction(nameof(OlvideContrasenaConfirmacion));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult OlvideContrasenaConfirmacion()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult RestablecerContrasena(string? email = null, string? token = null)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            ViewData["EnlaceInvalido"] = true;
            return View(new RestablecerContrasenaViewModel());
        }

        return View(new RestablecerContrasenaViewModel
        {
            Email = email,
            Token = token
        });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestablecerContrasena(
        RestablecerContrasenaViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _authService.RestablecerContrasenaAsync(
            new RestablecerContrasenaDto(model.Email, model.Token, model.NuevaContrasena),
            cancellationToken);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return View(model);
        }

        TempData["MensajeExito"] = resultado.Mensaje;
        return RedirectToAction(nameof(RestablecerContrasenaConfirmacion));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult RestablecerContrasenaConfirmacion()
    {
        return View();
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccesoDenegado(string? returnUrl = null)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    private string ConstruirEnlaceRecuperacion(string email, string token)
    {
        if (!string.IsNullOrWhiteSpace(_emailSettings.PublicBaseUrl))
        {
            var baseUrl = _emailSettings.PublicBaseUrl.TrimEnd('/');
            var rutaRelativa = Url.Action(nameof(RestablecerContrasena), "Cuenta", new { email, token }) ?? "/Cuenta/RestablecerContrasena";
            return $"{baseUrl}{rutaRelativa}";
        }

        return Url.Action(
            nameof(RestablecerContrasena),
            "Cuenta",
            new { email, token },
            protocol: Request.Scheme,
            host: Request.Host.ToString()) ?? string.Empty;
    }
}
