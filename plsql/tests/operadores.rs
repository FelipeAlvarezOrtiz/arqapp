mod common;

use common::{diags, ida_y_vuelta, kinds};
use plsql::keywords::Keyword;
use plsql::lexer::tokenize;
use plsql::token::TokenKind::*;

/// Tipos sin trivia ni Eof.
fn sig(src: &str) -> Vec<plsql::token::TokenKind> {
    kinds(src)
        .into_iter()
        .filter(|k| !k.is_trivia() && *k != Eof)
        .collect()
}

#[test]
fn maximo_bocado() {
    assert_eq!(sig("a:=b"), [Ident, Assign, Ident]);
    assert_eq!(sig("x=>1"), [Ident, Arrow, Integer]);
    assert_eq!(sig("a||b"), [Ident, Concat, Ident]);
    assert_eq!(sig("2**3"), [Integer, Power, Integer]);
    assert_eq!(sig("a<=b>=c"), [Ident, LtEq, Ident, GtEq, Ident]);
    assert_eq!(sig("a<b>c=d"), [Ident, Lt, Ident, Gt, Ident, Eq, Ident]);
}

#[test]
fn las_cuatro_formas_de_distinto() {
    for src in ["a<>b", "a!=b", "a~=b", "a^=b"] {
        assert_eq!(sig(src), [Ident, NotEq, Ident], "{src}");
    }
}

#[test]
fn puntuacion() {
    assert_eq!(
        sig("f(a, b.c);"),
        [
            Ident, LParen, Ident, Comma, Ident, Dot, Ident, RParen, Semicolon
        ]
    );
    assert_eq!(
        sig("a + b - c * d"),
        [Ident, Plus, Ident, Minus, Ident, Star, Ident]
    );
    assert_eq!(sig("x@dblink"), [Ident, At, Ident]);
    assert_eq!(sig("a / b"), [Ident, Slash, Ident]);
}

#[test]
fn porcentaje_type() {
    assert_eq!(sig("v_col%TYPE"), [Ident, Percent, Keyword(Keyword::Type)]);
}

#[test]
fn barra_vertical_sola_es_l004() {
    assert_eq!(sig("a|b"), [Ident, Unknown, Ident]);
    assert_eq!(diags("a|b"), [("L004", 1, 2)]);
    assert_eq!(tokenize("a|b").1[0].message, "Carácter no reconocido: `|`");
    assert_eq!(diags("¿"), [("L004", 0, 2)]); // 2 bytes, un carácter
}

#[test]
fn ida_y_vuelta_operadores() {
    ida_y_vuelta("a:=b=>c||d**e<>f!=g~=h^=i<=j>=k<l>m=n+o-p*q/r%s,t.u;(v)@w|x");
}
