# Conectar Claude Code por MCP

La app expone un servidor MCP en `/mcp` (Streamable HTTP, sin estado). Se autentica con un token personal; las operaciones quedan firmadas por tu usuario con `via = MCP`.

## 1. Crear el token

1. Levanta la API (`docker compose up -d` y `dotnet run --project api`) e inicia sesión en `/scalar` (`ana@andina.demo`, JP).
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

`catalogo_tipos`, `listar_proyectos`, `listar_componentes(deployId)`, `buscar_catalogo(texto, tipo?)`, `crear_proyecto`, `crear_diseno`, `cargar_lote(deployId, componentes, relaciones?, orden?)`, `listar_wiki` y `leer_wiki(slug)` (el Markdown vigente de la página de ayuda). Escribir exige ser JP o Dev miembro del proyecto, o Administrador y Arquitecto (ADR 0014); `crear_proyecto` deja como miembro a quien lo crea.

`orden` (`"columnas"` por defecto, o `"cebolla"`) fija cómo se acomoda el nivel raíz en la carga inicial. Columnas: web | gateway y externo | API | broker · job · mailing | cache | BD, con un máximo de 6 cajas por subcolumna. Cebolla: la web al centro y anillos hacia afuera en ese orden. Solo aplica si el diseño aún no tiene posiciones guardadas; lo calcula el editor la primera vez que alguien lo abre. Después se puede reordenar desde Ordenar → Por columnas o Cebolla (solo en el nivel raíz).

El catálogo incluye el tipo `cache` (Redis, Memcached), y `cargar-asis` lo usa para registrar el uso de caché.

## Límites conocidos

- `cargar_lote` solo opera sobre diseños abiertos, admite hasta 2000 elementos y rechaza props con claves como `password`, `secret`, `token` o `connectionString`.
- Es idempotente: repetir la carga no crea nada. Lo que existe en el diseño y no viene en el lote no se borra; se informa en `noIncluidos`.
- Las piezas de otro sistema se referencian por `piezaId`; fusionar un `externo` con la pieza real queda fuera del MVP.

## Prueba de punta a punta con AURORA (2026-12-05)

Carga del as-is real de AURORA con Claude Code, `cargar-asis` desde la carpeta de repos.

**Resuelto**
- Funcionó mejor de lo esperado: generó el proyecto completo (EmisionesPorIA) con ~70 mil tokens, todo documentado. Para una carga masiva el costo es razonable.
- **Layout de la carga inicial** (corregido el 2026-12-05): las cajas quedaban en una fila muy larga. Ahora se ordenan por capas, en columnas o en cebolla (ver Herramientas). Diseño: `docs/superpowers/specs/2026-12-05-orden-por-capas-design.md`.

**Por corregir**
- (nada pendiente por ahora)
