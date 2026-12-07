using ArqApp.Negocio.Comun;
using ArqApp.Operaciones;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Disenos;

public sealed class DeshacerCambio
{
    public sealed class Handler(Deshacer deshacer, ContextoOperacion ctx, Acceso acceso)
    {
        public async Task<Result<ResultadoDeshacer>> Handle(Guid deployId, CancellationToken ct)
        {
            if (ctx.UsuarioId is not Guid u) return Result<ResultadoDeshacer>.Failure("No hay una sesión activa.");
            if (await acceso.NoEditaDisenoAsync<ResultadoDeshacer>(deployId, ct) is { } no) return no;
            ResultadoDeshacer r;
            try { r = await deshacer.DeshacerAsync(deployId, u); }
            catch (DbUpdateConcurrencyException) { r = new(EstadoResultado.NadaQueHacer, "Ya se había aplicado."); } // doble clic
            return r.Estado == EstadoResultado.Rechazado ? Result<ResultadoDeshacer>.Conflict(r.Descripcion!, r) : Result<ResultadoDeshacer>.Success(r);
        }
    }
}
