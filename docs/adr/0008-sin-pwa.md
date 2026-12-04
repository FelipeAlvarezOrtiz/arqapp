# 0008. Sin PWA

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

Se evaluó convertir la app en PWA.

## Decisión

No es PWA.

## Consecuencias

El modo sin conexión choca con los avisos de disputa: editar offline significa enterarse tarde de un choque. Instalarla no aporta nada en una herramienta interna, y el service worker trae caché obsoleta.
