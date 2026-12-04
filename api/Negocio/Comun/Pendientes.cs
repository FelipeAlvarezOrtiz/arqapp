using ArqApp.Catalogo;
using ArqApp.Datos;

namespace ArqApp.Negocio.Comun;

public static class Pendientes
{
    /// Por componente no dado de baja, las claves obligatorias vacías; solo los que tienen alguna.
    public static Dictionary<Guid, string[]> Calcular(CatalogoTipos cat, IEnumerable<Componente> componentes) =>
        componentes.Where(c => c.EstadoCambio != EstadoCambio.Baja && cat.Existe(c.Tipo))
            .Select(c => (c.Id, Faltan: cat.Pendientes(c.Tipo, c.Nombre, c.Props)))
            .Where(x => x.Faltan.Count > 0)
            .ToDictionary(x => x.Id, x => x.Faltan.ToArray());
}
