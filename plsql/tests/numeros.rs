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
fn e_sin_digito_termina_el_numero() {
    // Oracle acepta `then 5else`: la e solo abre el exponente si la sigue un dígito (lo mostró el corpus).
    assert_eq!(kinds("1e"), [Integer, Ident, Eof]);
    assert_eq!(kinds("1ex"), [Integer, Ident, Eof]);
    assert_eq!(kinds("1e+"), [Integer, Ident, Plus, Eof]);
    assert!(diags("1e").is_empty());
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
        "5else",
    ] {
        ida_y_vuelta(src);
    }
}

#[test]
fn ninguna_e_sin_digitos_es_l006() {
    for src in ["1e.5", "1ee", "1ef", "1ed", "1e;", "1e-x", "1e+.", "1e-"] {
        assert!(diags(src).is_empty(), "{src}");
        assert_eq!(kinds(src)[0], Integer, "{src}");
        ida_y_vuelta(src);
    }
}
