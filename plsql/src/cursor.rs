//! Recorre el texto carácter a carácter sabiendo en qué byte va.

/// Cursor sobre un texto prestado: `'a` dice que el cursor no puede vivir más que el texto,
/// así nunca se copia el texto y el compilador garantiza que no queda una referencia colgando.
pub struct Cursor<'a> {
    src: &'a str,
    pos: usize,
}

impl<'a> Cursor<'a> {
    pub fn new(src: &'a str) -> Self {
        Cursor { src, pos: 0 }
    }

    /// Byte actual. `u32` alcanza: el texto pegado en la web no llega a 4 GB.
    pub fn pos(&self) -> u32 {
        self.pos as u32
    }

    pub fn at_end(&self) -> bool {
        self.pos >= self.src.len()
    }

    /// Lo que falta por leer. `pos` siempre cae en un límite de carácter (se avanza con
    /// `len_utf8`), pero `get` evita un `panic!` si algún día no fuera así.
    fn rest(&self) -> &'a str {
        self.src.get(self.pos..).unwrap_or("")
    }

    /// El carácter actual, sin consumirlo.
    pub fn peek(&self) -> Option<char> {
        self.rest().chars().next()
    }

    /// El carácter `n` posiciones más adelante (`peek_nth(0)` = `peek()`).
    pub fn peek_nth(&self, n: usize) -> Option<char> {
        self.rest().chars().nth(n)
    }

    /// Consume el carácter actual y avanza los bytes que ocupa (1 a 4 en UTF-8).
    pub fn bump(&mut self) -> Option<char> {
        let c = self.peek()?;
        self.pos += c.len_utf8();
        Some(c)
    }

    /// Consume mientras `pred` se cumpla.
    pub fn eat_while(&mut self, pred: impl Fn(char) -> bool) {
        while self.peek().is_some_and(&pred) {
            self.bump();
        }
    }
}
