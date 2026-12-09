//! Diagnósticos: el lexer reporta y sigue, nunca se detiene.

use crate::span::Span;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Severity {
    Error,
    Warning,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Diagnostic {
    pub severity: Severity,
    /// "L001"… (LEXER-SPEC.md §3.3) o "B001"… (balance).
    pub code: &'static str,
    /// En español (es-CL).
    pub message: String,
    pub span: Span,
}
