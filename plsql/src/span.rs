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

/// Inicio (en bytes) de cada línea, para pasar de byte a (línea, columna) solo al reportar.
/// Un salto de línea es `\r\n`, `\n` o un `\r` solo.
pub struct LineIndex {
    starts: Vec<u32>,
}

impl LineIndex {
    pub fn new(src: &str) -> Self {
        let mut starts = vec![0];
        let bytes = src.as_bytes();
        for (i, &b) in bytes.iter().enumerate() {
            let fin_de_linea = b == b'\n' || (b == b'\r' && bytes.get(i + 1) != Some(&b'\n'));
            if fin_de_linea {
                starts.push(i as u32 + 1);
            }
        }
        LineIndex { starts }
    }

    /// (línea, columna) desde 1. La columna se cuenta en caracteres, no en bytes.
    pub fn line_col(&self, src: &str, byte: u32) -> (u32, u32) {
        // partition_point: búsqueda binaria de la última línea que empieza en o antes de `byte`.
        let linea = self.starts.partition_point(|&s| s <= byte).max(1);
        let inicio = self.starts[linea - 1] as usize;
        let col = src
            .get(inicio..byte as usize)
            .map_or(0, |s| s.chars().count());
        (linea as u32, col as u32 + 1)
    }
}
