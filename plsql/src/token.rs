//! Tokens: un tipo y un rango. El texto no se copia: se lee con `&src[span]`.

use crate::span::Span;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Token {
    pub kind: TokenKind,
    pub span: Span,
}

/// Todos los tipos de token de M1 (LEXER-SPEC.md §3.2). Los que el lexer aún no emite
/// llegan en los pasos siguientes; `Keyword(..)` entra con la tabla de palabras clave (paso 4).
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TokenKind {
    // Trivia (se conserva; el balance la ignora)
    Whitespace,
    Newline,
    LineComment,
    BlockComment,

    // Palabras
    Ident,
    QuotedIdent,

    // Literales
    Integer,
    Decimal,
    BinaryFloat,
    BinaryDouble,
    String,
    NString,
    QString,

    // Variables y especiales
    BindVar,
    Substitution,
    LabelOpen,
    LabelClose,

    // Operadores y puntuación
    Assign,
    Arrow,
    Range,
    Concat,
    Power,
    NotEq,
    LtEq,
    GtEq,
    Eq,
    Lt,
    Gt,
    Plus,
    Minus,
    Star,
    Slash,
    Percent,
    Dot,
    Comma,
    Semicolon,
    Colon,
    LParen,
    RParen,
    At,

    /// Fin de bloque de SQL*Plus: `/` solo en su línea.
    SlashTerminator,

    /// Carácter no reconocido (el lexer nunca se detiene).
    Unknown,
    Eof,
}

impl TokenKind {
    /// Espacios, saltos y comentarios: el texto los conserva, el balance no los mira.
    pub fn is_trivia(self) -> bool {
        matches!(
            self,
            Self::Whitespace | Self::Newline | Self::LineComment | Self::BlockComment
        )
    }
}
