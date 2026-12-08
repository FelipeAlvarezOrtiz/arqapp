use plsql::lexer::tokenize;
use plsql::tablas::{Tabla, extraer_tablas};

fn t(src: &str) -> Vec<Tabla> {
    extraer_tablas(src, &tokenize(src).0)
}

fn una(src: &str) -> (Option<String>, String, String) {
    let mut v = t(src);
    assert_eq!(v.len(), 1, "{src}");
    let x = v.remove(0);
    (x.esquema, x.nombre, x.columnas)
}

#[test]
fn tabla_simple() {
    let (e, n, c) = una(
        "CREATE TABLE poliza (id NUMBER(10) NOT NULL, rut VARCHAR2(12 CHAR), CONSTRAINT pk_poliza PRIMARY KEY (id));",
    );
    assert_eq!(e, None);
    assert_eq!(n, "poliza");
    assert_eq!(c, "id NUMBER(10)\nrut VARCHAR2(12 CHAR)");
}

#[test]
fn tipos_compuestos() {
    let (_, _, c) = una(
        "create table x (\n  monto NUMBER(10,2),\n  ts TIMESTAMP(6)   WITH TIME ZONE,\n  fecha DATE DEFAULT SYSDATE\n)",
    );
    assert_eq!(
        c,
        "monto NUMBER(10,2)\nts TIMESTAMP(6) WITH TIME ZONE\nfecha DATE"
    );
}

#[test]
fn varias_tablas() {
    let src = "CREATE TABLE a (id NUMBER);\nCREATE OR REPLACE PACKAGE p AS PROCEDURE x; END p;\n/\nCREATE TABLE b (id NUMBER);";
    let nombres: Vec<String> = t(src).into_iter().map(|x| x.nombre).collect();
    assert_eq!(nombres, ["a", "b"]);
}

#[test]
fn quoted_y_temporal() {
    let (_, n, c) =
        una("CREATE GLOBAL TEMPORARY TABLE \"Mi Tabla\" (\"Col A\" CHAR(1)) ON COMMIT DELETE ROWS");
    assert_eq!(n, "Mi Tabla");
    assert_eq!(c, "Col A CHAR(1)");
    assert_eq!(
        una("CREATE PRIVATE TEMPORARY TABLE ora$ptt_x (id NUMBER)").1,
        "ora$ptt_x"
    );
}

#[test]
fn esquema_calificado() {
    assert_eq!(
        una("CREATE TABLE PORTAL.poliza (id NUMBER)").0.as_deref(),
        Some("PORTAL")
    );
    let (e, n, _) = una("CREATE TABLE \"lmweb\".\"Poliza\" (id NUMBER)");
    assert_eq!((e.as_deref(), n.as_str()), (Some("lmweb"), "Poliza"));
}

#[test]
fn ctas() {
    assert_eq!(una("CREATE TABLE t AS SELECT * FROM x").2, "");
}

#[test]
fn sin_tablas() {
    assert!(t(include_str!("../samples/package.sql")).is_empty());
    assert!(t("CREATE TABLE").is_empty());
}

#[test]
fn columna_virtual_y_cortes() {
    let (_, _, c) = una(
        "CREATE TABLE t (a NUMBER CONSTRAINT nn NOT NULL ENABLE, b NUMBER GENERATED ALWAYS AS (a*2) VIRTUAL, c VARCHAR2(10) COLLATE BINARY_CI, d AS (a+1), SUPPLEMENTAL LOG DATA (ALL) COLUMNS)",
    );
    assert_eq!(c, "a NUMBER\nb NUMBER\nc VARCHAR2(10)\nd");
}

#[test]
fn tablas_json() {
    let json: serde_json::Value =
        serde_json::from_str(&plsql::tablas("CREATE TABLE s.t (id NUMBER)")).unwrap();
    assert_eq!(
        json,
        serde_json::json!([{ "esquema": "s", "nombre": "t", "columnas": "id NUMBER" }])
    );
    let json: serde_json::Value =
        serde_json::from_str(&plsql::tablas("CREATE TABLE t (id NUMBER)")).unwrap();
    assert_eq!(json[0]["esquema"], serde_json::Value::Null);
}
