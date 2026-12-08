//! El autómata: un `match` sobre el primer carácter decide qué token sigue.

use crate::cursor::Cursor;
use crate::diag::Diagnostic;
use crate::span::Span;
use crate::token::{Token, TokenKind};

/// Lexer como iterador: cada `next()` produce un token y el último es `Eof`.
/// Los diagnósticos se acumulan aparte, así un error nunca corta la secuencia.
pub struct Lexer<'a> {
    cursor: Cursor<'a>,
    diagnostics: Vec<Diagnostic>,
    terminado: bool,
}

impl<'a> Lexer<'a> {
    pub fn new(src: &'a str) -> Self {
        Lexer {
            cursor: Cursor::new(src),
            diagnostics: Vec::new(),
            terminado: false,
        }
    }

    pub fn into_diagnostics(self) -> Vec<Diagnostic> {
        self.diagnostics
    }

    fn token(&mut self) -> TokenKind {
        let Some(c) = self.cursor.bump() else {
            return TokenKind::Eof;
        };
        match c {
            '\n' => TokenKind::Newline,
            '\r' => {
                if self.cursor.peek() == Some('\n') {
                    self.cursor.bump();
                }
                TokenKind::Newline
            }
            c if es_espacio(c) => {
                self.cursor.eat_while(es_espacio);
                TokenKind::Whitespace
            }
            _ => TokenKind::Unknown,
        }
    }
}

/// Espacio en blanco que no es salto de línea (incluye el espacio duro que trae un copiar y pegar).
fn es_espacio(c: char) -> bool {
    c.is_whitespace() && c != '\n' && c != '\r'
}

impl Iterator for Lexer<'_> {
    type Item = Token;

    fn next(&mut self) -> Option<Token> {
        if self.terminado {
            return None;
        }
        let start = self.cursor.pos();
        let kind = self.token();
        self.terminado = kind == TokenKind::Eof;
        Some(Token {
            kind,
            span: Span::new(start, self.cursor.pos()),
        })
    }
}

/// Todos los tokens de `src` (el último es `Eof`) y los diagnósticos encontrados.
pub fn tokenize(src: &str) -> (Vec<Token>, Vec<Diagnostic>) {
    let mut lexer = Lexer::new(src);
    let tokens = lexer.by_ref().collect();
    (tokens, lexer.into_diagnostics())
}
