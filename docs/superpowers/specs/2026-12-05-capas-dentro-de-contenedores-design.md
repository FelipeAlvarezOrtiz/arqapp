# Orden por capas dentro de los contenedores

Estado: aprobado, 2026-12-05. Extiende `2026-12-05-orden-por-capas-design.md` (nivel raíz).

## Por qué

Al abrir la web de EmisionesPorIA (11 páginas, 9 servicios web y 3 componentes UI) aparece el mismo problema que en la raíz: las cajas quedan en una fila larga. Lo mismo pasa dentro de la BD (19 tablas, 7 packages…), las APIs y el gateway.

## Decisión

Una tabla de capas por tipo de contenedor, de izquierda a derecha, con el mismo cálculo de columnas que la raíz (máximo 6 cajas por subcolumna, orden por vecinos, desempate por nombre):

| Contenedor | Capas |
|---|---|
| Web | página · componente UI → servicio web → modelo |
| API | controller · endpoint → servicio → repositorio · cliente → entidad · DTO → worker |
| BD | package · procedure · function · job · trigger → vista → tabla · secuencia |
| Gateway | ruta (una capa, en subcolumnas de 6) |
| Broker | exchange → cola |

En los demás contenedores, y para los tipos que no están en la tabla, todo va a una capa final.

- **Aplicación automática:** un nivel interno sin ninguna posición guardada se ordena por columnas al abrirlo. En la raíz, se mantiene la regla de `orden` (solo tras una carga por MCP).
- **Ordenar:** dentro de un contenedor, el menú ofrece "Separar encimadas" y "Por columnas". La cebolla queda solo para la raíz.
- **Sin cambios en la API ni en el MCP:** las tablas viven en `web/src/app/editor/layout.ts`, junto a la de la raíz.

## Enfoques considerados

- **Una tabla por contenedor en `porCapas()` (elegido):** reutiliza el cálculo existente.
- Capas por profundidad del grafo dentro de cada nivel: descartado, porque dentro de un contenedor hay pocas flechas y el resultado vuelve a ser una fila.
- Una skill para que la IA acomode las cajas al cargar: descartado, porque es un comportamiento de la app y no de la IA.
