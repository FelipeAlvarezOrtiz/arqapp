using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ArqApp.Negocio.Comun;

public static partial class Normalizar
{
    /// Clave para comparar nombres: trim, minúsculas y espacios colapsados; un endpoint lleva su método ("GET /ruta").
    public static string Nombre(string tipo, string nombre, JsonObject props)
    {
        var n = Espacios().Replace(nombre.Trim(), " ").ToLowerInvariant();
        if (tipo != "endpoint") return n;
        var m = props["method"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        return $"{(string.IsNullOrWhiteSpace(m) ? "GET" : m.Trim().ToUpperInvariant())} {n}";
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}
