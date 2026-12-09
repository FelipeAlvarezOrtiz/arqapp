//! Del `CREATE TABLE` al nombre y las columnas de un componente `tabla` (solo para la web).
//! No valida: lo que no entiende lo salta. La sintaxis la revisan el lexer y el balance.

use crate::token::{Token, TokenKind};
use serde::Serialize;

#[derive(Debug, Serialize, PartialEq, Eq)]
pub struct Tabla {
    /// Sin comillas; `None` si el nombre no viene calificado.
    pub esquema: Option<String>,
    pub nombre: String,
    /// Una línea `NOMBRE tipo` por columna; vacío en un `AS SELECT`.
    pub columnas: String,
}

/// Elementos de la lista que no son columnas.
const NO_COLUMNA: [&str; 6] = [
    "CONSTRAINT",
    "PRIMARY",
    "FOREIGN",
    "UNIQUE",
    "CHECK",
    "SUPPLEMENTAL",
];
/// Donde termina el tipo de una columna. `AS` corta las columnas virtuales sin `GENERATED`.
const CORTE: [&str; 17] = [
    "DEFAULT",
    "NOT",
    "NULL",
    "CONSTRAINT",
    "PRIMARY",
    "REFERENCES",
    "UNIQUE",
    "CHECK",
    "GENERATED",
    "COLLATE",
    "ENABLE",
    "DISABLE",
    "VISIBLE",
    "INVISIBLE",
    "ENCRYPT",
    "SORT",
    "AS",
];

/// Todas las tablas de `src`, en orden. `tokens` es la salida de `tokenize(src)`.
pub fn extraer_tablas(src: &str, tokens: &[Token]) -> Vec<Tabla> {
    let sig: Vec<&Token> = tokens.iter().filter(|t| !t.kind.is_trivia()).collect();
    let texto = |t: &Token| {
        src.get(t.span.start as usize..t.span.end as usize)
            .unwrap_or("")
    };
    let es = |i: usize, palabra: &str| {
        sig.get(i)
            .is_some_and(|t| texto(t).eq_ignore_ascii_case(palabra))
    };
    let es_nombre = |i: usize| {
        sig.get(i).is_some_and(|t| {
            matches!(
                t.kind,
                TokenKind::Ident | TokenKind::QuotedIdent | TokenKind::Keyword(_)
            )
        })
    };
    let nombre = |i: usize| sin_comillas(texto(sig[i]));

    let mut tablas = Vec::new();
    let mut i = 0;
    while i < sig.len() {
        if !es(i, "CREATE") {
            i += 1;
            continue;
        }
        let mut j = i + 1;
        if (es(j, "GLOBAL") || es(j, "PRIVATE")) && es(j + 1, "TEMPORARY") {
            j += 2;
        }
        if !es(j, "TABLE") || !es_nombre(j + 1) {
            i = j;
            continue;
        }
        j += 1;
        let (mut esquema, mut tabla) = (None, nombre(j));
        if sig.get(j + 1).is_some_and(|t| t.kind == TokenKind::Dot) && es_nombre(j + 2) {
            esquema = Some(tabla);
            tabla = nombre(j + 2);
            j += 2;
        }
        j += 1;
        let mut columnas = Vec::new();
        if sig.get(j).is_some_and(|t| t.kind == TokenKind::LParen) {
            // Elementos separados por las comas de profundidad 1, hasta el `)` que cierra.
            let mut inicio = j + 1;
            let mut prof = 1;
            j += 1;
            while let Some(t) = sig.get(j) {
                match t.kind {
                    TokenKind::LParen => prof += 1,
                    TokenKind::RParen => prof -= 1,
                    _ => {}
                }
                let fin_lista = prof == 0 || t.kind == TokenKind::Eof;
                if fin_lista || (prof == 1 && t.kind == TokenKind::Comma) {
                    if let Some(c) = columna(src, &sig[inicio..j], &texto) {
                        columnas.push(c);
                    }
                    inicio = j + 1;
                }
                j += 1;
                if fin_lista {
                    break;
                }
            }
        }
        tablas.push(Tabla {
            esquema,
            nombre: tabla,
            columnas: columnas.join("\n"),
        });
        i = j;
    }
    tablas
}

/// `NOMBRE tipo` de un elemento de la lista, o `None` si es una constraint u otra cláusula.
fn columna<'a>(src: &str, el: &[&Token], texto: &impl Fn(&Token) -> &'a str) -> Option<String> {
    let (primero, resto) = el.split_first()?;
    if NO_COLUMNA
        .iter()
        .any(|p| texto(primero).eq_ignore_ascii_case(p))
    {
        return None;
    }
    let mut linea = sin_comillas(texto(primero));
    let mut prof = 0;
    let mut anterior: Option<&Token> = None;
    for t in resto {
        if prof == 0 && CORTE.iter().any(|p| texto(t).eq_ignore_ascii_case(p)) {
            break;
        }
        match t.kind {
            TokenKind::LParen => prof += 1,
            TokenKind::RParen => prof -= 1,
            _ => {}
        }
        // Un espacio donde había trivia (espacios o comentarios) entre dos tokens.
        if anterior.is_none_or(|a| a.span.end != t.span.start) {
            linea.push(' ');
        }
        linea.push_str(
            src.get(t.span.start as usize..t.span.end as usize)
                .unwrap_or(""),
        );
        anterior = Some(t);
    }
    Some(linea)
}

fn sin_comillas(s: &str) -> String {
    s.strip_prefix('"')
        .and_then(|s| s.strip_suffix('"'))
        .unwrap_or(s)
        .to_string()
}
