using System.Text.Json.Nodes;
using ArqApp.Datos;

namespace ArqApp.Negocio.Disenos;

/// Con la baja y la obsolescencia del proyecto, para avisar a quien usa sus piezas.
public sealed record ProyectoRef(Guid Id, string Nombre, DateTimeOffset? DadoDeBajaEn = null, DateOnly? ObsolescenciaEl = null);

public sealed record DeployDto(Guid Id, Guid ProyectoId, string? Codigo, string Nombre, string? Objetivo, EstadoDeploy Estado, DateOnly Fecha,
    DateTimeOffset? DesplegadoEn, uint Version);

public sealed record ComponenteDto(Guid Id, Guid PiezaId, Guid? BaseId, Guid? ParentId, string Tipo, string Nombre, string? Descripcion,
    EstadoCambio EstadoCambio, JsonObject Props, Guid? AsignadoA, int Orden, uint Version, ProyectoRef ProyectoDueno);

public sealed record RelacionDto(Guid Id, Guid OrigenId, Guid DestinoId, string Tipo, int? Orden, JsonObject Props, EstadoCambio EstadoCambio, uint Version);

public sealed record VistaDto(Guid Id, Guid? ComponenteId, JsonObject Layout, uint Version);

public sealed record DisenoDetalle(DeployDto Deploy, IReadOnlyList<ComponenteDto> Componentes, IReadOnlyList<RelacionDto> Relaciones,
    IReadOnlyList<VistaDto> Vistas, bool Desactualizado, IReadOnlyDictionary<Guid, string[]> Pendientes, bool AsIsPorConfirmar, PermisosDiseno Permisos);

/// Lo que el usuario de la sesión puede hacer en este diseño (ADR 0014): Editar = editar, enviar a revisión y confirmar el as-is;
/// Dirigir = además aprobar, desplegar y reabrir.
public sealed record PermisosDiseno(bool Editar, bool Dirigir);
