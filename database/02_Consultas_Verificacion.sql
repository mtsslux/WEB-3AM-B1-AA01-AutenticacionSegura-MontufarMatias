-- ============================================================================
-- AutoTech Pro | Consultas de Verificación en SQL Server (AA01)
-- Ejecutar sobre la base de datos AutoTechAuthDB en .\SQLEXPRESS
-- ============================================================================

USE AutoTechAuthDB;
GO

-- 1. Verificar roles creados en el sistema
SELECT Id, Name, NormalizedName
FROM AspNetRoles
ORDER BY Name;

-- 2. Verificar usuarios, hashes PBKDF2 (nunca texto plano), estado y bloqueo
SELECT
    u.Id,
    u.NombreCompleto,
    u.Email,
    r.Name AS RolAsignado,
    u.EstaHabilitado,
    u.AccessFailedCount AS IntentosFallidos,
    u.LockoutEnd AS BloqueadoHastaUtc,
    LEFT(u.PasswordHash, 24) + '...' AS PrefijoHashPBKDF2,
    u.FechaRegistroUtc
FROM AspNetUsers u
LEFT JOIN AspNetUserRoles ur ON u.Id = ur.UserId
LEFT JOIN AspNetRoles r ON ur.RoleId = r.Id
ORDER BY r.Name, u.Email;

-- 3. Verificar historial de migraciones aplicadas por EF Core
SELECT MigrationId, ProductVersion
FROM __EFMigrationsHistory;
GO
