using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ArqApp.Datos;
using ArqApp.Negocio.Comun;
using Microsoft.OpenApi;

namespace ArqApp.Negocio.Paquete;

/// El contrato de una API del diseño, construido con Microsoft.OpenApi: válido por construcción.
public static partial class ContratoOpenApi
{
    private static readonly HashSet<string> ConCuerpo = ["POST", "PUT", "PATCH"];

    public static OpenApiDocument Api(Componente api, IReadOnlyList<Componente> hijos, IReadOnlyList<Relacion> rels)
    {
        var doc = new OpenApiDocument
        {
            Info = new OpenApiInfo { Title = api.Nombre, Version = "1.0.0", Description = api.Descripcion },
            Paths = [],
            Components = new OpenApiComponents { Schemas = new Dictionary<string, IOpenApiSchema>() },
        };
        if (Props.Texto(api.Props, "url") is { } url) doc.Servers = [new OpenApiServer { Url = url }];

        var dtos = hijos.Where(h => h.Tipo == "dto" && h.EstadoCambio != EstadoCambio.Baja).OrderBy(h => h.Nombre, StringComparer.Ordinal).ToList();
        var nombresDto = dtos.Select(d => d.Nombre).ToHashSet();
        foreach (var d in dtos) doc.Components.Schemas[d.Nombre] = Esquema(d, nombresDto, doc);
        var porId = dtos.ToDictionary(d => d.Id);
        // Un tag por controller: la IA agrupa los endpoints en el controller que corresponde.
        var ctrl = Controllers.PorEndpoint(hijos, rels);
        var tags = ctrl.Values.DistinctBy(c => c.Id).OrderBy(c => c.Nombre, StringComparer.Ordinal).ToList();
        if (tags.Count > 0) doc.Tags = tags.Select(c => new OpenApiTag { Name = c.Nombre, Description = c.Descripcion }).ToHashSet();

        var endpoints = hijos.Where(h => h.Tipo == "endpoint" && h.EstadoCambio != EstadoCambio.Baja)
            .Select(e => (E: e, Ruta: e.Nombre.StartsWith('/') ? e.Nombre.Trim() : "/" + e.Nombre.Trim(), Metodo: (Props.Texto(e.Props, "method") ?? "GET").ToUpperInvariant()))
            .OrderBy(x => x.Ruta, StringComparer.Ordinal).ThenBy(x => x.Metodo, StringComparer.Ordinal);
        foreach (var (e, ruta, metodo) in endpoints)
        {
            if (!doc.Paths.TryGetValue(ruta, out var item)) doc.Paths[ruta] = item = new OpenApiPathItem();
            var path = (OpenApiPathItem)item;
            path.Operations ??= [];
            var dto = rels.Where(r => r.OrigenId == e.Id && r.Tipo == "usa" && r.EstadoCambio != EstadoCambio.Baja)
                .Select(r => porId.GetValueOrDefault(r.DestinoId)).FirstOrDefault(d => d is not null);
            var op = new OpenApiOperation
            {
                Summary = $"{metodo} {ruta}",
                Description = Descripcion(e),
                Parameters = Parametro().Matches(ruta).Select(m => (IOpenApiParameter)new OpenApiParameter
                {
                    Name = m.Groups[1].Value, In = ParameterLocation.Path, Required = true, Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                }).ToList(),
                Responses = new OpenApiResponses { ["200"] = new OpenApiResponse { Description = "OK" } },
                Extensions = new Dictionary<string, IOpenApiExtension> { ["x-estado-cambio"] = new JsonNodeExtension(JsonValue.Create(e.EstadoCambio.ToString())) },
            };
            if (ctrl.TryGetValue(e.Id, out var c)) op.Tags = new HashSet<OpenApiTagReference> { new(c.Nombre, doc) };
            if (dto is not null)
            {
                var contenido = new Dictionary<string, IOpenApiMediaType> { ["application/json"] = new OpenApiMediaType { Schema = new OpenApiSchemaReference(dto.Nombre, doc) } };
                if (ConCuerpo.Contains(metodo)) op.RequestBody = new OpenApiRequestBody { Required = true, Content = contenido };
                else ((OpenApiResponse)op.Responses["200"]).Content = contenido;
            }
            path.Operations[new HttpMethod(metodo)] = op;
        }
        return doc;
    }

    public static string Yaml(OpenApiDocument doc)
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        doc.SerializeAsV3(new OpenApiYamlWriter(sw));
        return sw.ToString().Replace("\r\n", "\n") + "\n";
    }

    /// Descripción del endpoint más sus props (salvo el método y las credenciales), para que la IA no pierda nada.
    private static string? Descripcion(Componente e)
    {
        var extra = Props.Visibles(e.Props).Where(kv => kv.Clave != "method").Select(kv => $"{kv.Clave}: {kv.Valor}");
        var todo = new[] { e.Descripcion }.Concat(extra).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        return todo.Count > 0 ? string.Join("\n", todo) : null;
    }

    /// `props.atributos`, una por línea: "nombre tipo [?]"; "?" = opcional y nullable.
    private static OpenApiSchema Esquema(Componente dto, HashSet<string> dtos, OpenApiDocument doc)
    {
        var s = new OpenApiSchema { Type = JsonSchemaType.Object, Description = dto.Descripcion, Properties = new Dictionary<string, IOpenApiSchema>(), Required = new HashSet<string>() };
        foreach (var l in (Props.Texto(dto.Props, "atributos") ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            var tk = Blancos().Split(l);
            var opcional = tk.Contains("?") || tk[^1].EndsWith('?');
            var tipo = tk.Length > 1 ? tk[1].TrimEnd('?') : "string";
            var nombre = tk[0].TrimEnd('?');
            s.Properties[nombre] = Tipo(tipo, opcional, dtos, doc);
            if (!opcional) s.Required.Add(nombre);
        }
        return s;
    }

    private static IOpenApiSchema Tipo(string tipo, bool opcional, HashSet<string> dtos, OpenApiDocument doc)
    {
        var nulo = opcional ? JsonSchemaType.Null : 0;
        return tipo.ToLowerInvariant() switch
        {
            "string" => new OpenApiSchema { Type = JsonSchemaType.String | nulo },
            "int" => new OpenApiSchema { Type = JsonSchemaType.Integer | nulo, Format = "int32" },
            "long" => new OpenApiSchema { Type = JsonSchemaType.Integer | nulo, Format = "int64" },
            "decimal" => new OpenApiSchema { Type = JsonSchemaType.Number | nulo, Format = "double" },
            "bool" => new OpenApiSchema { Type = JsonSchemaType.Boolean | nulo },
            "date" => new OpenApiSchema { Type = JsonSchemaType.String | nulo, Format = "date" },
            "datetime" => new OpenApiSchema { Type = JsonSchemaType.String | nulo, Format = "date-time" },
            _ when dtos.Contains(tipo) => new OpenApiSchemaReference(tipo, doc),
            _ => new OpenApiSchema { Type = JsonSchemaType.String | nulo, Description = $"Tipo '{tipo}' sin DTO en el diseño: confirmar." },
        };
    }

    [GeneratedRegex(@"\{([^}/]+)\}")] private static partial Regex Parametro();
    [GeneratedRegex(@"\s+")] private static partial Regex Blancos();
}
