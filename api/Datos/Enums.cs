namespace ArqApp.Datos;

public enum OrigenProyecto { AsIs, Nuevo }

public enum EstadoDeploy { Borrador, EnRevision, Aprobado, EnImplementacion, Desplegado }

public enum EstadoCambio { Existente, Nuevo, Modificado, Baja }

public enum ViaOperacion { UI, MCP }

public enum TipoOperacion { Crear, Modificar, Eliminar }
