# Orden por capas (columnas y cebolla) · Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** que el nivel raíz de un diseño se ordene por capas (columnas o cebolla), automáticamente tras una carga por MCP y a pedido desde Ordenar, y sumar el tipo `cache`.

**Architecture:** el servidor solo deja el modo en `vista.layout.orden` (jsonb de la vista raíz) al cargar un lote. El cálculo de posiciones es una función pura en `web/src/app/editor/layout.ts`, que usan tanto la primera apertura (`posiciones()`) como el botón Ordenar.

**Tech Stack:** ASP.NET Core .NET 11 + EF Core (api), servidor MCP C# SDK, Angular standalone + signals + Syncfusion Diagram (web).

**Spec:** `docs/superpowers/specs/2026-12-05-orden-por-capas-design.md`

## Global Constraints

- Sin pruebas nuevas (regla vigente del usuario). Cada tarea se cierra con build en verde y las pruebas existentes en verde: `dotnet build arqapp.slnx`, `dotnet test arqapp.slnx` (168), `npm run build` y `npx ng test --watch=false` en `web/` (14).
- Antes de tocar `web/`, invocar las skills `modern-web-guidance`, `angular-developer` y `typescript-advanced-types` (CLAUDE.md).
- Interfaz en español (es-CL). Colores solo desde tokens o desde el catálogo, nunca fijos en los componentes.
- El layout es presentación: va en el `jsonb` de `vista`, sin operación firmada (igual que `GuardarVista`).
- EF Core solo por LINQ; nada de SQL a mano.
- Si la API local bloquea `bin/` al compilar, se detiene sin preguntar.
- Commits firmados con la cuenta personal ya configurada en `arqapp/.git/config`; terminan con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Recarga sobre un diseño ya ordenado:** si la vista raíz ya tiene `layout.nodos`, `cargar_lote` no escribe `orden` y las piezas nuevas caen debajo, como hoy. Nunca se reacomoda solo lo que el usuario ya ubicó.
2. **`orden` inválido** (`"Columnas"`, `"grid"`): el lote completo se rechaza con un error claro y no se aplica nada.
3. **Tipos raíz desconocidos** (un tipo que se agregue después al catálogo): van en una columna o anillo final, sin romper el cálculo.
4. **Columnas vacías y nivel con una sola caja:** sin huecos entre columnas; una sola caja queda en el margen (columnas) o al centro (cebolla).
5. **Ciclos y flechas hacia atrás** (API → gateway): el orden por vecinos no entra en bucle (usa solo las capas ya ubicadas).

---

### Task 1: API · tipo cache, parámetro `orden` y receta

**Files:**
- Modify: `catalog/tipos.json` (`raiz` y nuevo tipo `cache` junto a `mailing`)
- Modify: `api/Negocio/Comun/TipoRelacion.cs`
- Modify: `api/Negocio/Carga/CargarLote.cs` (record `LoteCarga`, `Validar`, antes del `SaveChangesAsync`)
- Modify: `api/Mcp/HerramientasEscritura.cs` (`CargarLote`)
- Modify: `api/Mcp/PromptsArq.cs` (pasos 2 y 7)

**Interfaces:**
- Produces: `vista.layout.orden` = `"columnas" | "cebolla"` en la vista con `ComponenteId == null`. Lo lee la Task 2.
- Produces: tipo de catálogo `cache` en `raiz`. Lo usa la Task 2 para las columnas.

- [ ] **Step 1: tipo `cache` en `catalog/tipos.json`.** Agregar `"cache"` a `raiz` entre `"mailing"` y `"db"`. Definir el tipo con la misma forma que `mailing`:
  - `etiqueta` "Cache", `plural` "caches", `color` "#0E7490", `campoClave` "producto", `forma` null, `hijos` [].
  - Campos: `producto` (control `opcion`, opciones `["Redis", "Memcached", "Otro"]`, obligatorio), `host` (texto, etiqueta "Host"), `notas` (texto, etiqueta "Prefijos y TTL").
- [ ] **Step 2: relación hacia la cache.** En `TipoRelacion.Inferir`, la línea de datos pasa a `if (Dbo.Contains(b) || b is "db" or "cache") return "datos";`.
- [ ] **Step 3: `orden` en el lote.**
  - `LoteCarga` suma un último parámetro `string? Orden = null`.
  - En `Validar`: si `lote.Orden` no es null y no es exactamente `"columnas"` o `"cebolla"`, agregar el error `orden debe ser "columnas" o "cebolla".`
  - En `Handle`, justo antes del `await db.SaveChangesAsync(ct)`: buscar la vista con `DeployId == deploy.Id && ComponenteId == null`. Si no existe, o si `Layout["nodos"]` no es un `JsonObject` con al menos una entrada, poner `Layout["orden"] = lote.Orden ?? "columnas"`. La vista se crea si no existe, con la misma forma que en `GuardarVista`.
- [ ] **Step 4: parámetro en la herramienta MCP.** `CargarLote` en `HerramientasEscritura.cs` suma `[Description("Orden del lienzo en la carga inicial: \"columnas\" (por defecto) o \"cebolla\"")] string? orden = null` antes del `CancellationToken`, y lo pasa a `new(deployId, componentes, relaciones ?? [], orden)`.
- [ ] **Step 5: receta `cargar-asis`.**
  - Paso 2: agregar al final `Registra el uso de Redis o caché (IDistributedCache, StackExchange.Redis, cadenas de conexión sin credenciales) como pieza "cache".`
  - Paso 7: agregar `Si el usuario pidió el orden en cebolla, pasa orden = "cebolla"; si no, omítelo.`
- [ ] **Step 6: verificar.** Correr `dotnet build arqapp.slnx` y `dotnet test arqapp.slnx`. Esperado: 0 errores y 168 pruebas en verde. Si alguna prueba cuenta los tipos de `raiz`, ajustar ese número (no es una prueba nueva).
- [ ] **Step 7: commit.**

```bash
git add catalog/tipos.json api/Negocio/Comun/TipoRelacion.cs api/Negocio/Carga/CargarLote.cs api/Mcp/HerramientasEscritura.cs api/Mcp/PromptsArq.cs
git commit -m "MCP: tipo cache y parámetro orden en cargar_lote"
```

### Task 2: Web · cálculo por capas y primera apertura

**Files:**
- Modify: `web/src/app/editor/layout.ts`
- Modify: `web/src/app/editor/diseno.store.ts:33` (tipo `Layout`)
- Modify: `web/src/app/editor/editor.component.ts:159` (`layout`)
- Modify: `web/src/app/editor/traductor.ts` (`ICONOS`)

**Interfaces:**
- Consumes: `vista.layout.orden` (Task 1), `NodoVista.tipo`, `ancho`, `alto`, `nombre`, `FlechaVista.origen` y `destino`.
- Produces: `export type ModoOrden = 'columnas' | 'cebolla'` y `export function porCapas(nodos: NodoVista[], flechas: FlechaVista[], modo: ModoOrden): Posiciones` en `layout.ts`. Lo usa la Task 3.
- Produces: `posiciones(nodos, flechas, guardado, modo?: ModoOrden)`, con el cuarto parámetro opcional.

- [ ] **Step 1: capas y orden dentro de cada capa.** En `layout.ts` definir:

```ts
export type ModoOrden = 'columnas' | 'cebolla';
/// Capas del nivel raíz, de izquierda a derecha (o del centro hacia afuera). Dentro de una capa, primero el orden de esta lista.
const CAPAS = [['web'], ['gateway', 'externo'], ['api'], ['broker', 'job', 'mailing'], ['cache'], ['db']];
const POR_COLUMNA = 6, SEP_CAPA = 160;
```

Agrupar las cajas por capa; un tipo que no esté en `CAPAS` va a una capa final extra. Omitir las capas vacías.

Orden dentro de una capa: primero el índice del tipo dentro de su grupo (gateway antes que externo); después el baricentro, es decir, el promedio de la posición (índice de orden) de sus vecinos en las capas **ya ubicadas**, mirando flechas en ambos sentidos; las que no tienen vecinos van al final; el desempate final es por `nombre` con `localeCompare('es')`.

- [ ] **Step 2: `porCapas` en modo `columnas`.**
  - Cada capa se parte en trozos de `POR_COLUMNA`, y cada trozo es una subcolumna.
  - Entre subcolumnas de la misma capa se usa `SEP_X`; entre capas, `SEP_CAPA`. El ancho de una subcolumna es el `ancho` máximo de sus cajas.
  - Dentro de una subcolumna, las cajas se apilan con `SEP_Y`, y la subcolumna se centra verticalmente respecto de la más alta.
  - Todo parte en `MARGEN`.
- [ ] **Step 3: `porCapas` en modo `cebolla`.** La capa 0 es el centro. Si tiene una sola caja, va en el centro; si tiene más, forman su propio anillo. Cada anillo `k`, con `n` cajas, usa:

```ts
// d = diagonal máxima de las cajas del anillo; el radio crece lo justo para que no se toquen ni pisen el anillo anterior.
r[k] = Math.max(r[k-1] + dPrev / 2 + d / 2 + SEP_CAPA / 2, (n * (d + SEP_X)) / (2 * Math.PI));
// caja i: ángulo 2π·i/n − π/2, centro (r·cos, r·sin); posición = centro − (ancho/2, alto/2)
```

Al final, trasladar todo para que el mínimo de x e y quede en `MARGEN`.

- [ ] **Step 4: modo en `posiciones()`.** Sumar `modo?: ModoOrden` como cuarto parámetro. Si hay modo, el nivel tiene cajas y **ninguna** tiene posición guardada, devolver `{ posiciones: porCapas(nodos, flechas, modo), nuevas: nodos.map(n => n.id) }`. En cualquier otro caso, el comportamiento sigue como hoy.
- [ ] **Step 5: conectar la primera apertura.**
  - En `diseno.store.ts`, `Layout` suma `orden?: ModoOrden`.
  - En `editor.component.ts`, `layout` pasa como cuarto argumento `this.store.nivel() === null ? this.store.layouts()['raiz']?.orden : undefined`. El `effect` que guarda las posiciones nuevas no cambia.
- [ ] **Step 6: icono de `cache`.** En `ICONOS`, agregar `cache: 'M3 4h10v3H3zM3 9h10v3H3zM5 5.5h1M5 10.5h1M10 5.5l1 1M10 10.5l1 1'`, que es un trazo de 16×16 en el estilo de los demás.
- [ ] **Step 7: verificar.** En `web/`, correr `npm run build` y `npx ng test --watch=false`. Esperado: build sin errores y 14 pruebas en verde.
- [ ] **Step 8: commit.**

```bash
git add web/src/app/editor/layout.ts web/src/app/editor/diseno.store.ts web/src/app/editor/editor.component.ts web/src/app/editor/traductor.ts
git commit -m "Editor: orden por capas (columnas y cebolla) en la primera apertura"
```

### Task 3: Web · menú Ordenar con columnas y cebolla

**Files:**
- Modify: `web/src/app/editor/diagrama.component.ts` (botón de la línea 116, `ordenar()` en la 409 y los inputs)
- Modify: `web/src/app/editor/editor.component.ts:110` (pasar `[raiz]`)

**Interfaces:**
- Consumes: `porCapas`, `ModoOrden` (Task 2) y `ConfirmarDialog` (`titulo`, `texto`, `boton`, `aceptar`, `cerrar`).

- [ ] **Step 1: input `raiz`.** `DiagramaComponent` suma `readonly raiz = input(false)`. El editor le pasa `[raiz]="store.nivel() === null"`.
- [ ] **Step 2: menú.** El botón Ordenar abre un menú con el atributo `popover` (sin librerías; antes, revisar `modern-web-guidance` para popover y anchor positioning). El menú tiene tres opciones:
  - "Separar encimadas", que es el `ordenar()` de hoy.
  - "Por columnas" y "Cebolla", solo si `raiz()`. Se muestra el botón aunque no haya flechas cuando `raiz()` es verdadero, porque ordenar por capas tiene sentido sin flechas.
- [ ] **Step 3: confirmación.** Agregar `readonly porOrdenar = signal<ModoOrden | null>(null)`. Las dos opciones de capas lo fijan, y con eso se muestra `<app-confirmar titulo="Ordenar por capas" texto="Reacomoda todas las cajas de este nivel; se pierde la posición que les diste a mano." boton="Ordenar" />`. Aceptar llama a `ordenar(modo)` y limpia la señal.
- [ ] **Step 4: `ordenar(modo?: ModoOrden)`.** Si viene `modo`, `actual` parte de `porCapas(this.nodos(), this.flechas(), modo)` en lugar de las posiciones del lienzo. Se aplican esas posiciones a los nodos (`offsetX = x + width/2`, igual que con `movidas`) antes de `separar`. El resto del método (separar, guardar, re-trazar las flechas y centrar las etiquetas) no cambia.
- [ ] **Step 5: verificar.** En `web/`, correr `npm run build` y `npx ng test --watch=false`. Esperado: build sin errores y 14 pruebas en verde.
- [ ] **Step 6: commit.**

```bash
git add web/src/app/editor/diagrama.component.ts web/src/app/editor/editor.component.ts
git commit -m "Editor: Ordenar ofrece separar, por columnas y cebolla"
```

### Task 4: Validación en el navegador y docs

**Files:**
- Modify: `docs/mcp.md` (Herramientas; mover el punto de layout a "Resuelto")

- [ ] **Step 1: levantar la app.** `docker compose up -d postgres`, `dotnet run --project api --launch-profile https` y `cd web && npm start`.
- [ ] **Step 2: recorrer con la skill `agent-browser`.**
  - Abrir EmisionesPorIA y usar Ordenar → Por columnas: las cajas quedan en columnas web | gateway + externo | API | … | BD, con un máximo de 6 por subcolumna. Tomar captura.
  - Usar Ordenar → Cebolla: la web queda al centro y los anillos hacia afuera. Tomar captura.
  - Recargar la página: las posiciones se mantienen.
  - En un nivel interno, el menú solo ofrece "Separar encimadas".
- [ ] **Step 3: docs.** En `docs/mcp.md`, agregar en Herramientas `cargar_lote(…, orden?)`, con una línea sobre `columnas`/`cebolla` y su aplicación solo en la carga inicial. Mover el punto "Layout de la carga inicial" de "Por corregir" a "Resuelto". Mencionar el tipo `cache`.
- [ ] **Step 4: commit.**

```bash
git add docs/mcp.md docs/superpowers/specs/2026-12-05-orden-por-capas-design.md docs/superpowers/plans/2026-12-05-orden-por-capas.md
git commit -m "Docs: orden por capas en la carga por MCP"
```
