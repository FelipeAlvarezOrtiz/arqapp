# Validador de sintaxis PL/SQL en Rust (WASM) · Plan de implementación

> **Para agentes:** sub-skill requerida: superpowers:subagent-driven-development (recomendada) o superpowers:executing-plans, tarea por tarea. Los pasos usan casillas (`- [ ]`).
> **Aquí sí hay pruebas, pero solo en Rust.** Lo exigen `LEXER-SPEC.md` y el ADR 0017: `cargo test` en verde y la prueba de ida y vuelta desde el paso 2. Es una excepción acotada a "sin pruebas nuevas", que se mantiene para Angular y .NET: el front se valida a mano en el navegador. En el front se invocan `modern-web-guidance`, `angular-developer` y `typescript-advanced-types`.

**Objetivo:** que en una pantalla de la app se pegue PL/SQL (un `CREATE TABLE`, un package, una function) y, mientras se escribe, se vean los errores de sintaxis básicos con línea y columna, sin Oracle y sin ir al servidor. Además, que al crear una tabla en el editor web, o desde su panel, se pegue su `CREATE TABLE` y se llenen el nombre y las columnas con sus tipos. Va de a una tabla.

**Arquitectura:** el crate `plsql/` (en Rust, sin E/S) expone `validar(texto) -> JSON`, que hace dos pasadas: el lexer M1 (L001–L008) y el balance de bloques sobre los tokens (B001–B003). `wasm-pack` lo compila a WASM. El paquete generado se versiona en `web/src/app/plsql/pkg/`, así `npm run build`, `dotnet build` y el `Dockerfile` no necesitan Rust. La pantalla `/plsql` carga el `.wasm` como asset, solo al abrirla.

**Stack:** Rust 1.100 (`wasm32-unknown-unknown`), `wasm-bindgen`, `serde` y `serde_json`, `insta` (solo en pruebas), `wasm-pack`, Angular (signals).

**Spec:** `docs/adr/0017-validador-plsql-en-rust-wasm.md` (manda) y `../LEXER-SPEC.md` (detalle del lexer, pasos 1 a 9). Donde no coinciden, manda el ADR: un solo crate `plsql` en vez del workspace `plsql-lexer` + `plsql-cli`, y sin CLI.

---

## Alcance

### Objetivos

1. **Para el usuario:** detectar al instante lo mal escrito o sin cerrar (comillas, comentarios, números, `BEGIN`/`END`, `IF`, `LOOP`, `CASE`, paréntesis), con línea y columna, y un clic que lleva al error.
2. **Para el proyecto:** que entre Rust con su CI y el contrato JSON estable de PROYECTO.md §11, que luego sirve para la CLI, la API o el MCP sin reescribir nada.
3. **Del PL/SQL al modelo, en la web:** al diseñar, si ya existe el script de una tabla, pegarlo al crearla (o en su panel) y obtener sus columnas sin escribirlas a mano. Va de a una tabla y no toca el MCP.
4. **Para el portfolio:** el autómata de números explícito, el parser sin `panic!` ante entrada no confiable y la explicación de por qué Rust calza en cada punto (préstamos y *slices* sin copiar texto, `match` exhaustivo, un binario WASM chico).

### Qué entra

- El lexer M1 completo según `LEXER-SPEC.md`, pasos 1 a 9, con los diagnósticos L001–L008.
- El balance de bloques, con los diagnósticos B001–B003 (algoritmo en la Task 9).
- `validar(texto) -> String` (JSON) compilado a WASM, y el paquete versionado.
- La pantalla `/plsql` ("Validar PL/SQL"), con el enlace en el menú, la lista de errores, el error marcado en el texto y el aviso de alcance.
- La CSP con `'wasm-unsafe-eval'`.
- El job `plsql` en CI: fmt, clippy, test, build del WASM y la revisión de que el paquete versionado no cambió.
- La prueba con el corpus local (`PLSQL_CORPUS`, `#[ignore]`).
- **Del PL/SQL a una tabla** (Task 10): `tablas(texto)` en Rust, que saca el esquema, el nombre y las columnas (`NOMBRE tipo`) del `CREATE TABLE`. En la web, "Importar desde PL/SQL" al crear una tabla y en el panel de una tabla existente (reemplaza sus columnas), con una pantalla de errores. Si el esquema es otro, avisa y ofrece importar igual o ir a la BD de ese esquema. Es atómico: una sola llamada a la API que ya existe, y nada se aplica si hay errores.

> **Cambia una decisión.** El diseño del MVP (§2, "Fuera") y CLAUDE.md dicen que no hay importador de DDL en la interfaz y que el insumo de BD llega por MCP. Lo pidió el usuario el 2026-12-08, y como el MVP ya cerró, este plan lo revierte de forma acotada: una tabla a la vez, solo columnas con su tipo y solo en la web. El MCP queda igual: carga el as-is desde un repositorio que se asume válido. Se anota en el ADR 0017 y en CLAUDE.md (Task 10, Step 6).

### Qué queda fuera de este plan

- **M2:** la gramática completa de `CREATE TABLE`, índices y constraints. Va en un plan propio cuando este cierre.
- **En la importación:** constraints, PK, FK y relaciones `fk`, `DEFAULT` y `NOT NULL`, comentarios de columna, `ALTER TABLE`, vistas y otros objetos. Tampoco importa varias tablas de una vez, ni migra una tabla a otra BD o crea BDs: eso se hace a mano.
- **El lexer en el MCP** (validar lo que carga `cargar-asis`): queda para otra iteración.
- La gramática de los cuerpos de package y functions, que se respalda con ANTLR en la API si hace falta (requiere otro ADR).
- La CLI `plsql lex` y sus `--stats` (pasos 10 y 11 de la spec, salvo la prueba con el corpus).
- La integración con el MCP y con el paquete para la IA, el coloreado de sintaxis, el análisis semántico y el *fuzzing* (opcional en el paso 9).

### Limitaciones conocidas (la pantalla las dice)

- La validación es **solo sintáctica y parcial**. No detecta columnas o tablas inexistentes, tipos mal usados ni sentencias mal formadas dentro de un bloque balanceado: `BEGIN SELEC x; END;` pasa.
- Si hay un comentario, un texto o un identificador entre comillas sin cerrar (L001–L003), **no se revisa el balance**, porque todo lo que sigue quedó dentro de ese token y solo saldrían errores falsos.
- El balance no reconoce `TYPE BODY`, *compound triggers*, subprogramas externos (`AS LANGUAGE C`) ni SQL dinámico dentro de textos, que es correcto porque es texto. Un subprograma con `IS … END` sin `BEGIN` se acepta.
- Las palabras clave no reservadas (`TYPE`, `DATE`…) usadas como nombre se marcan igual como `Keyword`. No genera error en M1, pero importa para M2.
- **Importación:** no es un parser de DDL. Toma lo que está entre los paréntesis de `CREATE TABLE`, separa por las comas de primer nivel y corta el tipo en la primera palabra de constraint. Un `CREATE TABLE … AS SELECT` no trae columnas y es un error. El esquema se toma del nombre calificado (`PORTAL.poliza`); si el script no lo trae, no se puede comparar con el de la BD y se asume el de la BD, avisándolo.

---

## Restricciones globales

- **Crate:** `plsql/` en la raíz de `arqapp/`, con `crate-type = ["cdylib", "rlib"]`. Solo se permiten `wasm-bindgen`, `serde` (derive) y `serde_json`, más `insta` en `[dev-dependencies]`. Sin E/S en la librería.
- **Toolchain:** `plsql/rust-toolchain.toml` con `channel = "1.100"`, `components = ["rustfmt", "clippy"]` y `targets = ["wasm32-unknown-unknown"]`.
- **Contrato (estable):** `validar` devuelve un arreglo JSON de `{ "severity": "error"|"warning", "code": "L001", "message": "…", "line": 1, "col": 1, "len": 3 }`, ordenado por posición. `line` y `col` parten en 1, y `col` y `len` se cuentan en **caracteres** (no en bytes ni en UTF-16).
- **Mensajes** en español (es-CL), con los textos de la tabla 3.3 de `LEXER-SPEC.md` y los de B001–B003 de la Task 9.
- **Nunca `panic!`, `unwrap()` ni indexar sin revisar** con entrada del usuario.
- **Cada paso** cierra con `cargo test`, `cargo clippy -- -D warnings` y `cargo fmt --check` en verde (desde `plsql/`). Además se regenera el paquete con `npm run plsql` (en `web/`) y va en el mismo commit; si no, CI falla.
- **Commits:** uno por paso de la spec, con el mensaje `paso N: …`. Se trabaja en la rama `validador-plsql`.
- **El corpus real nunca va al repo.** En `plsql/samples/` solo van muestras propias o anonimizadas.
- **Front:** standalone y signals, tokens CSS con `light-dark()` (ningún color fijo) y el texto insertado pasa por la interpolación de Angular (nunca `innerHTML`).

## Foco de revisión

1. **Palabras de bloque dentro de un texto o un comentario** (`'BEGIN'`, `-- END IF`, `'('`): no cuentan para el balance, porque el balance solo mira los tokens que no son trivia y un texto es un solo token (Task 9: `balance_ignora_textos_y_comentarios`).
2. **`END IF`, `END LOOP` y `END CASE`:** el `IF` que sigue a `END` no abre un bloque nuevo, y un `END` solo cierra un `CASE` de expresión (Task 9: `end_if_no_abre`, `case_expresion_cierra_con_end`).
3. **Un script con varios bloques separados por `/`:** un error en el primero no contamina los siguientes, porque la pila se vacía en cada `SlashTerminator` (Task 9: `slash_reinicia_pila`).
4. **Tildes, emojis y CRLF:** la columna y el marcado en el texto caen en el carácter correcto. En Rust, `col` cuenta caracteres (Task 2: `col_en_caracteres`). En el front, `aOffset` convierte a índice UTF-16 (Task 1, se valida a mano con `'😀' ||` sin cerrar).
5. **Pegar un archivo grande (~1 MB) y seguir escribiendo:** la pantalla no se congela (retardo de 300 ms y una sola validación en curso), y el lexer nunca entra en pánico (Task 8: `robustez_texto_grande`).
6. **Tipos compuestos al importar:** `NUMBER(10,2)` no se parte en la coma, y `TIMESTAMP(6) WITH TIME ZONE` y `VARCHAR2(100 CHAR)` quedan enteros (Task 10: `tipos_compuestos`).
7. **Una tabla de otro esquema** (`PORTAL.poliza` pegada en la BD de esquema `EMISION`): se avisa y no se importa sin marcar "Importar aquí de todos modos"; si existe la BD `PORTAL` en el diseño, se ofrece ir a ella. La comparación no distingue mayúsculas ni comillas (`"PORTAL"` = `lmweb`) (Task 10: `esquema_calificado` y la pantalla de importación).
8. **Una tabla que ya está en el catálogo global:** al crear se mantiene la consulta de duplicados de `store.crear`, que ofrece usar la pieza existente en vez de duplicarla en el mapa compartido (Task 10, Step 4).

---

### Task 1: Riesgo de carga · el crate mínimo hasta la pantalla (paso 0)

Primero se prueba el camino completo con un `validar` de mentira, antes de escribir el lexer. Es el riesgo principal del ADR.

**Archivos:**
- Crear: `plsql/Cargo.toml`, `plsql/rust-toolchain.toml`, `plsql/src/lib.rs`, `plsql/README.md` (cómo compilar, versión de `wasm-pack`, qué valida y qué no)
- Crear: `web/src/app/plsql/pkg/` (generado), `web/src/app/plsql/validador.ts`, `web/src/app/plsql/plsql.component.ts`
- Modificar: `web/package.json` (script `plsql`), `web/angular.json` (asset), `web/src/app/app.routes.ts`, `web/src/app/shell/shell.component.ts` (enlace e ícono), `api/Program.cs:150` (CSP), `.github/workflows/ci.yml` (job `plsql`)

**Interfaces:**
- Produce (Rust): `#[wasm_bindgen] pub fn validar(texto: &str) -> String` en `lib.rs`. Por ahora devuelve `"[]"`.
- Produce (TS): `type Diagnostico = { severity: 'error' | 'warning'; code: string; message: string; line: number; col: number; len: number }`, `cargarValidador(): Promise<(texto: string) => Diagnostico[]>` (memoizada) y `aOffset(texto: string, line: number, col: number): number` (índice UTF-16 en `texto`; `col` en caracteres, por eso usa `Array.from` en la línea), todas en `validador.ts`.

- [ ] **Step 1:** Crear la rama `validador-plsql`. Ejecutar `rustup target add wasm32-unknown-unknown` y `cargo install wasm-pack --locked`, y anotar la versión instalada en `plsql/README.md` y en el job de CI.
- [ ] **Step 2:** Crear el crate con lo indicado en las restricciones globales. En `Cargo.toml`, `[profile.release]` lleva `panic = "abort"` y `opt-level = "s"`, y `[package.metadata.wasm-pack.profile.release]` lleva `wasm-opt = false`: así no se descarga binaryen y el build es más reproducible.
- [ ] **Step 3:** Agregar el script `"plsql"` en `web/package.json`: `wasm-pack build ../plsql --target web --release --no-pack --out-dir ../web/src/app/plsql/pkg`, y después borrar el `.gitignore` que `wasm-pack` deja en `pkg/` (con `node -e "require('fs').rmSync(…,{force:true})"`). Ejecutar `npm run plsql` y comprobar que salen `plsql.js`, `plsql.d.ts` y `plsql_bg.wasm`.
- [ ] **Step 4:** Revisar que el `.wasm` no traiga rutas locales: `grep -c "Users" web/src/app/plsql/pkg/plsql_bg.wasm` debe dar 0. Si no, agregar `trim-paths = "all"` en `[profile.release]` si es estable en 1.100; si no lo es, anotarlo y seguir con la alternativa de la Task 1, Step 8.
- [ ] **Step 5:** Agregar el asset en `angular.json`: `{ "glob": "plsql_bg.wasm", "input": "src/app/plsql/pkg", "output": "plsql" }`. En `cargarValidador`, ejecutar `await init({ module_or_path: 'plsql/plsql_bg.wasm' })` y devolver `t => JSON.parse(validar(t))`. Se va directo al asset, sin intentar `new URL(…, import.meta.url)` con esbuild.
- [ ] **Step 6:** Crear la pantalla `PlsqlComponent`, en la ruta `plsql` dentro del shell con `loadComponent`, y el enlace "Validar PL/SQL" en el menú, después de Catálogo.
  - Un `<textarea>` (monoespaciado, `spellcheck="false"`) y, al lado o debajo, la lista de diagnósticos (código, `línea:columna`, mensaje, con el ícono según la severidad). Arriba, el resumen: "Sin errores", o "N errores · M advertencias".
  - Al hacer clic en un diagnóstico: `focus()` y `setSelectionRange(aOffset(...), aOffset(...) + len)`.
  - Al escribir: `texto` (signal) y un `setTimeout` de 300 ms que se reinicia en cada tecla; el resultado va a la signal `diagnosticos`. Si el texto está vacío, "Pega PL/SQL para validarlo".
  - Aviso fijo: *"Revisa solo la sintaxis básica: comillas, comentarios, números y que cada bloque y paréntesis cierre. No reemplaza al compilador de Oracle."*
  - Si el WASM no carga, el mensaje "No se pudo cargar el validador." y la consola con el detalle.
- [ ] **Step 7:** CSP: agregar `'wasm-unsafe-eval'` al `script-src` en `api/Program.cs:150`. No tocar nada más de la cabecera.
- [ ] **Step 8:** CI: agregar el job `plsql` en `ci.yml` con `actions/checkout`, `rustup show` (toma el `rust-toolchain.toml`) y la instalación de la versión fija de `wasm-pack`. En `plsql/`, correr `cargo fmt --check`, `cargo clippy -- -D warnings` y `cargo test`. Después, `cd web && npm run plsql` y `git diff --exit-code web/src/app/plsql/pkg`. Si el `.wasm` no sale idéntico en Linux y en Windows, la revisión de diff cubre solo `*.js` y `*.d.ts`, y se deja anotado en `plsql/README.md` (alternativa del ADR).
- [ ] **Step 9:** Verificar `npm run build` en `web/`, `dotnet build arqapp.slnx` y `dotnet test arqapp.slnx` (175).
  - Con `npm start`, abrir `/plsql`: el WASM carga y dice "Sin errores".
  - En el contenedor (`docker compose up -d --build app`, http://localhost:8080), con la CSP real: el WASM carga sin errores de CSP en la consola, y `plsql_bg.wasm` se sirve como `application/wasm`.
  - El bundle inicial no crece (el chunk de `/plsql` va aparte).
- [ ] **Step 10:** Commit `paso 0: crate plsql, WASM versionado, pantalla /plsql, CSP y CI`.

### Task 2: Span, Cursor, posiciones y esqueleto (pasos 1 y 2)

**Archivos:** crear `plsql/src/span.rs`, `cursor.rs`, `token.rs`, `diag.rs`, `lexer.rs`, `plsql/tests/lexer.rs` (integración). Modificar `lib.rs`.

**Interfaces:**
- Produce: `Span { start: u32, end: u32 }` y `Token { kind: TokenKind, span: Span }`, con `TokenKind` completo según la §3.2 de la spec desde ya (las variantes que todavía no se emiten quedan sin usar), `Cursor<'a>` con `peek`, `peek_nth`, `bump`, `eat_while` y `pos` (paso 1).
- Produce: `Diagnostic { severity: Severity, code: &'static str, message: String, span: Span }` y `Severity { Error, Warning }`.
- Produce: `LineIndex::new(src: &str)` y `LineIndex::line_col(&self, src: &str, byte: u32) -> (u32, u32)` (en caracteres y desde 1) en `span.rs`. Un salto de línea es `\r\n`, `\n` o un `\r` solo.
- Produce: `pub fn tokenize(src: &str) -> (Vec<Token>, Vec<Diagnostic>)` en `lexer.rs`, que usa `Lexer<'a>: Iterator<Item = Token>` por dentro y termina en `Eof`.

- [ ] **Step 1:** Escribir las pruebas del paso 1 de la spec: `"añb"` da 0, 1, 3, 4, y `peek_nth` más allá del final da `None`. Verlas fallar. Implementar `Cursor`. Verlas pasar. Commit `paso 1: Span y Cursor`.
- [ ] **Step 2:** Escribir las pruebas del paso 2: `"  \t\n"` da `Whitespace Newline Eof`; `\r\n` da un solo `Newline`; `col_en_caracteres` (en `"'ñ😀' x"`, `x` cae en la columna 6); y el helper `ida_y_vuelta(src)`, que concatena `&src[span]` de todos los tokens y debe dar `src`. Ese helper se reusa en cada prueba siguiente. Implementar el esqueleto (lo demás sale como `Unknown`) y `LineIndex`. Verificar en verde. Commit `paso 2: esqueleto del lexer e ida y vuelta`.

### Task 3: Comentarios (paso 3)

- [ ] **Step 1:** Escribir las pruebas del paso 3 de la spec: comentario al final sin salto; `/* a /* b */` termina en el primer `*/`; `/* sin cerrar` da `BlockComment` hasta el final y L001 con el span en el inicio. Todas con ida y vuelta.
- [ ] **Step 2:** Implementar, verificar en verde, regenerar el paquete y hacer commit `paso 3: comentarios`.

### Task 4: Identificadores y palabras clave (paso 4)

**Archivos:** crear `plsql/src/keywords.rs`. En adelante, los snapshots de `insta` van en `plsql/tests/snapshots/`.

**Interfaces:** produce `enum Keyword` y `fn keyword(texto: &str) -> Option<Keyword>` (sin distinguir mayúsculas). La tabla es la del paso 4 **más `IF`, `LOOP` y `CASE`**, que necesita el balance de la Task 9.

- [ ] **Step 1:** Escribir las pruebas del paso 4: `Create` da `Keyword(Create)`, `p_id$2#` da `Ident`, `"Mi Tabla"` da `QuotedIdent`, `""` da L008, una comilla sin cerrar da L003 y 129 bytes dan L007. Agregar `ñandú` como `Ident`: la primera letra se reconoce con `char::is_alphabetic`, para aceptar tildes. Usar snapshots de `insta`.
- [ ] **Step 2:** Implementar y anotar en el código que las palabras no reservadas igual salen como `Keyword` y que el parser decide. Verificar en verde, regenerar y hacer commit `paso 4: identificadores y palabras clave`.

### Task 5: Números con el autómata explícito (paso 5)

- [ ] **Step 1:** Escribir una prueba por fila y una por transición de error de la tabla del paso 5: `42`, `3.14`, `.5`, `1e10`, `2.5E-3`, `1.5f` y `1.5d`; `1..10` da `Integer Range Integer`; `1e` da L006. **Decidido:** `1.2.3` es un solo `Decimal` con L006, porque es más útil para un validador. Un `.` después de la fracción solo se consume si lo sigue un dígito; si lo sigue otro `.`, es un rango.
- [ ] **Step 2:** Implementar con `enum Estado` y `match (estado, c)`, de modo que la tabla de la spec y el código se lean igual. Verificar en verde, regenerar y hacer commit `paso 5: números con autómata explícito`.

### Task 6: Textos (paso 6)

- [ ] **Step 1:** Escribir las pruebas del paso 6 de la spec, todas con ida y vuelta: `'it''s'`, `q'[it's]'`, `q'!a!'`, `N'ñandú'`, `nq'(x)'`, `nombre` como `Ident`, un texto sin cerrar da L002 hasta el final, `q' x'` da L005 y `'-- no es comentario'` es un solo `String`.
- [ ] **Step 2:** Implementar, verificar en verde, regenerar y hacer commit `paso 6: textos`.

### Task 7: Operadores, puntuación y casos de Oracle (pasos 7 y 8)

- [ ] **Step 1:** Escribir las pruebas del paso 7: `a:=b`, `x=>1`, `a||b`, `2**3`, `a<>b`, `a!=b`, `a~=b` y `a^=b`; `v_col%TYPE` da `Ident Percent Keyword(Type)`; `|` solo da `Unknown` y L004 con el carácter en el mensaje. Implementar con máximo bocado. Verificar en verde, regenerar y hacer commit `paso 7: operadores y puntuación`.
- [ ] **Step 2:** Escribir las pruebas del paso 8: un package seguido de `/` en su propia línea da `SlashTerminator`; `a / b` da `Slash`; `:1` y `:p_id` dan `BindVar`; `:=` no es bind; `<<fin>>` da `LabelOpen Ident LabelClose`; `&var` y `&&var` dan `Substitution`. Implementar, verificar en verde, regenerar y hacer commit `paso 8: casos especiales de Oracle y SQL*Plus`.

### Task 8: Robustez, contrato de `validar` y corpus (paso 9)

**Archivos:** crear `plsql/samples/errores.sql` (un error de cada tipo, L001–L008) y `plsql/samples/package.sql` (un package propio, sin datos de clientes). Modificar `lib.rs`.

**Interfaces:**
- Produce: `#[derive(Serialize)] pub struct Reporte { severity: &'static str, code: &'static str, message: String, line: u32, col: u32, len: u32 }` y `pub fn diagnosticos(src: &str) -> Vec<Reporte>` (ordenados por posición), en `lib.rs`. `validar` pasa a devolver `serde_json::to_string(&diagnosticos(texto))`. Si la serialización falla, devuelve `"[]"`, sin `unwrap`.
- Consume: `tokenize` y `LineIndex` (Task 2).

- [ ] **Step 1:** Escribir las pruebas:
  - `robustez_un_error_de_cada_tipo` sobre `errores.sql`: aparecen los ocho códigos y se cumple la ida y vuelta.
  - `package_limpio` sobre `package.sql`: sin diagnósticos.
  - `robustez_texto_grande`: 1 MB generado con todo tipo de tokens, sin pánico y con ida y vuelta.
  - `validar_json`: `validar("'x")` se parsea, da `code == "L002"`, `line == 1`, `col == 1` y `len == 1` (la L002 marca solo la comilla de apertura, como la L001 marca el `/*`).
- [ ] **Step 2:** Escribir la prueba `corpus` con `#[ignore]`. Recorre `PLSQL_CORPUS` (`.sql`, `.pks`, `.pkb`, `.prc`, `.fnc`, `.trg` y `.vw`) y exige ida y vuelta y cero diagnósticos de error. Si falla, imprime el archivo y el diagnóstico. Si la variable no existe, termina sin hacer nada. Es la única E/S, y vive en `tests/`, no en la librería.
- [ ] **Step 3:** Implementar `diagnosticos`, verificar en verde y correr `cargo test -- --ignored` con el corpus local. Por cada archivo que falle por un caso que falta, agregar una muestra anonimizada con su prueba y corregir. Regenerar el paquete. En el navegador, pegar `errores.sql`: aparecen los ocho, y el clic marca cada error en su lugar (incluido el caso del emoji del foco 4). Commit `paso 9: robustez, contrato JSON de validar y corpus`.

### Task 9: Balance de bloques (B001–B003) y cierre

**Archivos:** crear `plsql/src/balance.rs` y `plsql/tests/balance.rs`. Modificar `lib.rs`, `../arqapp/docs/pendientes.md` y `plsql/README.md`.

**Interfaces:**
- Produce: `pub fn balance(tokens: &[Token]) -> Vec<Diagnostic>` en `balance.rs`.
- Modifica: `diagnosticos` agrega `balance(&tokens)` **solo si** no hay L001, L002 ni L003.

**Algoritmo** (recorre los tokens que no son trivia, con una pila de marcos `Begin`, `Declare`, `Subprograma`, `Package`, `If`, `Loop`, `Case` y `Paren`, cada uno con su span de apertura):

- `(` apila `Paren` y `)` cierra `Paren`.
- `IF`, `LOOP` y `CASE` apilan su marco, **salvo** que el token anterior sea `END`.
- `PACKAGE` apila `Package` solo si el anterior es `CREATE`, `REPLACE`, `EDITIONABLE` o `NONEDITIONABLE`. Así `DROP PACKAGE` y `ALTER PACKAGE` no abren.
- `PROCEDURE` y `FUNCTION` dejan un subprograma pendiente. Con `IS` o `AS` se apila `Subprograma`, y con `;` se descarta (es una declaración adelantada o una spec).
- `DECLARE` apila `Declare`.
- `BEGIN`: si el tope es `Declare`, `Subprograma` o `Package` sin `BEGIN` todavía, lo absorbe (lo marca y no apila). Si no, apila `Begin`.
- `END` seguido de `IF`, `LOOP` o `CASE` cierra ese marco. Un `END` solo cierra `Begin`, `Declare`, `Subprograma`, `Package` o `Case`.
- Al cerrar: si la pila está vacía, se emite **B002**. Si el tope no corresponde, se emite **B003** en el cierre; si el marco esperado está más abajo, se desapila hasta él sin más avisos, y si no está, se ignora el cierre.
- En `SlashTerminator` y en `Eof`, cada marco que queda emite **B001** en su apertura y la pila se vacía.

| Código | Severidad | Mensaje |
|---|---|---|
| B001 | Error | `{apertura}` sin cerrar (falta `{cierre}`), p. ej. "IF sin cerrar (falta END IF)" o "Paréntesis sin cerrar" |
| B002 | Error | `{cierre}` sin apertura, p. ej. "END IF sin apertura" o "Paréntesis de cierre sin apertura" |
| B003 | Error | Se esperaba `{cierre esperado}` y llegó `{cierre}` |

- [ ] **Step 1:** Escribir las pruebas en `tests/balance.rs`:
  - Bloque limpio: una function standalone, un package spec con `PROCEDURE x;`, un package body con dos procedures y un `BEGIN` de inicialización, un trigger con `DECLARE` y un `CREATE TABLE` con paréntesis anidados.
  - `end_if_no_abre`: `IF a THEN NULL; END IF;` limpio.
  - `case_expresion_cierra_con_end`: `x := CASE WHEN a THEN 1 END;` limpio.
  - `balance_ignora_textos_y_comentarios`: `BEGIN v := 'END IF ('; -- END\nEND;` limpio.
  - `slash_reinicia_pila`: `BEGIN NULL;\n/\nBEGIN NULL; END;\n/` da un solo B001, en la línea 1.
  - B001: `BEGIN IF a THEN NULL; END;` da B003 en `END`, y `IF` sin cerrar da B001.
  - B002: `END;` solo da B002.
  - B003: `LOOP NULL; END IF;` da B003.
  - `drop_package_no_abre`.
  - `sin_balance_con_texto_abierto`: con L002 no sale ningún B.
- [ ] **Step 2:** Implementar, y verificar en verde las pruebas, clippy y fmt. Correr `cargo test -- --ignored` con el corpus: cero B en el código real que compila. Regenerar el paquete.
- [ ] **Step 3:** En el navegador, pegar un package real (anonimizado) y luego borrarle un `END IF`: el error aparece mientras se escribe y el clic lo marca. Verificar que `npm run build` y `dotnet build arqapp.slnx` siguen bien.
- [ ] **Step 4:** Documentación:
  - En `docs/pendientes.md`, marcar el validador como hecho (M1 y balance) y anotar M2 y lo que quedó fuera.
  - En `plsql/README.md`, describir el contrato, los códigos y las limitaciones.
  - En `docs/adr/0017`, nada, salvo que la alternativa de reproducibilidad del Step 8 de la Task 1 se haya usado; en ese caso, una línea.
- [ ] **Step 5:** Commit `paso 10: balance de bloques (B001–B003)`.

### Task 10: Del PL/SQL a una tabla, desde la web y de a una

**Qué es:** al crear una tabla, o en el panel de una tabla que ya existe, se pega **un** `CREATE TABLE` y se obtiene el nombre y las columnas. Es solo para la web: no toca el MCP ni `CargarLote`, que siguen cargando el as-is desde un repositorio que se asume válido; integrar el lexer al MCP queda para otra iteración. Tampoco toca la API. Cada importación es **una** llamada que ya existe y es atómica: `POST /api/deploys/{id}/componentes` al crear o `PATCH /api/componentes/{id}` al editar. No se crea ni se cambia nada mientras la pantalla de errores tenga alguno.

**Decidido con el usuario (2026-12-08):**
- Se importa en dos lugares: en el formulario de creación de una tabla y en el panel de una tabla existente (reemplaza sus columnas). Los dos usan el mismo componente.
- Si la tabla es de otro esquema, se avisa y se ofrece "Importar aquí de todos modos" o "Ir a la BD `PORTAL`" (si está en el diseño). No se migra ni se crea una BD: eso se hace a mano.
- Cualquier error bloquea, sea de sintaxis (L y B) o de importación. Las advertencias no.
- Si al crear ya existe una tabla con ese nombre en la BD, es un error y no se crea.

**Archivos:** crear `plsql/src/tablas.rs`, `plsql/tests/tablas.rs`, `web/src/app/editor/importar-plsql.component.ts` y `web/src/app/plsql/lista-diagnosticos.component.ts` (sale de `/plsql`, que pasa a usarlo). Modificar `plsql/src/lib.rs`, `web/src/app/plsql/validador.ts`, `web/src/app/editor/crear.dialog.ts`, `web/src/app/editor/editor.component.ts` (`crearElemento`) y `web/src/app/editor/panel.component.ts`.

**Interfaces:**
- Produce (Rust): `#[derive(Serialize)] pub struct Tabla { esquema: Option<String>, nombre: String, columnas: String }`, con `esquema` sin comillas y `None` si el nombre no viene calificado. También `pub fn extraer_tablas(src: &str, tokens: &[Token]) -> Vec<Tabla>` en `tablas.rs`, y `#[wasm_bindgen] pub fn tablas(texto: &str) -> String` (JSON) en `lib.rs`, que hace `tokenize` y llama a `extraer_tablas`. Devuelve todas las que encuentra; la regla de "una a la vez" la aplica la web.
- Produce (TS): `cargarValidador()` pasa a devolver `{ validar: (t: string) => Diagnostico[]; tablas: (t: string) => { esquema: string | null; nombre: string; columnas: string }[] }`, y `/plsql` se ajusta a ese cambio.
- Produce (TS): `ImportarPlsqlComponent` (`app-importar-plsql`):
  - Inputs: `bdId: string` (la BD donde queda la tabla) y `tabla: ComponenteDto | null` (null al crear; la tabla, en el panel).
  - Outputs: `importar: { nombre: string; columnas: string }` e `irA: string` (id de otra BD).
  - Lee la BD, sus tablas hijas y las demás BDs desde `DisenoStore` (`store.por()` y `store.diseno().componentes`).
- Produce (TS): `ListaDiagnosticos` (`app-lista-diagnosticos`), con el input `diagnosticos: Diagnostico[]` y el output `elegir: Diagnostico`.
- Consume: `tokenize` (Task 2), `aOffset` (Task 1), `store.crear` (que mantiene la consulta de duplicados del catálogo global) y `store.editar` y `store.ir`, todos de `diseno.store.ts`.

**Algoritmo de `extraer_tablas`** (sobre los tokens que no son trivia):

- Se busca `CREATE`, seguido opcionalmente de `GLOBAL TEMPORARY` o `PRIVATE TEMPORARY` (se comparan por texto, sin distinguir mayúsculas), luego `TABLE` y el nombre (`Ident` o `QuotedIdent`). Si viene `esquema . nombre`, el primer tramo es `esquema` y el segundo `nombre`, los dos sin comillas.
- Si lo siguiente no es `(`, es un `AS SELECT`: se emite con `columnas` vacío.
- Dentro de los paréntesis se separa por las comas de profundidad 1. Un elemento que empieza con `CONSTRAINT`, `PRIMARY`, `FOREIGN`, `UNIQUE`, `CHECK` o `SUPPLEMENTAL` se salta.
- En los demás, el primer token es el nombre de la columna (sin comillas). El tipo es el texto fuente desde el segundo token hasta antes de la primera palabra de corte a profundidad 2: `DEFAULT`, `NOT`, `NULL`, `CONSTRAINT`, `PRIMARY`, `REFERENCES`, `UNIQUE`, `CHECK`, `GENERATED`, `COLLATE`, `ENABLE`, `DISABLE`, `VISIBLE`, `INVISIBLE`, `ENCRYPT` o `SORT` (comparadas por texto). Los espacios del tipo se juntan en uno.
- `columnas` = las líneas `NOMBRE tipo` unidas con `\n`. Una columna sin tipo (las virtuales) queda solo con el nombre.

**La pantalla de importación** (`ImportarPlsqlComponent`):

- Arriba, "BD de destino: `{nombre}` · esquema `{props.esquema}`", o "sin esquema definido" si la BD no tiene uno.
- Un `<textarea>`. Con un retardo de 300 ms se corren `validar` y `tablas`.
- **Sección "Errores"**, visible si hay alguno, con el resumen "N errores · M advertencias" y dos listas:
  - **Sintaxis:** los diagnósticos de `validar` en `ListaDiagnosticos`. El clic marca el error en el texto.
  - **Importación** (sin posición):
    - "No se encontró un CREATE TABLE."
    - "El script trae N CREATE TABLE: importa una tabla a la vez."
    - "CREATE TABLE … AS SELECT no trae columnas."
    - Al crear: "La tabla `{nombre}` ya está en esta BD", si una hija `tabla` de la BD tiene el mismo nombre (sin distinguir mayúsculas).
    - En el panel: "El script crea la tabla `{X}` y esta tabla es `{Y}`", si los nombres no coinciden (sin distinguir mayúsculas).
- **Aviso de esquema** (no es un error): `esquema` no es null, la BD tiene esquema y no coinciden (sin distinguir mayúsculas). Dice *"Se detectó que la tabla no corresponde al esquema seleccionado: es de `PORTAL` y esta BD es `EMISION`"*, con:
  - La casilla "Importar aquí de todos modos". Mientras no se marque, no se puede importar.
  - El botón "Ir a la BD `{nombre}`" si en el diseño hay un `db` con `props.esquema` igual a `PORTAL`: emite `irA(id)`. Si no hay ninguna, el texto "No hay una BD `PORTAL` en este diseño: créala en el diagrama de componentes."
- Si el script no trae esquema, la nota "Sin esquema en el script: queda en `EMISION`".
- **Vista previa** de lo que queda: el nombre y las columnas.
- Botón "Usar este PL/SQL" (o "Reemplazar columnas", en el panel), habilitado solo sin errores y con el esquema resuelto. Emite `importar`.

- [ ] **Step 1:** Escribir las pruebas en `tests/tablas.rs`:
  - `tabla_simple`: `CREATE TABLE poliza (id NUMBER(10) NOT NULL, rut VARCHAR2(12 CHAR), CONSTRAINT pk_poliza PRIMARY KEY (id));` da `esquema == None`, `nombre == "poliza"` y `columnas == "id NUMBER(10)\nrut VARCHAR2(12 CHAR)"`.
  - `tipos_compuestos`: `NUMBER(10,2)`, `TIMESTAMP(6) WITH TIME ZONE` y `fecha DATE DEFAULT SYSDATE` (queda `fecha DATE`).
  - `varias_tablas`: dos `CREATE TABLE` con un package entre medio dan dos tablas.
  - `quoted_y_temporal`: `CREATE GLOBAL TEMPORARY TABLE "Mi Tabla" ("Col A" CHAR(1))` da `Mi Tabla` y `Col A CHAR(1)`.
  - `esquema_calificado`: `CREATE TABLE PORTAL.poliza (id NUMBER)` da `esquema == Some("PORTAL")`, y `CREATE TABLE "lmweb"."Poliza" (id NUMBER)` da `Some("lmweb")` y `"Poliza"`.
  - `ctas`: `CREATE TABLE t AS SELECT * FROM x` da `columnas` vacío.
  - `sin_tablas`: un package da `[]`.
- [ ] **Step 2:** Implementar `extraer_tablas` y `tablas`, verificar en verde con clippy y fmt, y regenerar el paquete. Commit `paso 11: extraer tablas desde CREATE TABLE`.
- [ ] **Step 3:** Escribir `ImportarPlsqlComponent` y `ListaDiagnosticos` según "La pantalla de importación" de arriba, y pasar `/plsql` a `ListaDiagnosticos`.
- [ ] **Step 4:** Al crear, en `crear.dialog.ts`: cuando el tipo es `tabla`, un botón "Importar desde PL/SQL" despliega `app-importar-plsql` con `bdId` = el nivel actual y `tabla` = null. Al recibir `importar`, emite `crearElemento({ tipo: 'tabla', nombre, props: { columnas } })`. `NuevoElemento.props` ya es `Record<string, string>`. El editor sigue igual: `store.crear` consulta los duplicados del catálogo global y crea. `irA` cierra el diálogo y llama a `store.ir(id)`.
- [ ] **Step 5:** En el panel, `panel.component.ts`: en una `tabla`, si `store.editable()`, el botón "Importar desde PL/SQL" despliega `app-importar-plsql` con `bdId` = `tabla.parentId` y `tabla` = la seleccionada. Al recibir `importar`, llama a `store.editar(tabla, { props: { ...tabla.props, columnas } })`. Si la tabla era `existente`, queda como modificada, igual que al editar las columnas a mano.
- [ ] **Step 6:** Documentación:
  - En el ADR 0017, una sección "Ampliación 2026-12-08: del PL/SQL a una tabla", con lo decidido arriba, que es solo para la web (el MCP queda igual) y que revierte acotadamente la exclusión del diseño del MVP.
  - En `../CLAUDE.md`, la línea "En la solución real no hay importador de DDL…" pasa a "…salvo una tabla a la vez desde su formulario o su panel (ADR 0017); el as-is llega vía MCP".
  - Agregar la entrada en `docs/pendientes.md`, con "lexer en el MCP" como posible iteración.
- [ ] **Step 7:** Verificar `npm run build` en `web/` y `dotnet build arqapp.slnx`. En el navegador, dentro de la BD `EMISION` de un diseño en Borrador:
  - Crear una tabla pegando un `CREATE TABLE` sin esquema: se llenan el nombre y las columnas, y se crea como nueva (verde punteado), con sus columnas en el panel.
  - Pegar dos `CREATE TABLE`, una comilla sin cerrar, un paréntesis de más, un `AS SELECT` y uno con el nombre de una tabla existente: cada caso aparece en "Errores" y el botón queda deshabilitado.
  - Pegar `PORTAL.x`: aparece el aviso de esquema. Sin BD `PORTAL` en el diseño, da el texto para crearla; con ella, "Ir a la BD `PORTAL`" navega. Con "Importar aquí de todos modos" se crea en `EMISION`.
  - En el panel de una tabla, importar un script con más columnas: se reemplazan. Con otro nombre de tabla, da error.
  - Ctrl+Z deshace la creación y la edición.

  Commit `paso 12: importar una tabla desde PL/SQL en la web`. Fusionar a `main` solo con el visto bueno del usuario.
