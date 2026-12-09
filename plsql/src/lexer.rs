//! El autómata: un `match` sobre el primer carácter decide qué token sigue.

use crate::cursor::Cursor;
use crate::diag::{Diagnostic, Severity};
use crate::keywords::keyword;
use crate::numero::{self, Estado};
use crate::span::Span;
use crate::token::{Token, TokenKind};

/// Lexer como iterador: cada `next()` produce un token y el último es `Eof`.
/// Los diagnósticos se acumulan aparte, así un error nunca corta la secuencia.
pub struct Lexer<'a> {
    src: &'a str,
    cursor: Cursor<'a>,
    diagnostics: Vec<Diagnostic>,
    terminado: bool,
}

impl<'a> Lexer<'a> {
    pub fn new(src: &'a str) -> Self {
        Lexer {
            src,
            cursor: Cursor::new(src),
            diagnostics: Vec::new(),
            terminado: false,
        }
    }

    pub fn into_diagnostics(self) -> Vec<Diagnostic> {
        self.diagnostics
    }

    fn error(&mut self, code: &'static str, message: impl Into<String>, span: Span) {
        self.diag(Severity::Error, code, message, span);
    }

    fn warning(&mut self, code: &'static str, message: impl Into<String>, span: Span) {
        self.diag(Severity::Warning, code, message, span);
    }

    fn diag(
        &mut self,
        severity: Severity,
        code: &'static str,
        message: impl Into<String>,
        span: Span,
    ) {
        self.diagnostics.push(Diagnostic {
            severity,
            code,
            message: message.into(),
            span,
        });
    }

    /// Texto de `src` entre dos bytes; vacío si el rango no fuera válido (nunca `panic!`).
    fn texto(&self, start: u32, end: u32) -> &'a str {
        self.src.get(start as usize..end as usize).unwrap_or("")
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

    /// `'…'` con la apertura ya consumida (`apertura` = byte tras ella). `''` es una comilla dentro
    /// del texto, y puede haber saltos de línea. Sin cierre llega al final y es L002 sobre la apertura.
    fn cadena(&mut self, start: u32, apertura: u32, kind: TokenKind) -> TokenKind {
        loop {
            match self.cursor.bump() {
                Some('\'') if self.cursor.peek() == Some('\'') => {
                    self.cursor.bump();
                }
                Some('\'') => return kind,
                Some(_) => {}
                None => {
                    let span = Span::new(start, apertura);
                    self.error("L002", "Texto entre comillas sin cerrar", span);
                    return kind;
                }
            }
        }
    }

    /// `q'[…]'` con `q'` ya consumido. Con `[ { ( <` cierra el par; con otro carácter, el mismo.
    /// Un espacio (o nada) como delimitador es L005, y el resto se lee como un texto común.
    fn q_cadena(&mut self, start: u32) -> TokenKind {
        let apertura = self.cursor.pos();
        let Some(delim) = self.cursor.peek().filter(|c| !c.is_whitespace()) else {
            let span = Span::new(start, apertura);
            self.error("L005", "Delimitador de q'…' inválido", span);
            return self.cadena(start, apertura, TokenKind::QString);
        };
        self.cursor.bump();
        let tras_delim = self.cursor.pos();
        let cierre = match delim {
            '[' => ']',
            '{' => '}',
            '(' => ')',
            '<' => '>',
            d => d,
        };
        loop {
            match self.cursor.bump() {
                Some(c) if c == cierre && self.cursor.peek() == Some('\'') => {
                    self.cursor.bump();
                    return TokenKind::QString;
                }
                Some(_) => {}
                None => {
                    let span = Span::new(start, tras_delim);
                    self.error("L002", "Texto entre comillas sin cerrar", span);
                    return TokenKind::QString;
                }
            }
        }
    }

    /// Sin comillas: letra seguida de letras, dígitos, `_`, `$` o `#`. Si está en la tabla, es palabra clave.
    fn ident(&mut self, start: u32) -> TokenKind {
        self.cursor
            .eat_while(|c| c.is_alphanumeric() || matches!(c, '_' | '$' | '#'));
        let span = Span::new(start, self.cursor.pos());
        let texto = self.texto(span.start, span.end);
        self.largo_maximo(texto, span);
        keyword(texto).map_or(TokenKind::Ident, TokenKind::Keyword)
    }

    /// `"Mi Tabla"`: distingue mayúsculas y admite espacios. Sin cierre corta en el fin de línea
    /// (L003), para no tragarse el resto del archivo.
    fn quoted_ident(&mut self, start: u32) -> TokenKind {
        self.cursor
            .eat_while(|c| c != '"' && c != '\n' && c != '\r');
        let fin_texto = self.cursor.pos();
        if self.cursor.peek() != Some('"') {
            let span = Span::new(start, start + 1);
            self.error("L003", "Identificador entre comillas sin cerrar", span);
            return TokenKind::QuotedIdent;
        }
        self.cursor.bump();
        let span = Span::new(start, self.cursor.pos());
        let texto = self.texto(start + 1, fin_texto);
        if texto.is_empty() {
            self.warning("L008", "Identificador entre comillas vacío", span);
        }
        self.largo_maximo(texto, span);
        TokenKind::QuotedIdent
    }

    /// El autómata de `numero.rs`; si termina en un estado de error, L006 sobre todo el número.
    fn numero(&mut self, start: u32, inicial: Estado) -> TokenKind {
        let n = numero::numero(&mut self.cursor, inicial);
        if n.mal_formado {
            let span = Span::new(start, self.cursor.pos());
            self.error("L006", "Número mal formado", span);
        }
        n.kind
    }

    /// Oracle admite identificadores de hasta 128 bytes.
    fn largo_maximo(&mut self, texto: &str, span: Span) {
        if texto.len() > 128 {
            self.warning("L007", "Identificador de más de 128 bytes", span);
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
            '"' => self.quoted_ident(start),
            '\'' => {
                let apertura = self.cursor.pos();
                self.cadena(start, apertura, TokenKind::String)
            }
            // `n` y `q` son prefijo de texto solo si los sigue una comilla; si no, empiezan un identificador.
            'n' | 'N' if self.cursor.peek() == Some('\'') => {
                self.cursor.bump();
                let apertura = self.cursor.pos();
                self.cadena(start, apertura, TokenKind::NString)
            }
            'n' | 'N'
                if matches!(self.cursor.peek(), Some('q' | 'Q'))
                    && self.cursor.peek_nth(1) == Some('\'') =>
            {
                self.cursor.bump();
                self.cursor.bump();
                self.q_cadena(start)
            }
            'q' | 'Q' if self.cursor.peek() == Some('\'') => {
                self.cursor.bump();
                self.q_cadena(start)
            }
            c if c.is_ascii_digit() => self.numero(start, Estado::Entero),
            // `..` antes que `.5`: en `1..10` el segundo punto no inicia el decimal `.10`.
            '.' if self.cursor.peek() == Some('.') => {
                self.cursor.bump();
                TokenKind::Range
            }
            '.' if self.cursor.peek().is_some_and(|c| c.is_ascii_digit()) => {
                self.numero(start, Estado::PuntoInicial)
            }
            c if c.is_alphabetic() => self.ident(start),
            c if es_espacio(c) => {
                self.cursor.eat_while(es_espacio);
                TokenKind::Whitespace
            }
            c => self.operador(c, start),
        }
    }

    /// Consume `c` si es el carácter actual.
    fn sigue(&mut self, c: char) -> bool {
        let si = self.cursor.peek() == Some(c);
        if si {
            self.cursor.bump();
        }
        si
    }

    /// Si vienen espacios (sin salto de línea) y luego `c`, los consume junto con `c`.
    fn espacios_y(&mut self, c: char) -> bool {
        let mut n = 0;
        while self.cursor.peek_nth(n).is_some_and(es_espacio) {
            n += 1;
        }
        let si = self.cursor.peek_nth(n) == Some(c);
        if si {
            for _ in 0..=n {
                self.cursor.bump();
            }
        }
        si
    }

    /// Un `/` que es lo único en su línea (salvo espacios) es el terminador de bloque de SQL*Plus.
    fn sola_en_su_linea(&self, start: u32) -> bool {
        let fin_de_linea = |c: char| c == '\n' || c == '\r';
        let antes = self.texto(0, start);
        let antes = antes.rsplit(fin_de_linea).next().unwrap_or("");
        let despues = self.src.get(start as usize + 1..).unwrap_or("");
        let despues = despues.split(fin_de_linea).next().unwrap_or("");
        antes.chars().all(es_espacio) && despues.chars().all(es_espacio)
    }

    /// Operadores y puntuación con máximo bocado: siempre se prueba primero el más largo.
    fn operador(&mut self, c: char, start: u32) -> TokenKind {
        use TokenKind::*;
        match c {
            ':' if self.sigue('=') => Assign,
            // Bind: `:nombre` o `:1`.
            ':' if self.cursor.peek().is_some_and(|c| c.is_alphanumeric()) => {
                self.cursor
                    .eat_while(|c| c.is_alphanumeric() || matches!(c, '_' | '$' | '#'));
                BindVar
            }
            ':' => Colon,
            '<' if self.sigue('<') => LabelOpen,
            '>' if self.sigue('>') => LabelClose,
            // Sustitución de SQL*Plus: `&var` o `&&var`.
            '&' if self.cursor.peek() == Some('&')
                && self.cursor.peek_nth(1).is_some_and(|c| c.is_alphabetic())
                || self.cursor.peek().is_some_and(|c| c.is_alphabetic()) =>
            {
                self.sigue('&');
                self.cursor
                    .eat_while(|c| c.is_alphanumeric() || matches!(c, '_' | '$' | '#'));
                Substitution
            }
            '/' if self.sola_en_su_linea(start) => SlashTerminator,
            // Compilación condicional: `$IF … $THEN … $END` y `$$nombre`.
            '$' if self
                .cursor
                .peek()
                .is_some_and(|c| c.is_alphabetic() || c == '$') =>
            {
                self.sigue('$');
                self.cursor
                    .eat_while(|c| c.is_alphanumeric() || matches!(c, '_' | '$' | '#'));
                Directive
            }
            '=' if self.sigue('>') => Arrow,
            '=' => Eq,
            '|' if self.sigue('|') => Concat,
            '*' if self.sigue('*') => Power,
            '*' => Star,
            '<' if self.sigue('>') || self.sigue('=') => {
                if self.texto(start, self.cursor.pos()) == "<>" {
                    NotEq
                } else {
                    LtEq
                }
            }
            '<' => Lt,
            '>' if self.sigue('=') => GtEq,
            '>' => Gt,
            '!' | '~' | '^' if self.sigue('=') => NotEq,
            // Oracle tolera espacios entre `!` y `=` (`branch ! = 61`, del corpus real).
            '!' if self.espacios_y('=') => NotEq,
            '+' => Plus,
            '-' => Minus,
            '/' => Slash,
            '%' => Percent,
            '.' => Dot,
            ',' => Comma,
            ';' => Semicolon,
            '(' => LParen,
            ')' => RParen,
            '@' => At,
            c => {
                let span = Span::new(start, self.cursor.pos());
                self.error("L004", format!("Carácter no reconocido: `{c}`"), span);
                Unknown
            }
        }
    }
}

/// Espacio en blanco que no es salto de línea (incluye el espacio duro que trae un copiar y pegar).
/// También el BOM (U+FEFF) que dejan algunos editores al inicio del archivo.
fn es_espacio(c: char) -> bool {
    (c.is_whitespace() || c == '\u{feff}') && c != '\n' && c != '\r'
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
