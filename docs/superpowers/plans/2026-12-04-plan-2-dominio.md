# Plan 2 · Dominio — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** La API completa del dominio: proyectos y diseños, edición de piezas, ciclo de vida, catálogo global con búsqueda y "agregar desde el catálogo", disputas (brillo amarillo), actualización con mezcla de tres vías, impacto, y una semilla ficticia que muestra todo. Al terminar, la demo se puede recorrer completa desde Scalar.

**Architecture:** CQRS por casos de uso, con la forma de MediatR pero **sin MediatR** (ADR 0012). Cada caso de uso es un archivo `api/Negocio/<Tema>/<Caso>.cs` con una clase contenedora que anida su `…Command` o `…Query` (record), su `…Response` (record) y su `Handler`. Los handlers se registran solos (escaneo del ensamblado) y los endpoints los reciben inyectados: no hay `Send` ni despachador. Las Queries solo leen (`AsNoTracking`); los Commands escriben, y cada request es un grupo de operaciones firmado (plan 1). Los handlers devuelven `Result<T>`: los errores de negocio viajan en el resultado y `ToHttp` los convierte en ProblemDetails. Toda escritura carga la entidad y luego la modifica (nunca `Update`/`Attach`), para que `RegistrarOperaciones` capture bien el "antes". La infraestructura del plan 1 (`Auth/`, `Datos/`, `Operaciones/`, `Catalogo/`) no se mueve.

**Tech Stack:** el del plan 1. Sin paquetes nuevos (en particular, sin MediatR).

**Spec:** `docs/superpowers/specs/2026-12-04-mvp-design.md` §5.2–§5.5 (y §5.3 para las reglas de transición). Plan anterior: `docs/superpowers/plans/2026-12-04-plan-1-fundacion.md`.

## Forma de un caso de uso

```csharp
namespace ArqApp.Negocio.Disenos;

public sealed class CrearDiseno
{
    public sealed record CrearDisenoCommand(string Nombre);
    public sealed record CrearDisenoResponse(Guid DisenoId);

    public sealed class Handler(AppDbContext db, Vigencia vigencia, Copiador copiador)
    {
        public async Task<Result<CrearDisenoResponse>> Handle(Guid proyectoId, CrearDisenoCommand c, CancellationToken ct)
        {
            if (!await db.Proyectos.AnyAsync(p => p.Id == proyectoId, ct)) return Result<CrearDisenoResponse>.NotFound("El proyecto no existe.");
            ...
            return Result<CrearDisenoResponse>.Success(new(diseno.Id));
        }
    }
}
```

```csharp
// Negocio/Disenos/DisenosEndpoints.cs
g.MapPost("/proyectos/{id:guid}/disenos", async (Guid id, CrearDiseno.CrearDisenoCommand c, CrearDiseno.Handler h, CancellationToken ct) =>
        (await h.Handle(id, c, ct)).ToHttp(r => TypedResults.Created($"/api/deploys/{r.DisenoId}", r)))
    .RequireAuthorization(Politicas.Editar)
    .Produces<CrearDiseno.CrearDisenoResponse>(201).ProducesProblem(404);
```

- **Nombres únicos:** los records anidados llevan el nombre del caso (`CrearDisenoCommand`, no `Command`), porque el OpenAPI nombra los esquemas por el nombre corto del tipo y el plan 4 genera el cliente Angular desde ahí.
- Los ids de ruta van como parámetro de `Handle`, no dentro del Command.
- Un handler puede inyectar otro handler cuando reusa un caso completo (por ejemplo, la semilla o `cargar_lote` del plan 3). La lógica compartida que no es un caso de uso va en servicios de `Negocio/Comun/`.

## Global Constraints

- Todas las del plan 1: snake_case por convención, LINQ sin SQL a mano, `TimeProvider`, enums como texto, `xmin`, cookie + header `X-ArqApp: 1`, mensajes en español (es-CL), commits `paso N: …` con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Errores de negocio = `Result<T>`, no excepciones.** `Failure` → 400, `NotFound` → 404, `Conflict` → 409, `Invalid` → 422, cada uno con mensaje en español y un `Detalle` opcional que va a `extensions["detalle"]` del ProblemDetails. Las excepciones quedan para lo inesperado; la única que se traduce globalmente es `DbUpdateConcurrencyException` → 409 *"Otra persona modificó esto; recarga."*.
- **Toda mutación del dominio exige `Politicas.Editar`** y un diseño **abierto** (`Borrador` o `EnRevision`), comprobado con `Guardas.DisenoEditableAsync`. Si no, 409 con *"El diseño está cerrado: reábrelo para editarlo."*, salvo la excepción explícita de "Actualizar" en diseños cerrados sin conflictos (Task 7).
- **Las lecturas exigen sesión**, con cualquier rol.
- **Cargar y luego mutar:** los handlers nunca usan `Update()`/`Attach()` sobre entidades desconectadas.
- **Concurrencia optimista desde el cliente:** los PATCH de componentes y relaciones reciben `version` (el `xmin` que el cliente leyó). Se asigna como `OriginalValue` de `Version`; si choca → 409 (vía el manejador global).
- **Normalización de nombres** (duplicados y disputas): `trim`, minúsculas y espacios internos colapsados. En endpoints, `"{METHOD} {ruta}"` con METHOD en mayúsculas desde `props.method` (por defecto `GET`).
- Las consultas sobre `props` (host, method) se hacen en memoria sobre conjuntos ya filtrados.
- Sin ambientes ni snapshot (spec §5.2).
- **Contratos con nombre:** todo endpoint recibe y devuelve `record`s con nombre (anidados en su caso de uso, o en `Negocio/<Tema>/Dtos.cs` si los comparten varios casos), mediante `TypedResults` y con `Produces`/`ProducesProblem` cuando hay varios códigos. No se devuelven objetos anónimos. Los nombres de propiedades JSON son los camelCase que aparecen en este plan.

## Review Focus

1. **Un endpoint que modifica un diseño `Desplegado`, `Aprobado` o `EnImplementacion`** → 409 y nada cambia; la foto desplegada es inmutable. *(Task 3: `EditarComponente_DisenoCerrado_409`; Task 4: `Desplegado_NoAdmiteTransiciones`)*
2. **Copiar un mapa cuyas piezas tienen la versión vigente en DEPLOYs de otro sistema** → el padre y las relaciones se reconectan por `pieza_id`, sin apuntar a componentes de otro DEPLOY. *(Task 2: `CrearDiseno_UsaVersionVigenteDeOtroSistema`)*
3. **Dos diseños del mismo proyecto; uno se despliega con una pieza nueva y el otro no la tiene** → el segundo queda desactualizado y no puede desplegarse hasta actualizar; si no, la pieza desaparecería del mapa. *(Task 1: `Desactualizado_PorPiezaNuevaEnElMapa`; Task 7: `Actualizar_AgregaPiezasNuevasDelMapa`)*
4. **Actualizar cuando solo cambié los pasos (relaciones) de un endpoint** → cuenta como "tocado" y no se pierden. *(Task 7: `Actualizar_RelacionesPropias_CuentanComoTocado`)*
5. **Búsqueda o duplicados con mayúsculas, espacios extra o un endpoint escrito con otro método** → se normaliza; `GET /polizas` y `POST /polizas` no son duplicados. *(Task 5: `Duplicados_Normaliza_YDistingueMetodo`)*
6. **Un handler que devuelve error a medio camino** → no deja cambios guardados a medias (no llama a `SaveChangesAsync` antes de validar todo).

---

### Task 1: Base: Result, registro de handlers, guardas, normalización, inferencia de relación y vigencia

**Files:**
- Create: `api/Negocio/Comun/Result.cs`, `api/Negocio/Comun/Handlers.cs`, `api/Negocio/Comun/Guardas.cs`, `api/Negocio/Comun/Normalizar.cs`, `api/Negocio/Comun/TipoRelacion.cs`, `api/Negocio/Comun/Vigencia.cs`, `api/Negocio/Comun/ManejadorConcurrencia.cs`
- Create: `docs/adr/0012-cqrs-sin-mediatr.md`
- Modify: `api/Program.cs` (`AddHandlers()`, `Vigencia`, `AddProblemDetails` + manejador de concurrencia)
- Create: `api.tests/Infra/Escenario.cs`, `api.tests/VigenciaTests.cs`

**Interfaces:**
- Produces (namespace `ArqApp.Negocio.Comun`):
  - `readonly record struct Unit { static Unit Value }`.
  - `sealed record Result<T>(T? Value, int Status, string? Error = null, object? Detalle = null)` con `bool IsSuccess => Status < 300` y fábricas `Success(T)`, `Failure(string, object? detalle = null)` (400), `NotFound(string)` (404), `Conflict(string, object? detalle = null)` (409), `Invalid(string, object? detalle = null)` (422). Para propagar un error a otro tipo: `Result<U> Como<U>()` (mismo status, error y detalle).
  - `static class ResultHttp`:
    - `IResult ToHttp<T>(this Result<T> r, Func<T, IResult> ok)`: si `IsSuccess` → `ok(r.Value!)`; si no → `TypedResults.Problem(detail: r.Error, statusCode: r.Status, extensions: detalle is null ? null : {["detalle"] = detalle})`.
    - `IResult ToHttp<T>(this Result<T> r)` = `ToHttp(v => v is Unit ? TypedResults.NoContent() : TypedResults.Ok(v))`.
  - `static class Handlers { IServiceCollection AddHandlers(this IServiceCollection s) }`: registra como scoped cada tipo anidado, no abstracto, llamado `Handler` del ensamblado de la API.
  - `static class Guardas { Task<Result<Deploy>> DisenoEditableAsync(AppDbContext db, Guid deployId, CancellationToken ct) }`: 404 *"El diseño no existe."*; 409 *"El diseño está cerrado: reábrelo para editarlo."* si no está en `Borrador` ni `EnRevision`; si no, `Success(deploy)` (con seguimiento, para mutarlo).
  - `sealed class ManejadorConcurrencia : IExceptionHandler`: `DbUpdateConcurrencyException` → 409 ProblemDetails *"Otra persona modificó esto; recarga."*; lo demás no lo maneja.
  - `static class Normalizar { static string Nombre(string tipo, string nombre, JsonObject props) }`
  - `static class TipoRelacion { static string Inferir(string tipoOrigen, string tipoDestino) }`: port literal de `kindFor` (prototipo.html:357-365). Los conjuntos `DBO` y las listas se copian tal cual (`DBO` = tabla, vista, procedure, function, package, dbjob, secuencia, trigger).
  - `sealed class Vigencia(AppDbContext db)` (scoped):
    - `Task<Componente?> VersionVigenteAsync(Guid piezaId)`: el componente de esa pieza en el DEPLOY `Desplegado` de mayor `DesplegadoEn`, de **cualquier** proyecto; puede estar en `Baja`.
    - `Task<Dictionary<Guid, Componente>> VersionesVigentesAsync(bool incluirRetiradas = false)`: pieza → versión vigente. Sin retiradas excluye las que están en `Baja`.
    - `Task<Deploy?> UltimoDesplegadoAsync(Guid proyectoId)`
    - `Task<IReadOnlyList<Componente>> MapaVigenteAsync(Guid proyectoId)`: piezas del último DEPLOY desplegado del proyecto que no estén en `Baja` en él, cada una en su versión vigente global y sin las retiradas. Sin DEPLOY desplegado → lista vacía.
    - `Task<bool> DesactualizadoAsync(Guid deployId)`: true si (a) algún componente tiene `BaseId` ≠ id de la versión vigente de su pieza, o (b) alguna pieza del mapa vigente del proyecto no está en el diseño.
  - ADR 0012: CQRS por casos de uso con la forma de MediatR (Command/Query + Handler anidados en una clase por caso), sin MediatR: sin licencia comercial (v13+), sin reflexión de despacho, F12 llega al handler; `Result<T>` como en los proyectos del autor. Consecuencia: el endpoint conoce el tipo del handler (acoplamiento aceptado).
  - Pruebas: `Escenario` (helper sobre `ApiFactory`) con métodos que crean datos directamente vía `AppDbContext` firmado:
    - `Task<Guid> Proyecto(string nombre)`
    - `Task<Guid> Deploy(Guid proyecto, EstadoDeploy estado, DateTimeOffset? desplegadoEn = null, string? codigo = null)`
    - `Task<Componente> Componente(Guid deploy, string tipo, string nombre, Guid? parent = null, Guid? pieza = null, Guid? baseId = null, EstadoCambio estado = Nuevo, JsonObject? props = null)`: crea la `Pieza` si no se da, con dueño = el proyecto del deploy.
    - `Task<Relacion> Relacion(Guid deploy, Guid origen, Guid destino, string tipo = "rest", int? orden = null)`
    - `Guid Editor`, `Guid Editor2`: dos usuarios Editor ("Ana" y "Beto") creados en `InitializeAsync`.

- [ ] **Step 1: Escribir las pruebas que fallan** (`VigenciaTests.cs` + `TipoRelacion` / `Normalizar` / `Result` en la misma clase)
  - `Inferir_PortaKindFor`: `("endpoint","tabla")→"datos"`, `("pagina","endpoint")→"rest"`, `("tabla","tabla")→"fk"`, `("cola","job")→"consume"`, `("endpoint","cola")→"publica"`, `("job","plantilla")→"correo"`, `("servicio","repositorio")→"usa"`.
  - `Normalizar_Endpoint`: `("endpoint","  /Polizas/{id} ", {method:"get"})` → `"GET /polizas/{id}"`; `("tabla","  POLIZA   HIST ", {})` → `"poliza hist"`.
  - `VersionVigente_EsLaDelUltimoDesplegado_DeCualquierProyecto`: la pieza X aparece en D1 (AURORA, desplegado 10:00) y en D2 (Siniestros, desplegado 11:00) → la versión vigente es la de D2. Un diseño en Borrador posterior no cuenta.
  - `MapaVigente_ExcluyeBajasYRetiradas`: el último desplegado de AURORA tiene A (Existente), B (Baja) y C; C quedó en `Baja` en un DEPLOY posterior de Siniestros → el mapa es solo [A].
  - `MapaVigente_SinDesplegados_Vacio`.
  - `Desactualizado_PorBaseVieja`: el diseño copia X de D1; luego se despliega D2 con X modificada → true.
  - `Desactualizado_PorPiezaNuevaEnElMapa`: el diseño de AURORA se crea desde D1; luego se despliega D3 de AURORA con una pieza nueva Y → true.
  - `Desactualizado_AlDia_False`.
  - `Result_SeTraduceAProblemDetails`: un endpoint de prueba registrado solo en el test que devuelve `Result<Unit>.Conflict("x", new { a = 1 }).ToHttp()` → 409 con `detail == "x"` y `detalle.a == 1`; `Success(Unit.Value)` → 204.
  - `Concurrencia_SeTraduceA409`: un endpoint de prueba que lanza `DbUpdateConcurrencyException` → 409 con el mensaje.

- [ ] **Step 2: Correr y verificar que fallan**

Run: `dotnet test arqapp.slnx --filter VigenciaTests`
Expected: FAIL (tipos no definidos).

- [ ] **Step 3: Implementar.** La versión vigente se calcula con LINQ: componentes unidos a deploys `Desplegado`, agrupados por `PiezaId`, tomando el de mayor `DesplegadoEn` (subconsulta correlacionada o `GroupBy` + `OrderByDescending().First()`, lo que EF traduzca). En `Program.cs`: `AddHandlers()`, `AddScoped<Vigencia>()`, `AddProblemDetails()`, `AddExceptionHandler<ManejadorConcurrencia>()` y `app.UseExceptionHandler()`.

- [ ] **Step 4: Correr y verificar que pasan**

Run: `dotnet test arqapp.slnx`
Expected: PASS.

- [ ] **Step 5: Commit** — `paso 6: base del dominio (Result, handlers) y vigencia de piezas`

---

### Task 2: Proyectos y diseños (crear, copiar el mapa, leer)

**Files:**
- Create: `api/Negocio/Comun/Copiador.cs`, `api/Negocio/Comun/Pendientes.cs`
- Create: `api/Negocio/Proyectos/CrearProyecto.cs`, `api/Negocio/Proyectos/ListarProyectos.cs`, `api/Negocio/Proyectos/ProyectosEndpoints.cs`
- Create: `api/Negocio/Disenos/CrearDiseno.cs`, `api/Negocio/Disenos/ObtenerDiseno.cs`, `api/Negocio/Disenos/ActualizarDatosDiseno.cs`, `api/Negocio/Disenos/DisenosEndpoints.cs`
- Modify: `api/Program.cs`
- Create: `api.tests/DisenosTests.cs`

**Interfaces:**
- Consumes: `Vigencia`, `Result`, `Guardas` (Task 1); `CatalogoTipos` (plan 1).
- Produces:
  - `sealed class Copiador(AppDbContext db)` (scoped, en Comun): `Task<Dictionary<Guid, Guid>> CopiarAsync(Guid deployDestino, IReadOnlyList<Componente> versiones, IReadOnlyDictionary<Guid, Guid>? yaEnDestino = null)` devuelve pieza → id del componente nuevo (incluye `yaEnDestino`). Por cada versión crea un componente con los mismos `Tipo`, `Nombre`, `Descripcion`, `Props` (clonado), `Orden` y `PiezaId`, más `Id` nuevo, `DeployId = destino`, `BaseId = versión.Id`, `EstadoCambio = Existente`, `AsignadoA = null` y `ParentId` = el componente nuevo cuya pieza es la del padre de la versión (si el padre no está en el mapa, el componente **no se copia**). Copia las relaciones salientes de cada versión (en su propio DEPLOY) que no estén en `Baja` y cuyo destino tenga pieza en el resultado, como `Existente`. Procesa en orden de profundidad (padres antes que hijos). No llama a `SaveChangesAsync`: lo hace el handler.
  - `static class Pendientes { Dictionary<Guid, string[]> Calcular(CatalogoTipos cat, IEnumerable<Componente> componentes) }`: por componente no `Baja`, las claves de los campos obligatorios (`r:1`) vacíos; solo los que tienen alguno.
  - `CrearProyecto` — `CrearProyectoCommand(string Nombre, string? Descripcion, OrigenProyecto Origen)` → `CrearProyectoResponse(Guid ProyectoId, Guid DisenoId)`: crea el proyecto y su primer diseño en `Borrador`, vacío, con nombre `"As-is"` (AsIs) o `"Diseño inicial"` (Nuevo) y `Fecha` = hoy en `America/Santiago`.
  - `ListarProyectos` — `ListarProyectosQuery` → `IReadOnlyList<ProyectoResumen>` con `ProyectoResumen(Guid Id, string Nombre, OrigenProyecto Origen, DeployVigente? Vigente, IReadOnlyList<DisenoAbierto> Abiertos)`, `DeployVigente(Guid Id, string? Codigo, DateTimeOffset DesplegadoEn)`, `DisenoAbierto(Guid Id, string? Codigo, string Nombre, EstadoDeploy Estado)`.
  - `CrearDiseno` — `Handle(Guid proyectoId, CrearDisenoCommand(string Nombre))` → `CrearDisenoResponse(Guid DisenoId)`: diseño en `Borrador` con la copia del `MapaVigenteAsync`. Copia también las vistas del último DEPLOY desplegado del proyecto, remapeando `ComponenteId` y las claves de `layout.nodos` vía pieza.
  - `ObtenerDiseno` — `Handle(Guid deployId)` → `DisenoDetalle(DeployDto Deploy, IReadOnlyList<ComponenteDto> Componentes, IReadOnlyList<RelacionDto> Relaciones, IReadOnlyList<VistaDto> Vistas, bool Desactualizado, IReadOnlyDictionary<Guid, string[]> Pendientes)`. Estos DTOs van en `Negocio/Disenos/Dtos.cs` porque otros casos los reusan. Cada `ComponenteDto` incluye `Version` y `ProyectoDueno` (`ProyectoRef(Guid Id, string Nombre)`, para la etiqueta "de AURORA").
  - `ActualizarDatosDiseno` — `Handle(Guid deployId, ActualizarDatosDisenoCommand(string? Codigo, string? Nombre, string? Objetivo, DateOnly? Fecha))` → `Unit`: solo en diseño abierto (`Guardas`); un código repetido → `Conflict("El código DEPLOY-XXXX ya existe.")`.
  - Endpoints:
    - `POST /api/proyectos` (Editar) → 201 `CrearProyectoResponse`
    - `GET /api/proyectos` → 200 `ProyectoResumen[]`
    - `POST /api/proyectos/{id}/disenos` (Editar) → 201 `CrearDisenoResponse`; 404 si el proyecto no existe
    - `GET /api/deploys/{id}` → 200 `DisenoDetalle`; 404
    - `PATCH /api/deploys/{id}` (Editar) → 204; 404/409

- [ ] **Step 1: Escribir las pruebas que fallan** (por HTTP con `ClienteComo(Editor)`, salvo indicación)
  - `CrearProyecto_AsIs_CreaDisenoBorradorVacio` (nombre `"As-is"`).
  - `CrearProyecto_ComoLector_403`.
  - `CrearDiseno_CopiaMapaVigente`: el último desplegado tiene `polizas-api › GET /polizas/{id}` con una relación `datos` → `aurora-db › POLIZA`. El diseño nuevo tiene 4 componentes `Existente` con `BaseId` = cada versión, la jerarquía reconstruida y 1 relación `Existente` entre los componentes nuevos.
  - `CrearDiseno_UsaVersionVigenteDeOtroSistema`: el endpoint de AURORA fue modificado (nombre `"/polizas/{id}/v2"`) en un DEPLOY desplegado de Siniestros → la copia de AURORA trae `"/polizas/{id}/v2"` con su padre = el componente nuevo de `polizas-api`.
  - `CrearDiseno_CopiaVistasRemapeadas`: la vista de arquitectura con `layout.nodos[<idViejo>] = {x:10,y:20}` → en el diseño nuevo, `layout.nodos[<idNuevo>]` vale lo mismo.
  - `CrearDiseno_ProyectoInexistente_404`.
  - `GetDiseno_IncluyePendientesYDesactualizado`: un `api` sin `framework` → `pendientes[id]` contiene `"framework"`; `desactualizado == false`.
  - `PatchDeploy_CodigoRepetido_409`.

- [ ] **Step 2: Correr y verificar que fallan** — `dotnet test arqapp.slnx --filter DisenosTests` → FAIL.

- [ ] **Step 3: Implementar `Copiador`, `Pendientes`, los casos de uso y los endpoints** (`app.MapProyectos()`, `app.MapDisenos()` en `Program.cs`; `AddScoped<Copiador>()`).

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 7: proyectos y diseños con copia del mapa vigente`

---

### Task 3: Edición de componentes, relaciones y vistas

**Files:**
- Create en `api/Negocio/Edicion/`: `CrearComponente.cs`, `EditarComponente.cs`, `EliminarComponente.cs`, `CrearRelacion.cs`, `EditarRelacion.cs`, `EliminarRelacion.cs`, `GuardarVista.cs`, `EdicionEndpoints.cs`
- Create: `api.tests/EdicionTests.cs`

**Interfaces:**
- Consumes: `CatalogoTipos` (plan 1), `TipoRelacion`, `Guardas`, `Result` (Task 1).
- Produces: un caso de uso por endpoint. Todos devuelven `Conflict` si el diseño no está abierto (vía `Guardas`) y `Failure` si el tipo no existe en el catálogo.
  - `CrearComponente` — `POST /api/deploys/{id}/componentes` `CrearComponenteCommand(string Tipo, string Nombre, Guid? ParentId, string? Descripcion, JsonObject? Props)` → 201 `CrearComponenteResponse(Guid Id, Guid PiezaId)`. Valida que `Tipo` esté en `HijosPermitidos(tipo del padre o null)` (si no, `Failure("Un {tipo} no puede ir dentro de {tipoPadre}.")`) y que el padre sea del mismo diseño. Crea la `Pieza` (dueño = proyecto del diseño) y el componente `Nuevo`.
  - `EditarComponente` — `PATCH /api/componentes/{id}` `EditarComponenteCommand(uint Version, string? Nombre, string? Descripcion, JsonObject? Props, Guid? AsignadoA, EstadoCambio? EstadoCambio)` → 204. Si el componente tiene `BaseId` y está `Existente`, al editarlo pasa a `Modificado`. `EstadoCambio` acepta solo `Baja` (dar de baja) o `Existente`/`Modificado` (restaurar), y solo en heredados (con `BaseId`). `AsignadoA` debe ser un usuario existente.
  - `EliminarComponente` — `DELETE /api/componentes/{id}` → 204. Si es `Nuevo` sin `BaseId`: borra de verdad el subárbol y las relaciones que tocan el subárbol. Si es heredado: marca `Baja` el componente y su subárbol heredado (los `Nuevo` del subárbol se borran).
  - `CrearRelacion` — `POST /api/deploys/{id}/relaciones` `CrearRelacionCommand(Guid OrigenId, Guid DestinoId, string? Tipo, int? Orden, JsonObject? Props)` → 201 `CrearRelacionResponse(Guid Id)`. Sin `Tipo` → `TipoRelacion.Inferir`. Origen y destino deben ser del mismo diseño.
  - `EditarRelacion` — `PATCH /api/relaciones/{id}` `EditarRelacionCommand(uint Version, int? Orden, JsonObject? Props, EstadoCambio? EstadoCambio)` y `EliminarRelacion` — `DELETE /api/relaciones/{id}`, con las mismas reglas Nuevo/heredado que los componentes. Editar una relación heredada `Existente` la pasa a `Modificado`.
  - `GuardarVista` — `PUT /api/deploys/{id}/vistas` `GuardarVistaCommand(Guid? ComponenteId, JsonObject Layout)` → 204. Upsert por `(deploy, componenteId)`.
  - El tipo exacto de `Version` es el que el plan 1 mapeó para `xmin` (verificar en `Entidades.cs`).

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `CrearComponente_CreaPiezaYComponenteNuevo`
  - `CrearComponente_HijoNoPermitido_400` (una `tabla` dentro de una `api`)
  - `CrearComponente_TipoDesconocido_400`
  - `EditarHeredado_PasaAModificado`
  - `EditarComponente_VersionVieja_409`: dos PATCH con la misma `version` → el segundo da 409.
  - `EditarComponente_DisenoCerrado_409`: con el diseño en `Aprobado` y en `Desplegado`.
  - `EliminarNuevo_BorraSubarbolYRelaciones`
  - `EliminarHeredado_MarcaBajaSubarbol`
  - `CrearRelacion_InfiereTipo` (endpoint → tabla ⇒ `datos`)
  - `CrearRelacion_EntreDisenos_400`
  - `GuardarVista_Upsert`
  - `Edicion_QuedaComoOperacionFirmada`: tras un POST de componente existe una `Operacion` `Crear` con `UsuarioId` = el editor.

- [ ] **Step 2: Correr y verificar que fallan** — `dotnet test arqapp.slnx --filter EdicionTests` → FAIL.

- [ ] **Step 3: Implementar los casos de uso y los endpoints** (cargar y luego mutar; `version` como `OriginalValue`; la `DbUpdateConcurrencyException` la traduce `ManejadorConcurrencia`).

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 8: edición de componentes, relaciones y vistas`

---

### Task 4: Ciclo de vida, deshacer/rehacer por HTTP y pendientes del plan 1

**Files:**
- Create: `api/Negocio/Disenos/CambiarEstado.cs`, `api/Negocio/Disenos/DeshacerCambio.cs`, `api/Negocio/Disenos/RehacerCambio.cs`
- Modify: `api/Negocio/Disenos/DisenosEndpoints.cs`
- Modify: `api/Auth/AuthEndpoints.cs`, `api/Auth/UsuariosEndpoints.cs` (menores diferidos del plan 1)
- Create: `api.tests/CicloDeVidaTests.cs`

**Interfaces:**
- Consumes: `Vigencia.DesactualizadoAsync`, `Pendientes`, `Deshacer` (plan 1, `Operaciones/Deshacer.cs`), `ContextoOperacion`.
- Produces:
  - `CambiarEstado` — `POST /api/deploys/{id}/estado` `CambiarEstadoCommand(EstadoDeploy Estado)` → 204. Transiciones permitidas: Borrador↔EnRevision, EnRevision→Aprobado, Aprobado→EnImplementacion, EnImplementacion→Desplegado, y reabrir Aprobado|EnImplementacion→Borrador. Cualquier otra → `Conflict("No se puede pasar de {a} a {b}.")`.
    - **→ Aprobado** exige `Codigo` y cero pendientes en los componentes que no están en `Baja`; si no, `Invalid(…, detalle: new BloqueoAprobacion(bool SinCodigo, IReadOnlyDictionary<Guid, string[]> Pendientes))` → 422.
    - **→ Desplegado** exige `!DesactualizadoAsync`; si no, `Conflict("El diseño está desactualizado: actualízalo antes de desplegar.")`. Fija `DesplegadoEn = reloj.GetUtcNow()`.
  - `DeshacerCambio` y `RehacerCambio` — `POST /api/deploys/{id}/deshacer` y `/rehacer` → 200 `ResultadoDeshacer` (plan 1) si fue `Hecho` o `NadaQueHacer`; 409 con `detalle = ResultadoDeshacer` si fue `Rechazado`. Una `DbUpdateConcurrencyException` (doble clic) se captura en el handler → 200 `NadaQueHacer`. El usuario sale de `ContextoOperacion.UsuarioId`.
  - Menores del plan 1: revisar el resultado de `AddToRoleAsync` (si falla, revertir y devolver 400), usando una transacción en `/api/usuarios`; el 409 por carrera de `primera-cuenta` lleva el mismo mensaje que el 409 normal. Se quedan donde están (`Auth/`): son infraestructura de identidad.

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `Aprobar_SinCodigo_422` y `Aprobar_ConPendientes_422_ListaCampos`.
  - `Aprobar_Completo_204` y `Reabrir_AprobadoABorrador_204`.
  - `Desplegar_Desactualizado_409` y `Desplegar_FijaDesplegadoEn` (= hora del `FakeTimeProvider`).
  - `Desplegado_NoAdmiteTransiciones` (ni reabrir).
  - `Transicion_Invalida_409` (Borrador → Desplegado).
  - `Deshacer_Http_DevuelveRechazoConNombre`: Ana edita, Beto edita lo mismo, Ana deshace → 409 con `detalle.bloqueadoPor == "Beto"`.
  - `Rehacer_Http_TrasDeshacer_200`.

- [ ] **Step 2: Correr y verificar que fallan** — `--filter CicloDeVidaTests` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 9: ciclo de vida y deshacer por HTTP`

---

### Task 5: Catálogo global: búsqueda, duplicados y agregar desde el catálogo

**Files:**
- Create en `api/Negocio/CatalogoGlobal/`: `PiezaCatalogo.cs` (DTO compartido), `BuscarPiezas.cs`, `BuscarDuplicados.cs`, `AgregarDesdeCatalogo.cs`, `CatalogoGlobalEndpoints.cs`
- Create: `api.tests/CatalogoGlobalTests.cs`

La carpeta se llama `CatalogoGlobal` para no chocar con `api/Catalogo/` (catálogo de tipos, plan 1).

**Interfaces:**
- Consumes: `Vigencia`, `Copiador`, `Normalizar`, `Guardas`.
- Produces (los tres handlers son públicos y el plan 3 — `cargar_lote` — los inyecta y reusa):
  - `PiezaCatalogo(Guid PiezaId, string Tipo, string Nombre, string? Descripcion, IReadOnlyList<string> Ruta /*nombres de los padres*/, ProyectoRef ProyectoDueno, string Origen /*"vigente"|"diseno"*/, DeployRef? Deploy)` con `DeployRef(Guid Id, string? Codigo)`.
  - `BuscarPiezas` — `GET /api/catalogo/piezas?texto=&tipo=` → `PiezaCatalogo[]`. Busca en las versiones vigentes no retiradas y en los componentes `Nuevo` de diseños abiertos. El texto se compara normalizado y por `Contains` contra el nombre normalizado y la descripción en minúsculas. Máximo 50 resultados, ordenados por nombre.
  - `BuscarDuplicados` — `GET /api/deploys/{id}/duplicados?tipo=&nombre=&parentId=&method=` → `PiezaCatalogo[]`. Mismo tipo y mismo nombre normalizado. Si hay `parentId`, solo se consideran las piezas cuyo padre es la **misma pieza** que la del `parentId` (por eso dos `GET /{id}` en APIs distintas no son duplicados). Se excluyen las piezas del propio diseño.
  - `AgregarDesdeCatalogo` — `POST /api/deploys/{id}/desde-catalogo` `AgregarDesdeCatalogoCommand(Guid PiezaId)` → 201 `AgregarDesdeCatalogoResponse(Guid ComponenteId)`. Copia vía `Copiador`:
    1. la versión vigente de la pieza;
    2. su cadena de padres (versiones vigentes);
    3. los destinos de sus relaciones salientes, cada uno con su cadena de padres;
    4. esas relaciones.

    No trae otras piezas. Reusa (`yaEnDestino`) las piezas que el diseño ya tiene. Si la pieza ya está en el diseño → `Conflict("Esta pieza ya está en el diseño.")`. Si está retirada o no tiene versión vigente → `NotFound`.

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `Buscar_EncuentraEnOtroSistema` (`"obtienepoliza"` encuentra `ObtienePoliza` de AURORA desde Siniestros, con `proyectoDueno.nombre == "AURORA"`).
  - `Buscar_IncluyeNuevosDeDisenosAbiertos` (`origen == "diseno"`).
  - `Buscar_ExcluyeRetiradas`.
  - `Duplicados_Normaliza_YDistingueMetodo`: existe `GET /polizas`; `nombre="  /POLIZAS ", method="get"` → 1 resultado; `method="POST"` → 0.
  - `Duplicados_MismoNombreOtroPadre_NoCuenta`.
  - `DesdeCatalogo_TraePiezaPadresYDependenciasDirectas`: endpoint `ObtienePoliza` (en `polizas-api`) → EXEC `aurora-db › PCK_POLIZAS › FN_OBTIENE`, y `FN_OBTIENE` → `usa` `TABLA_X`. El diseño de Inspecciones recibe exactamente `polizas-api`, `ObtienePoliza`, `aurora-db`, `PCK_POLIZAS` y `FN_OBTIENE` (no `TABLA_X`, no otros endpoints), más 1 relación.
  - `DesdeCatalogo_YaPresente_409`.

- [ ] **Step 2: Correr y verificar que fallan** — `--filter CatalogoGlobalTests` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 10: catálogo global, duplicados y agregar desde el catálogo`

---

### Task 6: Disputas (brillo amarillo)

**Files:**
- Create: `api/Negocio/Coordinacion/ObtenerDisputas.cs`, `api/Negocio/Coordinacion/CoordinacionEndpoints.cs`
- Create: `api.tests/DisputasTests.cs`

**Interfaces:**
- Produces:
  - `ObtenerDisputas` — `GET /api/deploys/{id}/disputas` → `Disputa[]` con `record Disputa(Guid ComponenteId, Guid PiezaId, Guid OtroDeployId, string? OtroCodigo, string OtroNombre, string OtroProyecto, string? AsignadoA)`. Una disputa es:
    - (a) un componente de este diseño cuya pieza aparece en **otro diseño abierto de cualquier proyecto** con `EstadoCambio ≠ Existente` (aunque aquí esté sin tocar: avisa antes de editar); o
    - (b) un componente `Nuevo` de este diseño con el mismo tipo, nombre normalizado y pieza del padre que un `Nuevo` de otro diseño abierto.

    Los diseños cerrados no generan disputas.

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `Disputa_MismaPiezaModificadaEnOtroDiseno`, con `OtroProyecto == "Siniestros"` y `AsignadoA == "Beto"`.
  - `Disputa_AunqueAquiNoEsteTocada`.
  - `Disputa_NuevosConMismoNombre`.
  - `SinDisputa_SiElOtroEstaCerrado` (Aprobado).
  - `SinDisputa_SiElOtroNoLaToca` (Existente).

- [ ] **Step 2: Correr y verificar que fallan** — `--filter DisputasTests` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 11: disputas entre diseños abiertos`

---

### Task 7: Actualizar (mezcla de tres vías por pieza)

**Files:**
- Create en `api/Negocio/Coordinacion/`: `Mezcla.cs` (servicio con el algoritmo), `ObtenerPlanActualizacion.cs` (Query), `ActualizarDiseno.cs` (Command)
- Modify: `api/Negocio/Coordinacion/CoordinacionEndpoints.cs`, `api/Program.cs` (`AddScoped<Mezcla>()`)
- Create: `api.tests/ActualizarTests.cs`

**Interfaces:**
- Consumes: `Vigencia`, `Copiador`.
- Produces:
  - `record FotoPieza(string Tipo, string Nombre, string? Descripcion, JsonObject Props, Guid? PadrePieza, EstadoCambio Estado, IReadOnlyList<FotoRelacion> Relaciones)` y `record FotoRelacion(Guid DestinoPieza, string Tipo, int? Orden, JsonObject Props, EstadoCambio Estado)`. Las relaciones salientes van ordenadas por `(DestinoPieza, Tipo, Orden)`. **Normalizada** = `Estado` (de la pieza y de sus relaciones) pasado a `Existente`. La igualdad compara campo a campo, con `JsonNode.DeepEquals` para `Props`.
  - `record Conflicto(Guid PiezaId, string Tipo, string Nombre, FotoPieza Mia, FotoPieza? Desplegada /*null = retirada*/)`.
  - `record PlanActualizacion(int Automaticos, int Nuevas, IReadOnlyList<Conflicto> Conflictos)`.
  - `sealed class Mezcla(AppDbContext db, Vigencia v, Copiador c)`: `Task<PlanActualizacion> PlanAsync(Guid deployId)` (solo lectura) y `Task<IReadOnlyList<Conflicto>> AplicarAsync(Guid deployId, IReadOnlyDictionary<Guid, string> resoluciones)`: aplica en el `DbContext` y devuelve los conflictos sin resolver; si hay alguno, no modifica nada. No guarda: guarda el handler.
  - `ObtenerPlanActualizacion` — `GET /api/deploys/{id}/actualizacion` → `PlanActualizacion`.
  - `ActualizarDiseno` — `POST /api/deploys/{id}/actualizar` `ActualizarDisenoCommand(IReadOnlyDictionary<Guid, string> Resoluciones /* pieza → "mia" | "desplegada" */)` → 204, o `Conflict(…, detalle: conflictos sin resolver)`.

  Algoritmo, por componente M del diseño cuya `BaseId` ≠ versión vigente V de su pieza:

  ```text
  B = FotoPieza(base, normalizada) · D = V en Baja ? null : FotoPieza(V, normalizada) · Mf = FotoPieza(M, sin normalizar)
  tocadoMio = Mf ≠ B (incluye Estado ≠ Existente y cambios en relaciones salientes)
  tocadoDesp = D ≠ B
  si !tocadoDesp                      → solo rebase: M.BaseId = V.Id
  si !tocadoMio                       → tomar desplegada
  si tocadoMio y Mf normalizada == D  → solo rebase (mismo cambio)
  si no                               → conflicto: se resuelve con resoluciones[pieza]; sin resolución → no se aplica nada
  tomar desplegada: D null → borrar M, su subárbol y las relaciones que lo tocan;
                    si no  → copiar campos de V a M, Estado = Existente, BaseId = V.Id,
                             reemplazar sus relaciones salientes por las de V (destinos mapeados por pieza)
  "mia": M.BaseId = V.Id, sin otros cambios
  ```

  Después, las piezas del mapa vigente que faltan en el diseño se agregan con `Copiador` (con `yaEnDestino` = las piezas del diseño). Todo en un request, así que es un solo grupo de operaciones.
  - **Diseño cerrado** (Aprobado o EnImplementacion): se permite solo si el plan no tiene conflictos; si los tiene → `Conflict("Hay conflictos: reabre el diseño para resolverlos.")`. Desplegado → `Conflict`.

- [ ] **Step 1: Escribir las pruebas que fallan** (escenario base: AURORA D1 desplegado; los diseños A y B se crean desde D1; luego B se modifica y se despliega)
  - `Actualizar_NoTocadoPorMi_TomaDesplegada`
  - `Actualizar_SoloMio_SeQueda` (B no tocó esa pieza; rebase sin cambios)
  - `Actualizar_AmbosIgual_SoloRebase`
  - `Actualizar_Conflicto_SinResolucion_409_YNadaCambia`
  - `Actualizar_Conflicto_ResueltoMia` y `Actualizar_Conflicto_ResueltoDesplegada`
  - `Actualizar_RetiradaEnDesplegado_BorraSiNoLaToque`
  - `Actualizar_RelacionesPropias_CuentanComoTocado`: A solo agregó un paso (relación) al endpoint y B renombró el endpoint → conflicto, no pérdida del paso.
  - `Actualizar_AgregaPiezasNuevasDelMapa` (B agregó Y → A recibe Y `Existente` con su padre).
  - `Actualizar_TrasActualizar_YaNoEstaDesactualizado` y luego `→ Desplegado` = 204.
  - `Actualizar_DisenoCerradoSinConflictos_204` y `Actualizar_DisenoCerradoConConflictos_409`.
  - `Actualizar_SeDeshaceEnteroDeUnaVez`.

- [ ] **Step 2: Correr y verificar que fallan** — `--filter ActualizarTests` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 12: actualizar con mezcla de tres vías`

---

### Task 8: Impacto: dependientes, host e historia

**Files:**
- Create en `api/Negocio/Impacto/`: `ObtenerDependientes.cs`, `BuscarPorHost.cs`, `ObtenerHistoria.cs`, `ImpactoEndpoints.cs`
- Create: `api.tests/ImpactoTests.cs`

**Interfaces:**
- Consumes: `Vigencia`.
- Produces:
  - `ObtenerDependientes` — `GET /api/piezas/{piezaId}/dependientes?transitivo=false&deploy=` → `Dependiente[]` con `Dependiente(Guid PiezaId, string Nombre, string Tipo, string Proyecto, int Nivel, IReadOnlyList<string> Tipos /*de relación*/)`.
    - Grafo: si viene `deploy`, los componentes y relaciones de ese diseño; si no, las versiones vigentes no retiradas y sus relaciones (que no estén en `Baja`).
    - Las relaciones que llegan a la pieza **o a cualquiera de sus descendientes** se agregan al **ancestro de primer nivel del origen**, excluyendo el propio ancestro de la pieza.
    - `transitivo=true` recorre en anchura sobre ese grafo agregado (`Nivel` = distancia), sin ciclos.
  - `BuscarPorHost` — `GET /api/catalogo/host/{host}` → `PiezaCatalogo[]` (Task 5): las versiones vigentes con `props.host` igual (sin distinguir mayúsculas), con su proyecto.
  - `ObtenerHistoria` — `GET /api/piezas/{piezaId}/historia` → `PasoHistoria[]` con `PasoHistoria(Guid DeployId, string? Codigo, string Nombre, string Proyecto, EstadoDeploy EstadoDeploy, DateOnly Fecha, DateTimeOffset? DesplegadoEn, EstadoCambio EstadoCambio)`, de todos los proyectos, ordenada por `DesplegadoEn` (los no desplegados al final, por `Fecha`).

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `Dependientes_AgregaAlAncestroYAgrupaPorSistema`: `inspecciones-web › Pagina` → `polizas-api › ObtienePoliza`, y `siniestros-api › X` → mismo endpoint. Los dependientes de `polizas-api` son `inspecciones-web` (Inspecciones) y `siniestros-api` (Siniestros), cada uno con `tipos = ["rest"]`.
  - `Dependientes_Transitivo_Niveles` (A→B→C: los dependientes transitivos de C son B nivel 1 y A nivel 2).
  - `Dependientes_ExcluyeRetiradasYBajas`.
  - `Host_BuscaSinMayusculas`.
  - `Historia_ListaTodosLosDeploys_YEstados` (Nuevo en D1, Modificado en D2 de otro sistema, Baja en D3).

- [ ] **Step 2: Correr y verificar que fallan** — `--filter ImpactoTests` → FAIL.

- [ ] **Step 3: Implementar.**

- [ ] **Step 4: Correr y verificar que pasan** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Commit** — `paso 13: impacto, host e historia`

---

### Task 9: Semilla ficticia de la demo

**Files:**
- Create: `api/Negocio/Semilla/CargarSemilla.cs`
- Modify: `api/Program.cs` (en Development, después de migrar y sembrar roles: si `Semilla:Activa` y no hay proyectos, ejecutar `CargarSemilla.Handler`), `README.md` (cuentas de la demo y qué mostrar)
- Create: `api.tests/SemillaTests.cs`

**Interfaces:**
- Produces: `CargarSemilla.Handler` con `Task<Result<Unit>> Handle(CancellationToken ct)`. Inyecta y usa los handlers de los casos de uso (no inserta filas a mano), firmando con el usuario sembrado correspondiente (asignando `ContextoOperacion.UsuarioId` antes de cada bloque). Datos **ficticios** ("Aseguradora Andina"; ningún nombre real de Andina):
  - **Usuarios** (contraseña `Demo-Andina1`, solo en Development): `admin@andina.demo` (Administrador, "Admin"), `ana@andina.demo` (Editor, "Ana"), `beto@andina.demo` (Editor, "Beto") y `rita@andina.demo` (Revisor, "Rita").
  - **Proyecto "Emisión"** (AsIs), con DEPLOY-0101 desplegado:
    - `emision-web` (Angular) › página "Emitir póliza";
    - `polizas-api` (.NET 10, host `srv-api-01`) › `GET /polizas/{id}` y `POST /polizas`;
    - `emision-db` (Oracle, host `ora-01`) › `POLIZA` y `PCK_POLIZAS` › `FN_OBTIENE`;
    - `gateway-andina` (Ocelot) › una ruta;
    - relaciones: página→POST, GET→`FN_OBTIENE` (EXEC) y POST→`POLIZA` (INSERT).
  - **Proyecto "Siniestros"** (AsIs), con DEPLOY-0102 desplegado: `siniestros-api` › `POST /siniestros` → **referencia vía catálogo** (`AgregarDesdeCatalogo`) a `GET /polizas/{id}` de Emisión.
  - **Diseños abiertos en paralelo:** DEPLOY-0103 de Emisión (Borrador, Ana), que modifica `GET /polizas/{id}` (agrega un campo), y DEPLOY-0104 de Siniestros (Borrador, Beto), que también lo modifica. Así ambos muestran el brillo amarillo.
  - Un endpoint `GET /polizas/legacy` dado de baja en DEPLOY-0103, para mostrar el rojo tachado.
  - **Todos los campos obligatorios del catálogo llenos** (`framework`, `repo`, `motor`, `columnas`…, con URLs de repo ficticias `https://git.andina.demo/...`), y DEPLOY-0103 con código. Así se puede aprobar sin pendientes; los planes 4 y 5 lo usan en la demo y en el golden del paquete.
  - Una tabla `POLIZA_HIST` **Modificada** en DEPLOY-0103 (agrega una columna), para que el paquete del plan 5 tenga DDL.
  - Si un handler devuelve error, la semilla se detiene y devuelve ese error (falla visible al arrancar en Development).

- [ ] **Step 1: Escribir la prueba que falla** — `Semilla_ArmaElEscenarioDeLaDemo`:
  - 2 proyectos;
  - `GET /api/deploys/{0103}/disputas` incluye `GET /polizas/{id}` con `OtroProyecto == "Siniestros"`;
  - los dependientes de `polizas-api` incluyen `siniestros-api`;
  - el catálogo encuentra `"polizas"`;
  - cargar dos veces no duplica (idempotente por "hay proyectos").

- [ ] **Step 2: Correr y verificar que falla** — `--filter SemillaTests` → FAIL.

- [ ] **Step 3: Implementar `CargarSemilla` y la carga en `Program.cs`.** El arranque de pruebas no debe sembrar: se controla con la configuración `Semilla:Activa` (true en `appsettings.Development.json`, false en `ApiFactory`).

- [ ] **Step 4: Correr toda la suite** — `dotnet test arqapp.slnx` → PASS.

- [ ] **Step 5: Verificación manual:** `docker compose down -v && docker compose up -d`, `dotnet run --project api --launch-profile https`, iniciar sesión en Scalar como `ana@andina.demo`, abrir DEPLOY-0103, ver sus disputas, buscar `"polizas"` en el catálogo y pedir los dependientes de `polizas-api`.

- [ ] **Step 6: Commit** — `paso 14: semilla ficticia de la demo`

---

## Lo que viene

- **Plan 3 · MCP:** `/mcp`, tokens Bearer (y su exención del CSRF), `listar_proyectos`, `listar_componentes`, `buscar_catalogo`, `cargar_lote` y `crear_diseno` sobre los handlers de este plan, más la receta `cargar-asis`.
- **Plan 4 · Angular** y **plan 5 · paquete para la IA**.
