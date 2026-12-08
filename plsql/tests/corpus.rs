//! Corpus real, siempre local y fuera del repo: `PLSQL_CORPUS=<carpeta> cargo test -- --ignored`.
//! Sin la variable, la prueba no hace nada.

mod common;

use common::ida_y_vuelta;
use plsql::diag::Severity;
use plsql::lexer::tokenize;
use std::path::{Path, PathBuf};

const EXTENSIONES: [&str; 7] = ["sql", "pks", "pkb", "prc", "fnc", "trg", "vw"];

fn archivos(dir: &Path, salida: &mut Vec<PathBuf>) {
    let Ok(entradas) = std::fs::read_dir(dir) else {
        return;
    };
    for e in entradas.flatten() {
        let p = e.path();
        if p.is_dir() {
            archivos(&p, salida);
        } else if p
            .extension()
            .and_then(|x| x.to_str())
            .is_some_and(|x| EXTENSIONES.contains(&x.to_ascii_lowercase().as_str()))
        {
            salida.push(p);
        }
    }
}

/// Los scripts exportados vienen en UTF-16 (con BOM), UTF-8 o Windows-1252. En la web el texto
/// llega ya decodificado; esto es solo para leer el corpus. Latin-1 cubre la Ñ y las tildes de 1252.
fn decodificar(bytes: &[u8]) -> String {
    let utf16 = |par: fn([u8; 2]) -> u16| {
        let unidades: Vec<u16> = bytes[2..]
            .as_chunks::<2>()
            .0
            .iter()
            .map(|&c| par(c))
            .collect();
        String::from_utf16_lossy(&unidades)
    };
    match bytes {
        [0xFF, 0xFE, ..] => utf16(u16::from_le_bytes),
        [0xFE, 0xFF, ..] => utf16(u16::from_be_bytes),
        _ => String::from_utf8(bytes.to_vec())
            .unwrap_or_else(|_| bytes.iter().map(|&b| b as char).collect()),
    }
}

#[test]
#[ignore]
fn corpus() {
    let Ok(raiz) = std::env::var("PLSQL_CORPUS") else {
        return;
    };
    let mut lista = Vec::new();
    archivos(Path::new(&raiz), &mut lista);
    let mut fallas = Vec::new();
    for p in &lista {
        let Ok(bytes) = std::fs::read(p) else {
            continue;
        };
        let src = decodificar(&bytes);
        ida_y_vuelta(&src);
        for d in tokenize(&src)
            .1
            .iter()
            .filter(|d| d.severity == Severity::Error)
        {
            let linea = src[..d.span.start as usize].matches('\n').count() + 1;
            fallas.push(format!("{}:{linea} {} {}", p.display(), d.code, d.message));
        }
    }
    println!("{} archivos, {} errores", lista.len(), fallas.len());
    // Resumen por código y mensaje (el de L004 trae el carácter), de mayor a menor.
    let mut resumen = std::collections::BTreeMap::<String, (usize, &str)>::new();
    for f in &fallas {
        let clave = f.split_once(' ').map_or(f.as_str(), |(_, r)| r);
        let e = resumen.entry(clave.to_string()).or_insert((0, f.as_str()));
        e.0 += 1;
    }
    let mut resumen: Vec<_> = resumen.into_iter().collect();
    resumen.sort_by_key(|(_, (n, _))| std::cmp::Reverse(*n));
    for (clave, (n, ejemplo)) in resumen.iter().take(20) {
        println!("{n:>7}  {clave}  (p. ej. {ejemplo})");
    }
    assert!(
        fallas.is_empty(),
        "{}",
        fallas
            .iter()
            .take(50)
            .cloned()
            .collect::<Vec<_>>()
            .join("\n")
    );
}
