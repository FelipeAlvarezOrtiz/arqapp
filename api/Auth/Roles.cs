namespace ArqApp.Auth;

public static class Roles
{
    public const string Administrador = "Administrador";
    /// Todo lo del Administrador menos administrar cuentas.
    public const string Arquitecto = "Arquitecto";
    public const string Editor = "Editor";
    public const string Revisor = "Revisor";
    public const string Lector = "Lector";

    public static readonly string[] Todos = [Administrador, Arquitecto, Editor, Revisor, Lector];
}

public static class Politicas
{
    public const string Editar = "Editar";
    public const string Administrar = "Administrar";
    /// Baja y obsolescencia de proyectos (el borrado es solo del Administrador).
    public const string Gobernar = "Gobernar";
    public const string Mcp = "Mcp";
}
