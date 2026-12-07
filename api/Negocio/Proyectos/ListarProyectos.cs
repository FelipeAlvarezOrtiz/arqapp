using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.Disenos;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Proyectos;

public sealed record DeployVigente(Guid Id, string? Codigo, DateTimeOffset DesplegadoEn);
public sealed record DisenoResumen(Guid Id, string? Codigo, string Nombre, EstadoDeploy Estado, DateOnly Fecha, DateTimeOffset? DesplegadoEn);
public sealed record ProyectoResumen(Guid Id, string Nombre, OrigenProyecto Origen, DeployVigente? Vigente, IReadOnlyList<DisenoResumen> Abiertos, IReadOnlyList<DisenoResumen> Desplegados, DateTimeOffset ActualizadoEn, Baja? Baja,
    DateOnly? ObsolescenciaEl, IReadOnlyList<ProyectoRef> Dependencias, IReadOnlyList<MiembroResumen> Miembros);
public sealed record MiembroResumen(Guid Id, string Nombre, string Rol);
public sealed record Baja(DateTimeOffset En, string Por);

public sealed class ListarProyectos
{
    /// IncluirBajas solo lo pide el Administrador (lo decide el endpoint).
    public sealed record ListarProyectosQuery(bool IncluirBajas = false);

    public sealed class Handler(AppDbContext db)
    {
        private static DisenoResumen Resumen(Deploy d) => new(d.Id, d.Codigo, d.Nombre, d.Estado, d.Fecha, d.DesplegadoEn);

        public async Task<Result<IReadOnlyList<ProyectoResumen>>> Handle(ListarProyectosQuery q, CancellationToken ct)
        {
            var proyectos = await db.Proyectos.AsNoTracking().Where(p => q.IncluirBajas || p.DadoDeBajaEn == null).OrderBy(p => p.Nombre).ToListAsync(ct);
            var nombres = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Nombre, ct);
            // Dependencias de las que hay que avisar: proyectos dados de baja o con obsolescencia programada.
            var avisables = await db.Proyectos.AsNoTracking().Where(p => p.DadoDeBajaEn != null || p.ObsolescenciaEl != null)
                .Select(p => new ProyectoRef(p.Id, p.Nombre, p.DadoDeBajaEn, p.ObsolescenciaEl)).ToDictionaryAsync(x => x.Id, ct);
            var ids = avisables.Keys.ToList();
            var usos = await (from c in db.Componentes.AsNoTracking()
                              join pz in db.Piezas.AsNoTracking() on c.PiezaId equals pz.Id
                              where ids.Contains(pz.ProyectoDuenoId) && c.EstadoCambio != EstadoCambio.Baja
                              select new { c.DeployId, pz.ProyectoDuenoId }).Distinct().ToListAsync(ct);
            var miembros = (await (from m in db.Miembros.AsNoTracking().Where(m => m.QuitadoEn == null)
                                   join u in db.Users.AsNoTracking() on m.UsuarioId equals u.Id
                                   join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                   join rol in db.Roles.AsNoTracking() on ur.RoleId equals rol.Id
                                   orderby rol.Name descending, u.Nombre // JP antes que Dev
                                   select new { m.ProyectoId, M = new MiembroResumen(u.Id, u.Nombre, rol.Name!) }).ToListAsync(ct))
                .ToLookup(x => x.ProyectoId, x => x.M);
            var deploys = await db.Deploys.AsNoTracking().OrderBy(d => d.CreadoEn).ToListAsync(ct);
            var ultimaOp = await db.Operaciones.GroupBy(o => o.DeployId).Select(g => new { g.Key, Max = g.Max(o => o.CreadoEn) }).ToDictionaryAsync(x => x.Key, x => x.Max, ct);
            IReadOnlyList<ProyectoResumen> r = proyectos.Select(p =>
            {
                var propios = deploys.Where(d => d.ProyectoId == p.Id).ToList();
                var v = propios.Where(d => d.Estado == EstadoDeploy.Desplegado).MaxBy(d => d.DesplegadoEn);
                var vivos = propios.Where(d => d == v || d.Estado != EstadoDeploy.Desplegado).Select(d => d.Id).ToHashSet();
                return new ProyectoResumen(p.Id, p.Nombre, p.Origen,
                    v is null ? null : new DeployVigente(v.Id, v.Codigo, v.DesplegadoEn!.Value),
                    propios.Where(d => d.Estado != EstadoDeploy.Desplegado).Select(Resumen).ToList(),
                    propios.Where(d => d.Estado == EstadoDeploy.Desplegado).OrderByDescending(d => d.DesplegadoEn).Select(Resumen).ToList(),
                    propios.Select(d => ultimaOp.TryGetValue(d.Id, out var f) ? f : d.CreadoEn).Append(p.CreadoEn).Max(),
                    p.DadoDeBajaEn is { } en ? new Baja(en, p.DadoDeBajaPor is { } u && nombres.TryGetValue(u, out var n) ? n : "?") : null,
                    p.ObsolescenciaEl,
                    usos.Where(u => vivos.Contains(u.DeployId) && u.ProyectoDuenoId != p.Id).Select(u => avisables[u.ProyectoDuenoId]).Distinct().ToList(),
                    miembros[p.Id].ToList());
            }).ToList();
            return Result<IReadOnlyList<ProyectoResumen>>.Success(r);
        }
    }
}
