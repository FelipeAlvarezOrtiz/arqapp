//! Casos que encontró el corpus real, como muestras propias y anonimizadas.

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
fn e_sin_digito_no_es_exponente() {
    // Oracle acepta `then 5else`: el 5 termina antes de la e.
    use plsql::keywords::Keyword as K;
    assert_eq!(
        sig("then 5else 6 end"),
        [
            Keyword(K::Then),
            Integer,
            Keyword(K::Else),
            Integer,
            Keyword(K::End)
        ]
    );
    assert!(diags("x =13 then 5else 0").is_empty());
    assert_eq!(sig("1e"), [Integer, Ident]);
    assert_eq!(sig("1.5e+x"), [Decimal, Ident, Plus, Ident]);
}

#[test]
fn compilacion_condicional() {
    assert_eq!(
        sig("$IF DBMS_DB_VERSION.VER_LE_10 $THEN x; $ELSE y; $END"),
        [
            Directive, Ident, Dot, Ident, Directive, Ident, Semicolon, Directive, Ident, Semicolon,
            Directive
        ]
    );
    assert_eq!(sig("$$plsql_unit"), [Directive]);
    assert!(diags("$IF a $THEN b; $END").is_empty());
}

#[test]
fn bom_al_inicio_es_espacio() {
    assert_eq!(
        kinds("\u{feff}CREATE"),
        [Whitespace, Keyword(plsql::keywords::Keyword::Create), Eof]
    );
    assert!(diags("\u{feff}x").is_empty());
}

#[test]
fn ida_y_vuelta_casos_del_corpus() {
    for src in ["then 5else 6", "$IF a $THEN b; $END", "\u{feff}x", "$$x$y"] {
        ida_y_vuelta(src);
    }
}

#[test]
fn distinto_con_espacio_entre_signos() {
    // Oracle acepta `po.branch ! = 61`.
    assert_eq!(sig("a ! = 61"), [Ident, NotEq, Integer]);
    assert!(diags("a ! = 61").is_empty());
    assert_eq!(diags("a ! b"), [("L004", 2, 3)]);
    ida_y_vuelta("a !  = b");
}
