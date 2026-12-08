//! El autómata: un `match` sobre el primer carácter decide qué token sigue.

use crate::cursor::Cursor;
use crate::diag::{Diagnostic, Severity};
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

    fn error(&mut self, code: &'static str, message: impl Into<String>, span: Span) {
        self.diagnostics.push(Diagnostic {
            severity: Severity::Error,
            code,
            message: message.into(),
            span,
        });
    }

    /// `/* … */`. Oracle no los anida: termina en el primer `*/`. Sin cierre llega al final y es L001.
    fn block_comment(&mut self, start: u32) -> TokenKind {
        self.cursor.bump(); // el *
        loop {
            match self.cursor.bump() {
                Some('*') if self.cursor.peek() == Some('/') => {
                    self.cursor.bump();
                    return TokenKind::BlockComment;
                }
                Some(_) => {}
                None => {
                    let span = Span::new(start, start + 2);
                    self.error("L001", "Comentario de bloque sin cerrar", span);
                    return TokenKind::BlockComment;
                }
            }
        }
    }

    /// `start` es el byte donde empieza el token (antes de consumir su primer carácter).
    fn token(&mut self, start: u32) -> TokenKind {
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
            '-' if self.cursor.peek() == Some('-') => {
                self.cursor.eat_while(|c| c != '\n' && c != '\r');
                TokenKind::LineComment
            }
            '/' if self.cursor.peek() == Some('*') => self.block_comment(start),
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
        let kind = self.token(start);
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
