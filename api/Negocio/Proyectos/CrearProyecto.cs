using ArqApp.Datos;
using ArqApp.Auth;
using ArqApp.Negocio.Comun;
using ArqApp.Operaciones;

namespace ArqApp.Negocio.Proyectos;

public sealed class CrearProyecto
{
    public sealed record CrearProyectoCommand(string Nombre, string? Descripcion, OrigenProyecto Origen);
    public sealed record CrearProyectoResponse(Guid ProyectoId, Guid DisenoId);

    public sealed class Handler(AppDbContext db, Acceso acceso, ContextoOperacion firma, TimeProvider reloj)
    {
        public async Task<Result<CrearProyectoResponse>> Handle(CrearProyectoCommand c, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(c.Nombre)) return Result<CrearProyectoResponse>.Failure("El proyecto necesita un nombre.");
            var p = new Proyecto { Id = Guid.NewGuid(), Nombre = c.Nombre.Trim(), Descripcion = c.Descripcion, Origen = c.Origen, CreadoEn = reloj.GetUtcNow() };
            var d = new Deploy
            {
                Id = Guid.NewGuid(), ProyectoId = p.Id, Estado = EstadoDeploy.Borrador, CreadoEn = reloj.GetUtcNow(),
                Nombre = c.Origen == OrigenProyecto.AsIs ? "As-is" : "Diseño inicial", Fecha = Calendario.Hoy(reloj),
            };
            db.Add(p);
            db.Add(d);
            // Quien lo crea queda como miembro, para seguir editándolo (un Dev que carga el as-is por MCP, por ejemplo).
            if (firma.UsuarioId is Guid u && await acceso.RolAsync(ct) is Roles.JP or Roles.Dev)
                db.Add(new MiembroProyecto { Id = Guid.NewGuid(), ProyectoId = p.Id, UsuarioId = u, CreadoEn = reloj.GetUtcNow() });
            await db.SaveChangesAsync(ct);
            return Result<CrearProyectoResponse>.Success(new(p.Id, d.Id));
        }
    }
}
