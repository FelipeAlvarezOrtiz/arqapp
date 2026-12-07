using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.EntityFrameworkCore;

namespace ArqApp.Negocio.Disenos;

public sealed class ActualizarDatosDiseno
{
    public sealed record ActualizarDatosDisenoCommand(string? Codigo, string? Nombre, string? Objetivo, DateOnly? Fecha);

    public sealed class Handler(AppDbContext db, Acceso acceso)
    {
        public async Task<Result<Unit>> Handle(Guid deployId, ActualizarDatosDisenoCommand c, CancellationToken ct)
        {
            var g = await acceso.DisenoEditableAsync(deployId, ct);
            if (!g.IsSuccess) return g.Como<Unit>();
            var d = g.Value!;

            var codigo = c.Codigo?.Trim();
            if (!string.IsNullOrEmpty(codigo) && await db.Deploys.AnyAsync(x => x.Codigo == codigo && x.Id != deployId, ct))
                return Result<Unit>.Conflict($"El código {codigo} ya existe.");
            if (c.Nombre is not null && string.IsNullOrWhiteSpace(c.Nombre)) return Result<Unit>.Failure("El diseño necesita un nombre.");

            if (c.Codigo is not null) d.Codigo = string.IsNullOrEmpty(codigo) ? null : codigo;
            if (c.Nombre is not null) d.Nombre = c.Nombre.Trim();
            if (c.Objetivo is not null) d.Objetivo = c.Objetivo;
            if (c.Fecha is { } f) d.Fecha = f;
            await db.SaveChangesAsync(ct);
            return Result<Unit>.Success(Unit.Value);
        }
    }
}
