//! Números: un autómata finito determinista explícito (LEXER-SPEC.md, paso 5).
//!
//! | Estado       | dígito     | `.`       | `e`/`E` | `+`/`-`  | `f`/`F` | `d`/`D` | otro      |
//! |--------------|------------|-----------|---------|----------|---------|---------|-----------|
//! | PuntoInicial | Fraccion   | —         | —       | —        | —       | —       | (no pasa) |
//! | Entero ✔     | Entero     | Fraccion* | Exp     | fin      | Float   | Double  | fin       |
//! | Fraccion ✔   | Fraccion   | fin**     | Exp     | fin      | Float   | Double  | fin       |
//! | Exp          | ExpDigitos | L006      | L006    | ExpSigno | L006    | L006    | L006      |
//! | ExpSigno     | ExpDigitos | L006      | L006    | L006     | L006    | L006    | L006      |
//! | ExpDigitos ✔ | ExpDigitos | fin       | fin     | fin      | Float   | Double  | fin       |
//!
//! ✔ = aceptación. Float y Double aceptan y terminan.
//! \* Si al `.` lo sigue otro `.`, es un rango (`1..10`): el número termina en `1`.
//! \** Si al `.` lo sigue un dígito (`1.2.3`), es un número mal formado: se consume entero y es L006.

use crate::cursor::Cursor;
use crate::token::TokenKind;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Estado {
    PuntoInicial,
    Entero,
    Fraccion,
    Exp,
    ExpSigno,
    ExpDigitos,
}

/// Resultado del autómata: el tipo de token y si quedó mal formado (L006).
pub struct Numero {
    pub kind: TokenKind,
    pub mal_formado: bool,
}

/// Recorre el número desde `inicial` (ya consumido su primer carácter) hasta su último carácter.
pub fn numero(cursor: &mut Cursor, inicial: Estado) -> Numero {
    use Estado::*;
    let ok = |kind| Numero {
        kind,
        mal_formado: false,
    };
    let mal = Numero {
        kind: TokenKind::Decimal,
        mal_formado: true,
    };
    let mut estado = inicial;
    loop {
        let c = cursor.peek();
        let digito = c.is_some_and(|c| c.is_ascii_digit());
        estado = match (estado, c) {
            (Entero, _) if digito => Entero,
            (PuntoInicial | Fraccion, _) if digito => Fraccion,
            (Exp | ExpSigno | ExpDigitos, _) if digito => ExpDigitos,

            (Entero, Some('.')) if cursor.peek_nth(1) != Some('.') => Fraccion,
            (Fraccion, Some('.')) if cursor.peek_nth(1).is_some_and(|c| c.is_ascii_digit()) => {
                while cursor.peek() == Some('.')
                    && cursor.peek_nth(1).is_some_and(|c| c.is_ascii_digit())
                {
                    cursor.bump();
                    cursor.eat_while(|c| c.is_ascii_digit());
                }
                return mal;
            }

            (Entero | Fraccion, Some('e' | 'E')) => Exp,
            (Exp, Some('+' | '-')) => ExpSigno,

            (Entero | Fraccion | ExpDigitos, Some('f' | 'F')) => {
                cursor.bump();
                return ok(TokenKind::BinaryFloat);
            }
            (Entero | Fraccion | ExpDigitos, Some('d' | 'D')) => {
                cursor.bump();
                return ok(TokenKind::BinaryDouble);
            }

            (Entero, _) => return ok(TokenKind::Integer),
            (Fraccion | ExpDigitos, _) => return ok(TokenKind::Decimal),
            (PuntoInicial | Exp | ExpSigno, _) => return mal,
        };
        cursor.bump();
    }
}
