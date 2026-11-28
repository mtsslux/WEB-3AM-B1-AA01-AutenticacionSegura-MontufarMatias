using AutoTechSeguridad.Datos.Entidades;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AutoTechSeguridad.Datos.Seed;

/// <summary>
/// Inicializador controlado de roles y cuentas de demostración ficticias.
/// Nunca asigna privilegios de administrador en registros públicos.
/// </summary>
public static class DbInitializer
{
    public const string RolAdministrador = "Administrador";
    public const string RolCliente = "Cliente";

    public static async Task InicializarAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger logger)
    {
        string[] roles = [RolAdministrador, RolCliente];
        foreach (var rol in roles)
        {
            if (!await roleManager.RoleExistsAsync(rol))
            {
                await roleManager.CreateAsync(new IdentityRole(rol));
            }
        }

        var habilitarSeedDemo = configuration.GetValue<bool?>("SeedSettings:EnableDemoSeed")
                                ?? environment.IsDevelopment();

        if (!habilitarSeedDemo)
        {
            logger.LogInformation("Seed de cuentas de demostración omitido fuera de entorno de desarrollo.");
            return;
        }

        // Administrador inicial mediante configuración segura o credenciales ficticias de laboratorio.
        var adminEmail = configuration["SeedSettings:AdminEmail"] ?? "admin@autotech.test";
        var adminPassword = configuration["SeedSettings:AdminPassword"];
        var adminNombre = configuration["SeedSettings:AdminNombre"] ?? "Administrador AutoTech Central";

        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            if (!environment.IsDevelopment())
            {
                logger.LogWarning("SeedSettings:AdminPassword no configurado; se omite creación automática del administrador.");
                return;
            }

            adminPassword = "AutoTech#Admin2026";
        }

        await CrearUsuarioSiNoExisteAsync(
            userManager,
            email: adminEmail,
            nombreCompleto: adminNombre,
            password: adminPassword,
            rol: RolAdministrador,
            estaHabilitado: true,
            logger: logger);

        // Cuentas ficticias de prueba para Cliente activo y Cliente deshabilitado.
        await CrearUsuarioSiNoExisteAsync(
            userManager,
            email: "cliente@autotech.test",
            nombreCompleto: "Matías Montúfar (Cliente Prueba)",
            password: configuration["SeedSettings:DemoClientPassword"] ?? "AutoTech#Cliente2026",
            rol: RolCliente,
            estaHabilitado: true,
            logger: logger);

        await CrearUsuarioSiNoExisteAsync(
            userManager,
            email: "inactivo@autotech.test",
            nombreCompleto: "Cuenta Deshabilitada Prueba",
            password: configuration["SeedSettings:DemoDisabledPassword"] ?? "AutoTech#Inactivo2026",
            rol: RolCliente,
            estaHabilitado: false,
            logger: logger);
    }

    private static async Task CrearUsuarioSiNoExisteAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string nombreCompleto,
        string password,
        string rol,
        bool estaHabilitado,
        ILogger logger)
    {
        var existente = await userManager.FindByEmailAsync(email);
        if (existente is not null)
        {
            return;
        }

        var nuevoUsuario = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            NombreCompleto = nombreCompleto,
            EstaHabilitado = estaHabilitado,
            FechaRegistroUtc = DateTime.UtcNow
        };

        var resultado = await userManager.CreateAsync(nuevoUsuario, password);
        if (resultado.Succeeded)
        {
            await userManager.AddToRoleAsync(nuevoUsuario, rol);
            logger.LogInformation("Usuario inicial de prueba creado: {Email} con rol {Rol}.", email, rol);
        }
        else
        {
            var errores = string.Join("; ", resultado.Errors.Select(e => e.Description));
            logger.LogWarning("No se pudo crear el usuario inicial {Email}: {Errores}", email, errores);
        }
    }
}
