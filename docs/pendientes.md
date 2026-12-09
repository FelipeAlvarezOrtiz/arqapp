# Pendientes después del MVP

Estado al 2026-12-05: los cinco planes del MVP están en `main`. Los planes 3 a 5 (MCP, Angular y paquete para la IA) se hicieron sin pruebas automáticas. Cada punto se puede tomar en una sesión limpia: trae el contexto que necesita y dice cuándo está hecho. Se hacen en orden; al cerrar uno, se marca `[x]`.

Para levantar la app en local: `docker compose up -d postgres`, luego `dotnet run --project api --launch-profile https` y `cd web && npm start` (http://localhost:4200). Las cuentas de la demo usan la contraseña `Demo-Andina1`: `ana@andina.demo` (JP de Emisión y Siniestros), `beto@andina.demo` (Dev de Siniestros), `rita@andina.demo` (QA) y `admin@andina.demo`.

---

## 1. [ ] Validar a mano los planes 3 a 5

**Contexto:** son la única verificación de lo implementado sin pruebas.
**Pasos:** recorrer `docs/demo.md` completo en la app levantada (brillo de disputas, catálogo, "Quién la usa", ciclo de vida, Actualizar con conflicto y paquete). Revisar también las pantallas de los pasos 25 a 27 (coordinación, catálogo e impacto, perfil con tokens MCP y administración), que nunca se recorrieron en el navegador.
**Hecho cuando:** cada bug encontrado está corregido o anotado aquí como un punto nuevo.

## 2. [ ] Descargar el paquete en un navegador normal

**Contexto:** el navegador automatizado cancela las descargas de blob. Solo se verificó que la app entrega `DEPLOY-0103.zip` (2951 bytes).
**Pasos:** entrar como Ana, llevar DEPLOY-0103 a Aprobado y hacer clic en "Paquete para la IA". Comprobar que baja `DEPLOY-0103.zip` con `README.md`, `polizas-api/` (tasks y openapi) y `emision-db/` (tasks y ddl). Después, "Reabrir" para dejarlo en Borrador.
**Código:** `web/src/app/editor/diseno.store.ts` (`descargarPaquete`) y `api/Negocio/Paquete/`.
**Hecho cuando:** el zip se descarga y se abre bien.

## 3. [ ] Prueba real del paquete con Claude

**Contexto:** es el plan 5, Task 1, Step 5. `docs/trabajo-con-ia.md` tiene la sección "Prueba real del paquete para la IA" en "Pendiente".
**Pasos:**
1. Descomprimir el zip de DEPLOY-0103 en una carpeta temporal.
2. En una sesión limpia de Claude Code, abierta sobre `samples/andina/polizas-api` con el paquete al lado, pedir: *"implementa polizas-api según este paquete"*.
3. Anotar qué entendió bien y qué le faltó al paquete.
4. Si algo faltó por culpa del paquete, corregir el generador (`api/Negocio/Paquete/`: `Tareas.cs`, `ContratoOpenApi.cs`, `GenerarPaquete.cs`).
**Hecho cuando:** la sección de `trabajo-con-ia.md` tiene el resultado real y el generador está corregido, si hizo falta.

## 4. [ ] Prueba de punta a punta de la carga por MCP

**Contexto:** `docs/mcp.md` termina con "Pendiente: la verificación de punta a punta con Claude Code no se ha corrido". La base local tiene un proyecto "Andina Demo" que quizás vino de una prueba así.
**Pasos:** seguir `docs/mcp.md`: crear el token en Perfil, ejecutar `claude mcp add …` y, en `samples/andina/`, pedir *"usa el prompt cargar-asis para cargar el proyecto Andina Demo"*. Revisar el diseño cargado en el editor.
**Hecho cuando:** `docs/mcp.md` reemplaza la línea "Pendiente" con lo que la IA resolvió y lo que no.

## 5. [ ] Publicar en GitHub con la cuenta personal

**Contexto:** el repo es solo local y CI (`.github/workflows/ci.yml`) nunca ha corrido. Los commits ya están firmados con el correo personal (configurado en `.git/config`). Nunca usar la cuenta corporativa.
**Pasos:**
1. Antes de subir, revisar de nuevo que no haya datos reales: `git grep -i -n "andina"` (solo debe aparecer en los ADR y en `docs/`) y `git grep -n -i "password\|secret" -- ':!*.md'`.
2. Crear el repo con la cuenta personal, hacer push de `main` y mirar CI.
3. Si CI falla, corregir.
**Hecho cuando:** el repo es público y CI está en verde.

## 6. [ ] Presentar a la célula

**Pasos:** ensayar `docs/demo.md` (10 minutos) y preparar la base limpia con `docker compose down -v && docker compose up -d --build`. **Ojo:** ese comando borra la base local, incluido el proyecto "Andina Demo".
**Hecho cuando:** está presentada y el resultado queda anotado (adopción, piloto o portfolio).

---

## Deuda del MVP (sin orden; tomar según lo que pida la validación)

- [x] **Pruebas automáticas** para el MCP, el paquete y la interfaz. `CargarLote`: `api.tests/CargarLoteTests.cs` (2026-12-04). MCP de punta a punta: `api.tests/McpTests.cs` (2026-12-05). Paquete: `api.tests/PaqueteTests.cs` (2026-12-05), con los cuatro casos del "Review Focus" del plan 5, el 409 antes de Aprobado y el DDL. Interfaz: `web/src/app/editor/traductor.spec.ts` y `layout.spec.ts` (2026-12-05), que corren con `npx ng test --watch=false` y en CI. De la interfaz solo se prueba la lógica pura (modelo → nodos y flechas, layout); los componentes y el store se siguen validando a mano.
- [x] **Prueba `Paquete_OpenApiValido` en rojo** (cerrado el 2026-12-05: la prueba siembra en una base propia, sin usuarios; 168/168) desde el 2026-12-05 (commit `7a95e53`): `CargarSemilla` ya no siembra si hay usuarios (para la carga en limpio por MCP), y la prueba siembra en una base que ya tiene usuarios, así que el paquete no genera ningún `openapi.yaml`. Arreglo: que la prueba siembre en una base sin usuarios, o un parámetro del handler para forzar la semilla. **Hecho cuando:** `dotnet test arqapp.slnx` da 168/168.
- [x] **Panel: "Estado en este diseño" muestra "Nuevo" en una pieza existente** (cerrado el 2026-12-05: el `<select>` deshabilitado tenía "Nuevo" fijo; ahora muestra el estado real. Sigue siendo de solo lectura sin `baseId`, porque la API solo deja cambiar el estado de una pieza heredada) (visto el 2026-12-05): al seleccionar la caja Web de EmisionesPorIA, el panel dice "Nuevo", pero en la base `componente.estado_cambio` es `Existente` y la caja se dibuja como existente. Sospecha: el `<select>` del panel no refleja el valor actual, por ejemplo porque no tiene la opción "Existente" o porque compara con otra capitalización. **Código:** `web/src/app/editor/panel.component.ts`. **Hecho cuando:** el panel muestra el estado real, y cambiarlo desde ahí guarda el valor correcto.
- [x] **Brechas de la interfaz** listadas al final de `docs/superpowers/plans/2026-12-04-plan-4-angular.md`. Cerradas el 2026-12-04 y vistas en el navegador: ruteo de flechas (niveles de hasta 40 cajas), caja UML con cabecera «tipo», fondo de etiquetas en oscuro, Ctrl+K (y soltar desde la paleta) con la vista desplazada, tooltip de disputa y bundle inicial (333,9 kB). Queda:
  - Admin sin edición de nombre ni reseteo de contraseña: cerrado el 2026-12-05 (`PATCH /api/usuarios/{id}` acepta `nombre` y `password`; la contraseña se valida antes de quitar la actual). Pruebas y recorrido en el navegador el 2026-12-07 (4 pruebas `ResetearPassword_*` en `AuthTests`; 175/175). Los mensajes de Identity están en español (`api/Auth/ErroresIdentity.cs`).
- [x] **Miembros por proyecto y roles JP, Dev y QA** (ADR 0014, parte 2; **hecho el 2026-12-07**, 171/171 y recorrido en el navegador). Tabla `miembro_proyecto`; `Acceso` (`api/Negocio/Comun/Acceso.cs`) revisa rol y pertenencia en cada caso de uso que modifica un diseño, también por MCP; `PUT/DELETE /api/proyectos/{id}/miembros/{usuarioId}`; sección *Miembros* en el detalle del proyecto; `DisenoDetalle.permisos` le dice al editor qué ofrecer. Decidido: JP y Dev crean proyectos y quedan como miembros; el Dev también confirma el as-is; al arrancar, `MigrarRoles` pasa Editor → Dev miembro de todo y Revisor/Lector → QA. Las pertenencias no se borran: quitar marca `quitado_en` y `quitado_por`, y volver a sumar crea una fila nueva, así queda la historia de quién sumó y quitó a quién. Queda: "Asignado a" sigue ofreciendo a cualquier persona, no solo a los miembros; las páginas de la wiki ya sembradas en una base existente no se actualizan solas (`04-roles` se edita en la app). Texto original: Tabla usuario ↔ proyecto; JP edita, aprueba y despliega en sus proyectos y suma devs; Dev edita los diseños de sus proyectos y lee todo; QA lee todo. Reemplazan a Editor, Revisor y Lector: migrar cuentas, semilla de la demo y `docs/demo.md`. Toca la autorización de cada endpoint que modifica datos y del MCP.
- [ ] **Vistas por proyecto** (ADR 0015): pestañas en el editor sobre el mismo modelo. En orden: modelo de BD (dibuja como entidad-relación las tablas y `fk` que ya existen), infraestructura (tipos nuevos, relación "se despliega en", URL y servidores por ambiente leídos del `README.md` por `cargar-asis`) y modelo lógico (por definir). La infraestructura cloud y Terraform son para uso personal; en Andina todo es on-premise (IIS y F5).
- [ ] **Seguridad de la sesión** (`docs/superpowers/specs/2026-12-05-seguridad-sesion.md`). Hecho el 2026-12-05 (171/171; recorrido en el navegador con la SPA servida por la API): límite de 10 intentos por minuto por IP (429), logout que invalida la cookie (sello de seguridad, validación cada 1 min, cookie de 8 h), cabeceras con CSP (sin `inlineCritical` en el build, porque su `onload` choca con `script-src 'self'`), HTTPS/HSTS y contraseñas de 12 caracteres. De paso: el login ahora muestra el `detail` de los errores (antes siempre decía "No se pudo completar la acción.", porque el cliente generado los recibe como texto). Queda:
  - 2.4, la enumeración de cuentas por el 423: **a decidir** si se quiere perder el aviso de bloqueo en la interfaz.
  - 2.5, las claves de Data Protection: solo para el despliegue.
  - Detrás de IIS/F5: `UseForwardedHeaders` con `KnownProxies`, o el límite pasa a ser global.
- [ ] **Skills de Andina recomendadas por el MCP** (anotado el 2026-12-06; sin ADR ni código). Las skills se distribuyen con el **marketplace de plugins de Claude Code** en un repo privado de la organización. La app no guarda ni sirve las skills: el MCP solo **recomienda** qué marketplace agregar y qué plugins instalar. El dev autoriza y su Claude instala o actualiza con sus propias credenciales de git.
  - **Alcance:** las skills de Andina (`estandar-Andina`, `branding-Andina`, `hu-Andina`, `estructura-andina`, `bitacora-deploy-andina`…) van como plugins `recomendada` del marketplace Andina. Las genéricas (Angular, .NET, TypeScript) van como `sugerida`, con su marketplace o URL pública. Nada de contenido de las skills ni credenciales de git en el servidor.
  - **Por qué así:** no se reparte nada que no esté aprobado. Lo que se instala es solo el commit fijado en el marketplace, y GitHub controla el acceso al repo. Además, Claude Code ya trae lo que habría que construir: versión fija, instalación y `update`. Un manifiesto propio con `git clone` sería reinventarlo. Por otro lado, clonar un repo con varias skills dentro de `~/.claude/skills/` deja un nivel de carpeta de más.
  - **Repo del marketplace** (privado; por ejemplo `andina-skills` en la organización): `.claude-plugin/marketplace.json` lista los plugins. Cada plugin agrupa skills (`plugins/<plugin>/.claude-plugin/plugin.json` y `skills/<skill>/SKILL.md`) y en el marketplace se fija con `"source": {"source": "git-subdir", "url", "path", "ref": "v1.1", "sha": "<commit>"}`.
  - **Versiones y aprobación:** se trabaja con *releases* (v1.0, v1.1…). Aprobar una versión es un PR al marketplace que cambia `ref` y `sha`, y sube `version` en el `plugin.json`, que es la versión que ve el dev. Lo que está en `main` sin fijar no llega a nadie. Volver atrás es un PR que fija el `sha` anterior.
  - **Instalar y actualizar (el "update"):** `claude plugin marketplace add <url>` y `claude plugin install <plugin>@<marketplace>` la primera vez. Después, `claude plugin marketplace update <marketplace>` y `claude plugin update <plugin>@<marketplace>`; hay que reiniciar Claude para aplicar. La app lo envuelve en un prompt MCP `preparar-skills` (en Claude Code `/mcp__arqapp__preparar-skills`) que muestra qué falta o qué está desactualizado, **pide autorización** y solo entonces ejecuta esos comandos.
  - **Qué guarda la app:** un archivo pequeño en el servidor de la API, fuera de la carpeta de la app, en una ruta configurable (`Skills:Recomendacion` en `appsettings`) y leído en cada llamada. Contiene la URL del marketplace Andina, su nombre, la lista de plugins con su tipo (`recomendada` o `sugerida`) y su descripción. Casi nunca cambia: publicar una versión nueva de una skill no lo toca y tampoco exige desplegar la API. Lo sirve la herramienta `skills_recomendadas`.
  - **Decidido el 2026-12-06:** la recomendación arranca como archivo en el servidor de la API. Después crecerá el panel de administración de la app para editarla (tabla, cada cambio como operación firmada); no es parte de esta primera versión.
  - **Aviso al conectarse:** el texto de instrucciones del servidor MCP (falta verificar que el SDK de C# lo soporte) dice "el publicador recomienda estas skills; usa `preparar-skills`". No se instala nada sin autorización y no hay actualización automática silenciosa.
  - **Prueba hecha el 2026-12-06** con un repo privado de la cuenta personal (`FelipeAlvarezOrtiz/prueba-marketplace-skills`, sin contenido de Andina):
    - Lo clonó con las credenciales del dev, con dos cuentas de GitHub en el gestor de credenciales.
    - Instaló la v1.0 fijada sin el borrador de `main`.
    - El cambio de `ref`/`sha` actualizó de 1.0.0 a 1.1.0.
    - **Hallazgo:** Claude no comprueba que el tag y el `sha` coincidan; instala el commit del `sha` e ignora el tag. Por eso el repo del marketplace necesita un paso de CI que falle si `git rev-parse <ref>^{commit}` es distinto del `sha` declarado.
  - **Seguridad:** el repo del marketplace es la raíz de confianza. Escribe en él solo quien aprueba, con revisión obligatoria por PR y el CI de tag contra `sha`. Las URLs `recomendada` del archivo de la app deben ser de la organización (lista permitida). El archivo es **solo datos**: los comandos van fijos en el prompt y la IA no ejecuta comandos que vengan en el archivo. Si el dev no tiene acceso al repo, falla el `marketplace add` y no pasa nada más. Antes de subir cada skill se revisa que no traiga rutas, hosts, usuarios ni secretos internos.
  - **Fuera de alcance (primera versión):** servir el contenido de las skills desde la app, clon o `git pull` en el servidor, edición de la recomendación desde la interfaz, permisos por skill, actualización automática.
  - **Por decidir:**
    - (a) Cuándo pasar el archivo a una tabla editable en el panel de admin.
    - (b) **Copilot:** si lee marketplaces con este formato. Si no, para Copilot queda un `git clone` del tag a su carpeta de skills, también guiado por el prompt.
    - (c) ~~Si `cargar-asis` también se publica como skill.~~ **Decidido el 2026-12-06: no.** Sigue como prompt del servidor MCP. Su receta depende de las herramientas de la app (parámetros de `cargar_lote`, `orden`, catálogo), así que se despliega con la misma versión de la API y nunca queda desalineada. Además, el nombre de las herramientas en Claude Code (`mcp__<nombre>__…`) depende de cómo cada dev registró el servidor, y el prompt funciona en cualquier cliente MCP sin instalar nada. Criterio: lo que depende de las herramientas de la app va como prompt del MCP; los estándares de Andina, que no dependen de la app, van como skills en el marketplace. El servidor MCP se mantiene igual.
    - (d) Si Andina permite el repo privado en la organización y quién lo aprueba.
    - (e) Si la actualización automática al iniciar Claude funciona con un repo privado o necesita `GITHUB_TOKEN` (no se probó).
  - **Pasos:**
    1. ADR corto.
    2. Repo del marketplace con el CI de tag contra `sha`.
    3. En `api/Mcp/`: modelo y lectura de la recomendación (con validación de URL contra la lista permitida) y la herramienta `skills_recomendadas`.
    4. Prompt `preparar-skills` en `PromptsArq.cs`.
    5. Ejemplo del archivo en `samples/`.
    6. Sección en `docs/mcp.md`.
    7. Pruebas: archivo válido, URL fuera de la lista y cambio del archivo visible sin reiniciar.
    **Hecho cuando:** un dev conectado recibe el aviso, autoriza y queda con los plugins Andina en la versión fijada; y al aprobar un release en el marketplace, `preparar-skills` lo actualiza sin desplegar la API.
- [ ] **Wiki dentro de la app** (anotado el 2026-12-06; **pasos 1 a 6 hechos el 2026-12-06**, falta lo de "Queda" abajo). Una sección de ayuda, con editor propio en la app, para que los devs sepan qué hace la app, cómo se usa y qué significa cada cosa, sin depender de que alguien se lo explique. También queda expuesta por MCP.
  - **Contenido mínimo:**
    - Qué es la app y para qué sirve: el mapa compartido de piezas y el diseño del *to-be* por sprint.
    - Cómo se usa: proyecto → diseño → editar → revisión → aprobación → paquete para la IA → desplegado, más "Nuevo diseño desde…" y "Actualizar" con conflictos.
    - Glosario: DEPLOY, diseño, pieza y `piezaId`, catálogo global, `externo`, estados de cambio (existente, nuevo, modificado, baja), disputas, tipos de relación, ciclo de vida.
    - Roles y qué puede hacer cada uno.
    - Conectar la IA por MCP: token, `cargar-asis`, `preparar-skills`.
    - Sugerencias de arquitectura: criterios y patrones recomendados para los diseños de Andina.
  - **Dónde vive el contenido: en la base de datos, versionado ahí mismo y sin git (decidido el 2026-12-06).** La idea es que la app sea casi agnóstica y no dependa de GitHub ni de otro proveedor. Dos tablas:
    - `pagina_wiki`: `slug`, `titulo`, `orden` y la versión vigente.
    - `pagina_wiki_version`: `pagina_id`, `numero`, `contenido` (el Markdown como texto), autor y fecha. Cada guardado agrega una fila.
    - Restaurar una versión anterior crea una versión nueva con ese contenido; no se borra nada.
    - Para que dos personas no se pisen, el guardado envía la versión sobre la que se editó y, si alguien guardó antes, la API responde 409, como en "Actualizar" con conflicto.
    - Cada guardado queda también como operación firmada. Así una página se corrige o se agrega sin desplegar la API.
  - **Editor en la webapp (decidido el 2026-12-06):** para Administrador y Arquitecto, con la política `Gobernar` que ya existe (`Program.cs`, línea 70). Usa el Rich Text Editor de Syncfusion (`@syncfusion/ej2-angular-richtexteditor`, dependencia nueva) en **modo Markdown**: barra de formato (títulos, listas, tablas, código, enlaces) y vista previa con el mismo conversor. Se guarda Markdown y no HTML, porque es lo que la IA lee directo por MCP y reduce la superficie de XSS. La pantalla también lista las versiones de cada página y permite restaurar una. Además se puede subir un `.md` existente, que entra como versión nueva. Las páginas iniciales se escriben en el repo (`docs/wiki/*.md`) y la semilla las carga si la tabla está vacía, como se hace con la demo. `docs/demo.md`, `docs/mcp.md` y el README se reusan como base, pero siguen siendo para el desarrollo y el portfolio.
  - **Mostrar el Markdown: `@syncfusion/ej2-markdown-converter`.** Lo revisé el 2026-12-06: existe en npm en la misma versión que el diagrama (35.2.12) y convierte Markdown a HTML en el navegador. Se muestra en una ruta de la app (por ejemplo `/ayuda`), con enlaces desde el editor ("¿qué es esto?" junto a cada término).
    - Es del mismo proveedor, así que suma a la dependencia de la licencia (ADR 0011). Si se migra a maxGraph, este conversor también hay que reemplazarlo; `marked` (MIT) es el reemplazo directo.
  - **Prueba del editor hecha el 2026-12-06** (en una rama desechable, ya borrada): el Rich Text Editor en modo Markdown (35.2.15) con `MarkdownConverter.toHtml(md, { gfm: true })` funciona.
    - La barra aplica Markdown sobre el texto: negrita envuelve con `**` e insertar tabla crea una tabla GFM. La vista previa se actualiza mientras se escribe (`saveInterval` de 200 ms).
    - Se convierten bien los títulos, las tablas, las listas anidadas, las citas, los bloques de código con `class="language-…"` (sin resaltado de sintaxis), el código en línea, los enlaces y las líneas horizontales.
    - El sanitizador de Angular quitó `<script>` y `onerror`, y dejó `javascript:` como `unsafe:`.
    - Al construirlo de verdad:
      - El CSS no puede ir global: con el tema del editor importado en `styles.css`, el CSS inicial pasa de 14 kB a 1,41 MB (185 kB comprimido) y se cargaría hasta en el login. Hay que cargarlo solo con la pantalla de edición (estilos del componente con `ViewEncapsulation.None`, no probado). El JS sí queda en un chunk aparte (838 kB, 150 kB comprimido).
      - El tema del editor no basta: hacen falta también `base`, `icons`, `button`, `input`, `popup`, `toolbar`, `drop-down-button` y `dialog`, además de `QuickToolbarService`.
      - Los estilos de la vista previa deben ser globales o con `::ng-deep`, porque el HTML de `[innerHTML]` no recibe el encapsulado del componente.
      - Las casillas de las listas de tareas (`- [x]`) se pierden porque el sanitizador quita los `<input>`; solo queda el texto.
      - El editor sale en tema claro dentro de la app oscura; hay que aplicar el modo oscuro del tema.
  - **Seguridad:** el contenido lo sube un usuario y termina como HTML.
    - Se muestra con `[innerHTML]`, que pasa por el sanitizador de Angular (quita scripts y atributos `on*`). Nunca se usa `bypassSecurityTrustHtml`. La CSP (`script-src 'self'`) es la segunda barrera.
    - Al guardar o subir: solo Administrador y Arquitecto; solo `.md` en texto UTF-8; tamaño máximo por archivo (por ejemplo 256 KB); `slug` validado contra `^[a-z0-9-]+$`.
  - **En el MCP (decidido el 2026-12-06):** las herramientas `listar_wiki` (slug, título) y `leer_wiki(slug)` devuelven el Markdown tal cual, que la IA lee sin convertir, para que la IA de cada dev responda "¿qué significa X?" o "¿qué patrón recomienda Andina?" con el texto oficial. Son de solo lectura y usan la misma política que el resto del MCP.
  - **Fuera de alcance (primera versión):** comparación visual entre versiones (diff), edición simultánea en vivo, búsqueda de texto completo, imágenes adjuntas, sincronización con git.
  - **Por decidir:**
    - (a) Si las páginas de la guía de uso, que dependen de la versión de la app, se vuelven a sembrar al desplegar o se mantienen a mano desde el panel de admin.
    - (b) Si el editor va como pantalla propia de la wiki (por ejemplo `/ayuda/<slug>/editar`) o dentro del panel de admin que vendrá. Sugerencia: pantalla propia, porque el Arquitecto no administra cuentas.
    - (c) El Rich Text Editor de Syncfusion suma otra pieza a la licencia (ADR 0011). Si Andina no compra la licencia comercial, la alternativa abierta es un `<textarea>` con vista previa y `marked`.
  - **Pasos:**
    1. Entidades y migración de `pagina_wiki` y `pagina_wiki_version`.
    2. Casos de uso `ListarPaginas`, `ObtenerPagina`, `GuardarPagina` (con la versión base y 409), `ListarVersiones` y `RestaurarVersion`, con la política `Gobernar` para escribir y la operación firmada.
    3. Semilla desde `docs/wiki/`.
    4. Herramientas MCP `listar_wiki` y `leer_wiki`.
    5. Ruta `/ayuda` con el conversor y los enlaces desde el editor de diseños; pantalla de edición con el Rich Text Editor en modo Markdown, versiones y restaurar.
    6. Las primeras páginas en `docs/wiki/`.
    **Implementado el 2026-12-06:** `api/Negocio/Wiki/` (sin caso `RestaurarVersion`: restaurar es guardar el contenido de la versión elegida, como dice arriba), migración `Wiki`, semilla `SembrarWiki` en todo ambiente si la tabla está vacía, `listar_wiki`/`leer_wiki`, `/ayuda`, `/ayuda/<slug>` (con `?version=n`) y `/ayuda/<slug>/editar` (guard `gobernarGuard`). Decisiones tomadas por defecto: (b) pantalla propia; (c) el Rich Text Editor de Syncfusion, como dice la spec. El título sale del primer `# …` del Markdown (no hay campo aparte). Subir `.md` lo carga en el editor y queda como versión al guardar (sin endpoint de subida). El tema del editor va como bundle aparte `rte.css` (angular.json, `inject: false`) que la pantalla agrega al abrirse, con `$is-inter-loaded: true` para que no traiga Google Fonts. La firma de cada guardado es la fila de versión (autor y fecha): la tabla `operacion` exige un DEPLOY y no aplica.
    **Queda:** los enlaces "¿qué es esto?" desde el editor de diseños; aviso al salir del editor con cambios sin guardar; borrar o renombrar páginas; `rte.css` no lleva hash (tras actualizar Syncfusion, el navegador puede servir la versión en caché); (a) sigue por decidir.
    **Hecho cuando:** un dev nuevo, solo con la wiki, entiende el flujo, los términos y cómo conectar su IA; un Arquitecto edita una página en la app, la guarda como versión nueva y puede restaurar la anterior, sin desplegar; y `leer_wiki` devuelve ese mismo contenido por MCP.
- [x] **Validador de sintaxis PL/SQL en Rust** (hecho el 2026-12-08, rama `validador-plsql`; ADR 0017, plan `docs/superpowers/plans/2026-12-08-validador-plsql.md`). Crate `plsql/` (Rust → WASM, sin E/S) con el lexer M1 (L001–L008) y el balance de bloques (B001–B003); pantalla `/plsql` que valida mientras se escribe, con línea y columna, y el clic marca el tramo. Contrato y códigos en `plsql/README.md`. El corpus local (16.975 archivos de EMISION y PORTAL) queda limpio salvo un archivo que de verdad está mal (`create or replace EMISION.PACKAGE …`); sumó al lexer la compilación condicional, `5else`, `! =` y el BOM. Queda:
  - **M2 · DDL completo** (columnas, tipos, constraints con su gramática) y, si hace falta, la gramática PL/SQL de ANTLR (`grammars-v4`) en la API para los cuerpos de package y functions.
  - Integrar el validador al MCP y a `CargarLote` (hoy el as-is se asume válido) y una CLI para la IA.
  - Coloreado de sintaxis en el cuadro de `/plsql` (los tokens ya están).
- [x] **Del PL/SQL a una tabla, desde la web** (hecho el 2026-12-08; ADR 0017, ampliación). Al crear una tabla o en su panel, "Importar desde PL/SQL" lee **un** `CREATE TABLE` y llena el nombre y las columnas. Bloquea ante cualquier error de sintaxis o de importación, y avisa si el esquema del script no es el de la BD ("Importar aquí de todos modos" o "Ir a la BD"). No toca la API ni el MCP. Posible iteración: el lexer en el MCP, para validar lo que llega desde `cargar-asis`.
- [x] **Presencia en vivo y lienzo a pantalla completa** (spec aprobada el 2026-12-07: `docs/superpowers/specs/2026-12-07-presencia-en-vivo-design.md`; plan en `docs/superpowers/plans/2026-12-07-presencia-en-vivo.md`). **Implementado el 2026-12-07** en la rama `presencia-en-vivo` (171/171 y 14/14; recorrido con dos navegadores: avatares, cursor, marco de selección, arrastre en vivo, recarga por cambio y por deshacer, tope con el cupo bajado a 1, quitar del proyecto, logout y pantalla completa). Código en `api/Negocio/EnVivo/`. Decidido al construir: el layout se guarda con `PATCH /vistas` por entrada (null borra) y ya no deja operación; las operaciones de vista viejas se ignoran al deshacer; bloquear una cuenta ahora cambia su sello de seguridad. Agregado el mismo día (spec actualizado): Ctrl+Z de los movimientos con una pila local en el navegador, y la caja tomada mientras alguien la edita en el panel (solo aviso; la API no lo exige). Fusionado en `main` el 2026-12-07 por decisión del usuario, sin el recorrido con tres navegadores ni el cambio por MCP con alguien mirando (quedan como validación manual). Verificado en el contenedor (`docker compose up -d --build app`, http://localhost:8080): la CSP deja pasar el WebSocket y cerrar el navegador libera la presencia al instante. Con `ng serve` tarda ~30 s, porque el proxy de Angular no cierra el WebSocket hacia la API. Texto original: Como el modo compartido de draw.io: avatares con halo de color, cursor blanco con halo y nombre, selección ajena marcada (sin bloqueo) y arrastre en vivo; hasta 6 editando y desde la séptima, solo lectura. Hub de SignalR con presencia en memoria; el aviso de cambios sale de `AppDbContext.SaveChangesAsync`, así cubre también el MCP. **Requisito previo:** el layout pasa a guardarse por caja, porque hoy gana el último. Parte 2: lienzo a pantalla completa con la Fullscreen API (detalle por confirmar al tomarla). **Para empezar:** leer la spec y escribir el plan en `docs/superpowers/plans/`. **Hecho cuando:** se cumple el "Hecho cuando" de la spec con tres navegadores.
- [ ] **Tiempo real** para las disputas (hoy se consultan al abrir un diseño y al seleccionar una pieza). Usa el canal de la presencia en vivo (punto anterior).
- [ ] **Fase 2 · colaboración entre equipos** (PROYECTO.md §12): SignalR para cambios y presencia en vivo y control por versión para los choques. Sin RabbitMQ para esto (decidido el 2026-12-05).
- [ ] **Detección de cambios incompatibles** en DTO de otros sistemas (hoy el paquete solo pide que los campos nuevos sean opcionales y nullables).
- [ ] **Fusión de un `externo`** con la pieza real que representa.
- [ ] **El admin revoca tokens MCP de otros** (anotado el 2026-12-07; sin código). Para un token filtrado sin bloquear a la persona: listar los tokens de un usuario (nombre y fechas, nunca el token) y revocar uno desde Administración. Bloquear la cuenta ya corta todos sus tokens (`TokenMcpHandler`, 2026-12-07).
- [ ] **Licencia del diagrama** si Andina lo adopta: Syncfusion comercial o maxGraph (ADR 0011).

## Limpieza menor

- [x] Borrar las ramas ya fusionadas: `git branch -d plan-3-mcp plan-4-angular plan-5-paquete-ia`.
- [x] Borrar el respaldo `C:\Users\Felipe\AppData\Local\Temp\claude\s\513026526401\scratchpad\arqapp-antes-de-reescribir.bundle`, que tiene el correo corporativo.
