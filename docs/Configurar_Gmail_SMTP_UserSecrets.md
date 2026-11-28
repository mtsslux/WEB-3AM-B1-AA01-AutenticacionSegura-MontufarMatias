# Configuración Segura de Correo Real (Gmail SMTP + User Secrets)

**Importante:** La guía de la actividad prohíbe simular correos o publicar contraseñas/claves SMTP en GitHub o en `appsettings.json`. Este proyecto utiliza **MailKit** contra `smtp.gmail.com:587` (STARTTLS) leyendo las credenciales exclusivamente desde **User Secrets** (en desarrollo local) o **variables de entorno** (en producción).

---

## Paso 1: Generar una Contraseña de Aplicación en Gmail

Google no permite usar la contraseña normal de tu cuenta en aplicaciones SMTP externas. Debes generar una **Contraseña de Aplicación** de 16 caracteres:

1. Ingresa a [myaccount.google.com/security](https://myaccount.google.com/security).
2. Verifica que tengas activa la **Verificación en 2 pasos (2FA)**.
3. En el buscador superior de tu Cuenta de Google, escribe **Contraseñas de aplicaciones** (*App passwords*).
4. Crea una nueva clave con el nombre `AutoTechPro-AA01`.
5. Copia la contraseña de 16 caracteres generada (por ejemplo `abcd efgh ijkl mnop` — se ingresa sin espacios o tal como la entrega Google).

---

## Paso 2: Guardar las credenciales en User Secrets (fuera del repositorio)

Ejecuta estos comandos desde la raíz del repositorio (`WEB-3AM-B1-AA01-AutenticacionSegura-MontufarMatias`):

```powershell
dotnet user-secrets set "EmailSettings:SenderEmail" "tu-correo@gmail.com" --project src/AutoTechSeguridad
dotnet user-secrets set "EmailSettings:Username" "tu-correo@gmail.com" --project src/AutoTechSeguridad
dotnet user-secrets set "EmailSettings:Password" "tu_app_password_16_caracteres" --project src/AutoTechSeguridad
```

Para verificar que se guardaron en el perfil local (`%APPDATA%\Microsoft\UserSecrets\...`) y **no dentro del proyecto**:

```powershell
dotnet user-secrets list --project src/AutoTechSeguridad
```

---

## Paso 3: Probar recuperación de cuenta con buzón real (Caso de Prueba 5)

1. Inicia la aplicación (`dotnet run --project src/AutoTechSeguridad --launch-profile https`).
2. Registra una cuenta nueva en `/Cuenta/Registro` utilizando un **correo electrónico real tuyo** (por ejemplo el mismo correo o un correo secundario real al que tengas acceso).
3. Ve a `/Cuenta/OlvideContrasena`, escribe ese correo real y pulsa **Enviar enlace de recuperación**.
4. Revisa tu bandeja de entrada real (o Spam): recibirás el correo HTML de **AutoTech Pro | Seguridad** con el enlace de un solo uso válido por **30 minutos**.
5. Haz clic en el enlace, establece la nueva contraseña y verifica que al intentar reutilizar el mismo enlace por segunda vez el sistema rechaza la operación (Caso 7).

---

## Paso 4: Configuración en Despliegue Público (Variables de Entorno)

En servidores o contenedores (Azure App Service, Linux/Docker, IIS), **User Secrets no se despliega**. Se configuran variables de entorno con doble guion bajo (`__`):

```bash
EmailSettings__SmtpHost=smtp.gmail.com
EmailSettings__SmtpPort=587
EmailSettings__UseStartTls=true
EmailSettings__SenderEmail=notificaciones@tudominio.com
EmailSettings__Username=notificaciones@tudominio.com
EmailSettings__Password=SECRETO_EN_VAULT_O_ENV
EmailSettings__PublicBaseUrl=https://autotech.tudominio.com
```
