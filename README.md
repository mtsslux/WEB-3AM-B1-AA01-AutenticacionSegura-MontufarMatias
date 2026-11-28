# INSTITUTO SUPERIOR TECNOLÓGICO CORDILLERA
## Carrera de Desarrollo de Software · Programación Web I (3AM)

# AA01 - Módulo Integral de Autenticación y Seguridad (`AutoTech Pro`)

- **Estudiante:** Matías Montúfar Ninahualpa
- **Paralelo:** 3AM (Tercero A Matutino)
- **Actividad:** B1 - AA01 (Actividad Autónoma 1)
- **Caso de Estudio:** Mantenimiento Automotriz (*AutoTech Pro* — evolución independiente del login demostrativo de AD01)
- **Repositorio:** `WEB-3AM-B1-AA01-AutenticacionSegura-MontufarMatias`

---

## 1. Objetivo y Alcance

Este repositorio implementa un módulo real de identidad, autenticación, recuperación de cuenta por correo electrónico real y control de acceso basado en roles (**RBAC**) en **ASP.NET Core MVC (.NET 10)** con persistencia en **SQL Server**, aplicando una **arquitectura lógica de tres capas**.

De acuerdo con los lineamientos de AA01, el proyecto se centra exclusivamente en el módulo de seguridad e identidad (no replica la página institucional ni el CRUD automotriz de AD01).

---

## 2. Arquitectura de Tres Capas

```text
WEB-3AM-B1-AA01-AutenticacionSegura-MontufarMatias/
├── database/
│   ├── 01_Esquema_AutoTechAuthDB.sql       # Script SQL idempotente (creación de BD, tablas Identity y roles)
│   └── 02_Consultas_Verificacion.sql       # Consultas de inspección para SQL Server
├── docs/
│   ├── Configurar_Gmail_SMTP_UserSecrets.md
│   ├── Guia_Pruebas_14_Casos_Y_Sustentacion.md
│   └── Uso_IA_Prompts_Fuentes_AA01_MontufarMatias.pdf
├── src/AutoTechSeguridad/
│   ├── Datos/                              # CAPA DE DATOS (EF Core, SQL Server, Identity, Repositorio, Seed)
│   │   ├── Contexto/ApplicationDbContext.cs
│   │   ├── Entidades/ApplicationUser.cs
│   │   ├── Migrations/
│   │   ├── Repositorios/
│   │   └── Seed/DbInitializer.cs
│   ├── Negocio/                            # CAPA DE NEGOCIO (Servicios, Reglas, DTOs, Interfaces, Políticas)
│   │   ├── Configuracion/
│   │   ├── DTOs/
│   │   ├── Interfaces/
│   │   └── Servicios/
│   ├── Infraestructura/                    # INFRAESTRUCTURA DE CORREO (SMTP Real vía MailKit)
│   │   └── Correo/GmailSmtpEmailService.cs
│   ├── Controllers/                        # CAPA DE PRESENTACIÓN (Controladores MVC delgados)
│   ├── ViewModels/                         # Modelos de vistas con validaciones DataAnnotations
│   ├── Views/                              # Vistas Razor accesibles (WCAG 2.2 AA)
│   └── Program.cs                          # Composición DI, Identity, Cookies, Antiforgery y cabeceras HTTP
└── tests/AutoTechSeguridad.Tests/          # Pruebas integrales xUnit (WebApplicationFactory)
```

- **Principio clave:** Los controladores (`CuentaController`, `PerfilController`, `AdminController`) **no** contienen consultas EF Core ni lógica de negocio; únicamente coordinan la petición HTTP, validan el modelo/Antiforgery y delegan en `IAuthService` e `IUsuarioService`.

---

## 3. Controles de Seguridad Implementados

- **Gestión de contraseñas (`PasswordHasher<ApplicationUser>`):** PBKDF2 (`IdentityV3`) con sal criptográfica única por usuario e iteraciones configuradas por ASP.NET Core Identity. No se almacenan contraseñas en texto plano ni hashes débiles.
- **Política de contraseñas y unicidad:** Mínimo 8 caracteres, mayúscula, minúscula, número y carácter especial; correo único validado en negocio y reforzado por índice único en SQL Server (`UX_AspNetUsers_NormalizedEmail`).
- **Bloqueo temporal (`Lockout`):** Tras **5 intentos fallidos**, la cuenta se bloquea automáticamente por **5 minutos**, devolviendo mensajes genéricos ante credenciales erróneas para prevenir enumeración de cuentas.
- **Cookies seguras (`AutoTech.Auth`):** Configuradas con `HttpOnly = true`, `SecurePolicy = CookieSecurePolicy.Always`, `SameSite = SameSiteMode.Lax`.
- **Protección CSRF y cabeceras:** Validación global `[AutoValidateAntiforgeryToken]`, cookie `AutoTech.AntiForgery` (`HttpOnly`, `Secure`, `SameSite = Strict`), más `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` y `Referrer-Policy: no-referrer` (para proteger tokens de recuperación en la URL).
- **Control de acceso en servidor:** `[Authorize]` para área personal (`/Perfil`) y `[Authorize(Roles = "Administrador")]` para administración (`/Admin/Usuarios`), con página formal HTTP 403 (`/Cuenta/AccesoDenegado`).
- **Protección de privilegios:** El registro público asigna siempre `Cliente` e ignora campos manipulados; el administrador no puede deshabilitarse a sí mismo ni degradar/deshabilitar al último `Administrador` activo. La rotación de `SecurityStamp` (validación cada 5 segundos) revoca de inmediato sesiones deshabilitadas o degradadas.

---

## 4. Cookie de Sesión vs. Cookie Persistente («Recordarme»)

- **Sin marcar «Recordarme» (`IsPersistent = false`):** La cabecera `Set-Cookie` **no** incluye atributo `Expires` ni `Max-Age`. El navegador la trata como **cookie de sesión**: sobrevive al refrescar la página y al abrir nuevas pestañas del mismo perfil, queda aislada frente a ventanas de incógnito y se descarta al cerrar completamente el navegador (sujeto a la opción *«Continuar donde lo dejaste»* del navegador) o tras 30 minutos de expiración interna del ticket.
- **Marcando «Recordarme» (`IsPersistent = true`):** `Set-Cookie` incluye fecha explícita `Expires` (+7 días), guardándose en el perfil del navegador hasta su vencimiento o hasta que el usuario ejecute `POST /Cuenta/Logout`, acción que invalida la cookie de autenticación.

---

## 5. Desarrollo Local (`localhost`) vs. Despliegue Público

| Aspecto | Desarrollo Local (`localhost`) | Despliegue Público (Producción) |
| :--- | :--- | :--- |
| **Enlaces de recuperación** | Usan `https://localhost:7121` (solo funcionan en el equipo local donde corre la app). | Requieren dominio público HTTPS configurado en `EmailSettings:PublicBaseUrl`. |
| **Certificados TLS** | Certificado de desarrollo (`dotnet dev-certs https`). | Certificado emitido por Autoridad Certificadora (ej. Let's Encrypt / Azure). |
| **Secretos SMTP y BD** | Guardados localmente con `dotnet user-secrets` fuera de Git. | Inyectados vía variables de entorno o Azure Key Vault / Secret Manager. |
| **Base de datos** | Instancia local `.\SQLEXPRESS` (`Trusted_Connection=True`). | Servidor SQL dedicado / Azure SQL con usuario de mínimos privilegios y TLS. |

---

## 6. Instrucciones de Ejecución

### Requisitos previos
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- SQL Server Express (`.\SQLEXPRESS`) o LocalDB (ajustando `ConnectionStrings:DefaultConnection` en `User Secrets` si usas otra instancia)
- Cuenta Gmail con **Verificación en 2 pasos** y **Contraseña de Aplicación** (para envío real SMTP)

### Paso 1: Preparar la base de datos
Opción A (automática mediante migraciones EF Core):
```powershell
dotnet tool restore
dotnet ef database update --project src/AutoTechSeguridad
```
Opción B (manual en SSMS / `sqlcmd`):
Ejecutar [database/01_Esquema_AutoTechAuthDB.sql](database/01_Esquema_AutoTechAuthDB.sql).

### Paso 2: Configurar credenciales SMTP reales en User Secrets (sin exponer secretos)
```powershell
dotnet user-secrets set "EmailSettings:SenderEmail" "tu-correo@gmail.com" --project src/AutoTechSeguridad
dotnet user-secrets set "EmailSettings:Username" "tu-correo@gmail.com" --project src/AutoTechSeguridad
dotnet user-secrets set "EmailSettings:Password" "tu_app_password_16_caracteres" --project src/AutoTechSeguridad
```
Consulta los detalles completos en [docs/Configurar_Gmail_SMTP_UserSecrets.md](docs/Configurar_Gmail_SMTP_UserSecrets.md).

### Paso 3: Ejecutar la aplicación y las pruebas
```powershell
# Ejecutar aplicación web en HTTPS (requerido para CookieSecurePolicy.Always)
dotnet run --project src/AutoTechSeguridad --launch-profile https

# Ejecutar batería de pruebas integrales automatizadas (xUnit)
dotnet test
```

---

## 7. Cuentas Ficticias Iniciales de Prueba (Entorno Desarrollo)

> Estas credenciales son **ficticias** y únicamente se cargan en `Development` mediante `DbInitializer`:

| Rol | Correo Electrónico | Contraseña de Prueba | Estado |
| :--- | :--- | :--- | :--- |
| **Administrador** | `admin@autotech.test` | `AutoTech#Admin2026` | Habilitada |
| **Cliente** | `cliente@autotech.test` | `AutoTech#Cliente2026` | Habilitada |
| **Cliente** | `inactivo@autotech.test` | `AutoTech#Inactivo2026` | Deshabilitada |

---

## 8. Casos Mínimos de Prueba (14/14)

La guía paso a paso para demostrar cada uno de los 14 casos en vivo y en SQL Server se encuentra en [docs/Guia_Pruebas_14_Casos_Y_Sustentacion.md](docs/Guia_Pruebas_14_Casos_Y_Sustentacion.md).
