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

## Códigos

| Código | Severidad | Qué es |
|---|---|---|
| L001 | error | Comentario de bloque sin cerrar (marca el `/*`) |
| L002 | error | Texto entre comillas sin cerrar (marca la apertura: `'`, `N'` o `q'[`) |
| L003 | error | Identificador entre comillas sin cerrar (corta en el fin de línea) |
| L004 | error | Carácter no reconocido |
| L005 | error | Delimitador de `q'…'` inválido |
| L006 | error | Número mal formado (`1.2.3`) |
| L007 | advertencia | Identificador de más de 128 bytes |
| L008 | advertencia | Identificador entre comillas vacío |
| B001 | error | Bloque o paréntesis sin cerrar (marca la apertura) |
| B002 | error | Cierre sin apertura |
| B003 | error | Cierre que no corresponde (`LOOP … END IF`) |

El balance no corre si hay L001 o L002: un texto o comentario sin cerrar se traga el resto del archivo. La pila del balance se vacía en cada `/` de SQL*Plus.

## Limitaciones

- `IF` abre un bloque solo al inicio de una sentencia (tras `;`, `THEN`, `ELSE`, `BEGIN`, `LOOP`, `>>`…): en SQL no es reservada y aparece como alias. `LOOP` y `CASE` siempre abren.
- La compilación condicional (`$IF … $END`) no cuenta para el balance: las dos ramas se leen como código.
- Una `e` sin dígito no abre exponente (`then 5else` es válido en Oracle), así que `1e` no se marca.
- `CREATE TYPE … AS OBJECT` y otros DDL fuera de tabla, package, subprograma, trigger y vista no están probados contra el corpus.

## Corpus real

`PLSQL_CORPUS=<carpeta> cargo test --release --test corpus -- --ignored --nocapture`. Lee `.sql .pks .pkb .prc .fnc .trg .vw` (UTF-8, UTF-16 con BOM o Windows-1252), revisa la ida y vuelta y lista los errores agrupados. El corpus nunca entra al repo.

## Compilar

Requisitos: la toolchain de `rust-toolchain.toml` (rustup la instala sola, con el target `wasm32-unknown-unknown`) y `wasm-pack` **0.15.1** (`cargo install wasm-pack --version 0.15.1 --locked`). La misma versión está fijada en CI.

```sh
cd plsql
cargo fmt --check && cargo clippy -- -D warnings && cargo test
cd ../web && npm run plsql   # regenera web/src/app/plsql/pkg
```

El paquete generado (`web/src/app/plsql/pkg/`) **se versiona**: quien no toca `plsql/` no necesita Rust para compilar la web, la API ni el contenedor. Si cambias `plsql/`, regenera el paquete y súbelo en el mismo commit; CI revisa que no difiera. `wasm-opt` está desactivado para que el `.wasm` salga igual en Windows y en Linux.
