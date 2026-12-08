import init, { validar } from './pkg/plsql.js';

/// Contrato de `validar` (crate plsql/): línea y columna desde 1; `col` y `len` en caracteres, no en UTF-16.
export interface Diagnostico {
  severity: 'error' | 'warning';
  code: string;
  message: string;
  line: number;
  col: number;
  len: number;
}

let carga: Promise<(texto: string) => Diagnostico[]> | undefined;

/// Carga el WASM una sola vez (asset en /plsql, ver angular.json) y devuelve el validador.
export function cargarValidador(): Promise<(texto: string) => Diagnostico[]> {
  carga ??= init({ module_or_path: new URL('plsql/plsql_bg.wasm', document.baseURI) })
    .then(() => (texto: string) => JSON.parse(validar(texto)) as Diagnostico[]);
  carga.catch(() => (carga = undefined)); // si falla, el próximo intento vuelve a cargar
  return carga;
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
