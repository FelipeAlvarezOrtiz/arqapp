using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Impacto;

public sealed class ObtenerHistoria
{
    public sealed record PasoHistoria(Guid DeployId, string? Codigo, string Nombre, string Proyecto, EstadoDeploy EstadoDeploy,
        DateOnly Fecha, DateTimeOffset? DesplegadoEn, EstadoCambio EstadoCambio);

    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<IReadOnlyList<PasoHistoria>>> Handle(Guid piezaId, CancellationToken ct)
        {
            var filas = await (from c in db.Componentes.AsNoTracking()
                               join d in db.Deploys on c.DeployId equals d.Id
                               join p in db.Proyectos on d.ProyectoId equals p.Id
                               where c.PiezaId == piezaId
                               select new PasoHistoria(d.Id, d.Codigo, d.Nombre, p.Nombre, d.Estado, d.Fecha, d.DesplegadoEn, c.EstadoCambio)).ToListAsync(ct);
            if (filas.Count == 0) return Result<IReadOnlyList<PasoHistoria>>.NotFound("La pieza no existe.");
            var res = filas.OrderBy(p => p.DesplegadoEn is null).ThenBy(p => p.DesplegadoEn).ThenBy(p => p.Fecha).ToList();
            return Result<IReadOnlyList<PasoHistoria>>.Success(res);
        }
    }
}
