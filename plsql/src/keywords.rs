//! Tabla de palabras clave.
//!
//! Muchas palabras de Oracle no son reservadas (`TYPE` o `DATE` pueden ser nombre de columna).
//! El lexer igual las marca como `Keyword`; decidir si en ese contexto actúan como
//! identificador es trabajo del parser, no del lexer.

/// Una sola lista genera el `enum` y la búsqueda, así nunca quedan desalineados.
macro_rules! keywords {
    ($($variante:ident => $texto:literal),* $(,)?) => {
        /// Largo de la palabra clave más larga, calculado en compilación desde la lista.
        const MAS_LARGA: usize = {
            let todas = [$($texto),*];
            let (mut max, mut i) = (0, 0);
            while i < todas.len() {
                if todas[i].len() > max { max = todas[i].len(); }
                i += 1;
            }
            max
        };

        #[derive(Debug, Clone, Copy, PartialEq, Eq)]
        pub enum Keyword { $($variante),* }

        impl Keyword {
            /// El texto en mayúsculas, tal como lo escribe Oracle.
            pub fn as_str(self) -> &'static str {
                match self { $(Keyword::$variante => $texto),* }
            }
        }

        /// La palabra clave de `texto`, sin distinguir mayúsculas; `None` si no es una.
        pub fn keyword(texto: &str) -> Option<Keyword> {
            if texto.len() > MAS_LARGA {
                return None; // no vale la pena pasar a mayúsculas un identificador largo
            }
            match texto.to_ascii_uppercase().as_str() {
                $($texto => Some(Keyword::$variante),)*
                _ => None,
            }
        }
    };
}

keywords! {
    Create => "CREATE", Or => "OR", Replace => "REPLACE",
    Editionable => "EDITIONABLE", Noneditionable => "NONEDITIONABLE",
    Package => "PACKAGE", Body => "BODY", Procedure => "PROCEDURE", Function => "FUNCTION",
    Return => "RETURN", Is => "IS", As => "AS", Begin => "BEGIN", End => "END", Declare => "DECLARE",
    Type => "TYPE", Subtype => "SUBTYPE", Record => "RECORD", Table => "TABLE", Of => "OF",
    Index => "INDEX", By => "BY", Varray => "VARRAY", Ref => "REF", Cursor => "CURSOR",
    Rowtype => "ROWTYPE", Constant => "CONSTANT", Default => "DEFAULT", Not => "NOT", Null => "NULL",
    In => "IN", Out => "OUT", Nocopy => "NOCOPY", Exception => "EXCEPTION", Pragma => "PRAGMA",
    Authid => "AUTHID", CurrentUser => "CURRENT_USER", Definer => "DEFINER",
    Deterministic => "DETERMINISTIC", Pipelined => "PIPELINED", ResultCache => "RESULT_CACHE",
    ParallelEnable => "PARALLEL_ENABLE", View => "VIEW", Sequence => "SEQUENCE", Trigger => "TRIGGER",
    Alter => "ALTER", Add => "ADD", Constraint => "CONSTRAINT", Primary => "PRIMARY", Key => "KEY",
    Foreign => "FOREIGN", References => "REFERENCES", Unique => "UNIQUE", Check => "CHECK",
    Start => "START", With => "WITH", Increment => "INCREMENT", Before => "BEFORE", After => "AFTER",
    Instead => "INSTEAD", For => "FOR", Each => "EACH", Row => "ROW", On => "ON",
    Date => "DATE", Timestamp => "TIMESTAMP", Interval => "INTERVAL",
    // Para el balance de bloques (no están en la tabla de LEXER-SPEC.md).
    If => "IF", Loop => "LOOP", Case => "CASE", Then => "THEN", Else => "ELSE",
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn la_mas_larga_cubre_la_tabla() {
        assert_eq!(keyword("noneditionable"), Some(Keyword::Noneditionable));
        assert_eq!(keyword("PARALLEL_ENABLE"), Some(Keyword::ParallelEnable));
        assert_eq!(Keyword::CurrentUser.as_str(), "CURRENT_USER");
        assert_eq!(keyword("pck_cobros"), None);
    }
}
