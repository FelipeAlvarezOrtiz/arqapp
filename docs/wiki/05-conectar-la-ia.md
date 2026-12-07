# Conectar la IA por MCP

La app tiene un servidor MCP en `/mcp`. Con él, la IA de cada dev (Claude Code o GitHub Copilot) lee el catálogo, carga un as-is y consulta esta wiki. Lo que la IA cambia queda firmado con tu usuario y la vía MCP.

## 1. Crear el token

En **Perfil → Tokens MCP**, crea un token. **Se muestra una sola vez**: cópialo en ese momento. El diálogo muestra la configuración ya armada para Claude Code, Copilot CLI y Copilot en VS Code. Un token vencido o revocado deja de funcionar.

## 2. Registrar el servidor

En Claude Code:

```bash
claude mcp add --transport http arqapp <origen>/mcp --header "Authorization: Bearer <token>"
```

## 3. Cargar un as-is

En una sesión abierta en la carpeta de los repos del sistema:

> usa el prompt cargar-asis para cargar el proyecto <nombre>

La IA lee los repos, consulta el catálogo para no duplicar piezas y envía una sola carga. El resultado queda como diseño en **Borrador** para que una persona lo revise. El código no sale de tu equipo: solo viaja el grafo.

## Herramientas

- Lectura: `catalogo_tipos`, `listar_proyectos`, `listar_componentes`, `buscar_catalogo`, `listar_wiki`, `leer_wiki`.
- Escritura (JP o Dev miembro del proyecto, o Administrador y Arquitecto; crear un proyecto deja como miembro a quien lo crea): `crear_proyecto`, `crear_diseno`, `cargar_lote`.
- Prompt: `cargar-asis`.
