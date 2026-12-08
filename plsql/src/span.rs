//! Posiciones en el texto.

/// Rango en bytes dentro del texto original: `[start, end)`.
///
/// El token guarda bytes (barato y exacto para cortar `&src[start..end]`); línea y columna
/// se calculan solo al reportar, con [`LineIndex`].
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Span {
    pub start: u32,
    pub end: u32,
}

impl Span {
    pub fn new(start: u32, end: u32) -> Self {
        Span { start, end }
    }
}
