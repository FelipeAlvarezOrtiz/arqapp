# 0004. Cada diseño es una copia completa

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

Hay que guardar el estado de cada DEPLOY y compararlo con otros.

## Decisión

Un diseño nuevo copia todas sus piezas (ids nuevos, mismo `pieza_id`, `base_id` = la versión copiada).

## Consecuencias

Son unos cientos de filas por DEPLOY; cada consulta toca un solo diseño, sin reconstruir deltas. Descartado: guardar deltas.
