# 0017. Validador de sintaxis PL/SQL en Rust, compilado a WASM

Fecha: 2026-12-06 · Estado: aceptada

## Contexto

Al crear una tabla o pegar un package o una function, se quiere saber al instante si el texto tiene errores de sintaxis. No se trata de compilarlo ni de conectarse a Oracle: basta con detectar que algo quedó mal escrito o sin cerrar. Hoy la app no valida PL/SQL en ninguna parte, y el paquete para la IA genera DDL sin revisarlo.

El ADR 0010 dejó el parser en Rust fuera del MVP porque solo se justificaba por aprendizaje. Ahora hay un caso de uso propio, y el usuario quiere Rust en el proyecto. La IA escribe el código y el usuario decide y revisa; el objetivo es entender el lenguaje y para qué sirve, no escribirlo a mano.

`LEXER-SPEC.md` (en la carpeta de diseño, fuera del repo) ya describe el lexer M1: tokens con posición, diagnósticos L001–L008 y una librería sin E/S, pensada para compilarse a WASM.

## Decisión

- **Una librería Rust en `plsql/`** (crate `plsql`, `crate-type = ["cdylib", "rlib"]`, sin E/S) que se compila a WASM con `wasm-bindgen` y `wasm-pack build --target web`. Expone una sola función, `validar(texto) -> diagnósticos`. Cada diagnóstico tiene `severity`, `code`, `message`, `line`, `col` y `len`. Ese contrato es estable, como pide PROYECTO.md §11.
- **Corre en el navegador.** Valida mientras se escribe (con un retardo corto entre teclas) y sin llamar a la API. Rust calza aquí porque es un parser rápido que recibe entrada no confiable, sin `panic!` y con un binario pequeño, y porque la misma librería sirve después como CLI o desde la API sin reescribirla.
- **Alcance, por etapas:**
  1. Lexer M1 según `LEXER-SPEC.md` (L001–L008).
  2. Balance de bloques sobre los tokens: cada `BEGIN`, `IF`, `LOOP`, `CASE`, `PACKAGE`/`FUNCTION`/`PROCEDURE … END` y paréntesis debe tener su cierre. Usa códigos nuevos con prefijo `B`: bloque sin cerrar, cierre sin apertura y cierre que no corresponde.
  3. M2: `CREATE TABLE`, índices y constraints con su gramática completa.

  La gramática completa de los cuerpos de package y functions no se escribe a mano. Si hace falta, el respaldo es la gramática PL/SQL de ANTLR (`grammars-v4`) en la API, y eso se decide en otro ADR.
- **En la interfaz:** una pantalla propia, `/plsql` ("Validar PL/SQL"), con el texto, la lista de errores y la línea marcada. El WASM se carga solo al abrir esa pantalla, como `rte.css`, para no pesar en el bundle inicial.
- **CSP:** se agrega `'wasm-unsafe-eval'` a `script-src` en `api/Program.cs`. Solo permite compilar WASM; `eval` de JavaScript sigue bloqueado.
- **El paquete generado se versiona en el repo**, como el cliente de la API (`web/src/app/api`). Así `npm run build`, `dotnet build` y el `Dockerfile` no necesitan Rust. La toolchain queda fijada con `rust-toolchain.toml`, y la versión de `wasm-pack` también.
- **CI:** un job `plsql` con `cargo fmt --check`, `cargo clippy -- -D warnings`, `cargo test` y `wasm-pack build`, que además revisa que el paquete versionado no cambió (`git diff --exit-code`).
- **Pruebas:** las de `LEXER-SPEC.md` (unitarias con `insta`, ida y vuelta, robustez con un error de cada tipo), más casos de balance. El corpus real nunca va al repo: se usa `PLSQL_CORPUS` con `cargo test -- --ignored`.

## Consecuencias

- Rust entra al repo con su CI. Quien solo toca .NET o Angular no necesita instalarlo, salvo que cambie `plsql/`.
- La CSP se afloja en un punto acotado.
- La validación es solo sintáctica y parcial hasta M2: no detecta columnas inexistentes, tipos mal usados ni errores dentro de un cuerpo que esté balanceado. La pantalla debe decirlo, para que nadie lo tome por un compilador.
- Queda fuera, por ahora: integración con el MCP o con el paquete para la IA, la CLI como herramienta para la IA, el coloreado de sintaxis en el editor y el análisis semántico.
- Riesgos a comprobar en el primer paso, antes de escribir el lexer completo:
  - **Carga del WASM:** que `@angular/build` (esbuild) cargue el `.wasm` que genera `wasm-pack`. Si `new URL(…, import.meta.url)` no funciona, el `.wasm` se copia como asset y su URL se pasa a `init()`.
  - **Build reproducible:** que el `.wasm` salga idéntico en local y en CI. Si no, el chequeo de CI compara solo el `.js` y el `.d.ts`.
- El ADR 0010 sigue vigente para el MVP. Este lo retoma después.
