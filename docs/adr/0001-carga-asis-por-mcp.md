# 0001. Cargar el as-is con la IA vía MCP

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

Poblar a mano el inventario actual de un sistema es el trabajo que nadie hace, y sin as-is no hay forma de responder qué está en uso ni qué depende de qué.

## Decisión

La app expone un servidor MCP. El dev, con los repos descargados en su equipo, le pide a Claude Code (u otro cliente MCP) que los analice y cargue el grafo con `cargar_lote`. La carga llega como diseño en Borrador y la revisa una persona.

## Consecuencias

La app no guarda API keys ni paga tokens: se usa la suscripción del dev. El código no sale del equipo; solo viaja el grafo. Descartadas: (B) la app llama a la API de Claude con Octokit, que trae costo por llamada, división de repos y gobierno de datos, y queda para usuarios sin Claude Code; (C) un escáner determinista, frágil y caro de escribir, que queda como complemento futuro. Límite: la IA infiere, y lo que no está en los repos descargados no aparece.
