import init, { tablas, validar } from './pkg/plsql.js';

/// Contrato de `validar` (crate plsql/): línea y columna desde 1; `col` y `len` en caracteres, no en UTF-16.
export interface Diagnostico {
  severity: 'error' | 'warning';
  code: string;
  message: string;
  line: number;
  col: number;
  len: number;
}

/// Una tabla de un `CREATE TABLE` (crate plsql/, `tablas`): `columnas` trae una línea `NOMBRE tipo` por columna.
export interface TablaPlsql { esquema: string | null; nombre: string; columnas: string }

export interface Validador {
  validar: (texto: string) => Diagnostico[];
  tablas: (texto: string) => TablaPlsql[];
}

let carga: Promise<Validador> | undefined;

/// Carga el WASM una sola vez (asset en /plsql, ver angular.json).
export function cargarValidador(): Promise<Validador> {
  carga ??= init({ module_or_path: new URL('plsql/plsql_bg.wasm', document.baseURI) }).then(() => ({
    validar: (texto: string) => JSON.parse(validar(texto)) as Diagnostico[],
    tablas: (texto: string) => JSON.parse(tablas(texto)) as TablaPlsql[],
  }));
  carga.catch(() => (carga = undefined)); // si falla, el próximo intento vuelve a cargar
  return carga;
}

/// "2 errores · 1 advertencia".
export function contar(errores: number, advertencias: number): string {
  const n = (k: number, uno: string, varios: string) => `${k} ${k === 1 ? uno : varios}`;
  return `${n(errores, 'error', 'errores')} · ${n(advertencias, 'advertencia', 'advertencias')}`;
}

/// Selecciona en el textarea el tramo del diagnóstico.
export function marcar(el: HTMLTextAreaElement, d: Diagnostico) {
  const inicio = aOffset(el.value, d.line, d.col);
  el.focus();
  el.setSelectionRange(inicio, aFin(el.value, inicio, Math.max(d.len, 1)));
}

/// Índice UTF-16 en `texto` de (línea, columna en caracteres). Un emoji es 1 carácter pero 2 unidades UTF-16.
export function aOffset(texto: string, line: number, col: number): number {
  const lineas = texto.split(/\r\n|\n|\r/);
  let offset = 0;
  for (let i = 0; i < line - 1 && i < lineas.length; i++) offset += lineas[i].length + (texto.startsWith('\r\n', offset + lineas[i].length) ? 2 : 1);
  const actual = lineas[line - 1] ?? '';
  return offset + Array.from(actual).slice(0, col - 1).join('').length;
}

/// Índice UTF-16 del final de un diagnóstico (inicio + `len` caracteres).
export function aFin(texto: string, inicio: number, len: number): number {
  return inicio + Array.from(texto.slice(inicio)).slice(0, len).join('').length;
}
