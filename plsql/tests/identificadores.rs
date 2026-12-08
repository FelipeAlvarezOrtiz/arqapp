mod common;

use common::{diags, ida_y_vuelta, kinds, tokens_texto};
use plsql::diag::Severity;
use plsql::keywords::Keyword;
use plsql::lexer::tokenize;
use plsql::token::TokenKind::*;

#[test]
fn palabras_clave_sin_distinguir_mayusculas() {
    assert_eq!(kinds("Create"), [Keyword(Keyword::Create), Eof]);
    assert_eq!(
        kinds("end if"),
        [Keyword(Keyword::End), Whitespace, Keyword(Keyword::If), Eof]
    );
}

#[test]
fn identificador_con_dolar_y_numeral() {
    assert_eq!(kinds("p_id$2#"), [Ident, Eof]);
    assert!(diags("p_id$2#").is_empty());
}

#[test]
fn identificador_con_tildes() {
    assert_eq!(kinds("ñandú"), [Ident, Eof]);
}

#[test]
fn identificador_entre_comillas() {
    assert_eq!(kinds("\"Mi Tabla\""), [QuotedIdent, Eof]);
    assert!(diags("\"Mi Tabla\"").is_empty());
}

#[test]
fn comillas_vacias_es_l008_advertencia() {
    let (tokens, ds) = tokenize("\"\"");
    assert_eq!(tokens[0].kind, QuotedIdent);
    assert_eq!((ds[0].code, ds[0].severity), ("L008", Severity::Warning));
    assert_eq!((ds[0].span.start, ds[0].span.end), (0, 2));
}

#[test]
fn comillas_sin_cerrar_es_l003_y_corta_en_la_linea() {
    assert_eq!(kinds("\"abierto\nx"), [QuotedIdent, Newline, Ident, Eof]);
    let (_, ds) = tokenize("\"abierto\nx");
    assert_eq!((ds[0].code, ds[0].severity), ("L003", Severity::Error));
    assert_eq!(ds[0].message, "Identificador entre comillas sin cerrar");
    assert_eq!((ds[0].span.start, ds[0].span.end), (0, 1));
}

#[test]
fn identificador_de_mas_de_128_bytes_es_l007() {
    let largo = "a".repeat(129);
    let (_, ds) = tokenize(&largo);
    assert_eq!((ds[0].code, ds[0].severity), ("L007", Severity::Warning));
    assert!(diags(&"a".repeat(128)).is_empty());
}

#[test]
fn snapshot_cabecera_de_package() {
    insta::assert_debug_snapshot!(tokens_texto(
        "CREATE OR REPLACE PACKAGE pck_cobros AS\n  v_total \"Mi Col\"%TYPE;"
    ));
}

#[test]
fn ida_y_vuelta_identificadores() {
    for src in [
        "CREATE OR REPLACE PACKAGE pck AS",
        "\"abierto",
        "\"\"",
        "ñandú$#",
        "a\"b\"c",
    ] {
        ida_y_vuelta(src);
    }
}
