using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArqApp.Catalogo;

public record CampoCatalogo(string Clave, string Etiqueta, string Control, string[] Opciones, bool Obligatorio);

public record TipoCatalogo(string Etiqueta, string Plural, string Color, string? CampoClave, string? Forma, CampoCatalogo[] Campos, string[] Hijos);

public record ArchivoCatalogo(string[] Raiz, Dictionary<string, TipoCatalogo> Tipos, Dictionary<string, CampoCatalogo[]> CamposPorMotor);

/// Catálogo de tipos (catalog/tipos.json): fuente única de tipos, campos y obligatorios.
public sealed class CatalogoTipos
{
    private readonly ArchivoCatalogo _a;

    public string Json { get; }

    private CatalogoTipos(string json)
    {
        Json = json;
        _a = JsonSerializer.Deserialize<ArchivoCatalogo>(json, JsonSerializerOptions.Web)
             ?? throw new InvalidOperationException("catalog/tipos.json vacío.");
    }

    public static CatalogoTipos Cargar(string ruta) => new(File.ReadAllText(ruta));

    public IEnumerable<string> Tipos => _a.Tipos.Keys;

    public bool Existe(string tipo) => _a.Tipos.ContainsKey(tipo);

    public string Etiqueta(string tipo) => _a.Tipos.TryGetValue(tipo, out var t) ? t.Etiqueta : tipo;

    public bool EsContenedor(string tipo) => _a.Tipos.TryGetValue(tipo, out var t) && t.Hijos.Length > 0;

    /// null = lienzo de arquitectura.
    public IReadOnlyList<string> HijosPermitidos(string? tipoPadre) =>
        tipoPadre is null ? _a.Raiz : _a.Tipos.TryGetValue(tipoPadre, out var t) ? t.Hijos : [];

    /// Campos del tipo; en una BD se suman los del motor elegido.
    public IReadOnlyList<CampoCatalogo> Campos(string tipo, JsonObject props)
    {
        var campos = _a.Tipos[tipo].Campos.AsEnumerable();
        if (tipo == "db" && props["motor"] is JsonValue v && v.TryGetValue<string>(out var motor) && _a.CamposPorMotor.TryGetValue(motor, out var extra))
            campos = campos.Concat(extra);
        return campos.ToList();
    }

    /// Claves obligatorias sin valor (más "nombre" si está en blanco): alimenta Pendientes y la regla → Aprobado.
    public IReadOnlyList<string> Pendientes(string tipo, string nombre, JsonObject props)
    {
        var faltan = new List<string>();
        if (string.IsNullOrWhiteSpace(nombre)) faltan.Add("nombre");
        faltan.AddRange(Campos(tipo, props)
            .Where(c => c.Obligatorio && string.IsNullOrWhiteSpace(props[c.Clave]?.ToString()))
            .Select(c => c.Clave));
        return faltan;
    }
}
