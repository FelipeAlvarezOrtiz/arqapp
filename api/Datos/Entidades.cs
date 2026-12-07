using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;

namespace ArqApp.Datos;

public class Usuario : IdentityUser<Guid>
{
    public string Nombre { get; set; } = "";
}

/// Un sistema (AURORA, Siniestros…).
public class Proyecto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public OrigenProyecto Origen { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public Guid CreadoPor { get; set; }
    /// Baja lógica: el proyecto deja de verse salvo para el Administrador.
    public DateTimeOffset? DadoDeBajaEn { get; set; }
    public Guid? DadoDeBajaPor { get; set; }
    /// Obsolescencia programada: solo avisa a quienes dependen del proyecto; la baja sigue siendo manual.
    public DateOnly? ObsolescenciaEl { get; set; }
}

/// Pertenencia de un JP o Dev a un proyecto (ADR 0014): decide qué diseños puede editar.
/// Nunca se borra: quitar marca quién y cuándo, y volver a sumar crea una fila nueva. Vigente = sin QuitadoEn.
public class MiembroProyecto
{
    public Guid Id { get; set; }
    public Guid ProyectoId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public Guid CreadoPor { get; set; }
    public DateTimeOffset? QuitadoEn { get; set; }
    public Guid? QuitadoPor { get; set; }
}

/// Identidad global y estable de una pieza; su contenido vive en sus versiones (Componente).
public class Pieza
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = "";
    public Guid ProyectoDuenoId { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
}

/// El diseño de un sprint; al llegar a PROD es la foto del DEPLOY.
public class Deploy
{
    public Guid Id { get; set; }
    public Guid ProyectoId { get; set; }
    public string? Codigo { get; set; }
    public string Nombre { get; set; } = "";
    public string? Objetivo { get; set; }
    public EstadoDeploy Estado { get; set; }
    public DateOnly Fecha { get; set; }
    public DateTimeOffset? DesplegadoEn { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public Guid CreadoPor { get; set; }
    [Timestamp] public uint Version { get; set; }
}

/// Una versión de una pieza dentro de un DEPLOY.
public class Componente
{
    public Guid Id { get; set; }
    public Guid DeployId { get; set; }
    public Guid PiezaId { get; set; }
    public Guid? BaseId { get; set; }
    public Guid? ParentId { get; set; }
    public string Tipo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public EstadoCambio EstadoCambio { get; set; }
    public JsonObject Props { get; set; } = [];
    public Guid? AsignadoA { get; set; }
    public int Orden { get; set; }
    public Guid CreadoPor { get; set; }
    public Guid ModificadoPor { get; set; }
    public DateTimeOffset ModificadoEn { get; set; }
    [Timestamp] public uint Version { get; set; }
}

public class Relacion
{
    public Guid Id { get; set; }
    public Guid DeployId { get; set; }
    public Guid OrigenId { get; set; }
    public Guid DestinoId { get; set; }
    public string Tipo { get; set; } = "";
    public int? Orden { get; set; }
    public JsonObject Props { get; set; } = [];
    public EstadoCambio EstadoCambio { get; set; }
    public Guid CreadoPor { get; set; }
    public Guid ModificadoPor { get; set; }
    public DateTimeOffset ModificadoEn { get; set; }
    [Timestamp] public uint Version { get; set; }
}

public class Vista
{
    public Guid Id { get; set; }
    public Guid DeployId { get; set; }
    public Guid? ComponenteId { get; set; }
    public JsonObject Layout { get; set; } = [];
    [Timestamp] public uint Version { get; set; }
}

public class Operacion
{
    public Guid Id { get; set; }
    public long Secuencia { get; set; }
    public Guid DeployId { get; set; }
    public Guid UsuarioId { get; set; }
    public Guid GrupoId { get; set; }
    public ViaOperacion Via { get; set; }
    public TipoOperacion Tipo { get; set; }
    public string Entidad { get; set; } = "";
    public Guid EntidadId { get; set; }
    public JsonObject? Antes { get; set; }
    public JsonObject? Despues { get; set; }
    public bool Deshecha { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
}

public class TokenMcp
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    public string Nombre { get; set; } = "";
    public string Hash { get; set; } = "";
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset? ExpiraEn { get; set; }
    public DateTimeOffset? RevocadoEn { get; set; }
}

/// Página de la wiki (ayuda). El contenido vive en sus versiones; Vigente es el número de la última.
public class PaginaWiki
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Titulo { get; set; } = "";
    public int Orden { get; set; }
    public int Vigente { get; set; }
}

/// Cada guardado agrega una versión (Markdown) firmada por su autor; nunca se borra. La semilla firma con null.
public class PaginaWikiVersion
{
    public Guid Id { get; set; }
    public Guid PaginaId { get; set; }
    public int Numero { get; set; }
    public string Contenido { get; set; } = "";
    public Guid? CreadoPor { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
}
