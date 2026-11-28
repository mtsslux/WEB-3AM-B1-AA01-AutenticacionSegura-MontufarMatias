using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using AutoTechSeguridad.Datos.Contexto;
using AutoTechSeguridad.Datos.Entidades;
using AutoTechSeguridad.Negocio.DTOs;
using AutoTechSeguridad.Negocio.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AutoTechSeguridad.Tests;

public sealed record CorreoCapturado(
    string CorreoDestino,
    string NombreDestino,
    string EnlaceRecuperacion,
    int MinutosVigencia);

public sealed class FakeEmailService : IEmailService
{
    public ConcurrentQueue<CorreoCapturado> Enviados { get; } = new();

    public bool EstaConfiguradoCorrectamente() => true;

    public Task EnviarCorreoRecuperacionAsync(
        string correoDestino,
        string nombreDestino,
        string enlaceRecuperacion,
        int minutosVigencia,
        CancellationToken cancellationToken = default)
    {
        Enviados.Enqueue(new CorreoCapturado(correoDestino, nombreDestino, enlaceRecuperacion, minutosVigencia));
        return Task.CompletedTask;
    }
}

public sealed class AutoTechWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _sqliteConnection = new("DataSource=:memory:");
    public FakeEmailService EmailFake { get; } = new();

    public async Task InitializeAsync()
    {
        await _sqliteConnection.OpenAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            var dbDescriptors = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>)
                         || d.ServiceType == typeof(DbContextOptions)
                         || (d.ServiceType.IsGenericType &&
                             d.ServiceType.Name.Contains("IDbContextOptionsConfiguration", StringComparison.Ordinal)))
                .ToList();

            foreach (var descriptor in dbDescriptors)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(_sqliteConnection));

            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(EmailFake);
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqliteConnection.DisposeAsync();
    }
}

public class AutenticacionSeguridadTests : IClassFixture<AutoTechWebFactory>
{
    private readonly AutoTechWebFactory _factory;

    public AutenticacionSeguridadTests(AutoTechWebFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CrearClienteHttps(bool seguirRedirecciones = false)
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = seguirRedirecciones,
            HandleCookies = true
        });
    }

    private static async Task<string> ExtraerAntiforgeryTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var match = Regex.Match(
            html,
            @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
            RegexOptions.IgnoreCase);

        Assert.True(match.Success, $"No se encontró __RequestVerificationToken en {url}");
        return match.Groups[1].Value;
    }

    private async Task<HttpResponseMessage> LoginPostAsync(
        HttpClient client,
        string email,
        string password,
        bool recordarme = false)
    {
        var token = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/Login");
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = email,
            ["Password"] = password,
            ["Recordarme"] = recordarme ? "true" : "false"
        });

        return await client.PostAsync("/Cuenta/Login", form);
    }

    [Fact]
    public async Task Caso01_RegistrarClienteValido_CreaUsuarioConHashPBKDF2YRolCliente()
    {
        using var client = CrearClienteHttps();
        var email = $"nuevo_{Guid.NewGuid():N}@autotech.test";
        var token = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/Registro");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["NombreCompleto"] = "Carlos Prueba",
            ["Email"] = email,
            ["Password"] = "Taller#2026Seguro",
            ["ConfirmPassword"] = "Taller#2026Seguro"
        });

        var resp = await client.PostAsync("/Cuenta/Registro", form);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Contains("/Cuenta/Login", resp.Headers.Location?.ToString());

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);

        Assert.NotNull(user);
        Assert.True(user!.EstaHabilitado);
        Assert.NotEqual("Taller#2026Seguro", user.PasswordHash);
        Assert.StartsWith("AQAAAA", user.PasswordHash); // Prefijo estándar PBKDF2 de ASP.NET Core Identity V3
        var roles = await userManager.GetRolesAsync(user);
        Assert.Equal([RolesSistema.Cliente], roles);
    }

    [Fact]
    public async Task Caso02_RegistroCorreoDuplicadoYContrasenaDebil_Rechazado()
    {
        using var client = CrearClienteHttps();
        var token = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/Registro");

        var duplicadoForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["NombreCompleto"] = "Duplicado",
            ["Email"] = "cliente@autotech.test",
            ["Password"] = "Taller#2026Seguro",
            ["ConfirmPassword"] = "Taller#2026Seguro"
        });

        var respDup = await client.PostAsync("/Cuenta/Registro", duplicadoForm);
        var htmlDup = WebUtility.HtmlDecode(await respDup.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, respDup.StatusCode);
        Assert.Contains("Ya existe una cuenta registrada", htmlDup);

        var debilForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["NombreCompleto"] = "Clave Débil",
            ["Email"] = $"debil_{Guid.NewGuid():N}@autotech.test",
            ["Password"] = "1234",
            ["ConfirmPassword"] = "1234"
        });

        var respDebil = await client.PostAsync("/Cuenta/Registro", debilForm);
        Assert.Equal(HttpStatusCode.OK, respDebil.StatusCode);
        var htmlDebil = WebUtility.HtmlDecode(await respDebil.Content.ReadAsStringAsync());
        Assert.Contains("al menos 8 caracteres", htmlDebil);
    }

    [Fact]
    public async Task Caso03Y12Y13Y14_LoginCookiesSeguras_Incognito_RecordarmeYLogout()
    {
        // Sesión estándar (Recordarme = false) -> Cookie de sesión sin atributo Expires
        using var clientNormal = CrearClienteHttps();
        var loginResp = await LoginPostAsync(clientNormal, "cliente@autotech.test", "AutoTech#Cliente2026", recordarme: false);
        Assert.Equal(HttpStatusCode.Redirect, loginResp.StatusCode);

        var setCookies = loginResp.Headers.GetValues("Set-Cookie").ToList();
        var authCookieHeader = setCookies.FirstOrDefault(c => c.StartsWith("AutoTech.Auth="));
        Assert.NotNull(authCookieHeader);
        Assert.Contains("httponly", authCookieHeader!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", authCookieHeader!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookieHeader!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", authCookieHeader!, StringComparison.OrdinalIgnoreCase);

        // Caso 12: otra petición en el mismo perfil (como otra pestaña) conserva la sesión
        var perfilResp = await clientNormal.GetAsync("/Perfil");
        Assert.Equal(HttpStatusCode.OK, perfilResp.StatusCode);

        // Caso 13: cliente aislado (simula ventana de incógnito) NO hereda la sesión
        using var clientIncognito = CrearClienteHttps();
        var incognitoPerfil = await clientIncognito.GetAsync("/Perfil");
        Assert.Equal(HttpStatusCode.Redirect, incognitoPerfil.StatusCode);
        Assert.Contains("/Cuenta/Login", incognitoPerfil.Headers.Location?.ToString());

        // Logout invalida el acceso
        var logoutToken = await ExtraerAntiforgeryTokenAsync(clientNormal, "/Perfil");
        var logoutResp = await clientNormal.PostAsync("/Cuenta/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = logoutToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, logoutResp.StatusCode);

        var perfilTrasLogout = await clientNormal.GetAsync("/Perfil");
        Assert.Equal(HttpStatusCode.Redirect, perfilTrasLogout.StatusCode);
        Assert.Contains("/Cuenta/Login", perfilTrasLogout.Headers.Location?.ToString());

        // Caso 14: Recordarme = true -> Cookie persistente CON fecha Expires definida
        using var clientPersistente = CrearClienteHttps();
        var rememberResp = await LoginPostAsync(clientPersistente, "cliente@autotech.test", "AutoTech#Cliente2026", recordarme: true);
        Assert.Equal(HttpStatusCode.Redirect, rememberResp.StatusCode);
        var rememberCookie = rememberResp.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("AutoTech.Auth="));
        Assert.Contains("expires=", rememberCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Caso04_ContrasenaIncorrectaRepetida_GeneraBloqueoTemporal()
    {
        using var client = CrearClienteHttps();
        var email = $"lockout_{Guid.NewGuid():N}@autotech.test";

        // Registrar cuenta nueva para no afectar la cuenta demo global
        var regToken = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/Registro");
        await client.PostAsync("/Cuenta/Registro", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = regToken,
            ["NombreCompleto"] = "Usuario Lockout",
            ["Email"] = email,
            ["Password"] = "Taller#2026Seguro",
            ["ConfirmPassword"] = "Taller#2026Seguro"
        }));

        for (var i = 1; i <= 5; i++)
        {
            var resp = await LoginPostAsync(client, email, "ClaveIncorrecta#1");
            var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            if (i < 5)
            {
                Assert.Contains("Credenciales inválidas", html);
            }
            else
            {
                Assert.Contains("bloqueada temporalmente", html, StringComparison.OrdinalIgnoreCase);
            }
        }

        // Incluso con la contraseña correcta sigue bloqueada durante la ventana de bloqueo
        var respCorrectaBloqueada = await LoginPostAsync(client, email, "Taller#2026Seguro");
        var htmlBloqueada = WebUtility.HtmlDecode(await respCorrectaBloqueada.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, respCorrectaBloqueada.StatusCode);
        Assert.Contains("bloqueado temporalmente", htmlBloqueada, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Caso05Y06Y07_RecuperacionCorreo_TokenUnSoloUsoYReutilizacionRechazada()
    {
        using var client = CrearClienteHttps();
        var email = $"reset_{Guid.NewGuid():N}@autotech.test";

        var regToken = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/Registro");
        await client.PostAsync("/Cuenta/Registro", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = regToken,
            ["NombreCompleto"] = "Usuario Recuperación",
            ["Email"] = email,
            ["Password"] = "Inicial#2026Ok",
            ["ConfirmPassword"] = "Inicial#2026Ok"
        }));

        // Caso 5: Solicitud genera correo con enlace y token
        var forgotToken = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/OlvideContrasena");
        var forgotResp = await client.PostAsync("/Cuenta/OlvideContrasena", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = forgotToken,
            ["Email"] = email
        }));
        Assert.Equal(HttpStatusCode.Redirect, forgotResp.StatusCode);

        var correo = _factory.EmailFake.Enviados.LastOrDefault(c => c.CorreoDestino == email);
        Assert.NotNull(correo);
        Assert.Equal(30, correo!.MinutosVigencia);

        var uri = new Uri(correo.EnlaceRecuperacion);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
        var tokenUrl = query["token"].ToString();
        Assert.False(string.IsNullOrWhiteSpace(tokenUrl));

        // Caso 7a: Token inválido rechazado
        var csrfReset = await ExtraerAntiforgeryTokenAsync(client, uri.PathAndQuery);
        var invalidResp = await client.PostAsync("/Cuenta/RestablecerContrasena", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = csrfReset,
            ["Email"] = email,
            ["Token"] = "TOKEN-MANIPULADO-INVALIDO",
            ["NuevaContrasena"] = "Nueva#2026Segura",
            ["ConfirmarContrasena"] = "Nueva#2026Segura"
        }));
        var invalidHtml = WebUtility.HtmlDecode(await invalidResp.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, invalidResp.StatusCode);
        Assert.Contains("inválido", invalidHtml, StringComparison.OrdinalIgnoreCase);

        // Caso 6: Restablecer con token válido
        var validResp = await client.PostAsync("/Cuenta/RestablecerContrasena", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = csrfReset,
            ["Email"] = email,
            ["Token"] = tokenUrl,
            ["NuevaContrasena"] = "Nueva#2026Segura",
            ["ConfirmarContrasena"] = "Nueva#2026Segura"
        }));
        Assert.Equal(HttpStatusCode.Redirect, validResp.StatusCode);
        Assert.Contains("/Cuenta/RestablecerContrasenaConfirmacion", validResp.Headers.Location?.ToString());

        // Inicia sesión con la nueva contraseña
        var loginNuevo = await LoginPostAsync(client, email, "Nueva#2026Segura");
        Assert.Equal(HttpStatusCode.Redirect, loginNuevo.StatusCode);
        Assert.Contains("/Perfil", loginNuevo.Headers.Location?.ToString());

        // Caso 7b: Reutilizar el mismo token ya usado debe ser rechazado
        using var client2 = CrearClienteHttps();
        var csrfReuse = await ExtraerAntiforgeryTokenAsync(client2, uri.PathAndQuery);
        var reuseResp = await client2.PostAsync("/Cuenta/RestablecerContrasena", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = csrfReuse,
            ["Email"] = email,
            ["Token"] = tokenUrl,
            ["NuevaContrasena"] = "Otra#2026Segura",
            ["ConfirmarContrasena"] = "Otra#2026Segura"
        }));
        var reuseHtml = WebUtility.HtmlDecode(await reuseResp.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, reuseResp.StatusCode);
        Assert.Contains("inválido", reuseHtml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Caso08Y10_ClienteEnUrlAdminYAutoasignacionRol_RechazadosEnServidor()
    {
        using var client = CrearClienteHttps();

        // Caso 10a: Intentar enviar Rol=Administrador en el POST público de registro no otorga privilegios
        var emailTamper = $"tamper_{Guid.NewGuid():N}@autotech.test";
        var regToken = await ExtraerAntiforgeryTokenAsync(client, "/Cuenta/Registro");
        await client.PostAsync("/Cuenta/Registro", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = regToken,
            ["NombreCompleto"] = "Intento Escalada",
            ["Email"] = emailTamper,
            ["Password"] = "Taller#2026Seguro",
            ["ConfirmPassword"] = "Taller#2026Seguro",
            ["Rol"] = RolesSistema.Administrador
        }));

        await LoginPostAsync(client, emailTamper, "Taller#2026Seguro");

        // Caso 8: Cliente entra a URL administrativa -> Redirige a AccesoDenegado (403)
        var adminGet = await client.GetAsync("/Admin/Usuarios");
        Assert.Equal(HttpStatusCode.Redirect, adminGet.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", adminGet.Headers.Location?.ToString());

        var deniedPage = await client.GetAsync(adminGet.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, deniedPage.StatusCode);

        // Caso 10b: Cliente intenta invocar POST /Admin/CambiarRol directamente
        var csrfToken = await ExtraerAntiforgeryTokenAsync(client, "/Perfil");
        var postEscalate = await client.PostAsync("/Admin/CambiarRol", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = csrfToken,
            ["UsuarioId"] = "cualquiera",
            ["NuevoRol"] = RolesSistema.Administrador
        }));
        Assert.Equal(HttpStatusCode.Redirect, postEscalate.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", postEscalate.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Caso09_AdministradorCambiaEstadoYProtegeUltimoAdministrador()
    {
        using var adminClient = CrearClienteHttps();
        var loginAdmin = await LoginPostAsync(adminClient, "admin@autotech.test", "AutoTech#Admin2026");
        Assert.Equal(HttpStatusCode.Redirect, loginAdmin.StatusCode);

        // Crear usuario temporal para deshabilitar sin dañar cuenta cliente@autotech.test
        var emailTarget = $"target_{Guid.NewGuid():N}@autotech.test";
        using (var regClient = CrearClienteHttps())
        {
            var regToken = await ExtraerAntiforgeryTokenAsync(regClient, "/Cuenta/Registro");
            await regClient.PostAsync("/Cuenta/Registro", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = regToken,
                ["NombreCompleto"] = "Objetivo Admin",
                ["Email"] = emailTarget,
                ["Password"] = "Taller#2026Seguro",
                ["ConfirmPassword"] = "Taller#2026Seguro"
            }));
        }

        string targetId;
        string adminId;
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            targetId = (await userManager.FindByEmailAsync(emailTarget))!.Id;
            adminId = (await userManager.FindByEmailAsync("admin@autotech.test"))!.Id;
        }

        var adminCsrf = await ExtraerAntiforgeryTokenAsync(adminClient, "/Admin/Usuarios");

        // Deshabilitar usuario objetivo
        var disableResp = await adminClient.PostAsync("/Admin/CambiarEstado", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = adminCsrf,
            ["UsuarioId"] = targetId,
            ["Habilitar"] = "false"
        }));
        Assert.Equal(HttpStatusCode.Redirect, disableResp.StatusCode);

        // Usuario deshabilitado ya no puede iniciar sesión
        using var disabledClient = CrearClienteHttps();
        var disabledLogin = await LoginPostAsync(disabledClient, emailTarget, "Taller#2026Seguro");
        var disabledHtml = await disabledLogin.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, disabledLogin.StatusCode);
        Assert.Contains("deshabilitada", disabledHtml, StringComparison.OrdinalIgnoreCase);

        // Último Administrador activo no puede degradarse ni deshabilitarse
        var demoteLastAdmin = await adminClient.PostAsync("/Admin/CambiarRol", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = adminCsrf,
            ["UsuarioId"] = adminId,
            ["NuevoRol"] = RolesSistema.Cliente
        }));
        Assert.Equal(HttpStatusCode.Redirect, demoteLastAdmin.StatusCode);

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var userManager = verifyScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var adminUser = await userManager.FindByIdAsync(adminId);
            Assert.True(adminUser!.EstaHabilitado);
            Assert.True(await userManager.IsInRoleAsync(adminUser, RolesSistema.Administrador));
        }
    }

    [Fact]
    public async Task Caso11_CambioContrasenaConActualErronea_NoModificaClave()
    {
        using var client = CrearClienteHttps();
        await LoginPostAsync(client, "cliente@autotech.test", "AutoTech#Cliente2026");

        var csrf = await ExtraerAntiforgeryTokenAsync(client, "/Perfil");
        var changeResp = await client.PostAsync("/Perfil/CambiarContrasena", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = csrf,
            ["CambioContrasena.ContrasenaActual"] = "ClaveActualMala#1",
            ["CambioContrasena.NuevaContrasena"] = "NuevaClave#2026Ok",
            ["CambioContrasena.ConfirmarContrasena"] = "NuevaClave#2026Ok"
        }));

        var html = WebUtility.HtmlDecode(await changeResp.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, changeResp.StatusCode);
        Assert.Contains("contraseña actual ingresada es incorrecta", html, StringComparison.OrdinalIgnoreCase);

        // Verificar que la contraseña original sigue vigente
        using var freshClient = CrearClienteHttps();
        var verifyOriginal = await LoginPostAsync(freshClient, "cliente@autotech.test", "AutoTech#Cliente2026");
        Assert.Equal(HttpStatusCode.Redirect, verifyOriginal.StatusCode);
        Assert.Contains("/Perfil", verifyOriginal.Headers.Location?.ToString());
    }
}
