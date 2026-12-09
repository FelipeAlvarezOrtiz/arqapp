# Aseguradora Andina (ficticia)

Mini-repos sin lógica real para probar la carga de un as-is por MCP (`cargar-asis`). Todo es inventado: no hay código ni datos de ninguna organización real.

- `gateway-andina/`: Ocelot con dos rutas.
- `polizas-api/`: API de pólizas (2 endpoints con DTO de entrada y salida, un DTO interno que la receta no debe cargar, un servicio y `DbContext` hacia Oracle).
- `emision-db/`: DDL de `POLIZA` y spec de `PCK_POLIZAS`.

Abre Claude Code en esta carpeta y sigue `docs/mcp.md`.
