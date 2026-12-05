namespace ArqApp.Auth;

public static class Roles
{
    public const string Administrador = "Administrador";
    public const string Editor = "Editor";
    public const string Revisor = "Revisor";
    public const string Lector = "Lector";

    public static readonly string[] Todos = [Administrador, Editor, Revisor, Lector];
}

public static class Politicas
{
    public const string Editar = "Editar";
    public const string Administrar = "Administrar";
    public const string Mcp = "Mcp";
}
