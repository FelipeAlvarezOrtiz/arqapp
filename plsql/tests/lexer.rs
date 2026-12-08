mod common;

use common::{ida_y_vuelta, kinds};
use plsql::span::LineIndex;
use plsql::token::TokenKind::*;

#[test]
fn espacios_salto_y_fin() {
    assert_eq!(kinds("  \t\n"), [Whitespace, Newline, Eof]);
}

#[test]
fn crlf_es_un_solo_salto() {
    assert_eq!(kinds("\r\n"), [Newline, Eof]);
    assert_eq!(kinds("\r"), [Newline, Eof]);
    assert_eq!(kinds("\n\n"), [Newline, Newline, Eof]);
}

#[test]
fn texto_vacio_es_solo_eof() {
    assert_eq!(kinds(""), [Eof]);
}

#[test]
fn lo_no_reconocido_por_ahora_es_unknown() {
    assert_eq!(kinds("a b"), [Unknown, Whitespace, Unknown, Eof]);
}

#[test]
fn col_en_caracteres() {
    let src = "'ñ😀' x";
    let idx = LineIndex::new(src);
    let x = src.find('x').unwrap() as u32;
    assert_eq!(idx.line_col(src, x), (1, 6)); // la ñ son 2 bytes y el emoji 4, pero 1 columna cada uno
    let src = "a\r\nb\rc";
    let idx = LineIndex::new(src);
    assert_eq!(idx.line_col(src, 3), (2, 1));
    assert_eq!(idx.line_col(src, 5), (3, 1));
}

#[test]
fn ida_y_vuelta_esqueleto() {
    for src in [
        "",
        "  \t\n",
        "añb\r\n\t😀",
        "BEGIN NULL; END;\n/\n",
        "\r\r\n\n",
    ] {
        ida_y_vuelta(src);
    }
}
