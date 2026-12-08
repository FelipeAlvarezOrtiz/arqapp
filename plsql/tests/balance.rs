use plsql::balance::balance;
use plsql::lexer::tokenize;

/// Diagnósticos de balance como (código, texto marcado).
fn b(src: &str) -> Vec<(&'static str, String)> {
    let (tokens, _) = tokenize(src);
    balance(&tokens)
        .into_iter()
        .map(|d| {
            (
                d.code,
                src[d.span.start as usize..d.span.end as usize].to_string(),
            )
        })
        .collect()
}

fn limpio(src: &str) {
    assert_eq!(b(src), [], "{src}");
}

#[test]
fn bloques_limpios() {
    limpio(
        "CREATE OR REPLACE FUNCTION f(p IN NUMBER) RETURN NUMBER IS\n  v NUMBER;\nBEGIN\n  RETURN p;\nEND f;\n/",
    );
    limpio("CREATE PACKAGE pck AS\n  PROCEDURE x;\n  FUNCTION y RETURN NUMBER;\nEND pck;\n/");
    limpio(
        "CREATE OR REPLACE PACKAGE BODY pck IS\n  PROCEDURE x IS BEGIN NULL; END x;\n  FUNCTION y RETURN NUMBER IS BEGIN RETURN 1; END y;\nBEGIN\n  x;\nEND pck;\n/",
    );
    limpio(
        "CREATE OR REPLACE TRIGGER t BEFORE INSERT ON x FOR EACH ROW\nDECLARE\n  v NUMBER;\nBEGIN\n  :NEW.id := 1;\nEND;\n/",
    );
    limpio("CREATE TABLE t (id NUMBER(10,2), CONSTRAINT pk PRIMARY KEY (id));");
    limpio(
        "BEGIN FOR i IN 1..10 LOOP IF i > 1 THEN NULL; ELSIF i = 0 THEN NULL; ELSE NULL; END IF; END LOOP; END;",
    );
    limpio(include_str!("../samples/package.sql"));
}

#[test]
fn end_if_no_abre() {
    limpio("IF a THEN NULL; END IF;");
}

#[test]
fn case_expresion_cierra_con_end() {
    limpio("BEGIN x := CASE WHEN a THEN 1 END; END;");
    limpio("BEGIN CASE a WHEN 1 THEN NULL; END CASE; END;");
}

#[test]
fn balance_ignora_textos_y_comentarios() {
    limpio("BEGIN v := 'END IF ('; -- END\n /* ) BEGIN */ END;");
}

#[test]
fn slash_reinicia_pila() {
    assert_eq!(
        b("BEGIN NULL;\n/\nBEGIN NULL; END;\n/"),
        [("B001", "BEGIN".into())]
    );
}

#[test]
fn b001_bloque_sin_cerrar() {
    assert_eq!(
        b("BEGIN IF a THEN NULL; END IF;"),
        [("B001", "BEGIN".into())]
    );
    assert_eq!(b("f(a, (b)"), [("B001", "(".into())]);
}

#[test]
fn b002_cierre_sin_apertura() {
    assert_eq!(b("END;"), [("B002", "END".into())]);
    assert_eq!(b("a)"), [("B002", ")".into())]);
}

#[test]
fn b003_cierre_que_no_corresponde() {
    // El IF queda dentro del BEGIN: se avisa en el END y se desapila hasta el BEGIN, sin más avisos.
    assert_eq!(b("BEGIN IF a THEN NULL; END;"), [("B003", "END".into())]);
    assert_eq!(
        b("LOOP NULL; END IF;"),
        [("B003", "END IF".into()), ("B001", "LOOP".into())]
    );
}

#[test]
fn mensajes() {
    let (t, _) = tokenize("BEGIN IF a THEN NULL; END;\nEND;\nIF b THEN");
    let ms: Vec<String> = balance(&t).into_iter().map(|d| d.message).collect();
    assert_eq!(
        ms,
        [
            "Se esperaba END IF y llegó END",
            "END sin apertura",
            "IF sin cerrar (falta END IF)"
        ]
    );
    let (t, _) = tokenize("(a");
    assert_eq!(balance(&t)[0].message, "Paréntesis sin cerrar");
}

#[test]
fn drop_package_no_abre() {
    limpio("DROP PACKAGE pck;\nALTER PACKAGE pck COMPILE;");
}

#[test]
fn compilacion_condicional_no_cuenta() {
    limpio("BEGIN $IF DBMS_DB_VERSION.VER_LE_10 $THEN NULL; $ELSE NULL; $END END;");
}

#[test]
fn sin_balance_con_texto_abierto() {
    let codigos: Vec<&str> = plsql::diagnosticos("BEGIN x := 'abierto")
        .iter()
        .map(|d| d.code)
        .collect();
    assert_eq!(codigos, ["L002"]);
    let codigos: Vec<&str> = plsql::diagnosticos("BEGIN x := 1;")
        .iter()
        .map(|d| d.code)
        .collect();
    assert_eq!(codigos, ["B001"]);
}

#[test]
fn if_como_alias_de_tabla_no_abre() {
    // Del corpus: IF no es reservada en SQL y aparece como alias (`instituciones_fianza if`).
    limpio("BEGIN SELECT if.client INTO v FROM instituciones_fianza if WHERE if.client = 1; END;");
    limpio("BEGIN IF a THEN IF b THEN NULL; ELSE IF c THEN NULL; END IF; END IF; END IF; END;");
    limpio("BEGIN <<l>> IF a THEN NULL; END IF; LOOP IF b THEN EXIT; END IF; END LOOP; END;");
    limpio("BEGIN NULL; EXCEPTION WHEN OTHERS THEN IF a THEN NULL; END IF; END;");
    limpio("IF a THEN NULL; END IF;");
}
