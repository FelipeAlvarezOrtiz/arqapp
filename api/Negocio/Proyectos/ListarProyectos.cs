using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

public sealed record DeployVigente(Guid Id, string? Codigo, DateTimeOffset DesplegadoEn);
public sealed record DisenoAbierto(Guid Id, string? Codigo, string Nombre, EstadoDeploy Estado);
public sealed record ProyectoResumen(Guid Id, string Nombre, OrigenProyecto Origen, DeployVigente? Vigente, IReadOnlyList<DisenoAbierto> Abiertos);

public sealed class ListarProyectos
{
    public sealed record ListarProyectosQuery;

    public sealed class Handler(AppDbContext db)
    {
        public async Task<Result<IReadOnlyList<ProyectoResumen>>> Handle(ListarProyectosQuery _, CancellationToken ct)
        {
            var proyectos = await db.Proyectos.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync(ct);
            var deploys = await db.Deploys.AsNoTracking().OrderBy(d => d.CreadoEn).ToListAsync(ct);
            IReadOnlyList<ProyectoResumen> r = proyectos.Select(p =>
            {
                var propios = deploys.Where(d => d.ProyectoId == p.Id).ToList();
                var v = propios.Where(d => d.Estado == EstadoDeploy.Desplegado).MaxBy(d => d.DesplegadoEn);
                return new ProyectoResumen(p.Id, p.Nombre, p.Origen,
                    v is null ? null : new DeployVigente(v.Id, v.Codigo, v.DesplegadoEn!.Value),
                    propios.Where(d => d.Estado != EstadoDeploy.Desplegado).Select(d => new DisenoAbierto(d.Id, d.Codigo, d.Nombre, d.Estado)).ToList());
            }).ToList();
            return Result<IReadOnlyList<ProyectoResumen>>.Success(r);
        }
    }
}
