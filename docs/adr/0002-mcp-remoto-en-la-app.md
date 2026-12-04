# 0002. Servidor MCP remoto dentro de la misma API

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

Claude Code debe hablar con la app para cargar y consultar piezas.

## Decisión

Un endpoint `/mcp` (Streamable HTTP, `ModelContextProtocol.AspNetCore`) en la misma API, autenticado con un token personal Bearer cuyo hash se guarda en `token_mcp`.

## Consecuencias

Nada que instalar en el equipo de cada dev aparte de `claude mcp add`. Las operaciones quedan firmadas con `via = MCP`. Descartado: un proceso MCP local que reenvía a la API, que es una pieza más sin ganancia.
