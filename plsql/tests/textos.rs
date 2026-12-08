mod common;

use common::{diags, ida_y_vuelta, kinds};
use plsql::lexer::tokenize;
use plsql::token::TokenKind::*;

fn solo(src: &str) -> plsql::token::TokenKind {
    let k = kinds(src);
    assert_eq!(k.len(), 2, "{src:?} debería ser un solo token: {k:?}");
    assert!(
        diags(src).is_empty(),
        "{src:?} no debería tener diagnósticos: {:?}",
        diags(src)
    );
    k[0]
}

#[test]
fn texto_con_comilla_duplicada() {
    assert_eq!(solo("'it''s'"), String);
    assert_eq!(solo("''"), String);
    assert_eq!(solo("''''"), String);
}

#[test]
fn texto_con_saltos_de_linea() {
    assert_eq!(solo("'a\nb\r\nc'"), String);
}

#[test]
fn n_texto() {
    assert_eq!(solo("N'ñandú'"), NString);
    assert_eq!(solo("n'x'"), NString);
}

#[test]
fn q_texto_con_pares_y_con_el_mismo_caracter() {
    for src in [
        "q'[it's]'",
        "q'{a}'",
        "q'(a)'",
        "q'<a>'",
        "q'!a!'",
        "Q'#a#'",
        "nq'(x)'",
        "NQ'[x]'",
        "q'[a]b]'",
    ] {
        assert_eq!(solo(src), QString, "{src}");
    }
}

#[test]
fn n_y_q_solos_son_identificadores() {
    assert_eq!(
        kinds("nombre q n nq"),
        [
            Ident, Whitespace, Ident, Whitespace, Ident, Whitespace, Ident, Eof
        ]
    );
}

#[test]
fn texto_sin_cerrar_es_l002_y_llega_al_final() {
    let (tokens, ds) = tokenize("x := 'abc\nEND;");
    let s = tokens.iter().find(|t| t.kind == String).unwrap();
    assert_eq!((s.span.start, s.span.end), (5, 14));
    assert_eq!(diags("x := 'abc\nEND;"), [("L002", 5, 6)]); // apunta a la comilla de apertura
    assert_eq!(ds[0].message, "Texto entre comillas sin cerrar");
    assert_eq!(diags("q'[abc"), [("L002", 0, 3)]);
    assert_eq!(diags("N'abc"), [("L002", 0, 2)]);
}

#[test]
fn q_con_espacio_como_delimitador_es_l005() {
    assert_eq!(kinds("q' x'"), [QString, Eof]);
    assert_eq!(diags("q' x'"), [("L005", 0, 2)]);
    assert_eq!(
        tokenize("q' x'").1[0].message,
        "Delimitador de q'…' inválido"
    );
}

#[test]
fn nada_se_detecta_dentro_de_un_texto() {
    assert_eq!(solo("'-- no es comentario'"), String);
    assert_eq!(solo("'/* tampoco'"), String);
    assert_eq!(solo("'\"x'"), String);
}

#[test]
fn ida_y_vuelta_textos() {
    for src in [
        "'it''s' N'ñ' q'[a]' nq'!b!'",
        "'abierto\nx",
        "q' x'",
        "q'",
        "q'[",
        "N'",
        "x'y'z",
    ] {
        ida_y_vuelta(src);
    }
}
