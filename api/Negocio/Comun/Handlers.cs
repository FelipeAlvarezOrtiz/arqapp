namespace ArqApp.Negocio.Comun;

public static class Handlers
{
    /// Registra como scoped cada clase anidada `Handler` del ensamblado.
    public static IServiceCollection AddHandlers(this IServiceCollection s)
    {
        foreach (var t in typeof(Handlers).Assembly.GetTypes())
            if (t is { Name: "Handler", IsNested: true, IsAbstract: false }) s.AddScoped(t);
        return s;
    }
}
