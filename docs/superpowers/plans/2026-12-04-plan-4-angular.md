# Plan 4 · Angular — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** La interfaz web completa del MVP sobre la API de los planes 2 y 3: inicio, editor por niveles con Syncfusion Diagram, coordinación (brillo amarillo, actualizar, ciclo de vida), catálogo, impacto e historia, perfil con tokens MCP y administración de usuarios. Una sola app desplegable: la API sirve el Angular compilado, y `docker compose up` levanta todo.

**Architecture:** Angular standalone con signals en `web/`. El **modelo es el del servidor**: un `DisenoStore` (signals) guarda la respuesta de `GET /api/deploys/{id}`, y cada mutación llama a la API y recarga lo afectado. Un **traductor puro** (`modelo → nodos y conectores`) arma lo que Syncfusion dibuja; Syncfusion nunca es la fuente de datos (`SaveDiagram()` no se usa). El layout se guarda en `vista.layout` vía `PUT /api/deploys/{id}/vistas`. El cliente HTTP se genera desde el OpenAPI de la API, que se escribe a disco al compilar.

**Tech Stack:** Angular (la estable vigente al empezar; verificar con `npm view @angular/core version`), standalone + signals, `@syncfusion/ej2-angular-diagrams` (Community; plan B maxGraph), `ng-openapi-gen` para el cliente (verificar que soporte la versión de Angular; si no, `@hey-api/openapi-ts`, y se registra la decisión), el runner de pruebas que genera `ng new` por defecto (Vitest en las versiones recientes), Playwright para un solo smoke e2e, y `simple-icons`. En la API se agrega `Microsoft.Extensions.ApiDescription.Server`, que genera el OpenAPI al compilar.

**Spec:** `docs/superpowers/specs/2026-12-04-mvp-design.md` §5.7, y para el comportamiento, §5.3–§5.5. La referencia de comportamiento y estilo es `../prototipo.html`, y la línea visual sale de PROYECTO.md §2. ADRs 0007, 0008, 0009 y 0011.

## Global Constraints

- **La UI no decide reglas de negocio.** Si la API responde 409 o 422, se muestra su `detail` en español. La UI solo oculta o deshabilita lo que el rol o el estado no permiten, como ayuda; la API es la que hace cumplir.
- **Sesión:** la cookie `HttpOnly` del mismo origen. Un interceptor agrega `X-ArqApp: 1` a toda mutación y redirige a `/login` ante un 401. **Nada de tokens en `localStorage`.** El único uso permitido de `localStorage` es la vista por nivel (pan y zoom), que no es un dato.
- **Estilo:** tokens en variables CSS con `light-dark()`, portados del `:root` de `prototipo.html`. Fuentes Geist y Geist Mono (paquete npm `geist`, servidas localmente, sin CDN). Verde = nuevo (borde punteado), ámbar = modificado, rojo tachado = baja. **Ningún color fijo en los componentes**, y el tema de Syncfusion se ajusta por CSS sobre esos tokens.
- **Interfaz en español (es-CL).** Angular escapa por defecto: **prohibido `innerHTML` y `bypassSecurityTrust*`** con datos del modelo.
- **Licencia de Syncfusion:** la clave **no va al repo**. El script `web/scripts/licencia.mjs` genera `src/app/licencia.generated.ts` (en `.gitignore`) desde la variable de entorno `SYNCFUSION_LICENSE`; sin la variable, exporta `''` y Syncfusion muestra su aviso, lo que se acepta en CI.
- **Pruebas:** la lógica pura (traductor, agregación, mezcla de estados de la UI) lleva pruebas unitarias. Los componentes, solo donde una regla visible podría romperse, como el brillo o el modo de solo lectura. Cada tarea termina con `npm test` y `npm run build` en verde, además de `dotnet test arqapp.slnx`.
- **Accesibilidad básica:** foco visible, `aria-label` en los botones de ícono, y teclado para deshacer (Ctrl+Z), rehacer (Ctrl+Y) y borrar (Supr).
- Commits `paso N: …`, como en los planes anteriores.

## Review Focus

1. **Un diseño Desplegado, o un usuario Revisor:** no aparece ningún control de edición, y si se fuerza una acción, se muestra el 409 o 403 de la API sin romper el estado local. *(Task 6: `editor-solo-lectura.spec.ts`)*
2. **Agregación de flechas entre niveles:** una relación de un endpoint hacia una tabla se dibuja en el nivel de arquitectura como una sola flecha de la API a la BD, con su etiqueta agregada, y nunca se guarda como dibujo. *(Task 5: `traductor.spec.ts`)*
3. **Dos personas editan el mismo componente:** el segundo PATCH da 409, la UI recarga el componente y avisa, y no se pierde el resto del diseño. *(Task 6: `disenostore.spec.ts`, caso `conflicto de versión`)*
4. **El layout de un nodo nuevo sin posición** se ordena solo, se guarda una vez, y no pisa posiciones que ya existen. *(Task 5: `layout.spec.ts`)*
5. **La clave de Syncfusion no aparece en ningún archivo versionado:** `git grep -i "ngo9\|@32"` y `git grep SYNCFUSION_LICENSE` muestran solo el script y la documentación. *(Task 2, Step 6)*


## Pendientes heredados del plan 2 (revisión final)

Resolver al empezar el plan 4 (son de la API, pero el cliente los nota):
- Tipar el 409 de `POST /api/deploys/{id}/actualizar` (`ProblemaActualizacion` con `Conflicto[]`), como ya se hizo con el 422 de aprobar.
- Deshacer queda bloqueado por cualquier cambio de estado, incluso Borrador→EnRevision: acotarlo a cuando el estado restaurado sería Aprobado/EnImplementacion/Desplegado.
- Restaurar un componente heredado no restaura sus relaciones (quedan en Baja; se restauran una a una o con deshacer). La UI debe mostrarlo.
- `EditarComponente` no permite limpiar `AsignadoA` ni `Descripcion` (null = sin cambio).
- `ListarProyectos.Abiertos` incluye Aprobado/EnImplementacion; el spec llama "abierto" solo a Borrador/EnRevision. Renombrar el campo antes de generar el cliente si molesta.
- El Dockerfile debe incluir tzdata (`Calendario` usa America/Santiago).

---

### Task 1: El contrato y los endpoints que faltan en la API

**Files:**
- Modify: `Directory.Packages.props`, `api/api.csproj` (`Microsoft.Extensions.ApiDescription.Server`, `OpenApiGenerateDocuments=true`, `OpenApiDocumentsDirectory=../web/openapi`)
- Create: `web/openapi/api.json` (generado y **versionado**: así un cambio de contrato se ve en el diff)
- Modify: `api/Auth/UsuariosEndpoints.cs` (`GET /api/usuarios` → `[UsuarioResumen(id, email, nombre, rol, bloqueado)]`, solo Administrador; `PATCH /api/usuarios/{id} {rol?, bloqueado?}` → 204. Un Administrador no puede quitarse su propio rol ni bloquearse: 409.)
- Modify: `api/Program.cs` (`app.UseStaticFiles()` y `app.MapFallbackToFile("index.html")`, excluyendo `/api` y `/mcp`. Un `/api/...` inexistente debe seguir dando 404 y no `index.html`.)
- Create: `api.tests/UsuariosAdminTests.cs`, `api.tests/SpaTests.cs`

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `ListarUsuarios_SoloAdmin` (Editor → 403).
  - `CambiarRol_Admin_204`, y `Admin_NoPuedeQuitarseSuRol_409`.
  - `Bloquear_ImpideLogin` (login → 423).
  - `Spa_RutaDesconocida_DevuelveIndex`, usando un `wwwroot/index.html` mínimo de prueba creado por la fábrica en un directorio temporal (`WebRootPath`).
  - `Spa_ApiDesconocida_404`.

- [ ] **Step 2: Correr y verificar que fallan** — `dotnet test arqapp.slnx --filter "UsuariosAdminTests|SpaTests"` → FAIL.

- [ ] **Step 3: Implementar.** Al compilar se escribe `web/openapi/api.json`. Hay que revisar que todos los endpoints del plan 2 tengan esquemas con nombre (regla de contratos del plan 2) y corregir los que no.

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS; `web/openapi/api.json` existe, y cada respuesta 2xx de `/api/deploys/*`, `/api/proyectos` y `/api/catalogo/*` usa un `$ref` a un esquema con nombre.

- [ ] **Step 5: Commit** — `paso 19: contrato OpenAPI en disco, admin de usuarios y fallback de la SPA`

---

### Task 2: Spike de Syncfusion (decide el motor de dibujo)

**Files:**
- Create: `web/` (`ng new web --style=css --ssr=false --routing`, standalone por defecto), `web/scripts/licencia.mjs`, `web/.gitignore` (+ `src/app/licencia.generated.ts`)
- Create (temporal): `web/src/app/spike/` (se borra en el Step 5)
- Create: `docs/adr/0013-resultado-spike-syncfusion.md`

**Interfaces:**
- Produces: la decisión del motor de dibujo (Syncfusion o maxGraph), y las piezas de API de Syncfusion verificadas en la documentación de **Angular**, que las tareas 5 y 6 usan sin volver a investigar.

El spike responde **tres preguntas** (la cuarta, exportar, quedó fuera del MVP), con datos de mentira armados a mano:
1. **Caja HTML con un puerto por endpoint:** un nodo de API con plantilla HTML (cabecera más una fila por endpoint), alto calculado desde el número de filas, y un `PointPort` por endpoint con offset fraccional, agregado en tiempo de ejecución. Un conector que nace en el puerto de un endpoint y llega al nodo de una BD.
2. **Edición de segmentos ortogonales** entre cajas, y si existe ruteo automático que esquive cajas (*line routing*).
3. **Reconstruir la vista de un nivel desde el modelo:** al cambiar de nivel, se limpia el diagrama y se cargan nodos y conectores calculados, con buen rendimiento con 80 nodos y 150 conectores (el render inicial debe tardar menos de 1 s en un equipo de desarrollo).

- [ ] **Step 1: Crear `web/` y el script de licencia.** `npm i @syncfusion/ej2-angular-diagrams`. `licencia.mjs` corre en `prebuild` y `pretest`, y `main.ts` llama a `registerLicense(LICENCIA)` si no está vacía.
- [ ] **Step 2: Armar las tres pruebas** en la ruta `/spike`.
- [ ] **Step 3: Evaluar.** Para cada pregunta: funciona / funciona con un rodeo (cuál) / no funciona. Se toman capturas para el ADR (en `docs/adr/img/`).
- [ ] **Step 4: Si alguna falla sin un rodeo razonable,** se repite con maxGraph (`@maxgraph/core`) y se elige.
- [ ] **Step 5: Escribir el ADR 0013** con el resultado, las API concretas que se usarán (nombres reales de Angular: plantillas de nodos, puertos, eventos de conexión y colección, `dataSourceSettings` o carga manual, tipo de conector y routing) y los rodeos. Se borra `src/app/spike/`.
- [ ] **Step 6: Verificar la licencia:** `git status` no muestra `licencia.generated.ts`; `git grep -n SYNCFUSION_LICENSE` aparece solo en el script y en el README.
- [ ] **Step 7: Commit** — `paso 20: spike de Syncfusion y ADR 0013`

**Si el resultado es maxGraph,** las tareas 5 y 6 cambian solo en la capa de dibujo (`DiagramaComponent`); el traductor, el store y las pantallas quedan igual. Esa separación es la razón de ser del traductor.

---

### Task 3: Esqueleto de la app: estilo, sesión, cliente generado y servido por la API

**Files:**
- Create: `web/src/styles/tokens.css` (portado de `:root` en `prototipo.html`), `web/src/styles.css`
- Create: `web/ng-openapi-gen.json` (entrada `openapi/api.json`, salida `src/app/api/`, generado y versionado), script `npm run api` en `package.json`
- Create: `web/src/app/core/csrf.interceptor.ts`, `web/src/app/core/sesion.service.ts` (signal `usuario`: `{id, email, nombre, rol} | null`), `web/src/app/core/auth.guard.ts`, `web/src/app/core/permisos.ts` (`puedeEditar(rol)`, `esAdmin(rol)`)
- Create: `web/src/app/login/login.component.ts` (si no hay cuentas, muestra el formulario de "primera cuenta": se intenta `POST /primera-cuenta` solo cuando el usuario elige "Crear la primera cuenta"; si da 409, se oculta para siempre)
- Create: `web/src/app/shell/shell.component.ts` (barra superior: nombre de la app, migas, usuario, cerrar sesión)
- Create: `web/proxy.conf.json` (`/api` → `https://localhost:7192` (perfil `https` de `launchSettings.json`), `secure: false`)
- Modify: `api/api.csproj`: un target `PublishWeb`, solo en `dotnet publish`, que corre `npm ci && npm run build` y copia `web/dist/web/browser` a `wwwroot`. `dotnet build` y `dotnet test` **no** dependen de Node.
- Create: `web/src/app/core/csrf.interceptor.spec.ts`, `auth.guard.spec.ts`

- [ ] **Step 1: Escribir las pruebas que fallan**
  - El interceptor agrega `X-ArqApp: 1` en POST, PUT, PATCH y DELETE, y no en GET.
  - Un 401 redirige a `/login?volver=<url>`.
  - El guard sin sesión redirige; con sesión pasa.
  - `permisos`: Revisor y Lector no editan.

- [ ] **Step 2: Correr y verificar que fallan** — `cd web && npm test` → FAIL.

- [ ] **Step 3: Implementar.** `provideHttpClient(withInterceptors([csrf]))`, rutas `''` (inicio), `/login`, `/disenos/:id`, `/catalogo`, `/perfil` y `/admin`, todas bajo el guard salvo login. Al cargar la app se llama `GET /api/auth/yo` para saber si hay sesión.

- [ ] **Step 4: Verificar**
  - `npm test` y `npm run build` → PASS.
  - Manual: `dotnet run --project api` + `npm start`; iniciar sesión como `ana@andina.demo` (semilla del plan 2) → el shell muestra "Ana · Editor". Cerrar sesión → `/login`.

- [ ] **Step 5: Commit** — `paso 21: esqueleto de Angular, sesión y cliente generado`

---

### Task 4: Inicio: proyectos y diseños

**Files:**
- Create: `web/src/app/inicio/inicio.component.ts`, `nuevo-proyecto.dialog.ts`, `nuevo-diseno.dialog.ts`
- Create: `web/src/app/inicio/inicio.component.spec.ts`

**Comportamiento** (prototipo + spec §5.7):
- Una lista de proyectos. Cada uno muestra su vigente (código y fecha de despliegue) y sus diseños abiertos (código, nombre y una chapa de estado).
- "Nuevo proyecto" pregunta nombre, descripción y **"¿Tiene sistema actual (as-is) o es un sistema nuevo?"**. Al crearlo navega al diseño inicial. Si es as-is, muestra una nota con el enlace a `docs/mcp.md`: *"Puedes cargarlo con Claude vía MCP"*.
- "Nuevo diseño" en un proyecto pide el nombre, explica *"Copia el mapa vigente; todo parte como existente"* y navega al diseño.
- Una guía de cuatro pasos cuando no hay proyectos (PROYECTO.md §6).
- Si el rol no edita, se ocultan los botones de crear.

- [ ] **Step 1: Escribir las pruebas que fallan** (con un `HttpTestingController`): renderiza los proyectos y sus abiertos; Revisor no ve "Nuevo proyecto"; crear un proyecto navega a `/disenos/<id>`.
- [ ] **Step 2: Correr y verificar que fallan** — `npm test` → FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Verificar:** `npm test` y `npm run build` → PASS; manual con la semilla.
- [ ] **Step 5: Commit** — `paso 22: inicio con proyectos y diseños`

---

### Task 5: Editor (lectura): store, traductor, niveles y layout

**Files:**
- Create: `web/src/app/editor/diseno.store.ts`
  - signals: `diseno`, `nivel` (id del contenedor visto, o `null`), `seleccion`, `disputas`;
  - computed: `hijosDelNivel`, `ruta` (migas), `pendientes`;
  - `cargar(id)`, `entrar(id)`, `subir()`, `ir(id)`.
- Create: `web/src/app/editor/traductor.ts` (puro, **sin** importar Syncfusion): `traducir(diseno, nivel, catalogo, disputas) → { nodos: NodoVista[], flechas: FlechaVista[] }`.
  - `NodoVista {id, tipo, nombre, estado, color, alto, filas[], ajeno?: string, disputa?: string, pendientes: [hechos,total]}`.
  - `FlechaVista {id, origen, destino, puertoOrigen?, estado, etiqueta, relaciones: string[]}`.
  - Port de `visAnc`, `groups`, `groupLabel`, `relLabel` y `grpStatus` (prototipo.html:249, 366–379).
- Create: `web/src/app/editor/layout.ts` (puro): `posiciones(nodos, layoutGuardado) → {posiciones, nuevas: string[]}`. Los nodos sin posición se ordenan por capas: los que solo originan relaciones arriba, luego por profundidad en el grafo del nivel, en una grilla.
- Create: `web/src/app/editor/diagrama.component.ts`: el **único** archivo que importa Syncfusion (según el ADR 0013). Recibe `nodos`, `flechas` y `posiciones`, y emite `seleccionar`, `entrar` (doble clic en un contenedor), `movido` (posiciones al soltar, con debounce de 500 ms) y `conectar` (origen y destino).
- Create: `web/src/app/editor/editor.component.ts` (ruta `/disenos/:id`): barra con el código, el estado, migas, una advertencia de solo lectura y el lienzo.
- Create: `traductor.spec.ts`, `layout.spec.ts`, `diseno.store.spec.ts`

- [ ] **Step 1: Escribir las pruebas que fallan**
  - **traductor:** en el nivel de arquitectura, un endpoint (dentro de una API) que llega a una tabla (dentro de una BD) produce una flecha API→BD con etiqueta `"INSERT POLIZA"`. Dos relaciones `datos` agrupadas dan `"2 ops · EF Core"`. Dentro de la API se dibuja el endpoint con la flecha saliendo de su puerto. Una relación interna del mismo ancestro no se dibuja. El estado de la flecha agregada es "nuevo" si alguna relación lo es, y "baja" solo si todas lo son.
  - **traductor:** un nodo ajeno lleva `ajeno = "Emisión"`; uno en disputa lleva el texto *"También en edición en DEPLOY-0104 · Siniestros (asignada a Beto)"*; `pendientes` lleva hechos y total.
  - **layout:** con 3 nodos sin posición, se asignan sin superponerse y aparecen en `nuevas`. Con 1 nodo con posición y 1 sin ella, el primero no se mueve.
  - **store:** `entrar` en una hoja no cambia de nivel; `ruta` sale de `parentId`; `subir` en la raíz no hace nada.

- [ ] **Step 2: Correr y verificar que fallan** — `npm test` → FAIL.

- [ ] **Step 3: Implementar.** Las posiciones nuevas se guardan con `PUT vistas` **una sola vez** por apertura. Pan y zoom por nivel quedan en `localStorage` (clave `arq-vista-<deploy>-<nivel>`).

- [ ] **Step 4: Verificar:** `npm test` y `npm run build` → PASS. Manual con la semilla: DEPLOY-0103 muestra la arquitectura; doble clic en `polizas-api` entra a sus endpoints; las migas funcionan; las flechas se agregan; mover un nodo y recargar conserva la posición.

- [ ] **Step 5: Commit** — `paso 23: editor de lectura con niveles y layout`

---

### Task 6: Editor (edición): paleta, panel, pendientes, deshacer

**Files:**
- Create: `web/src/app/editor/paleta.component.ts` (tipos permitidos en el nivel, desde `catalogo.hijos` o `raiz`), `panel.component.ts` (propiedades desde `catalog/tipos.json`: campos por tipo, y los de BD según el motor; nombre, descripción, `asignadoA` con la lista de usuarios), `pendientes.component.ts` (clic → `ir(id)`), `duplicado.dialog.ts`
- Modify: `diseno.store.ts`: `crear`, `editar`, `borrar`, `conectar`, `deshacer` y `rehacer`, cada uno llamando a la API y recargando el diseño (simple y correcto; optimizar solo si se nota lento).
- Create: `editor-solo-lectura.spec.ts`, y casos nuevos en `diseno.store.spec.ts`

**Comportamiento:**
- **Crear:** se arrastra desde la paleta o se usa Ctrl+K (`api pagos-api`, como el prototipo). Antes de crear se consulta `GET duplicados`; si hay coincidencias, el diálogo ofrece **"Usar la existente"** (llama a `desde-catalogo`) o **"Crear igual"**.
- **Conectar:** se arrastra de nodo a nodo (o de puerto de endpoint a nodo). El tipo lo infiere la API; el panel de la relación permite fijar `orden` y las props `op`/`acc` cuando el tipo es `datos`.
- **Editar:** el panel guarda al perder el foco (PATCH con `version`). Si es una **pieza ajena**, muestra el aviso del spec §5.3 con el número de sistemas, sacado de `dependientes`.
- **Borrar** (Supr): pide confirmación si el subárbol tiene más de un elemento, con un diálogo propio (nunca `confirm()`).
- **Deshacer y rehacer** (botones y Ctrl+Z / Ctrl+Y). Un `Rechazado` muestra la `descripcion` de la API (*"Beto modificó esto después"*).
- **409 por versión:** se recarga el diseño y se muestra *"Otra persona modificó esto; se recargó."*.
- **Solo lectura:** si el rol no edita o el diseño no está abierto, no hay paleta, el panel queda deshabilitado, no se puede borrar ni conectar, y una barra explica por qué (*"Diseño aprobado: reábrelo para editar"* o *"Tu rol es Revisor"*).

- [ ] **Step 1: Escribir las pruebas que fallan**
  - store: `editar` envía `version`; ante un 409 recarga y deja el aviso; `crear` con duplicados abre el diálogo y no llama a POST hasta elegir.
  - `editor-solo-lectura.spec.ts`: con un diseño `Desplegado`, o con el rol Revisor, no se renderizan la paleta, los botones de borrar ni los campos editables.
  - panel: una BD Oracle muestra los campos de `camposPorMotor.Oracle`.

- [ ] **Step 2: Correr y verificar que fallan** — `npm test` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Verificar:** `npm test` y `npm run build` → PASS. Manual con dos navegadores (Ana y Beto): crear, editar, conectar, borrar heredado (queda rojo tachado), deshacer, el choque de versión y el deshacer rechazado.

- [ ] **Step 5: Commit** — `paso 24: edición en el editor`

---

### Task 7: Coordinación: brillo, ajenas, ciclo de vida y Actualizar

**Files:**
- Modify: `editor.component.ts`, `diagrama.component.ts`, `diseno.store.ts`
- Create: `web/src/app/editor/estado.component.ts` (botones de transición válidos para el estado actual; un 422 muestra la lista de pendientes y un clic lleva a cada uno), `web/src/app/actualizar/actualizar.component.ts` (ruta `/disenos/:id/actualizar`)
- Create: `actualizar.component.spec.ts`, más casos en `traductor.spec.ts`

**Comportamiento:**
- **Brillo amarillo:** `GET disputas` al abrir el diseño y al seleccionar un nodo. Los nodos en disputa llevan un halo con el token `--color-disputa` y un tooltip con el texto. **No bloquea.**
- **Etiqueta "de Emisión"** en las piezas ajenas.
- **Desactualizado:** una banda arriba dice *"Otro diseño llegó a producción. Actualiza antes de desplegar."* con un botón "Actualizar". El botón "Desplegar" se deshabilita con esa explicación.
- **Pantalla Actualizar:** el resumen (`automaticos`, `nuevas`) y la lista de conflictos. Cada conflicto muestra lado a lado **Mía** y **Desplegada** (nombre, descripción, props como lista clave/valor con las diferencias resaltadas, y relaciones salientes), con la elección "Quedarme con la mía" / "Tomar la desplegada". El botón "Aplicar" se habilita cuando todos están resueltos y llama a `POST actualizar`; después vuelve al editor. Para un diseño cerrado con conflictos se muestra el 409 y el botón "Reabrir".

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `actualizar.component.spec.ts`: "Aplicar" deshabilitado hasta resolver todos; envía las resoluciones correctas; marca como diferentes solo las props que difieren.
  - `traductor.spec.ts`: un nodo en disputa lleva la clase `disputa`.
  - `estado.component.spec.ts`: en `Borrador` ofrece "Enviar a revisión"; en `Desplegado` no ofrece nada; un 422 lista los pendientes.

- [ ] **Step 2: Correr y verificar que fallan** — `npm test` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Verificar:** `npm test` y `npm run build` → PASS. Manual del **escenario del éxito** del spec §1: con la semilla, DEPLOY-0103 (Ana) y DEPLOY-0104 (Beto) brillan en `GET /polizas/{id}`. Beto lleva 0104 hasta Desplegado. Ana ve 0103 desactualizado, actualiza, resuelve el conflicto y despliega.

- [ ] **Step 5: Commit** — `paso 25: coordinación entre diseños en la UI`

---

### Task 8: Catálogo, agregar desde el catálogo, impacto e historia

**Files:**
- Create: `web/src/app/catalogo/catalogo.component.ts` (ruta `/catalogo`: búsqueda por texto y tipo; resultados con dueño, ruta de padres, descripción y "quién la usa", que pide los dependientes al expandir)
- Create: `web/src/app/editor/agregar-catalogo.dialog.ts` (la misma búsqueda; "Agregar" llama a `desde-catalogo` y selecciona la pieza agregada)
- Create: `web/src/app/editor/impacto.component.ts` (pestañas en el panel de la pieza seleccionada: **Dependientes**, agrupados por sistema, con un interruptor "incluir indirectos" y el nivel; **Mismo host**, si la pieza tiene `props.host`; e **Historia**, una línea de DEPLOYs con el estado de cambio en cada uno. Al pie: *"Según lo dibujado o cargado, no según el tráfico real."*)
- Create: `catalogo.component.spec.ts`, `impacto.component.spec.ts`

- [ ] **Step 1: Escribir las pruebas que fallan:** la búsqueda llama con texto y tipo con debounce de 300 ms; los dependientes se agrupan por sistema; el interruptor de indirectos llama con `transitivo=true`; la historia se ordena como la devuelve la API.
- [ ] **Step 2: Correr y verificar que fallan** — `npm test` → FAIL.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Verificar:** `npm test` y `npm run build` → PASS. Manual: buscar "polizas" desde un diseño de Siniestros y agregar `GET /polizas/{id}` (llega con su API y su función de BD, nada más); los dependientes de `polizas-api` muestran Siniestros.
- [ ] **Step 5: Commit** — `paso 26: catálogo, impacto e historia`

---

### Task 9: Perfil (tokens MCP) y administración

**Files:**
- Create: `web/src/app/perfil/perfil.component.ts` (lista de tokens con nombre, creación, vencimiento y estado; "Crear token" muestra el token **una sola vez** con un botón de copiar y el comando `claude mcp add …` ya armado con el origen actual; revocar con confirmación)
- Create: `web/src/app/admin/admin.component.ts` (solo Administrador: lista de usuarios, crear cuenta, cambiar rol y bloquear)
- Create: `perfil.component.spec.ts`, `admin.component.spec.ts`

- [ ] **Step 1: Escribir las pruebas que fallan:** el token creado se muestra y desaparece al cerrar el diálogo (no queda en ningún signal persistente); el comando incluye `--header "Authorization: Bearer <token>"`; un Editor que entra a `/admin` es redirigido.
- [ ] **Step 2: Correr y verificar que fallan** — `npm test` → FAIL.
- [ ] **Step 3: Implementar** (con un guard `admin` en la ruta).
- [ ] **Step 4: Verificar:** `npm test` y `npm run build` → PASS; manual.
- [ ] **Step 5: Commit** — `paso 27: perfil con tokens MCP y administración`

---

### Task 10: Entrega: imagen única, compose completo, CI y smoke e2e

**Files:**
- Create: `Dockerfile` (multi-etapa: `node` compila `web/`; `mcr.microsoft.com/dotnet/sdk:11.0` publica la API con `wwwroot`; `aspnet:11.0` ejecuta como usuario no root. `SYNCFUSION_LICENSE` entra como build secret, `--mount=type=secret`, nunca como `ARG`.)
- Modify: `docker-compose.yml` (servicio `app` que depende de `db` con healthcheck, puerto `8080`, `ASPNETCORE_ENVIRONMENT=Development` para la demo local, y la cadena de conexión por variable de entorno)
- Modify: `.github/workflows/ci.yml` (job `web`: `npm ci`, `npm test` y `npm run build`; job `e2e`: compose + Playwright, con la licencia vacía)
- Create: `web/e2e/demo.spec.ts` (Playwright)
- Modify: `README.md` ("Levantar todo": `docker compose up --build` → http://localhost:8080 con las cuentas de la demo)

- [ ] **Step 1: Escribir el smoke que falla** — `demo.spec.ts`, el recorrido del éxito en corto:
  1. Ana inicia sesión y abre DEPLOY-0103: `GET /polizas/{id}` brilla;
  2. busca "polizas" en el catálogo: aparece con dueño Emisión;
  3. abre el impacto de `polizas-api`: aparece Siniestros;
  4. Rita (Revisor) abre el diseño: no ve la paleta.
- [ ] **Step 2: Levantar con compose y correr** — `docker compose up -d --build && cd web && npx playwright test` → falla hasta que la imagen esté bien.
- [ ] **Step 3: Implementar el Dockerfile, compose y CI.** La migración en el arranque ya está limitada a Development (plan 1); para la demo local se usa Development a propósito y se documenta.
- [ ] **Step 4: Verificar:** `docker compose down -v && docker compose up -d --build`; el smoke pasa; `dotnet test arqapp.slnx` y `npm test` pasan; `docker history` no muestra la licencia.
- [ ] **Step 5: Commit** — `paso 28: imagen única, compose completo y smoke e2e`

## Brechas conocidas al cerrar el plan 4 (implementado sin pruebas)

- ~~Sin ruteo automático de flechas~~ Cerrada el 2026-12-04: ruteo encendido en niveles de hasta 40 cajas (ADR 0013).
- ~~La caja UML es la genérica~~ Cerrada: cabecera «tipo» y un compartimento por atributos y métodos, como el prototipo.
- Para conectar hay que pasar el mouse por el puerto antes de arrastrar.
- ~~El fondo de la etiqueta de flecha no se ve en tema oscuro~~ Cerrada: token `--etiqueta` (Syncfusion fija en 0 el borde de ese fondo).
- ~~Tras Ctrl+K, a veces el nodo nuevo no queda seleccionado~~ Cerrada: sí quedaba seleccionado, pero fuera de la vista (Ctrl+K no recibía posición y `centro()`/`alSoltar()` tenían invertido el signo del desplazamiento).
- ~~El tooltip de disputa es el `title` nativo~~ Cerrada: aviso propio al pasar el mouse; al seleccionar, el panel lo muestra.
- Admin no edita nombre ni resetea contraseña (la API no lo ofrece).
- `ListarProyectos.Abiertos` sigue con ese nombre; la UI para restaurar relaciones de un componente no existe.
- ~~Bundle inicial 498,5 kB con presupuesto de 500 kB~~ Cerrada: 333,9 kB, al mover `registerLicense` de `main.ts` a `DiagramaComponent`.
- Las pantallas de los pasos 25–27 no se recorrieron en el navegador.
