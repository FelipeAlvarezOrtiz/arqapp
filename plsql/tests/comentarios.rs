mod common;

use common::{diags, ida_y_vuelta, kinds};
use plsql::diag::Severity;
use plsql::lexer::tokenize;
use plsql::token::TokenKind::*;

#[test]
fn comentario_de_linea_hasta_el_salto() {
    assert_eq!(kinds("-- hola\n"), [LineComment, Newline, Eof]);
    assert_eq!(kinds("-- hola\r\n"), [LineComment, Newline, Eof]);
}

#[test]
fn comentario_de_linea_al_final_sin_salto() {
    assert_eq!(kinds("  --fin"), [Whitespace, LineComment, Eof]);
    assert_eq!(kinds("--"), [LineComment, Eof]);
}

#[test]
fn comentario_de_bloque_multilinea() {
    assert_eq!(kinds("/* a\n b */\n"), [BlockComment, Newline, Eof]);
    assert!(diags("/* a\n b */").is_empty());
}

#[test]
fn los_bloques_no_se_anidan() {
    // Oracle: termina en el primer */
    let k = kinds("/* a /* b */ x");
    assert_eq!(k[..2], [BlockComment, Whitespace]);
}

#[test]
fn bloque_sin_cerrar_es_l001_en_el_inicio() {
    let src = "x /* sin cerrar\nBEGIN";
    let (tokens, ds) = tokenize(src);
    let bloque = tokens.iter().find(|t| t.kind == BlockComment).unwrap();
    assert_eq!((bloque.span.start, bloque.span.end), (2, src.len() as u32)); // hasta el final
    assert_eq!(ds.len(), 1);
    assert_eq!((ds[0].code, ds[0].severity), ("L001", Severity::Error));
    assert_eq!(ds[0].message, "Comentario de bloque sin cerrar");
    assert_eq!((ds[0].span.start, ds[0].span.end), (2, 4)); // apunta al /*
}

#[test]
fn guion_o_barra_solos_no_son_comentario() {
    assert_eq!(kinds("-"), [Minus, Eof]);
    assert_eq!(kinds("x/y"), [Ident, Slash, Ident, Eof]);
}

#[test]
fn ida_y_vuelta_comentarios() {
    for src in [
        "-- a\n/* b */",
        "/* sin cerrar",
        "--",
        "/**/",
        "/*/",
        "a--b\r\nc/*ñ😀*/",
    ] {
        ida_y_vuelta(src);
    }
}
