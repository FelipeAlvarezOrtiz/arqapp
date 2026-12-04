# Diseño del MVP — Sistema X (nombre de trabajo)

Fecha: 2026-12-04 · Estado: borrador para aprobación

Este documento **reemplaza** a PROYECTO.md en lo que se contradigan. PROYECTO.md sigue valiendo como visión y como referencia del catálogo de tipos, la línea visual y las reglas de base de datos.

---

## 1. Intención y por qué

**El dolor (célula de desarrollo de Andina):**
1. **Falta de coordinación en el sprint.** Varios devs tocan piezas que se cruzan (web, APIs, BD) sin saber qué crea, modifica o da de baja el otro. El resultado es trabajo repetido, tablas creadas que ya existían y choques descubiertos tarde. Además, **hay DEPLOYs del mismo proyecto en curso a la vez**, a cargo de equipos que no saben que el otro toca las mismas piezas.
2. **Crecimiento sin control.** Hay endpoints repetidos y una suma de minimal APIs que quizás debería ser un monolito o pasar a estar tras un gateway. Nadie tiene el mapa completo.
3. **APIs olvidadas.** No se sabe con certeza qué está en uso, qué depende de qué ni qué impacto tendría migrar algo a otra máquina.
4. **Reutilización a ciegas entre sistemas.** Para saber si ya existe una API que haga X (por ejemplo, obtener una póliza) hay que preguntarle a varias personas o buscar en GitHub. Y si se modifica una API ajena, se puede romper a otro sistema que la usa. La regla de Andina es usar el servicio de otro sistema solo si sirve tal cual, o agregarle campos opcionales y nullables.

**La herramienta:** un **mapa compartido y vivo de piezas y dependencias**, con un **catálogo global**: cada pieza tiene un sistema dueño y cualquier sistema puede usarla. Cada sprint se diseña sobre ese mapa (*to-be*), y al llegar a PROD el diseño se convierte en la foto del DEPLOY. El paquete de especificación para la IA es un beneficio secundario.

**Para quién:**
- Primero, una propuesta a la célula en Andina como herramienta interna.
- Si no se adopta, queda como herramienta personal y como **pieza de portfolio**: debe demostrar criterio de ingeniero senior trabajando con la IA como co-worker.

Aprender un lenguaje **no** es objetivo. Las decisiones que PROYECTO.md justificaba solo por aprendizaje se revisaron (§4).

**Éxito:** en la presentación a la célula, cargar el as-is de un proyecto con Claude vía MCP, abrir dos diseños en paralelo y mostrar que el sistema avisa cuando ambos tocan la misma pieza, que responde "¿quién usa esta API?" y que guarda la foto de cada DEPLOY.

## 2. Objetivos, no objetivos y antiobjetivos

**Objetivos del MVP**
- Proyectos con as-is (cargado por IA vía MCP o dibujado) o sistema nuevo.
- Diseños por DEPLOY con ciclo de vida, copia completa desde el mapa vigente del proyecto y foto inmutable al desplegar.
- Editor por niveles (C4) con estados de cambio, panel de propiedades desde el catálogo JSON y pendientes.
- Coordinación: pieza asignada a un dev, brillo amarillo para piezas en disputa con otro diseño abierto, bloqueo de diseños desactualizados y "Actualizar" con lista de conflictos, también entre sistemas.
- Catálogo global de piezas con búsqueda ("¿ya existe?"), uso de piezas de otros sistemas y avisos de duplicado al crear. Un catálogo precargado de APIs de Andina queda fuera: el catálogo se llena a medida que se cargan los sistemas.
- Impacto: quién depende de esta pieza (directo y transitivo), qué hay en el host X y la historia de una pieza entre DEPLOYs.
- Varios usuarios con roles y operaciones firmadas, con deshacer y rehacer por usuario.
- Servidor MCP dentro de la app, con la receta `cargar-asis`.
- Paquete para la IA (README, `openapi.yaml`, `tasks.md`, DDL), al final del MVP.

**No objetivos (después del MVP)**
- Edición en tiempo real o presencia (SignalR), y comentarios.
- Parser de PL/SQL en Rust e importador de DDL en la interfaz. El insumo de BD llega vía MCP: Claude lee los scripts.
- OAuth con Google o Microsoft.
- Matriz CRUD, Ishikawa, comparación visual entre dos DEPLOYs cualesquiera, línea de tiempo gráfica.
- Lectura de GitHub desde el servidor.
- Exportar a PDF o imagen.
- Ambientes (DESA, QA, PROD) como dato: todo diseño recorre los tres, y `Desplegado` significa que llegó a PROD.
- Varios temas visuales: uno solo, con modo oscuro.
- PWA o modo sin conexión.
- Despliegue en un servidor de Andina y demo pública alojada en internet. *(Decisión del builder)* La demo del MVP corre con `docker compose` en el equipo del usuario, con varias cuentas sembradas para mostrar el trabajo en paralelo, y el MCP apunta a `localhost`. El "antiobjetivo" de datos reales aplica al repo público y a cualquier demo futura.

**Antiobjetivos (sería un fracaso aunque funcione)**
- Que la demo pública contenga **arquitectura real de Andina**. La semilla de datos es ficticia (una aseguradora inventada) y los datos reales viven solo en la instancia local del usuario.
- Que la IA escriba directo en la verdad. Toda carga de la IA llega como Borrador y la revisa una persona.
- Que un candado bloquee a alguien. Los avisos de disputa son informativos.
- Que el código fuente de los repos salga del equipo del dev hacia la app. Solo viaja el grafo estructurado.

## 3. Restricciones

- Las reglas de PROYECTO.md §3 «Base de datos» y §10, y las de CLAUDE.md para `arqapp/`:
  - EF Core con PostgreSQL y `UseSnakeCaseNamingConvention()`, todo por LINQ, sin SQL a mano;
  - `DateTimeOffset`/`timestamptz` en UTC y `DateOnly`; `TimeProvider` y nunca `DateTime.Now`;
  - cookie `HttpOnly` desde el mismo origen y nunca tokens en `localStorage`;
  - ningún endpoint que modifique datos sin autenticación.
- Portabilidad a Oracle sin construirla: un solo `DbContext`, sin funciones propias del motor. Las consultas sobre `props` (jsonb) que no se puedan traducir se hacen en memoria sobre el diseño cargado, que tiene unos cientos de filas.
- Interfaz en español (es-CL). La línea visual de PROYECTO.md §2 aplica: tokens CSS, Geist, verde = nuevo, ámbar = modificado, rojo tachado = baja.
- Licencia de Syncfusion Community: sirve para uso personal y para la demo, pero **no cubre a Andina** si la adopta. Es un riesgo aceptado y documentado, con maxGraph (Apache-2.0) como plan B.
- El repo será público para el portfolio: sin secretos ni datos de clientes.

## 4. Enfoques considerados

| Tema | Opciones | Elegida y por qué |
|---|---|---|
| Carga del as-is | **A.** MCP en la app y Claude Code analiza los repos locales · B. la app llama a la API de Claude (Octokit + prompts) · C. escáner determinista sin IA | **A.** Usa los tokens de la suscripción del dev, la app no guarda API keys, el código no sale del equipo y es poco código. B queda para usuarios sin Claude Code; C, como complemento futuro. |
| Transporte del MCP | **Remoto HTTP dentro de la app** · proceso MCP local que reenvía a la API | **Remoto.** Claude Code ya habla HTTP; un proceso local es una pieza más que instalar en cada equipo, sin ninguna ganancia. |
| Diseños en paralelo | **A.** Avisos en vivo + bloqueo por desactualizado + "Actualizar" a pedido con mezcla de tres vías · B. actualización automática al desplegar · C. diseños como diferencias sobre el vigente | **A.** Los choques se ven mientras se diseña. B cambia el trabajo ajeno sin aviso. C hace que cada lectura sea una mezcla y contradice la copia completa. |
| Alcance de una pieza | A. cada proyecto es un ecosistema completo · B. proyectos separados con consultas cruzadas por nombre · **C. catálogo global de piezas con identidad compartida** | **C.** En Andina las APIs se reutilizan entre sistemas (por ejemplo, `ObtienePoliza` de AURORA), y hoy nadie sabe si algo ya existe ni a quién afecta un cambio. B falla con nombres distintos y A no refleja cómo se organiza Andina. |
| Guardado de un diseño | **Copia completa por DEPLOY** con `pieza_id` · deltas | **Copia completa.** Son unos cientos de filas; cada consulta toca un solo diseño. |
| Foto del DEPLOY | columna `snapshot jsonb` · **las filas del DEPLOY desplegado son la foto** | **Las filas.** El snapshot duplicaba los datos. Una foto desplegada nunca se corrige: el cambio va en un DEPLOY nuevo. |
| Frontend | **Angular** · Blazor · React | **Angular**, por la demanda laboral. El usuario lee sus conceptos (componentes, abstracción) sin dificultad y hará la inducción. |
| PWA | sí · **no** | **No.** El modo sin conexión choca con los avisos de disputa; instalarla no aporta y el service worker trae caché obsoleta. |
| Despliegue | API y SPA por separado · **la API sirve el Angular compilado** | **Una sola app.** Mismo origen para la cookie, un solo sitio en IIS. |
| Parser en Rust (Etapa 1 de PROYECTO.md) | mantener como primera etapa · **sacarlo del MVP** | **Fuera.** Solo lo justificaba el aprendizaje, y el MCP cubre la lectura de DDL. |

## 5. Diseño decidido

### 5.1 Arquitectura y repo

```
arqapp/                       ← repo git propio (público)
 ├── api/                     ← ASP.NET Core .NET 11: REST + OpenAPI, /mcp, EF Core, Identity,
 │                              sirve web/ compilado desde wwwroot
 ├── api.tests/               ← xUnit + Testcontainers (PostgreSQL real)
 ├── web/                     ← Angular (standalone + signals), Syncfusion Diagram
 ├── catalog/tipos.json       ← catálogo de tipos y campos obligatorios (fuente única)
 ├── docs/adr/                ← una decisión por archivo (las filas de §4 son las primeras)
 ├── docs/trabajo-con-ia.md   ← cómo se construyó con la IA como co-worker (portfolio)
 ├── docker-compose.yml       ← app + postgres; levanta la demo con un comando
 └── README.md
```

- La semilla de datos de la demo es ficticia y se carga al primer arranque en desarrollo.
- CI en GitHub Actions: build, pruebas de la API, build de Angular y lint.

### 5.2 Modelo de datos

**Idea central: el catálogo de piezas es global, no de un proyecto.** Una pieza (una API, un endpoint como `ObtienePoliza`, una tabla) tiene **un sistema dueño**, pero cualquier proyecto puede usarla en sus diseños, e incluso modificarla. En Andina, cuando una API de otro sistema sirve tal cual, se usa; si le falta algo, se le agregan campos opcionales y nullables. Así se responde "¿ya existe una API que haga X?" y "si la cambio, ¿a quién le pego?" a través de todos los sistemas.

```
proyecto     id, nombre, descripcion, origen (AsIs|Nuevo), creado_en, creado_por
             (un proyecto = un sistema: AURORA, Siniestros…)
pieza        id, tipo, proyecto_dueno_id → proyecto, creado_en
             (identidad global y estable; su nombre y contenido viven en sus versiones)
deploy       id, proyecto_id, codigo (único global; obligatorio desde Aprobado), nombre, objetivo,
             estado, fecha (date, planificada),
             desplegado_en (timestamptz, null hasta llegar a PROD), creado_en, creado_por
componente   id, deploy_id, pieza_id → pieza, base_id → componente (versión de la que se copió;
             null si nació en este diseño), parent_id → componente (null = lienzo de arquitectura),
             tipo, nombre, descripcion, estado_cambio (Existente|Nuevo|Modificado|Baja),
             props (jsonb), asignado_a → usuario?, orden,
             creado_por, modificado_por, modificado_en
relacion     id, deploy_id, origen_id → componente, destino_id → componente,
             tipo (rest|datos|publica|consume|correo|usa|fk), orden?, props (jsonb),
             estado_cambio, creado_por, modificado_por, modificado_en
vista        id, deploy_id, componente_id? (null = arquitectura), layout (jsonb)
operacion    id, deploy_id, usuario_id, grupo_id, via (UI|MCP), tipo, entidad, entidad_id,
             antes (jsonb), despues (jsonb), deshecha, creado_en
token_mcp    id, usuario_id, nombre, hash, creado_en, expira_en, revocado_en
usuario      tablas de ASP.NET Core Identity + roles (Administrador, Editor, Revisor, Lector)
```

- Un `componente` es **una versión de una pieza dentro de un DEPLOY**. El `pieza_id` reemplaza al `linaje_id` de PROYECTO.md y ahora es global.
- **El dueño de la pieza** es el proyecto del diseño donde nació. Cambiar de dueño (migrar una API a otro sistema) queda fuera del MVP.
- **Las relaciones pertenecen a su pieza de origen** (los pasos de `POST /polizas` son de ese endpoint) y viajan y se mezclan con ella.
- Los enums se guardan como texto. Concurrencia optimista con `xmin` por fila.
- **Deshacer:** cada usuario deshace sus propias operaciones, en orden. Si otra persona (o el MCP) modificó después la misma entidad, el deshacer se rechaza con un aviso (PROYECTO.md §3).
- **Pasos de un endpoint** = sus relaciones salientes con `orden`. No llevan tabla propia.
- **DTO y campos**: componentes de tipo `dto`, con sus campos en `props` como lista `{nombre, tipo, obligatorio, descripcion}`.
- `host` es un campo común del catálogo en los tipos desplegables (API, web, gateway, job, broker, BD); de ahí sale "qué hay en el host X".
- `repo` guarda la URL de `git remote`.
- **Layout:** `{nodos:{<componente_id>:{x,y,w,h}}, viewport:{x,y,zoom}}`. Una vista sin posición para un nodo se ordena automáticamente en el cliente al abrirla y se guarda.

**Derivados, sin columnas:**
- **Versión vigente de una pieza:** su componente en el DEPLOY `Desplegado` de mayor `desplegado_en`, **de cualquier proyecto**. Si esa versión está en `Baja`, la pieza está retirada.
- **Mapa vigente de un proyecto:** las piezas de su último DEPLOY desplegado (propias y ajenas que usa), cada una en su versión vigente.
- **Catálogo vigente:** la versión vigente de todas las piezas no retiradas. Es lo que se busca.
- **Componente desactualizado:** `base_id ≠ versión vigente` de su pieza. Un diseño está desactualizado si tiene al menos uno. La marca es por pieza, así que solo afecta donde de verdad hubo cambios.
- **Historia de una pieza:** sus componentes en todos los DEPLOYs, de todos los proyectos, ordenados por `desplegado_en` o por `fecha`.
- **Pieza en disputa:** la misma `pieza_id` en otro diseño *abierto*, **de cualquier proyecto**, con `estado_cambio ≠ Existente`.

### 5.3 Ciclo de vida y edición

```
Borrador → En revisión → Aprobado → En implementación → Desplegado
└──── abierto ──────────┘ └──── cerrado ────────────────┘ └─ foto inmutable ─┘
```

- **Abierto** (Borrador, En revisión): se edita y "toma" sus piezas modificadas, nuevas o dadas de baja.
- **Cerrado** (Aprobado, En implementación): solo lectura y suelta sus piezas. Un Administrador o Editor puede **reabrirlo** a Borrador mientras no esté desplegado; queda como operación firmada.
- **Desplegado:** inmutable para siempre. Se fija `desplegado_en` con `TimeProvider`.
- **Reglas de transición:**
  - **→ Aprobado** exige `codigo` y cero pendientes (campos obligatorios del catálogo).
  - **→ Desplegado** exige que el diseño **no esté desactualizado**.
  - Solo Administrador y Editor cambian estados y editan. Revisor y Lector solo leen.
- **Nuevo diseño de un proyecto:** copia completa de su **mapa vigente**: ids nuevos, misma `pieza_id`, `base_id` = la versión copiada, todo en `Existente`, sin lo retirado.
- **Usar una pieza de otro sistema:** "Agregar desde el catálogo" busca en el catálogo vigente y copia al diseño como `Existente`:
  1. la pieza elegida (por ejemplo, el endpoint `ObtienePoliza`);
  2. su cadena de padres (`polizas-api`);
  3. sus **dependencias directas**, es decir, los destinos de sus relaciones salientes, cada uno con su cadena de padres (`aurora-db › PCK_POLIZAS › FN_OBTIENE`);
  4. esas relaciones salientes.

  **No se trae el resto del sistema dueño**: ni otras APIs, ni otros endpoints, ni el resto del schema. *(Decisión del builder)* Solo las dependencias directas, no las transitivas: traer la cadena completa podría arrastrar medio sistema. Una relación hacia una pieza que no se trajo se muestra hacia la pieza, sin su interior, y el panel de impacto muestra la cadena completa. Las piezas ajenas llevan una etiqueta del dueño ("de AURORA"), y los contenedores ajenos incompletos, la etiqueta "parcial".
- **Modificar una pieza ajena** está permitido, como hace Andina hoy. Al editarla, el panel avisa: *"Esta pieza es de AURORA y la usan N sistemas: los cambios deben ser compatibles (campos nuevos opcionales y nullables)"*. Detectar automáticamente un cambio incompatible (un campo eliminado o un obligatorio nuevo en un DTO) queda fuera del MVP.
- **Proyecto nuevo:**
  - *As-is*: se crea un diseño inicial en Borrador vacío. Se puebla vía MCP o a mano y se lleva hasta Desplegado; queda como línea base.
  - *Sistema nuevo*: el primer diseño parte vacío.

### 5.4 Coordinación entre diseños

- **Brillo amarillo:** al abrir un diseño, el cliente pide sus piezas en disputa (`GET /deploys/{id}/disputas` → pieza, otro DEPLOY y su proyecto, asignado). Vuelve a consultar al seleccionar una pieza. Las piezas en disputa brillan en amarillo con el texto *"También en edición en DEPLOY-0012 · Siniestros (asignada a Juan)"*. No bloquea nada. No hay tiempo real: basta con consultar al abrir y al seleccionar.
- **Buscar antes de crear (catálogo):** una búsqueda por texto (nombre y descripción) y tipo sobre el **catálogo vigente de todos los sistemas** y los diseños abiertos. Responde "¿ya existe una API que obtenga pólizas?". Se usa desde una pantalla de catálogo y desde el aviso de duplicado. La búsqueda es por texto con LINQ (`Contains`, sin mayúsculas), portable a Oracle.
- **Duplicados al crear:** mismo tipo y nombre normalizado (sin mayúsculas ni espacios extremos; en endpoints, método + ruta) en el catálogo vigente o en diseños abiertos. El aviso ofrece **usar la existente** (la agrega desde el catálogo) o continuar igual.
- **Actualizar** (diseños desactualizados). Mezcla de tres vías **por pieza**, con la clave `pieza_id`:
  - *Base* = el componente `base_id`; *Desplegado* = la versión vigente actual de la pieza; *Mío* = el componente del diseño.
  - "Tocado" significa distinto de la base en tipo, nombre, descripción, props, pieza del padre o `estado_cambio`. La posición no cuenta.
  - No lo toqué yo → toma la versión desplegada, incluida su baja (desaparece).
  - Lo toqué solo yo → se queda.
  - Lo tocamos los dos → **conflicto**: la interfaz muestra ambas versiones y el usuario elige.
  - **Piezas nuevas en el mapa:** las piezas del proyecto que nacieron en otro DEPLOY desplegado después de crear el diseño se agregan como `Existente`.
  - Las relaciones se mezclan junto con su pieza de origen, con la clave `(pieza destino, tipo)`.
  - Al terminar, cada `base_id` apunta a la versión vigente, y toda la actualización es un grupo de operaciones que se deshace de una vez.
  - *(Decisión del builder)* La base se compara **normalizada como lo hace `clone`**: todo `estado_cambio` pasa a `Existente`. Así una copia recién hecha no aparece como "tocada".
  - *(Decisión del builder)* **Borrar en un diseño abierto:** una pieza `Nuevo` se elimina de verdad; una heredada (con `base_id`) solo se marca `Baja`. Por lo tanto, "falta en Mío" solo puede significar que era nueva y se borró.
  - *(Decisión del builder)* **Diseño cerrado y desactualizado** (Aprobado o En implementación cuando otro llegó antes a PROD): puede "Actualizar" sin reabrirse si no hay conflictos. Si hay conflictos, hay que reabrirlo a Borrador para resolverlos. Es el caso común, porque los diseños avanzan por DESA y QA en paralelo.

### 5.5 Impacto

- **Dependientes de una pieza:** relaciones entrantes hacia ella (o hacia sus hijos) en la versión vigente de **todas** las piezas, agregadas hacia el ancestro de primer nivel y agrupadas por sistema. Transitivo opcional (recorrido sobre el grafo en memoria).
- **Búsqueda por host** en el catálogo vigente.
- **Historia:** lista de DEPLOYs, de todos los proyectos, donde aparece la pieza, con su `estado_cambio` en cada uno.
- La interfaz advierte que esto responde "según lo dibujado o cargado", no según el tráfico real.

### 5.6 Servidor MCP

- Es un endpoint `/mcp` en la misma app (Streamable HTTP, SDK oficial `ModelContextProtocol.AspNetCore`).
- Se autentica con `Authorization: Bearer <token>`. Cada dev genera su token en Perfil → Tokens MCP; se guarda solo el hash, con expiración y revocación. Las operaciones quedan firmadas por ese usuario con `via = MCP`.
- Configuración en el equipo del dev: `claude mcp add --transport http sistemax <url>/mcp --header "Authorization: Bearer <token>"`.
- **Herramientas:**
  - `listar_proyectos`, `listar_componentes(deploy)`: leer el estado, para que una recarga sea idempotente.
  - `buscar_catalogo(texto, tipo?)`: piezas vigentes de todos los sistemas, con su `pieza_id`, dueño y padres.
  - `cargar_lote(deploy, componentes[], relaciones[])`: todo el grafo en una llamada. Los componentes se identifican por tipo + nombre + ruta de padres, con una clave temporal para enlazar relaciones dentro del lote. Un elemento puede traer `pieza_id` para **referenciar una pieza existente de otro sistema** en vez de crearla. Si ya existen, se actualizan; si no, se crean. Solo opera sobre diseños **abiertos**, y la carga entera es un grupo de operaciones. *(Decisión del builder)* En un diseño sin base (as-is), todo entra como `Existente`. En un diseño *to-be*, lo creado entra como `Nuevo` y lo cambiado como `Modificado`. Las piezas que existen pero no vienen en el lote **no se tocan** y se informan en la respuesta.
  - `crear_diseno(proyecto, nombre)`: crea un diseño en Borrador desde el mapa vigente, o vacío si es as-is.
- **Prompt MCP `cargar-asis`**, la receta que cualquier IA conectada sigue:
  1. Leer primero el gateway (`ocelot.json`: upstream → host, puerto y path downstream) para resolver qué API hay detrás de cada ruta; el nombre del host suele revelar la API real.
  2. Por cada API: endpoints (controllers, `Map*`), clientes HTTP y sus URL base, cadenas de conexión (nunca credenciales), `DbContext`, `DbSet` y SQL de Dapper para los pasos de datos.
  3. Scripts de BD: tablas, vistas y packages con sus firmas.
  4. Web: rutas y llamadas a APIs.
  5. Antes de crear una pieza que pertenece a **otro sistema** (por ejemplo, una API que se llama vía gateway y cuyo repo no se descargó), buscarla con `buscar_catalogo` y referenciarla por `pieza_id`. Si no existe en el catálogo, se crea como tipo `externo` y se informa. Fusionar después ese externo con la pieza real, cuando su sistema se cargue, queda fuera del MVP.
  6. Mapear todo al catálogo de tipos, registrar `repo` desde `git remote`, enviar un solo `cargar_lote` e informar lo que no se pudo resolver.
  - Supuesto: los repos están descargados en el equipo del dev.

### 5.7 Interfaz (MVP)

- **Inicio:** lista de proyectos con su vigente y sus diseños abiertos. "Nuevo proyecto" pregunta si es as-is o sistema nuevo.
- **Editor:** el prototipo es la referencia de comportamiento y estilo. Niveles con doble clic y migas de pan, paleta contextual según el contenedor, panel de propiedades desde `catalog/tipos.json` con su campo `asignado_a`, pendientes, deshacer y rehacer, brillo de disputa y aviso de duplicado.
- **Catálogo:** búsqueda de piezas vigentes de todos los sistemas (texto y tipo), con su dueño, su descripción y quién la usa. Desde el editor, "Agregar desde el catálogo".
- **Panel de impacto e historia** de la pieza seleccionada.
- **Pantalla "Actualizar"** con la lista de conflictos.
- **Perfil:** tokens MCP. **Administración:** usuarios y roles. El Administrador crea cuentas; no hay registro abierto después de la primera.
- **Al iniciar Angular, el primer trabajo es un spike de Syncfusion** (PROYECTO.md §3, cuatro pruebas, salvo la de exportar, que sale del MVP). Si falla, se usa maxGraph.

### 5.8 Paquete para la IA (último del MVP)

Se genera desde un diseño Aprobado según la estructura de PROYECTO.md §7, sin `.pks`: `README.md`, `openapi.yaml` por API y `tasks.md` por pieza, más el DDL de tablas y vistas nuevas o modificadas. Se descarga como zip.

## 6. Orden de construcción

1. Esqueleto del repo, CI, `docker-compose`, ADRs de §4.
2. Modelo con EF Core y migraciones, Identity con roles, operaciones con deshacer y rehacer, catálogo JSON.
3. API REST: proyectos, diseños, componentes y relaciones, transiciones, disputas, duplicados, actualizar, impacto. Pruebas de integración con Testcontainers; la mezcla de tres vías lleva pruebas unitarias propias.
4. Servidor MCP y su receta. Hito de demo temprana: cargar el as-is ficticio desde Claude Code y verlo vía Scalar.
5. Angular: spike de Syncfusion → editor → coordinación → impacto.
6. Paquete para la IA.
7. README y `docs/trabajo-con-ia.md` del portfolio.

## 7. Queda a criterio del builder

- Forma exacta de los endpoints REST y los DTO (el cliente de Angular se genera desde el OpenAPI).
- Granularidad de las operaciones y su fusión (el prototipo fusiona cambios del mismo usuario en menos de 2,5 s).
- Algoritmo de ordenamiento automático (el layout jerárquico de Syncfusion es el candidato).
- Contenido exacto de la semilla ficticia: dos o tres DEPLOYs con un diseño abierto en paralelo para mostrar el brillo.
- Versión de Angular (la estable vigente) y librería de pruebas del frontend.

## 8. Seguimiento fuera de este documento

- Actualizar PROYECTO.md y CLAUDE.md: el parser en Rust deja de ser la Etapa 1, el trabajo "codo a codo" pasa a co-trabajo, la Etapa 2 incluye el MCP y desaparece `snapshot jsonb`.
