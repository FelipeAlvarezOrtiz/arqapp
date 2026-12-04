# Plan 5 · Paquete para la IA y cierre del portfolio — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Desde un diseño Aprobado se descarga un zip con la especificación que una IA implementa (README, `openapi.yaml` por API, `tasks.md` por pieza contenedora y DDL de la BD). Luego se cierra el MVP como pieza de portfolio: README final, `docs/trabajo-con-ia.md` y el guion de la demo para Andina.

**Architecture:** Un caso de uso `GenerarPaquete` (CQRS sin MediatR, como el plan 2) arma el zip en memoria a partir del diseño (las filas son la foto; nada se guarda). El OpenAPI se construye con `Microsoft.OpenApi` (ya viene con `Microsoft.AspNetCore.OpenApi`) y se serializa a YAML, así que es válido por construcción. El DDL es un port de `ddl()` del prototipo. Las listas de tareas salen del `estado_cambio` y de los pasos (relaciones salientes con `orden`).

**Tech Stack:** el de los planes anteriores. `System.IO.Compression` para el zip. Sin paquetes nuevos (si `Microsoft.OpenApi` no queda referenciado de forma transitiva y explícita, se agrega en `Directory.Packages.props` con la versión que ya resuelve el proyecto).

**Spec:** `docs/superpowers/specs/2026-12-04-mvp-design.md` §5.8 y §6 (pasos 6 y 7); PROYECTO.md §7 (estructura del paquete, sin `.pks`).

## Global Constraints

- Todas las de los planes anteriores.
- **Solo desde Aprobado, EnImplementacion o Desplegado.** Desde un diseño abierto → 409 *"Aprueba el diseño para generar el paquete."*.
- **Determinista:** el mismo diseño produce un zip con el mismo contenido (orden estable por tipo, nombre e `orden`; fecha fija de las entradas = `DesplegadoEn ?? hora de aprobación`, o la del `TimeProvider` si no hay). Eso permite pruebas golden.
- **Nombres de archivo seguros:** las carpetas se nombran con el nombre del contenedor normalizado a `[a-z0-9-]`; nada de `..`, ni rutas absolutas, ni separadores del nombre original.
- **Sin datos sensibles:** el paquete solo lleva lo dibujado. Las props con claves de credenciales nunca llegan (el plan 3 ya las rechaza), y este plan además las filtra al generar.
- Texto del paquete en español, para la IA y el equipo; los identificadores tal cual.

## Review Focus

1. **Un endpoint dado de baja** aparece en `tasks.md` como "Eliminar" y **no** aparece en `openapi.yaml`. *(Task 1: `Paquete_Baja_EnTareasNoEnContrato`)*
2. **Un nombre de contenedor malicioso** (`../../etc`, `C:\x`) no produce entradas fuera de la raíz del zip. *(Task 1: `Paquete_NombresSeguros`)*
3. **El `openapi.yaml` generado se vuelve a leer con `OpenApiDocument` sin errores** para cada API de la semilla. *(Task 1: `Paquete_OpenApiValido`)*
4. **Una tabla Modificada** no genera un `CREATE TABLE` que el implementador corra a ciegas: va marcada como cambio a revisar, con el DDL completo de referencia. *(Task 1: `Paquete_TablaModificada_MarcadaParaRevisar`)*

---

### Task 1: Generador del paquete

**Files:**
- Create: `api/Negocio/Paquete/GenerarPaquete.cs` (caso de uso: Query + Handler), `api/Negocio/Paquete/Ddl.cs`, `api/Negocio/Paquete/ContratoOpenApi.cs`, `api/Negocio/Paquete/Tareas.cs`, `api/Negocio/Paquete/PaqueteEndpoints.cs`
- Create: `api.tests/PaqueteTests.cs`, `api.tests/Golden/paquete-0103/` (salida esperada, revisada a mano una vez)

**Interfaces:**
- Produces:
  - `GenerarPaquete.Handler(AppDbContext db, CatalogoTipos cat, TimeProvider reloj)`: `Task<Result<PaqueteGenerado>> Handle(Guid deployId, CancellationToken ct)` con `PaqueteGenerado(string NombreArchivo, byte[] Zip)`; antes de Aprobado → `Conflict`.
  - `GET /api/deploys/{id}/paquete` → `application/zip`, con `Content-Disposition: attachment; filename="DEPLOY-0103.zip"` (o `diseno-<id>.zip` sin código).
  - `static class Ddl { static string Tabla(string nombre, string columnas) }`: port literal de `ddl()` (prototipo.html:711–716). Columnas, una por línea: `NOMBRE TIPO [PK] [NN] [FK → TABLA(COL)]`; tipo por defecto `VARCHAR2(100)`.
  - `static class ContratoOpenApi { static OpenApiDocument Api(Componente api, IReadOnlyList<Componente> hijos, IReadOnlyList<Relacion> rels) }`. Un path por endpoint que no esté en `Baja`: la ruta sale del `nombre`, el método de `props.method`, `summary` del nombre y `description` de la descripción. Un schema por `dto` hijo de la API, con `props.atributos` una por línea: `nombre tipo [?]`, donde `?` significa opcional; tipos simples `string|int|long|decimal|bool|date|datetime` mapeados a OpenAPI, y cualquier otro va como `$ref` a otro DTO si existe o queda como `string` con una nota. La relación `usa` de un endpoint a un DTO marca el request (POST/PUT/PATCH) o el response (GET). `x-estado-cambio` en cada operación.

**Contenido del zip** (raíz `DEPLOY-0103/`):

```text
README.md            objetivo, estado, fecha; tabla de cambios por sistema y contenedor
                     (Nuevo / Modificado / Baja); diagrama Mermaid flowchart con los contenedores
                     tocados y sus vecinos directos (clases nuevo/modificado/baja como en la UI);
                     instrucciones para la IA: "implementa por carpeta, respeta openapi.yaml,
                     los campos nuevos en DTO ajenos van opcionales y nullables"
<contenedor>/tasks.md
                     una sección por hijo con cambio (Crear / Modificar / Eliminar), con
                     descripción, props relevantes y, si es endpoint, sus pasos ordenados
                     ("1. INSERT POLIZA vía EF Core", "2. publica cola X"); piezas ajenas
                     marcadas "de Emisión: cambio compatible (opcional y nullable)";
                     al final, "Criterios de aceptación" derivados (un ítem por endpoint
                     nuevo o modificado: responde según openapi.yaml; un ítem por paso)
<api>/openapi.yaml   solo para contenedores de tipo api con al menos un endpoint
<db>/ddl.sql         tablas y vistas Nuevo (CREATE) y Modificado (comentario
                     "-- MODIFICADA: escribir el ALTER; DDL completo de referencia:" + CREATE comentado)
```

Solo se incluyen los contenedores de primer nivel con algún cambio en su subárbol (o en sus relaciones salientes). Si el diseño no tiene cambios, el zip solo trae el README, con *"Este diseño no tiene cambios."*.

- [ ] **Step 1: Escribir las pruebas que fallan** (sobre la semilla del plan 2, aprobando DEPLOY-0103 en la prueba)
  - `Paquete_DisenoAbierto_409`.
  - `Paquete_ContieneEstructura`: las entradas son exactamente `README.md`, `polizas-api/tasks.md`, `polizas-api/openapi.yaml` y `emision-db/tasks.md` + `emision-db/ddl.sql` (por `POLIZA_HIST` modificada).
  - `Paquete_Baja_EnTareasNoEnContrato` (`GET /polizas/legacy`).
  - `Paquete_OpenApiValido`: se lee con `OpenApiDocument.Load`/`OpenApiStreamReader` (lo que exponga la versión instalada) y da cero errores, con el path `/polizas/{id}` en `get`.
  - `Paquete_TablaModificada_MarcadaParaRevisar`.
  - `Ddl_PortaElPrototipo`: `"ID NUMBER PK\nPOLIZA_ID NUMBER NN FK → POLIZA(ID)\nGLOSA"` → el texto exacto esperado (PK, NOT NULL, FK y `VARCHAR2(100)` por defecto).
  - `Paquete_NombresSeguros`: un contenedor llamado `../../etc` queda como carpeta `etc`, y ninguna entrada empieza con `/` ni contiene `..`.
  - `Paquete_Determinista`: dos generaciones producen bytes idénticos.
  - `Paquete_Golden`: el contenido de cada entrada coincide con `Golden/paquete-0103/`. Para regenerar a propósito: `ARQ_GOLDEN=1 dotnet test --filter Paquete_Golden`, y revisar el diff.

- [ ] **Step 2: Correr y verificar que fallan** — `dotnet test arqapp.slnx --filter PaqueteTests` → FAIL.

- [ ] **Step 3: Implementar.** Generar la primera vez con `ARQ_GOLDEN=1`, **leer el resultado completo** y ajustar hasta que sea algo que se le entregaría a una IA sin vergüenza, y recién entonces fijarlo como golden.

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Prueba real del paquete:** descomprimir el zip de 0103 en una carpeta temporal y pedirle a Claude Code, en una sesión limpia, *"implementa polizas-api según este paquete"* sobre `samples/andina/polizas-api`. Anotar en `docs/trabajo-con-ia.md` qué entendió bien y qué faltó en el paquete. Si algo faltó por culpa del paquete, se corrige el generador (y el golden) antes del commit.

- [ ] **Step 6: Commit** — `paso 29: paquete para la IA`

---

### Task 2: Botón del paquete en la UI

**Files:**
- Modify: `web/src/app/editor/editor.component.ts` (botón "Paquete para la IA" visible desde Aprobado; descarga con `HttpClient` como blob y un `<a download>` temporal; en un diseño abierto aparece deshabilitado con el tooltip *"Aprueba el diseño para generar el paquete"*)
- Modify: `web/openapi/api.json` (regenerado) y `src/app/api/` (`npm run api`)
- Create: caso en `editor-solo-lectura.spec.ts` o en `editor.component.spec.ts`

- [ ] **Step 1: Escribir la prueba que falla:** en `Borrador` el botón está deshabilitado; en `Aprobado` llama a `GET /api/deploys/{id}/paquete` con `responseType: 'blob'`.
- [ ] **Step 2: Correr y verificar que falla** — `cd web && npm test` → FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Verificar:** `npm test`, `npm run build` y `dotnet test arqapp.slnx` → PASS; manual: aprobar 0103 y descargar.
- [ ] **Step 5: Commit** — `paso 30: descarga del paquete desde el editor`

---

### Task 3: Cierre del portfolio: README, trabajo con IA y guion de la demo

**Files:**
- Modify: `README.md` (reescrito para quien llega desde un CV)
- Create: `docs/trabajo-con-ia.md`, `docs/demo.md`, `docs/img/` (capturas y un GIF corto del recorrido del éxito)
- Modify (fuera del repo, carpeta raíz): `../CLAUDE.md` (estado: MVP completo; quitar "en construcción (plan 1 · fundación)"), `../PROYECTO.md` (roadmap: MVP hecho; lo pendiente queda como "después del MVP")

**Contenido:**
- **README.md**, en este orden:
  1. Una frase de qué es y para qué dolor (spec §1, en corto).
  2. GIF del recorrido: dos diseños que chocan, brillo, catálogo, impacto.
  3. "Probarlo en 2 minutos": `docker compose up --build` y las cuentas demo.
  4. Arquitectura: un diagrama (Mermaid) con API, SPA, Postgres, MCP y Claude Code local, más el modelo pieza/componente en 5 líneas.
  5. **Decisiones**: tabla con enlaces a cada ADR (0001–0013) y una línea de "por qué".
  6. Calidad: número de pruebas, qué cubre la suite, y CI.
  7. Cargar un as-is con Claude (enlace a `docs/mcp.md`).
  8. Límites conocidos y "después del MVP" (honesto: sin tiempo real, sin detección de cambios incompatibles, sin fusión de externos, licencia de Syncfusion).
  9. Enlace a `docs/trabajo-con-ia.md`.
- **docs/trabajo-con-ia.md** (la pieza que demuestra el criterio senior):
  - **El método:** diseño (brainstorming con decisiones del humano) → spec aprobado → planes con TDD → ejecución por tareas con subagentes → revisión independiente en cada tarea → verificación manual.
  - **Qué decidió el humano y qué propuso la IA**, con ejemplos concretos tomados del historial de git y de los ADRs: el catálogo global (decisión del usuario a partir del dolor de `ObtienePoliza`), el candado blando con brillo amarillo, el MCP como puente local, el portfolio como objetivo.
  - **Lo que la revisión atrapó:** casos reales del historial, por ejemplo la truncación a microsegundos que habría roto todo deshacer en producción, el rehacer ajeno que revivía cambios y el catch demasiado amplio de `primera-cuenta`. Cada uno con commit y prueba que lo fija.
  - **Dónde la IA se equivocó o hubo que corregirla,** y cómo lo detectaron las pruebas o la revisión.
  - **Límites de este modo de trabajo** y qué haría distinto.
  - El resultado de la prueba real del paquete (Task 1, Step 5).
- **docs/demo.md**: guion de 10 minutos para la célula de Andina, con datos ficticios.
  1. El dolor, en 3 frases.
  2. Cargar el as-is con Claude vía MCP desde `samples/andina` (o el resultado ya cargado si el tiempo aprieta).
  3. Dos diseños en paralelo: el brillo.
  4. "¿Ya existe una API que obtenga pólizas?": catálogo.
  5. "¿Quién usa esta API?": impacto.
  6. Desplegar uno, actualizar el otro y resolver el conflicto.
  7. Paquete para la IA.
  8. Riesgos y costos para adoptarlo: licencia de Syncfusion o maxGraph, Postgres vs Oracle (todo por LINQ, sin SQL a mano), hosting en IIS, cuentas.
  9. Qué se necesitaría para un piloto.

- [ ] **Step 1: Grabar las capturas y el GIF** con la semilla (con la herramienta de navegador disponible o a mano). **Revisar que no aparezca ningún dato real** de Andina.
- [ ] **Step 2: Escribir README, `trabajo-con-ia.md` y `demo.md`.** Cada afirmación de `trabajo-con-ia.md` se respalda con un commit, un ADR o una prueba (con el enlace o el nombre); nada inventado.
- [ ] **Step 3: Verificación final del MVP:**
  - `docker compose down -v && docker compose up -d --build`;
  - recorrer `docs/demo.md` completo;
  - `dotnet test arqapp.slnx`, `cd web && npm test && npx playwright test` en verde;
  - `git grep -i -n "andina"` solo encuentra menciones en los documentos de contexto y la demo, nunca en datos de la semilla;
  - `git grep -n -i "password\|secret" -- ':!*.md'` no encuentra secretos reales (solo la contraseña demo documentada, solo para Development).
- [ ] **Step 4: Actualizar `../CLAUDE.md` y `../PROYECTO.md`** (carpeta raíz, fuera del repo).
- [ ] **Step 5: Commit** — `paso 31: cierre del MVP para portfolio`

**Después del MVP** (no es parte de este plan): publicar el repo en GitHub con una cuenta personal (nunca la corporativa) y CI en verde, desplegar una demo pública con datos ficticios si se quiere, y presentarlo a la célula siguiendo `docs/demo.md`.
