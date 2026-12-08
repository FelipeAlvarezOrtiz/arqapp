//! Validador de sintaxis PL/SQL. Sin E/S: recibe texto y devuelve diagnósticos.

pub mod balance;
pub mod cursor;
pub mod diag;
pub mod keywords;
pub mod lexer;
pub mod numero;
pub mod span;
pub mod tablas;
pub mod token;

use diag::Severity;
use lexer::tokenize;
use serde::Serialize;
use span::LineIndex;
use wasm_bindgen::prelude::wasm_bindgen;

/// Un diagnóstico como lo recibe la web (contrato estable, ver `README.md`).
#[derive(Debug, Serialize)]
pub struct Reporte {
    pub severity: &'static str,
    pub code: &'static str,
    pub message: String,
    /// Línea y columna desde 1; la columna en caracteres.
    pub line: u32,
    pub col: u32,
    /// Largo del tramo marcado, en caracteres.
    pub len: u32,
}

/// Todos los diagnósticos de `src`, ordenados por posición.
pub fn diagnosticos(src: &str) -> Vec<Reporte> {
    let (tokens, mut ds) = tokenize(src);
    // Un texto o comentario sin cerrar se traga el resto: el balance solo sumaría ruido.
    if !ds.iter().any(|d| matches!(d.code, "L001" | "L002")) {
        ds.extend(balance::balance(&tokens));
    }
    ds.sort_by_key(|d| d.span.start); // estable: a igual posición se mantiene el orden de emisión
    let lineas = LineIndex::new(src);
    ds.into_iter()
        .map(|d| {
            let (line, col) = lineas.line_col(src, d.span.start);
            let tramo = src
                .get(d.span.start as usize..d.span.end as usize)
                .unwrap_or("");
            Reporte {
                severity: match d.severity {
                    Severity::Error => "error",
                    Severity::Warning => "warning",
                },
                code: d.code,
                message: d.message,
                line,
                col,
                len: tramo.chars().count() as u32,
            }
        })
        .collect()
}

/// Diagnósticos de `texto` como arreglo JSON (el contrato de `README.md`).
#[wasm_bindgen]
pub fn validar(texto: &str) -> String {
    serde_json::to_string(&diagnosticos(texto)).unwrap_or_else(|_| "[]".to_string())
}

/// Las tablas de los `CREATE TABLE` de `texto`, como arreglo JSON de `{esquema, nombre, columnas}`.
/// Devuelve todas: la regla de "una a la vez" la aplica la web.
#[wasm_bindgen]
pub fn tablas(texto: &str) -> String {
    let (tokens, _) = tokenize(texto);
    serde_json::to_string(&tablas::extraer_tablas(texto, &tokens))
        .unwrap_or_else(|_| "[]".to_string())
}
