# 0010. El parser de PL/SQL en Rust queda fuera del MVP

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

PROYECTO.md lo ponía como Etapa 1, justificado por un objetivo de aprendizaje que ya no existe.

## Decisión

Fuera del MVP. El insumo de BD llega vía MCP: Claude lee los scripts DDL.

## Consecuencias

Se libera el camino crítico. `LEXER-SPEC.md` se conserva como posible trabajo futuro.

Retomado después del MVP como validador de sintaxis: ver ADR 0017.
