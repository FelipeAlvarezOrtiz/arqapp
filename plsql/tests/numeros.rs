mod common;

use common::{diags, ida_y_vuelta, kinds};
use plsql::lexer::tokenize;
use plsql::token::TokenKind::*;

fn uno(src: &str) -> plsql::token::TokenKind {
    let k = kinds(src);
    assert_eq!(k.len(), 2, "{src:?} debería ser un solo token: {k:?}");
    assert!(
        diags(src).is_empty(),
        "{src:?} no debería tener diagnósticos"
    );
    k[0]
}

#[test]
fn enteros() {
    assert_eq!(uno("42"), Integer);
    assert_eq!(uno("0"), Integer);
}

#[test]
fn decimales_y_exponentes() {
    for src in ["3.14", ".5", "1.", "1e10", "2.5E-3", "1e+3", "6.02e23"] {
        assert_eq!(uno(src), Decimal, "{src}");
    }
}

#[test]
fn sufijos_binary_float_y_double() {
    assert_eq!(uno("1.5f"), BinaryFloat);
    assert_eq!(uno("2F"), BinaryFloat);
    assert_eq!(uno("1.5d"), BinaryDouble);
    assert_eq!(uno("1e3D"), BinaryDouble);
}

#[test]
fn rango_no_es_fraccion() {
    // FOR i IN 1..10: el punto después del 1 no inicia una fracción
    let (tokens, ds) = tokenize("1..10");
    assert_eq!(
        (tokens[0].kind, tokens[0].span.start, tokens[0].span.end),
        (Integer, 0, 1)
    );
    assert_eq!(kinds("1..10"), [Integer, Range, Integer, Eof]);
    assert!(ds.is_empty());
}

#[test]
fn exponente_sin_digitos_es_l006() {
    assert_eq!(diags("1e"), [("L006", 0, 2)]);
    assert_eq!(diags("1e+"), [("L006", 0, 3)]);
    assert_eq!(kinds("1ex"), [Decimal, Ident, Eof]);
    assert_eq!(diags("1ex"), [("L006", 0, 2)]);
    assert_eq!(tokenize("1e").1[0].message, "Número mal formado");
}

#[test]
fn dos_puntos_decimales_es_l006_en_un_solo_token() {
    assert_eq!(kinds("1.2.3"), [Decimal, Eof]);
    assert_eq!(diags("1.2.3"), [("L006", 0, 5)]);
}

#[test]
fn numero_seguido_de_identificador() {
    assert_eq!(kinds("12abc"), [Integer, Ident, Eof]);
}

#[test]
fn ida_y_vuelta_numeros() {
    for src in [
        "42 3.14 .5 1e10 2.5E-3 1.5f 1.5d",
        "1..10",
        "1e",
        "1.2.3",
        "1e+x",
    ] {
        ida_y_vuelta(src);
    }
}

#[test]
fn cada_transicion_de_error_del_exponente() {
    // Exp con `.`, `e`, `f`, `d` u otro carácter, y ExpSigno con cualquier cosa que no sea dígito.
    for (src, fin) in [
        ("1e.5", 2),
        ("1ee", 2),
        ("1ef", 2),
        ("1ed", 2),
        ("1e;", 2),
        ("1e-x", 3),
        ("1e+.", 3),
        ("1e-", 3),
    ] {
        assert_eq!(diags(src), [("L006", 0, fin)], "{src}");
        ida_y_vuelta(src);
    }
}
