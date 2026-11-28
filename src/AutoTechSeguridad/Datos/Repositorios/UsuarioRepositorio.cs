using AutoTechSeguridad.Datos.Contexto;
using AutoTechSeguridad.Datos.Entidades;
using Microsoft.EntityFrameworkCore;

namespace AutoTechSeguridad.Datos.Repositorios;

/// <summary>
/// Implementación EF Core del repositorio de usuarios para consultas administrativas.
/// </summary>
public class UsuarioRepositorio : IUsuarioRepositorio
{
    private readonly ApplicationDbContext _context;

    public UsuarioRepositorio(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<UsuarioConRolRegistro>> ListarUsuariosConRolAsync(
        string? busqueda,
        string? rolFiltro,
        bool? habilitadoFiltro,
        CancellationToken cancellationToken = default)
    {
        var query =
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId into userRolesGroup
            from ur in userRolesGroup.DefaultIfEmpty()
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id into rolesGroup
            from r in rolesGroup.DefaultIfEmpty()
            select new
            {
                Usuario = u,
                Rol = r != null && r.Name != null ? r.Name : "Cliente"
            };

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim();
            query = query.Where(x =>
                x.Usuario.NombreCompleto.Contains(termino) ||
                (x.Usuario.Email != null && x.Usuario.Email.Contains(termino)));
        }

        if (!string.IsNullOrWhiteSpace(rolFiltro))
        {
            var rolNormalizado = rolFiltro.Trim();
            query = query.Where(x => x.Rol == rolNormalizado);
        }

        if (habilitadoFiltro.HasValue)
        {
            query = query.Where(x => x.Usuario.EstaHabilitado == habilitadoFiltro.Value);
        }

        var resultados = await query
            .OrderByDescending(x => x.Rol == "Administrador")
            .ThenBy(x => x.Usuario.NombreCompleto)
            .ToListAsync(cancellationToken);

        return resultados
            .Select(x => new UsuarioConRolRegistro(x.Usuario, x.Rol))
            .ToList();
    }

    public async Task<int> ContarAdministradoresActivosAsync(
        string? excluirUsuarioId = null,
        CancellationToken cancellationToken = default)
    {
        var query =
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where r.Name == "Administrador" && u.EstaHabilitado
            select u.Id;

        if (!string.IsNullOrWhiteSpace(excluirUsuarioId))
        {
            query = query.Where(id => id != excluirUsuarioId);
        }

        return await query.Distinct().CountAsync(cancellationToken);
    }
}
