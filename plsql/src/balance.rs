//! Balance de bloques: cada `BEGIN`, `IF`, `LOOP`, `CASE`, package, subprograma y paréntesis
//! debe tener su cierre. Recorre solo los tokens que no son trivia: un `END` dentro de un texto
//! o de un comentario no cuenta, porque ahí es parte de un solo token.
//!
//! - B001: bloque sin cerrar (se marca la apertura).
//! - B002: cierre sin apertura.
//! - B003: cierre que no corresponde; si la apertura esperada está más abajo, se desapila hasta
//!   ella sin más avisos, y si no está, se ignora el cierre.
//!
//! La pila se vacía en cada `/` de SQL*Plus, así un error no contamina el bloque siguiente.

use crate::diag::{Diagnostic, Severity};
use crate::keywords::Keyword as K;
use crate::span::Span;
use crate::token::{Token, TokenKind};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Tipo {
    Begin,
    Declare,
    Subprograma,
    Package,
    If,
    Loop,
    Case,
    Paren,
}

impl Tipo {
    fn cierre(self) -> &'static str {
        match self {
            Tipo::If => "END IF",
            Tipo::Loop => "END LOOP",
            Tipo::Case => "END CASE",
            Tipo::Paren => ")",
            Tipo::Begin | Tipo::Declare | Tipo::Subprograma | Tipo::Package => "END",
        }
    }

    fn de(k: K) -> Option<Tipo> {
        match k {
            K::If => Some(Tipo::If),
            K::Loop => Some(Tipo::Loop),
            K::Case => Some(Tipo::Case),
            _ => None,
        }
    }
}

struct Marco {
    tipo: Tipo,
    /// Texto de la apertura para el mensaje: "BEGIN", "IF", "PROCEDURE"…
    apertura: &'static str,
    span: Span,
    /// `DECLARE`, un subprograma o un package ya absorbieron su `BEGIN` (no se apila otro marco).
    con_begin: bool,
}

#[derive(Default)]
struct Pila {
    marcos: Vec<Marco>,
    diags: Vec<Diagnostic>,
}

impl Pila {
    fn abrir(&mut self, tipo: Tipo, apertura: &'static str, span: Span) {
        self.marcos.push(Marco {
            tipo,
            apertura,
            span,
            con_begin: false,
        });
    }

    fn error(&mut self, code: &'static str, message: String, span: Span) {
        self.diags.push(Diagnostic {
            severity: Severity::Error,
            code,
            message,
            span,
        });
    }

    fn cerrar(&mut self, esperados: &[Tipo], cierre: &str, span: Span) {
        let Some(tope) = self.marcos.last() else {
            let message = if cierre == ")" {
                "Paréntesis de cierre sin apertura".to_string()
            } else {
                format!("{cierre} sin apertura")
            };
            return self.error("B002", message, span);
        };
        if esperados.contains(&tope.tipo) {
            self.marcos.pop();
            return;
        }
        let message = format!("Se esperaba {} y llegó {cierre}", tope.tipo.cierre());
        self.error("B003", message, span);
        if let Some(j) = self
            .marcos
            .iter()
            .rposition(|m| esperados.contains(&m.tipo))
        {
            self.marcos.truncate(j);
        }
    }

    /// Lo que queda abierto es B001, en orden de aparición.
    fn vaciar(&mut self) {
        for m in std::mem::take(&mut self.marcos) {
            let message = if m.tipo == Tipo::Paren {
                "Paréntesis sin cerrar".to_string()
            } else {
                format!("{} sin cerrar (falta {})", m.apertura, m.tipo.cierre())
            };
            self.error("B001", message, m.span);
        }
    }
}

/// Diagnósticos B001–B003 sobre los tokens de `tokenize`.
pub fn balance(tokens: &[Token]) -> Vec<Diagnostic> {
    use TokenKind::*;
    let sig: Vec<&Token> = tokens.iter().filter(|t| !t.kind.is_trivia()).collect();
    let mut pila = Pila::default();
    // `PROCEDURE`/`FUNCTION` vistos: con `IS`/`AS` abren un subprograma; con `;` eran una declaración.
    let mut subprograma: Option<(&'static str, Span)> = None;
    let mut i = 0;
    while let Some(t) = sig.get(i) {
        let anterior = i.checked_sub(1).and_then(|j| sig.get(j)).map(|t| t.kind);
        match t.kind {
            LParen => pila.abrir(Tipo::Paren, "(", t.span),
            RParen => pila.cerrar(&[Tipo::Paren], ")", t.span),
            // IF solo abre al inicio de una sentencia: en SQL no es reservada y puede ser un alias
            // (`FROM instituciones_fianza if`, del corpus real).
            Keyword(K::If) if !inicio_de_sentencia(anterior) => {}
            Keyword(k @ (K::If | K::Loop | K::Case)) if anterior != Some(Keyword(K::End)) => {
                if let Some(tipo) = Tipo::de(k) {
                    pila.abrir(tipo, k.as_str(), t.span);
                }
            }
            // Solo `CREATE [OR REPLACE] [EDITIONABLE] PACKAGE`: `DROP PACKAGE` y `ALTER PACKAGE` no abren.
            Keyword(K::Package)
                if matches!(
                    anterior,
                    Some(Keyword(
                        K::Create | K::Replace | K::Editionable | K::Noneditionable
                    ))
                ) =>
            {
                pila.abrir(Tipo::Package, "PACKAGE", t.span)
            }
            Keyword(k @ (K::Procedure | K::Function)) => subprograma = Some((k.as_str(), t.span)),
            Keyword(K::Is | K::As) => {
                if let Some((apertura, span)) = subprograma.take() {
                    pila.abrir(Tipo::Subprograma, apertura, span);
                }
            }
            Semicolon => subprograma = None,
            Keyword(K::Declare) => pila.abrir(Tipo::Declare, "DECLARE", t.span),
            Keyword(K::Begin) => match pila.marcos.last_mut() {
                Some(m)
                    if matches!(m.tipo, Tipo::Declare | Tipo::Subprograma | Tipo::Package)
                        && !m.con_begin =>
                {
                    m.con_begin = true
                }
                _ => pila.abrir(Tipo::Begin, "BEGIN", t.span),
            },
            Keyword(K::End) => {
                let siguiente = sig.get(i + 1);
                match siguiente.and_then(|s| match s.kind {
                    Keyword(k) => Tipo::de(k).map(|tipo| (tipo, s.span.end)),
                    _ => None,
                }) {
                    // `END IF`, `END LOOP`, `END CASE`: cierran ese bloque y consumen la palabra.
                    Some((tipo, fin)) => {
                        pila.cerrar(&[tipo], tipo.cierre(), Span::new(t.span.start, fin));
                        i += 1;
                    }
                    None => pila.cerrar(
                        &[
                            Tipo::Begin,
                            Tipo::Declare,
                            Tipo::Subprograma,
                            Tipo::Package,
                            Tipo::Case,
                        ],
                        "END",
                        t.span,
                    ),
                }
            }
            SlashTerminator | Eof => {
                pila.vaciar();
                subprograma = None;
            }
            _ => {}
        }
        i += 1;
    }
    pila.diags
}

/// Lo que puede preceder a una sentencia PL/SQL.
fn inicio_de_sentencia(anterior: Option<TokenKind>) -> bool {
    use TokenKind::*;
    matches!(
        anterior,
        None | Some(
            Semicolon
                | LabelClose
                | Directive
                | Keyword(
                    K::Then
                        | K::Else
                        | K::Begin
                        | K::Loop
                        | K::Declare
                        | K::Exception
                        | K::Is
                        | K::As
                )
        )
    )
}
