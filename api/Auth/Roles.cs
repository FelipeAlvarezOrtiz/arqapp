namespace ArqApp.Auth;

/// Roles corporativos (ADR 0014). JP y Dev editan solo los proyectos donde son miembros; QA solo lee.
public static class Roles
{
    public const string Administrador = "Administrador";
    /// Todo lo del Administrador menos administrar cuentas.
    public const string Arquitecto = "Arquitecto";
    /// Edita, aprueba y despliega en sus proyectos; suma o quita devs en ellos.
    public const string JP = "JP";
    /// Edita los diseños de sus proyectos y los envía a revisión; no aprueba.
    public const string Dev = "Dev";
    public const string QA = "QA";

    public static readonly string[] Todos = [Administrador, Arquitecto, JP, Dev, QA];
    /// Los que pueden ser miembros de un proyecto: a Administrador y Arquitecto no les hace falta, y QA no edita.
    public static readonly string[] Miembros = [JP, Dev];
}

public static class Politicas
{
    /// Puertas de los endpoints que modifican diseños: el rol. La pertenencia al proyecto la revisa `Acceso` en cada caso de uso.
    public const string Editar = "Editar";
    public const string Administrar = "Administrar";
    /// Baja y obsolescencia de proyectos (el borrado es solo del Administrador).
    public const string Gobernar = "Gobernar";
    public const string Mcp = "Mcp";
}
