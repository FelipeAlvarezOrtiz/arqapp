# plsql — validador de sintaxis PL/SQL (Rust → WASM)

Librería sin E/S que recibe texto PL/SQL y devuelve diagnósticos. Se compila a WebAssembly y corre en el navegador, en la pantalla `/plsql` de la web. Decisión: [ADR 0017](../docs/adr/0017-validador-plsql-en-rust-wasm.md). Spec del lexer: `LEXER-SPEC.md` (carpeta de diseño). Plan: `docs/superpowers/plans/2026-12-08-validador-plsql.md`.

## Qué valida y qué no

Solo sintaxis básica: comillas, comentarios, números y que cada bloque y paréntesis cierre. No es un compilador: no revisa tablas, columnas ni tipos, ni sentencias mal escritas dentro de un bloque balanceado.

## Contrato

`validar(texto: &str) -> String` devuelve un arreglo JSON, ordenado por posición:

```json
[{ "severity": "error", "code": "L002", "message": "Texto entre comillas sin cerrar", "line": 1, "col": 1, "len": 2 }]
```

`line` y `col` parten en 1; `col` y `len` se cuentan en caracteres (no bytes ni UTF-16). El contrato es estable (PROYECTO.md §11).

## Compilar

Requisitos: la toolchain de `rust-toolchain.toml` (rustup la instala sola, con el target `wasm32-unknown-unknown`) y `wasm-pack` **0.15.1** (`cargo install wasm-pack --version 0.15.1 --locked`). La misma versión está fijada en CI.

```sh
cd plsql
cargo fmt --check && cargo clippy -- -D warnings && cargo test
cd ../web && npm run plsql   # regenera web/src/app/plsql/pkg
```

El paquete generado (`web/src/app/plsql/pkg/`) **se versiona**: quien no toca `plsql/` no necesita Rust para compilar la web, la API ni el contenedor. Si cambias `plsql/`, regenera el paquete y súbelo en el mismo commit; CI revisa que no difiera. `wasm-opt` está desactivado para que el `.wasm` salga igual en Windows y en Linux.
