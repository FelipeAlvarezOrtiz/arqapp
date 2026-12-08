mod common;

use common::ida_y_vuelta;
use plsql::lexer::tokenize;
use plsql::{diagnosticos, validar};

const ERRORES: &str = include_str!("../samples/errores.sql");
const PACKAGE: &str = include_str!("../samples/package.sql");

#[test]
fn robustez_un_error_de_cada_tipo() {
    let mut codigos: Vec<&str> = tokenize(ERRORES).1.iter().map(|d| d.code).collect();
    codigos.extend(tokenize("x := 'sin cerrar").1.iter().map(|d| d.code));
    codigos.sort();
    assert_eq!(
        codigos,
        [
            "L001", "L002", "L003", "L004", "L005", "L006", "L007", "L008"
        ]
    );
    ida_y_vuelta(ERRORES);
}

#[test]
fn package_limpio() {
    assert!(tokenize(PACKAGE).1.is_empty(), "{:?}", tokenize(PACKAGE).1);
    ida_y_vuelta(PACKAGE);
}

#[test]
fn robustez_texto_grande() {
    // ~1 MB con todo tipo de tokens, errores incluidos: sin pánico y con ida y vuelta.
    let trozo = "BEGIN x := 'a''b' || q'[c]' || N'ñ'; y := 1.5e-3 * :b <> &v; -- c\n/* d */ \"Q\" | ¿ 1e <<l>> END;\n/\n";
    let grande = trozo.repeat(1_000_000 / trozo.len());
    ida_y_vuelta(&grande);
}

#[test]
fn diagnosticos_ordenados_con_linea_y_columna() {
    let ds = diagnosticos(ERRORES);
    let pos: Vec<(u32, u32)> = ds.iter().map(|d| (d.line, d.col)).collect();
    let mut ordenadas = pos.clone();
    ordenadas.sort();
    assert_eq!(pos, ordenadas);
    let l006 = ds.iter().find(|d| d.code == "L006").unwrap();
    assert_eq!(
        (l006.line, l006.col, l006.len, l006.severity),
        (3, 17, 5, "error")
    );
    let l008 = ds.iter().find(|d| d.code == "L008").unwrap();
    assert_eq!(l008.severity, "warning");
}

#[test]
fn validar_json() {
    let json: serde_json::Value = serde_json::from_str(&validar("'x")).unwrap();
    let d = &json[0];
    assert_eq!(d["code"], "L002");
    assert_eq!(d["severity"], "error");
    assert_eq!(d["message"], "Texto entre comillas sin cerrar");
    assert_eq!(
        (d["line"].as_u64(), d["col"].as_u64(), d["len"].as_u64()),
        (Some(1), Some(1), Some(1))
    );
    assert_eq!(validar("BEGIN NULL; END;"), "[]");
}

#[test]
fn len_en_caracteres() {
    let ds = diagnosticos("¿");
    assert_eq!((ds[0].col, ds[0].len), (1, 1)); // 2 bytes, un carácter
}
