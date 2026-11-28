# Guía de Verificación: 14 Casos Mínimos de Prueba y Sustentación Oral

**Asignatura:** Programación Web I (3AM) | **Actividad:** AA01 - Módulo Integral de Autenticación y Seguridad  
**Estudiante:** Matías Montúfar Ninahualpa | **Caso:** AutoTech Pro (Mantenimiento Automotriz)

---

## 1. Cuentas Ficticias Iniciales (Seeding Controlado)

Al arrancar la aplicación en entorno `Development`, `DbInitializer` crea automáticamente los roles `Administrador` y `Cliente`, además de las siguientes **cuentas ficticias de laboratorio**:

| Rol | Correo Electrónico | Contraseña de Prueba | Estado Inicial |
| :--- | :--- | :--- | :--- |
| **Administrador** | `admin@autotech.test` | `AutoTech#Admin2026` | Habilitada |
| **Cliente** | `cliente@autotech.test` | `AutoTech#Cliente2026` | Habilitada |
| **Cliente** | `inactivo@autotech.test` | `AutoTech#Inactivo2026` | **Deshabilitada** |

> *Nota:* Para probar el **Caso 5 (Recuperación con correo real)**, registra en `/Cuenta/Registro` una cuenta con un correo electrónico real tuyo (o usa un buzón real disponible), tras configurar Gmail SMTP en `User Secrets`.

---

## 2. Matriz Ejecutable de los 14 Casos Mínimos de Prueba

| N.° | Caso de Prueba | Pasos para Demostrar en Navegador | Resultado Verificable |
| :---: | :--- | :--- | :--- |
| **1** | Registrar Cliente válido | Ir a `/Cuenta/Registro`, llenar Nombre, Correo nuevo único y contraseña fuerte (`Taller#2026Ok`) + Confirmación. | Usuario insertado en `AspNetUsers` (SQL Server), hash PBKDF2 (`AQAAAA...`) y rol `Cliente` en `AspNetUserRoles`. |
| **2** | Correo duplicado o contraseña inválida | Intentar registrar nuevamente `cliente@autotech.test` o ingresar clave corta (`1234`). | Formulario rechazado en servidor con resumen accesible de errores y mensajes por campo. |
| **3** | Login válido y logout | Iniciar sesión con `cliente@autotech.test`, visitar `/Perfil`, pulsar **Cerrar Sesión** (POST con Antiforgery) e intentar volver a `/Perfil`. | Al cerrar sesión se destruye `AutoTech.Auth`; navegar a `/Perfil` redirige a `/Cuenta/Login`. |
| **4** | Contraseña incorrecta repetida | Ingresar contraseña errónea 5 veces seguidas sobre una cuenta de prueba (ej. la registrada en Caso 1). | Primeros 4 intentos muestran mensaje genérico (`Credenciales inválidas`); el 5.º activa bloqueo temporal de 5 minutos en `LockoutEnd`. |
| **5** | Solicitar recuperación por correo real | Configurar `User Secrets` de Gmail SMTP. Ir a `/Cuenta/OlvideContrasena` con cuenta de correo real. | Llega un correo real HTML vía `MailKit` con botón y token con vigencia de 30 minutos. |
| **6** | Restablecer con token válido | Abrir el enlace recibido en el buzón real, escribir nueva contraseña y enviar. | Muestra confirmación e inicia sesión correctamente con la nueva contraseña. |
| **7** | Token inválido, vencido o reutilizado | Recargar o volver a abrir el mismo enlace del Caso 6, o alterar el parámetro `?token=...` en la URL. | El servidor rechaza el restablecimiento (`SecurityStamp` rotado tras el primer uso). |
| **8** | Cliente entra a URL administrativa | Autenticado como `Cliente`, escribir manualmente `/Admin/Usuarios` en la barra del navegador. | Servidor responde con redirección a `/Cuenta/AccesoDenegado` (HTTP `403 Forbidden`). |
| **9** | Administrador cambia rol o estado | Entrar como `admin@autotech.test` -> `/Admin/Usuarios`. Cambiar rol de usuario o deshabilitarlo. | Se aplica en SQL Server y rota `SecurityStamp`; el usuario afectado pierde privilegios o sesión al instante. Además, intentar deshabilitar/degradar al último admin activo es rechazado. |
| **10** | Cliente intenta asignarse Administrador | Inspeccionar/alterar formulario POST de `/Cuenta/Registro` añadiendo `Rol=Administrador`, o enviar POST a `/Admin/CambiarRol` siendo `Cliente`. | Registro ignora campos no autorizados (siempre asigna `Cliente`); `/Admin/CambiarRol` responde `403 Acceso Denegado`. |
| **11** | Cambio con contraseña actual errónea | En `/Perfil`, ingresar una contraseña actual incorrecta en el formulario de cambio de clave. | Operación rechazada (`La contraseña actual ingresada es incorrecta`); la clave original no cambia. |
| **12** | Actualizar página y abrir otra pestaña | Iniciar sesión, pulsar `F5` y abrir `/Perfil` en una nueva pestaña del mismo perfil de navegador. | La cookie `AutoTech.Auth` se comparte en el mismo perfil y mantiene la sesión activa. |
| **13** | Abrir ventana de incógnito | Copiar la URL `/Perfil` y abrirla en una ventana de **Incógnito / InPrivate**. | No hereda cookies del perfil normal; el servidor redirige inmediatamente a `/Cuenta/Login`. |
| **14** | Probar «Recordarme» y cerrar sesión | Probar login SIN marcar «Recordarme» (DevTools -> Cookies -> `Expires: Session`) vs CON «Recordarme» (`Expires` +7 días). Luego pulsar **Cerrar Sesión**. | Cookie de sesión carece de `Expires`; cookie persistente conserva fecha +7 días; Logout elimina la cookie e impide volver a entrar. |

---

## 3. Preguntas Clave de Sustentación Técnica

1. **¿Por qué MVC no reemplaza a la arquitectura de tres capas?**  
   MVC es un patrón de **Presentación** (Controladores, ViewModels y Vistas Razor). En nuestro proyecto, los controladores (`CuentaController`, `PerfilController`, `AdminController`) son delgados: no inyectan `ApplicationDbContext` ni `UserManager` directamente, sino interfaces de **Negocio** (`IAuthService`, `IUsuarioService`). La lógica y reglas (unicidad, bloqueo, resguardo del último administrador, invalidación de sesiones) residen en `Negocio/`, y la persistencia en `Datos/`.
2. **¿Cómo se almacenan las contraseñas en SQL Server?**  
   Mediante `PasswordHasher<ApplicationUser>` de ASP.NET Core Identity (formato `IdentityV3`: **PBKDF2** con **HMAC-SHA512/SHA256**, sal aleatoria de 128 bits por usuario e iteraciones configuradas — nunca texto plano, cifrado reversible ni SHA-256 directo sin sal ni estiramiento).
3. **¿Cuál es la diferencia entre cookie de sesión y cookie persistente («Recordarme»)?**  
   Cuando `IsPersistent = false`, la cabecera `Set-Cookie` **no incluye atributo `Expires` ni `Max-Age`**, por lo que el navegador la mantiene en memoria volátil y la descarta al cerrar el proceso del navegador (sujeta además a la configuración de restauración de sesiones del navegador y una expiración interna del ticket de 30 minutos). Cuando `IsPersistent = true`, `Set-Cookie` sí incluye `Expires` a 7 días y el navegador la almacena en disco hasta esa fecha o hasta que el usuario haga Logout.
4. **¿Qué diferencia existe entre desarrollo local (`localhost`) y despliegue público?**  
   En desarrollo local, los enlaces de recuperación apuntan a `https://localhost:7121` (solo accesibles en el equipo local donde corre Kestrel), la BD apunta a `.\SQLEXPRESS` y los secretos viven en `dotnet user-secrets`. En despliegue público, la URL base debe ser un dominio público HTTPS (`EmailSettings:PublicBaseUrl`), los certificados deben ser emitidos por una CA válida (como Let's Encrypt), `CookieSecurePolicy.Always` exige HTTPS real y los secretos se inyectan mediante variables de entorno o gestores de secretos en la nube.
