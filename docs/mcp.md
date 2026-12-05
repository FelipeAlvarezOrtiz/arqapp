# Conectar Claude Code por MCP

La app expone un servidor MCP en `/mcp` (Streamable HTTP, sin estado). Se autentica con un token personal; las operaciones quedan firmadas por tu usuario con `via = MCP`.

## 1. Crear el token

1. Levanta la API (`docker compose up -d` y `dotnet run --project api`) e inicia sesión en `/scalar` (`ana@andina.demo`, Editor).
2. `POST /api/tokens-mcp` con `{"nombre": "mi equipo", "dias": 90}` (envía el header `X-ArqApp: 1`). La respuesta trae `token` (`arq_...`). **Se muestra una sola vez**: en la base solo queda su hash SHA-256.
3. `GET /api/tokens-mcp` lista los tuyos; `DELETE /api/tokens-mcp/{id}` revoca. Un token vencido o revocado recibe 401.

## 2. Registrar el servidor

```bash
claude mcp add --transport http sistemax https://localhost:7192/mcp --header "Authorization: Bearer <token>"
```

Ajusta el puerto al que muestre `dotnet run`. Para quitarlo: `claude mcp remove sistemax`.

El servidor es MCP estándar (HTTP + Bearer), así que GitHub Copilot también sirve. El diálogo de Perfil → Crear token muestra la configuración ya armada para los tres clientes:

- **GitHub Copilot CLI** (`copilot`): en `~/.copilot/mcp-config.json`, `{"mcpServers": {"arqapp": {"type": "http", "url": "<origen>/mcp", "headers": {"Authorization": "Bearer <token>"}, "tools": ["*"]}}}`. Revísalo con `/mcp` dentro de la sesión.
- **Copilot en VS Code** (modo agente): en `.vscode/mcp.json`, `{"servers": {"arqapp": {"type": "http", "url": "<origen>/mcp", "headers": {"Authorization": "Bearer <token>"}}}}`. El prompt `cargar-asis` aparece como `/mcp.arqapp.cargar-asis` en el chat.

Con certificado de desarrollo, usa el origen `http://localhost:4200` (el proxy de `npm start` reenvía `/mcp`): los clientes basados en Node pueden rechazar el certificado autofirmado de `https://localhost:7192`.

## 3. Cargar un as-is

En una sesión de Claude Code abierta en `samples/andina/`:

> usa el prompt cargar-asis para cargar el proyecto Andina Demo

La IA lee los repos, consulta `catalogo_tipos` y `buscar_catalogo`, crea el proyecto y envía un solo `cargar_lote`. Revisa el resultado en `GET /api/deploys/{id}`.

## Herramientas

`catalogo_tipos`, `listar_proyectos`, `listar_componentes(deployId)`, `buscar_catalogo(texto, tipo?)`, `crear_proyecto`, `crear_diseno` y `cargar_lote`. Escribir exige rol Administrador o Editor.

## Límites conocidos

- `cargar_lote` solo opera sobre diseños abiertos, admite hasta 2000 elementos y rechaza props con claves como `password`, `secret`, `token` o `connectionString`.
- Es idempotente: repetir la carga no crea nada. Lo que existe en el diseño y no viene en el lote no se borra; se informa en `noIncluidos`.
- Las piezas de otro sistema se referencian por `piezaId`; fusionar un `externo` con la pieza real queda fuera del MVP.
- Pendiente: la verificación de punta a punta con Claude Code no se ha corrido; anota aquí lo que la IA no resuelva.
