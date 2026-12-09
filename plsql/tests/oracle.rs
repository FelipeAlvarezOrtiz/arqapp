mod common;

use common::{diags, ida_y_vuelta, kinds};
use plsql::token::TokenKind::*;

fn sig(src: &str) -> Vec<plsql::token::TokenKind> {
    kinds(src)
        .into_iter()
        .filter(|k| !k.is_trivia() && *k != Eof)
        .collect()
}

#[test]
fn barra_sola_en_su_linea_es_terminador() {
    let k = sig("END pck;\n/\n");
    assert_eq!(k.last(), Some(&SlashTerminator));
    assert_eq!(sig("  /  \r\nx"), [SlashTerminator, Ident]);
    assert_eq!(sig("/"), [SlashTerminator]);
}

#[test]
fn barra_con_algo_en_la_linea_es_division() {
    assert_eq!(sig("a / b"), [Ident, Slash, Ident]);
    assert_eq!(sig("x\n/ y"), [Ident, Slash, Ident]);
    assert_eq!(sig("x /\n"), [Ident, Slash]);
}

#[test]
fn variables_bind() {
    assert_eq!(sig(":1"), [BindVar]);
    assert_eq!(sig(":p_id"), [BindVar]);
    assert_eq!(sig("a := :b"), [Ident, Assign, BindVar]);
    assert_eq!(sig(": x"), [Colon, Ident]);
}

#[test]
fn etiquetas() {
    assert_eq!(sig("<<fin>>"), [LabelOpen, Ident, LabelClose]);
}

#[test]
fn sustitucion_de_sqlplus() {
    assert_eq!(sig("&var"), [Substitution]);
    assert_eq!(sig("&&var."), [Substitution, Dot]);
    assert_eq!(diags("a & b"), [("L004", 2, 3)]);
}

#[test]
fn ida_y_vuelta_oracle() {
    ida_y_vuelta("BEGIN\n  <<fin>>\n  :1 := &&v + :p;\nEND;\n/\n  /  \na / b");
}
