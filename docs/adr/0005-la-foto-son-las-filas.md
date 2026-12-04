# 0005. La foto del DEPLOY son sus filas (sin columna snapshot)

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

PROYECTO.md proponía una columna `snapshot jsonb` llenada al desplegar.

## Decisión

Las filas de un DEPLOY en estado Desplegado son la foto, y el dominio las hace inmutables. Una foto desplegada nunca se corrige: el cambio va en un DEPLOY nuevo.

## Consecuencias

No se duplican datos. La línea de tiempo de una pieza (estuvo en el DEPLOY-2 y se dio de baja en el 3) es una consulta por `pieza_id`.
