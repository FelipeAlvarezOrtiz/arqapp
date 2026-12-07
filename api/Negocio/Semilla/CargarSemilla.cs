using System.Text.Json.Nodes;
using ArqApp.Auth;
using ArqApp.Datos;
using ArqApp.Negocio.CatalogoGlobal;
using ArqApp.Negocio.Comun;
using ArqApp.Negocio.Disenos;
using ArqApp.Negocio.Edicion;
using ArqApp.Negocio.Proyectos;
using ArqApp.Operaciones;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Semilla;

/// Datos ficticios de "Aseguradora Andina" para la demo. Solo se usa en Development.
public sealed class CargarSemilla
{
    public const string Clave = "Demo-Andina1";

    private sealed class FalloSemilla(Result<Unit> r) : Exception(r.Error) { public Result<Unit> Resultado { get; } = r; }

    public sealed class Handler(
        AppDbContext db, UserManager<Usuario> usuarios, ContextoOperacion firma,
        CrearProyecto.Handler proyectos, CrearDiseno.Handler disenos, ActualizarDatosDiseno.Handler datos, CambiarEstado.Handler estados,
        CrearComponente.Handler componentes, EditarComponente.Handler editor, CrearRelacion.Handler relaciones, AgregarDesdeCatalogo.Handler catalogo, Miembros.Handler miembros)
    {
        public async Task<Result<Unit>> Handle(CancellationToken ct)
        {
            // Solo en una base vacía: con usuarios y sin proyectos (carga en limpio por MCP) no se siembra.
            if (await db.Proyectos.AnyAsync(ct) || await db.Users.AnyAsync(ct)) return Result<Unit>.Success(Unit.Value);
            try { await Cargar(ct); }
            catch (FalloSemilla f) { return f.Resultado; }
            return Result<Unit>.Success(Unit.Value);
        }

        private static T Ok<T>(Result<T> r) => r.IsSuccess ? r.Value! : throw new FalloSemilla(r.Como<Unit>());

        private async Task<Guid> Usuario(string correo, string nombre, string rol)
        {
            var u = new Usuario { Id = Guid.NewGuid(), UserName = correo, Email = correo, Nombre = nombre };
            var r = await usuarios.CreateAsync(u, Clave);
            if (r.Succeeded) r = await usuarios.AddToRoleAsync(u, rol);
            if (!r.Succeeded) throw new FalloSemilla(Result<Unit>.Failure(string.Join("; ", r.Errors.Select(e => e.Description))));
            return u.Id;
        }

        /// Firmado por quien esté firmando (el Administrador o el JP).
        private async Task Miembro(Guid proyecto, Guid usuario, CancellationToken ct) => Ok(await miembros.Agregar(proyecto, usuario, ct));

        private void Firmar(Guid usuario) { firma.UsuarioId = usuario; firma.NuevoGrupo(); }

        private async Task<Guid> Comp(Guid deploy, string tipo, string nombre, Guid? padre, JsonObject? props, CancellationToken ct) =>
            Ok(await componentes.Handle(deploy, new(tipo, nombre, padre, null, props), ct)).Id;

        private async Task Rel(Guid deploy, Guid origen, Guid destino, string? op, CancellationToken ct) =>
            Ok(await relaciones.Handle(deploy, new(origen, destino, null, null, op is null ? null : new JsonObject { ["op"] = op }), ct));

        private async Task Datos(Guid deploy, string codigo, string nombre, string objetivo, CancellationToken ct) =>
            Ok(await datos.Handle(deploy, new(codigo, nombre, objetivo, null), ct));

        private async Task Desplegar(Guid deploy, CancellationToken ct)
        {
            foreach (var e in new[] { EstadoDeploy.EnRevision, EstadoDeploy.Aprobado, EstadoDeploy.EnImplementacion, EstadoDeploy.Desplegado })
                Ok(await estados.Handle(deploy, new(e), ct));
        }

        private async Task Editar(Guid deploy, string nombre, JsonObject? props, EstadoCambio? estado, CancellationToken ct)
        {
            var c = await db.Componentes.AsNoTracking().SingleAsync(x => x.DeployId == deploy && x.Nombre == nombre, ct);
            Ok(await editor.Handle(c.Id, new(c.Version, null, null, props, null, estado), ct));
        }

        private static JsonObject P(params (string, string)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

        private async Task Cargar(CancellationToken ct)
        {
            var admin = await Usuario("admin@andina.demo", "Admin", Roles.Administrador);
            var ana = await Usuario("ana@andina.demo", "Ana", Roles.JP);
            var beto = await Usuario("beto@andina.demo", "Beto", Roles.Dev);
            await Usuario("rita@andina.demo", "Rita", Roles.QA);

            // Emisión: DEPLOY-0101 (as-is) desplegado.
            Firmar(admin);
            var emision = Ok(await proyectos.Handle(new("Emisión", "Emisión de pólizas de Aseguradora Andina", OrigenProyecto.AsIs), ct));
            await Miembro(emision.ProyectoId, ana, ct);
            Firmar(ana);
            var d1 = emision.DisenoId;
            await Datos(d1, "DEPLOY-0101", "As-is de Emisión", "Levantar lo que hoy está en producción", ct);
            var web = await Comp(d1, "web", "emision-web", null, P(("framework", "Angular"), ("repo", "https://git.andina.demo/emision/emision-web")), ct);
            var pagina = await Comp(d1, "pagina", "Emitir póliza", web, P(("ruta", "/emitir")), ct);
            var api = await Comp(d1, "api", "polizas-api", null, P(("framework", ".NET 10"), ("repo", "https://git.andina.demo/emision/polizas-api"), ("host", "srv-api-01")), ct);
            var get = await Comp(d1, "endpoint", "/polizas/{id}", api, P(("method", "GET")), ct);
            var post = await Comp(d1, "endpoint", "/polizas", api, P(("method", "POST")), ct);
            await Comp(d1, "endpoint", "/polizas/legacy", api, P(("method", "GET")), ct);
            var bd = await Comp(d1, "db", "emision-db", null, P(("motor", "Oracle"), ("host", "ora-01"), ("sid", "ORAEMI"), ("esquema", "EMISION")), ct);
            var poliza = await Comp(d1, "tabla", "POLIZA", bd, P(("columnas", "ID NUMBER\nNUMERO VARCHAR2(20)\nESTADO VARCHAR2(10)")), ct);
            await Comp(d1, "tabla", "POLIZA_HIST", bd, P(("columnas", "ID NUMBER\nPOLIZA_ID NUMBER\nFECHA DATE")), ct);
            var pck = await Comp(d1, "package", "PCK_POLIZAS", bd, null, ct);
            var fn = await Comp(d1, "function", "FN_OBTIENE", pck, P(("retorna", "SYS_REFCURSOR")), ct);
            var gw = await Comp(d1, "gateway", "gateway-andina", null, P(("producto", "Ocelot"), ("url", "https://api.andina.demo")), ct);
            await Comp(d1, "ruta", "/emision/*", gw, P(("publica", "/emision/{everything}")), ct);
            await Rel(d1, pagina, post, null, ct);
            await Rel(d1, get, fn, "EXEC", ct);
            await Rel(d1, post, poliza, "INSERT", ct);
            await Desplegar(d1, ct); // antes de que Siniestros la use: el catálogo solo sirve versiones vigentes

            // Siniestros: DEPLOY-0102 desplegado, con una pieza de Emisión traída del catálogo.
            Firmar(admin);
            var sin = Ok(await proyectos.Handle(new("Siniestros", "Gestión de siniestros de Aseguradora Andina", OrigenProyecto.AsIs), ct));
            // Ana es JP de los dos; Beto, Dev de Siniestros (lo suma Ana).
            await Miembro(sin.ProyectoId, ana, ct);
            Firmar(ana);
            Ok(await miembros.Agregar(sin.ProyectoId, beto, ct));
            Firmar(beto);
            var d2 = sin.DisenoId;
            await Datos(d2, "DEPLOY-0102", "As-is de Siniestros", "Levantar lo que hoy está en producción", ct);
            var sapi = await Comp(d2, "api", "siniestros-api", null, P(("framework", ".NET 10"), ("repo", "https://git.andina.demo/siniestros/siniestros-api"), ("host", "srv-api-02")), ct);
            var spost = await Comp(d2, "endpoint", "/siniestros", sapi, P(("method", "POST")), ct);
            var piezaGet = (await db.Componentes.AsNoTracking().SingleAsync(c => c.Id == get, ct)).PiezaId;
            var ext = Ok(await catalogo.Handle(d2, new(piezaGet), ct)).ComponenteId;
            await Rel(d2, spost, ext, null, ct);
            Firmar(ana); // desplegar es del JP
            await Desplegar(d2, ct);

            // Diseños abiertos en paralelo que tocan la misma pieza (brillo amarillo en ambos).
            Firmar(ana);
            var d3 = Ok(await disenos.Handle(emision.ProyectoId, new("Endosos de pólizas"), ct)).DisenoId;
            await Datos(d3, "DEPLOY-0103", "Endosos de pólizas", "Devolver el estado del endoso y retirar el endpoint legacy", ct);
            await Editar(d3, "/polizas/{id}", P(("method", "GET"), ("campos", "id, numero, estado, endoso")), null, ct);
            await Editar(d3, "/polizas/legacy", null, EstadoCambio.Baja, ct);
            await Editar(d3, "POLIZA_HIST", P(("columnas", "ID NUMBER\nPOLIZA_ID NUMBER\nFECHA DATE\nENDOSO VARCHAR2(20)")), null, ct);

            Firmar(beto);
            var d4 = Ok(await disenos.Handle(sin.ProyectoId, new("Alertas de siniestros"), ct)).DisenoId;
            await Datos(d4, "DEPLOY-0104", "Alertas de siniestros", "Consultar la vigencia de la póliza al denunciar", ct);
            await Editar(d4, "/polizas/{id}", P(("method", "GET"), ("campos", "id, numero, vigencia")), null, ct);
        }
    }
}
