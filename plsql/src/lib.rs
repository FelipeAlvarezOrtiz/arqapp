//! Validador de sintaxis PL/SQL. Sin E/S: recibe texto y devuelve diagnósticos.

pub mod cursor;
pub mod diag;
pub mod keywords;
pub mod lexer;
pub mod numero;
pub mod span;
pub mod token;

use wasm_bindgen::prelude::wasm_bindgen;

/// Diagnósticos de `texto` como arreglo JSON (contrato estable, ver `README.md`).
#[wasm_bindgen]
pub fn validar(texto: &str) -> String {
    let _ = texto; // el lexer llega en los pasos siguientes
    "[]".to_string()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn validar_devuelve_arreglo_json() {
        assert_eq!(validar("BEGIN NULL; END;"), "[]");
    }
}
