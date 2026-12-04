using ArqApp.Datos;

namespace ArqApp.Operaciones;

/// Quién firma las mutaciones de esta request. Scoped: cada request es un grupo de operaciones.
public sealed class ContextoOperacion
{
    public Guid? UsuarioId { get; set; }
    public ViaOperacion Via { get; set; } = ViaOperacion.UI;
    public Guid GrupoId { get; private set; } = Guid.NewGuid();

    /// Mientras se deshace o rehace no se registran operaciones nuevas.
    public bool Suspendido { get; set; }

    public void NuevoGrupo() => GrupoId = Guid.NewGuid();
}
