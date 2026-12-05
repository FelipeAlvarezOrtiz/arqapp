namespace ArqApp.Negocio.Comun;

public static class TipoRelacion
{
    private static readonly HashSet<string> Dbo = ["tabla", "vista", "procedure", "function", "package", "dbjob", "secuencia", "trigger"];

    /// Port literal de `kindFor` del prototipo.
    public static string Inferir(string a, string b)
    {
        if (a is "cola" or "exchange" or "broker" && b is not ("cola" or "exchange")) return "consume";
        if (Dbo.Contains(a) && Dbo.Contains(b)) return a == "tabla" && b == "tabla" ? "fk" : "usa";
        if (Dbo.Contains(b) || b is "db" or "cache") return "datos";
        if (b is "broker" or "cola" or "exchange") return "publica";
        if (b is "mailing" or "plantilla") return "correo";
        if (b is "endpoint" or "api" or "gateway" or "externo" or "ruta") return "rest";
        return "usa";
    }
}
