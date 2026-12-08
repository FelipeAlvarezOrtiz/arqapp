#![allow(dead_code)] // cada archivo de pruebas usa una parte

use plsql::lexer::tokenize;
use plsql::token::TokenKind;

/// Tipos de token de `src`, en orden.
pub fn kinds(src: &str) -> Vec<TokenKind> {
    tokenize(src).0.into_iter().map(|t| t.kind).collect()
}

/// La concatenación de todos los tokens reconstruye exactamente el texto (prueba de "ida y vuelta").
pub fn ida_y_vuelta(src: &str) {
    let (tokens, _) = tokenize(src);
    let mut fin = 0;
    let mut texto = String::new();
    for t in &tokens {
        assert_eq!(
            t.span.start, fin,
            "hueco o solape antes de {t:?} en {src:?}"
        );
        texto.push_str(&src[t.span.start as usize..t.span.end as usize]);
        fin = t.span.end;
    }
    assert_eq!(texto, src);
    assert_eq!(tokens.last().map(|t| t.kind), Some(TokenKind::Eof));
}
