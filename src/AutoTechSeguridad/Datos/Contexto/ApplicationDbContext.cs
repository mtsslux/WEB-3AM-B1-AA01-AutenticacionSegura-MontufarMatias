using AutoTechSeguridad.Datos.Entidades;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AutoTechSeguridad.Datos.Contexto;

/// <summary>
/// Contexto de Entity Framework Core e Identity para persistencia en SQL Server.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.NombreCompleto)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(u => u.FechaRegistroUtc)
                .IsRequired();

            entity.Property(u => u.EstaHabilitado)
                .IsRequired()
                .HasDefaultValue(true);

            // Garantiza correo único también a nivel de índice en SQL Server.
            entity.HasIndex(u => u.NormalizedEmail)
                .HasDatabaseName("UX_AspNetUsers_NormalizedEmail")
                .IsUnique()
                .HasFilter("[NormalizedEmail] IS NOT NULL");
        });
    }
}
