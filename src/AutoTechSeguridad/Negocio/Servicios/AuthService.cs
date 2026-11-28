using System.Security.Claims;
using System.Text;
using AutoTechSeguridad.Datos.Entidades;
using AutoTechSeguridad.Negocio.Configuracion;
using AutoTechSeguridad.Negocio.DTOs;
using AutoTechSeguridad.Negocio.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AutoTechSeguridad.Negocio.Servicios;

/// <summary>
/// Implementación de la capa de negocio para registro, login, cookies, bloqueo y recuperación real por correo.
/// </summary>
public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailService _emailService;
    private readonly SecurityPolicySettings _securityPolicy;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailService emailService,
        IOptions<SecurityPolicySettings> securityPolicy,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailService = emailService;
        _securityPolicy = securityPolicy.Value;
        _logger = logger;
    }

    public async Task<OperacionResultado> RegistrarClienteAsync(
        RegistroDto dto,
        CancellationToken cancellationToken = default)
    {
        var emailNormalizado = dto.Email.Trim();
        var nombreLimpio = dto.NombreCompleto.Trim();

        var existente = await _userManager.FindByEmailAsync(emailNormalizado);
        if (existente is not null)
        {
            return OperacionResultado.Fallido(
                "Ya existe una cuenta registrada con ese correo electrónico.",
                "EmailTaken");
        }

        var nuevoUsuario = new ApplicationUser
        {
            UserName = emailNormalizado,
            Email = emailNormalizado,
            NombreCompleto = nombreLimpio,
            EstaHabilitado = true,
            FechaRegistroUtc = DateTime.UtcNow,
            EmailConfirmed = true
        };

        var crearResultado = await _userManager.CreateAsync(nuevoUsuario, dto.Password);
        if (!crearResultado.Succeeded)
        {
            var errores = IdentityErrorTranslator.Traducir(crearResultado.Errors);
            return OperacionResultado.Fallido(errores.First(), "ValidationError", errores);
        }

        // Regla de negocio: el registro público SIEMPRE asigna únicamente el rol Cliente.
        var rolResultado = await _userManager.AddToRoleAsync(nuevoUsuario, RolesSistema.Cliente);
        if (!rolResultado.Succeeded)
        {
            await _userManager.DeleteAsync(nuevoUsuario);
            var errores = IdentityErrorTranslator.Traducir(rolResultado.Errors);
            return OperacionResultado.Fallido("No se pudo asignar el rol Cliente a la cuenta.", "RoleAssignFailed", errores);
        }

        _logger.LogInformation("Nuevo cliente registrado con correo {Email}.", emailNormalizado);
        return OperacionResultado.Exito("Cuenta creada exitosamente con rol Cliente. Ya puedes iniciar sesión.");
    }

    public async Task<OperacionResultado<LoginResultadoDto>> IniciarSesionAsync(
        LoginDto dto,
        CancellationToken cancellationToken = default)
    {
        var emailNormalizado = dto.Email.Trim();
        var usuario = await _userManager.FindByEmailAsync(emailNormalizado);

        if (usuario is null)
        {
            return OperacionResultado<LoginResultadoDto>.Fallido(
                "Credenciales inválidas. Verifica tu correo electrónico y contraseña.",
                "InvalidCredentials");
        }

        if (await _userManager.IsLockedOutAsync(usuario))
        {
            var minutosRestantes = CalcularMinutosRestantesBloqueo(usuario.LockoutEnd);
            return OperacionResultado<LoginResultadoDto>.Fallido(
                $"Acceso bloqueado temporalmente por política de seguridad tras múltiples intentos fallidos. Intenta nuevamente en aproximadamente {minutosRestantes} minuto(s).",
                "LockedOut");
        }

        var passwordCheck = await _signInManager.CheckPasswordSignInAsync(
            usuario,
            dto.Password,
            lockoutOnFailure: true);

        if (!passwordCheck.Succeeded)
        {
            if (passwordCheck.IsLockedOut)
            {
                var minutosRestantes = CalcularMinutosRestantesBloqueo(usuario.LockoutEnd);
                _logger.LogWarning("Cuenta bloqueada temporalmente por intentos fallidos: {UserId}.", usuario.Id);
                return OperacionResultado<LoginResultadoDto>.Fallido(
                    $"Has superado el máximo de {_securityPolicy.MaxFailedAccessAttempts} intentos fallidos. La cuenta ha sido bloqueada temporalmente por {minutosRestantes} minuto(s).",
                    "LockedOut");
            }

            return OperacionResultado<LoginResultadoDto>.Fallido(
                "Credenciales inválidas. Verifica tu correo electrónico y contraseña.",
                "InvalidCredentials");
        }

        // Verificar habilitación únicamente después de validar credenciales para no filtrar estados a atacantes.
        if (!usuario.EstaHabilitado)
        {
            await _userManager.ResetAccessFailedCountAsync(usuario);
            return OperacionResultado<LoginResultadoDto>.Fallido(
                "Tu cuenta se encuentra deshabilitada por un administrador. Comunícate con soporte del taller.",
                "Disabled");
        }

        await _userManager.ResetAccessFailedCountAsync(usuario);

        var roles = await _userManager.GetRolesAsync(usuario);
        var rolPrincipal = roles.Contains(RolesSistema.Administrador)
            ? RolesSistema.Administrador
            : roles.FirstOrDefault() ?? RolesSistema.Cliente;

        var duracion = dto.Recordarme
            ? TimeSpan.FromDays(_securityPolicy.RememberMeDays)
            : TimeSpan.FromMinutes(_securityPolicy.SessionMinutes);

        var expiraEnUtc = DateTimeOffset.UtcNow.Add(duracion);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = dto.Recordarme,
            ExpiresUtc = expiraEnUtc,
            AllowRefresh = true
        };

        var claimsAdicionales = new List<Claim>
        {
            new("NombreCompleto", usuario.NombreCompleto),
            new("TipoSesion", dto.Recordarme ? $"Persistente ({_securityPolicy.RememberMeDays} días)" : "Cookie de sesión"),
            new("ExpiraEnUtc", expiraEnUtc.ToString("O"))
        };

        await _signInManager.SignInWithClaimsAsync(usuario, authProperties, claimsAdicionales);

        return OperacionResultado<LoginResultadoDto>.Exito(
            new LoginResultadoDto(
                usuario.Id,
                usuario.NombreCompleto,
                usuario.Email ?? emailNormalizado,
                rolPrincipal,
                dto.Recordarme,
                expiraEnUtc),
            "Inicio de sesión exitoso.");
    }

    public async Task CerrarSesionAsync()
    {
        await _signInManager.SignOutAsync();
    }

    public async Task<OperacionResultado> SolicitarRecuperacionContrasenaAsync(
        OlvideContrasenaDto dto,
        Func<string, string, string> generarUrlCallback,
        CancellationToken cancellationToken = default)
    {
        if (!_emailService.EstaConfiguradoCorrectamente())
        {
            return OperacionResultado.Fallido(
                "El servicio SMTP real no está configurado en User Secrets o variables de entorno. Revisa la guía de configuración antes de solicitar correos.",
                "SmtpNotConfigured");
        }

        var emailNormalizado = dto.Email.Trim();
        var usuario = await _userManager.FindByEmailAsync(emailNormalizado);

        var mensajeGenerico =
            $"Si el correo electrónico ingresado está registrado y activo en AutoTech Pro, recibirás en pocos segundos un enlace de recuperación válido por {_securityPolicy.ResetTokenLifespanMinutes} minutos.";

        if (usuario is null || !usuario.EstaHabilitado)
        {
            return OperacionResultado.Exito(mensajeGenerico);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(usuario);
        var tokenCodificado = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var enlace = generarUrlCallback(usuario.Email!, tokenCodificado);

        try
        {
            await _emailService.EnviarCorreoRecuperacionAsync(
                usuario.Email!,
                usuario.NombreCompleto,
                enlace,
                _securityPolicy.ResetTokenLifespanMinutes,
                cancellationToken);

            _logger.LogInformation("Correo real de recuperación enviado al usuario {UserId}.", usuario.Id);
            return OperacionResultado.Exito(mensajeGenerico);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al enviar correo SMTP real de recuperación para {UserId}.", usuario.Id);
            return OperacionResultado.Fallido(
                "No se pudo enviar el correo electrónico mediante el servidor SMTP configurado. Verifica las credenciales en User Secrets y la conectividad.",
                "SmtpDeliveryFailed");
        }
    }

    public async Task<OperacionResultado> RestablecerContrasenaAsync(
        RestablecerContrasenaDto dto,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Token))
        {
            return OperacionResultado.Fallido(
                "El enlace de recuperación es inválido o está incompleto.",
                "InvalidToken");
        }

        string tokenDecodificado;
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(dto.Token);
            tokenDecodificado = Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            return OperacionResultado.Fallido(
                "El token de recuperación tiene un formato inválido.",
                "InvalidToken");
        }

        var usuario = await _userManager.FindByEmailAsync(dto.Email.Trim());
        if (usuario is null || !usuario.EstaHabilitado)
        {
            return OperacionResultado.Fallido(
                "El enlace de recuperación es inválido, expiró o ya fue utilizado.",
                "InvalidToken");
        }

        var resultado = await _userManager.ResetPasswordAsync(usuario, tokenDecodificado, dto.NuevaContrasena);
        if (!resultado.Succeeded)
        {
            var errores = IdentityErrorTranslator.Traducir(resultado.Errors);
            var esTokenInvalido = resultado.Errors.Any(e => e.Code == "InvalidToken");
            return OperacionResultado.Fallido(
                errores.First(),
                esTokenInvalido ? "InvalidToken" : "ValidationError",
                errores);
        }

        // Al restablecer exitosamente mediante token verificado por correo, limpia cualquier bloqueo temporal previo.
        await _userManager.SetLockoutEndDateAsync(usuario, null);
        await _userManager.ResetAccessFailedCountAsync(usuario);

        _logger.LogInformation("Contraseña restablecida e invalidación de token completada para {UserId}.", usuario.Id);
        return OperacionResultado.Exito("Contraseña restablecida correctamente. El enlace ha quedado invalidado y ya puedes iniciar sesión.");
    }

    private int CalcularMinutosRestantesBloqueo(DateTimeOffset? lockoutEnd)
    {
        if (!lockoutEnd.HasValue)
        {
            return _securityPolicy.LockoutMinutes;
        }

        var diferencia = lockoutEnd.Value - DateTimeOffset.UtcNow;
        return Math.Max(1, (int)Math.Ceiling(diferencia.TotalMinutes));
    }
}
