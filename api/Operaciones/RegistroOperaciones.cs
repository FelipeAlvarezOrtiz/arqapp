using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ArqApp.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ArqApp.Operaciones;

/// Convierte entidades en fotos JSON (antes/después) y las vuelve a aplicar.
public static class RegistroOperaciones
{
    public static readonly IReadOnlyDictionary<Type, string> Auditadas = new Dictionary<Type, string>
    {
        [typeof(Componente)] = "componente",
        [typeof(Relacion)] = "relacion",
        [typeof(Vista)] = "vista",
        [typeof(Deploy)] = "deploy",
    };

    public static readonly IReadOnlyDictionary<string, Type> Tipos = Auditadas.ToDictionary(kv => kv.Value, kv => kv.Key);

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // xmin lo maneja PostgreSQL; nunca se restaura.
    private static IEnumerable<Microsoft.EntityFrameworkCore.Metadata.IProperty> Propiedades(EntityEntry e) =>
        e.Metadata.GetProperties().Where(p => p.Name != "Version");

    public static JsonObject Foto(EntityEntry e, bool originales)
    {
        var o = new JsonObject();
        foreach (var p in Propiedades(e))
            o[JsonNamingPolicy.CamelCase.ConvertName(p.Name)] = JsonSerializer.SerializeToNode(originales ? e.OriginalValues[p] : e.CurrentValues[p], p.ClrType, Opciones);
        return o;
    }

    public static void Aplicar(EntityEntry e, JsonObject foto, bool incluirClave)
    {
        foreach (var p in Propiedades(e).Where(p => incluirClave || !p.IsKey()))
            if (foto.TryGetPropertyValue(JsonNamingPolicy.CamelCase.ConvertName(p.Name), out var v))
                e.Property(p.Name).CurrentValue = v.Deserialize(p.ClrType, Opciones);
    }

    public static Guid DeployDe(EntityEntry e) => e.Entity is Deploy d ? d.Id : (Guid)e.Property("DeployId").CurrentValue!;

    public static void SiExiste(EntityEntry e, string propiedad, object valor)
    {
        if (e.Metadata.FindProperty(propiedad) is not null) e.Property(propiedad).CurrentValue = valor;
    }
}
