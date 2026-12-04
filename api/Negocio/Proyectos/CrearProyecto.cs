using ArqApp.Datos;
using ArqApp.Negocio.Comun;

namespace ArqApp.Negocio.Proyectos;

public sealed class CrearProyecto
{
    public sealed record CrearProyectoCommand(string Nombre, string? Descripcion, OrigenProyecto Origen);
    public sealed record CrearProyectoResponse(Guid ProyectoId, Guid DisenoId);

    public sealed class Handler(AppDbContext db, TimeProvider reloj)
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
            await db.SaveChangesAsync(ct);
            return Result<CrearProyectoResponse>.Success(new(p.Id, d.Id));
        }
    }
}
