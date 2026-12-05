using System.Text.RegularExpressions;

namespace ArqApp.Negocio.Paquete;

/// Port literal de `ddl()` del prototipo: columnas "NOMBRE TIPO [PK] [NN] [FK → TABLA(COL)]", una por línea.
public static partial class Ddl
{
    public static string Tabla(string nombre, string columnas)
    {
        List<string> salida = [], pk = [];
        List<(string C, string T, string Tc)> fk = [];
        foreach (var l in columnas.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            var tk = Blancos().Split(l);
            var i = 1;
            var tipo = new List<string>();
            while (i < tk.Length && tk[i] is not ("PK" or "NN" or "FK")) tipo.Add(tk[i++]);
            var flags = string.Join(' ', tk.Skip(i));
            var esPk = PkFlag().IsMatch(flags);
            if (esPk) pk.Add(tk[0]);
            if (FkFlag().Match(flags) is { Success: true } fm) fk.Add((tk[0], fm.Groups[1].Value, fm.Groups[2].Success ? fm.Groups[2].Value : tk[0]));
            salida.Add($"  {tk[0],-18} {(tipo.Count > 0 ? string.Join(' ', tipo) : "VARCHAR2(100)")}{(esPk || NnFlag().IsMatch(flags) ? " NOT NULL" : "")}");
        }
        if (pk.Count > 0) salida.Add($"  CONSTRAINT PK_{nombre} PRIMARY KEY ({string.Join(", ", pk)})");
        salida.AddRange(fk.Select(f => $"  CONSTRAINT FK_{nombre}_{f.T} FOREIGN KEY ({f.C}) REFERENCES {f.T} ({f.Tc})"));
        return $"CREATE TABLE {nombre} (\n{string.Join(",\n", salida)}\n);";
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Blancos();
    [GeneratedRegex(@"\bPK\b")] private static partial Regex PkFlag();
    [GeneratedRegex(@"\bNN\b")] private static partial Regex NnFlag();
    [GeneratedRegex(@"FK\s*→\s*([\w$#]+)(?:\(([^)]*)\))?")] private static partial Regex FkFlag();
}
