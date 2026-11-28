using AutoTechSeguridad.Datos.Contexto;
using AutoTechSeguridad.Datos.Entidades;
using AutoTechSeguridad.Datos.Repositorios;
using AutoTechSeguridad.Datos.Seed;
using AutoTechSeguridad.Infraestructura.Correo;
using AutoTechSeguridad.Negocio.Configuracion;
using AutoTechSeguridad.Negocio.Interfaces;
using AutoTechSeguridad.Negocio.Servicios;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Configuración tipada (los secretos reales llegan vía User Secrets o Variables de entorno)
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));
builder.Services.Configure<SecurityPolicySettings>(builder.Configuration.GetSection(SecurityPolicySettings.SectionName));

var policyConfig = builder.Configuration
    .GetSection(SecurityPolicySettings.SectionName)
    .Get<SecurityPolicySettings>() ?? new SecurityPolicySettings();

// 2. Capa de Datos: SQL Server + EF Core + ASP.NET Core Identity
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'DefaultConnection'.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Política razonable de contraseñas (ASP.NET Core Identity PasswordHasher PBKDF2)
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredUniqueChars = 1;

        // Correo único obligatorio
        options.User.RequireUniqueEmail = true;

        // Bloqueo temporal por intentos fallidos
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = policyConfig.MaxFailedAccessAttempts;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(policyConfig.LockoutMinutes);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// Vigencia explícita de tokens de recuperación (Olvidé mi contraseña)
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
    options.TokenLifespan = TimeSpan.FromMinutes(policyConfig.ResetTokenLifespanMinutes);
});

// Validación frecuente del SecurityStamp para aplicar cambios de rol o deshabilitación en vivo
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromSeconds(5);
});

// 3. Seguridad transversal: Cookies seguras (HttpOnly, Secure, SameSite) y rutas protegidas
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "AutoTech.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;

    options.LoginPath = "/Cuenta/Login";
    options.LogoutPath = "/Cuenta/Logout";
    options.AccessDeniedPath = "/Cuenta/AccesoDenegado";

    options.ExpireTimeSpan = TimeSpan.FromDays(policyConfig.RememberMeDays);
    options.SlidingExpiration = true;
});

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "AutoTech.AntiForgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

// 4. Inyección de dependencias por capas (Datos -> Negocio -> Infraestructura -> Presentación)
builder.Services.AddScoped<IUsuarioRepositorio, UsuarioRepositorio>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<IEmailService, GmailSmtpEmailService>();

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

var app = builder.Build();

// 5. Inicialización de BD y Seed controlado
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    var db = services.GetRequiredService<ApplicationDbContext>();

    if (db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true)
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }

    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    await DbInitializer.InicializarAsync(userManager, roleManager, app.Configuration, app.Environment, logger);
}

// 6. Pipeline HTTP con cabeceras de seguridad
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    // Evita filtrar tokens de recuperación en query string mediante cabeceras Referer
    context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
    await next();
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

public partial class Program { }
