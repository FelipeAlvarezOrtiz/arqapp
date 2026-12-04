# Plan 1 · Fundación — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Dejar el repo `arqapp/` con la API .NET 11 arrancando, el modelo completo en PostgreSQL, el login con roles, las operaciones firmadas con deshacer y rehacer, y el catálogo de tipos servido. Es la base sobre la que se montan los planes 2 (dominio), 3 (MCP), 4 (Angular) y 5 (paquete para la IA).

**Architecture:** Una sola API ASP.NET Core con minimal APIs organizadas por carpeta de funcionalidad. Un `AppDbContext` (Identity + modelo) con EF Core y Npgsql. Las operaciones se registran en el propio `SaveChangesAsync`, a partir del ChangeTracker, así que ninguna mutación puede saltárselas. Las pruebas de integración usan PostgreSQL real con Testcontainers.

**Tech Stack:** .NET SDK 11.0.100 · ASP.NET Core minimal APIs · EF Core + Npgsql.EntityFrameworkCore.PostgreSQL · EFCore.NamingConventions · ASP.NET Core Identity · Microsoft.AspNetCore.OpenApi + Scalar.AspNetCore · xUnit · Microsoft.AspNetCore.Mvc.Testing · Testcontainers.PostgreSql · Microsoft.Extensions.TimeProvider.Testing · PostgreSQL 17 (Docker). Versiones de paquetes: la última estable compatible con `net11.0`, fijadas en `Directory.Packages.props`.

**Spec:** `docs/superpowers/specs/2026-12-04-mvp-design.md` (en la Task 1 se mueve a `arqapp/docs/superpowers/specs/`). Este plan cubre §5.1, §5.2, §5.3 (solo roles) y la parte de deshacer de §5.2, es decir, los pasos 1 y 2 de §6.

## Global Constraints

- Repo en `C:\Users\Felipe\OneDrive\Escritorio\Proyectos\Organizador\arqapp`, solo git local (sin remoto). Ninguna tarea hace `git push`.
- `TargetFramework` `net11.0`; `global.json` fija el SDK `11.0.100` con `rollForward: latestFeature`.
- EF Core: snake_case **solo** con `UseSnakeCaseNamingConvention()`; todo por LINQ, sin SQL escrito a mano en el código de la app.
- Instantes: `DateTimeOffset` → `timestamptz`, siempre en UTC. Días de calendario: `DateOnly` → `date`. **Nunca** `DateTime.Now` ni `DateTimeOffset.Now`: se inyecta `TimeProvider`. No se activa `Npgsql.EnableLegacyTimestampBehavior`.
- Enums guardados como texto. Concurrencia optimista con `xmin` (propiedad `uint Version` con `[Timestamp]`).
- Ningún endpoint que modifique datos queda sin autenticación. La sesión va por cookie `HttpOnly`, `Secure`, `SameSite=Strict`; nunca tokens en `localStorage`.
- Nunca se guardan usuarios ni contraseñas de los sistemas diseñados en `props`.
- Interfaz y mensajes al usuario en español (es-CL).
- Sin secretos en el repo: la contraseña de PostgreSQL local va en `.env` (ignorado) con `.env.example` versionado.
- Commits: un commit por tarea, en español, terminando con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Las pruebas de integración requieren Docker Desktop corriendo.

## Review Focus

1. **Llamar a `primera-cuenta` cuando ya hay usuarios** → 409 y ningún usuario nuevo. Nunca debe aparecer un segundo Administrador por esa vía. *(Task 3: `PrimeraCuenta_SegundaVez_Devuelve409`)*
2. **Deshacer cuando otro usuario tocó después la misma entidad** → se rechaza nombrando a ese usuario y los datos quedan intactos. *(Task 4: `Deshacer_EntidadTocadaPorOtro_SeRechaza`)*
3. **Deshacer un grupo** (por ejemplo, una carga del MCP con componente + relación) → se deshace entero y en orden inverso, sin violar llaves foráneas. *(Task 4: `Deshacer_Grupo_SeDeshaceCompleto`)*
4. **Request que modifica datos con cookie válida pero sin el header CSRF** → 403. *(Task 3: `Post_SinHeaderCsrf_Devuelve403`)*
5. **Instantes en un equipo con zona `America/Santiago`** → se guardan y se leen con offset 0 (UTC), sin correrse. Npgsql rechaza escribir un `DateTimeOffset` con offset distinto de cero en `timestamptz`, así que todo instante debe nacer de `TimeProvider.GetUtcNow()`. *(Task 2: `Instantes_SeGuardanEnUtc`)*

---

### Task 1: Esqueleto del repo, CI y ADRs

**Files:**
- Create: `arqapp/.gitignore` (plantilla `dotnet new gitignore` + `node_modules/`, `dist/`, `.angular/`, `.env`)
- Create: `arqapp/.editorconfig`, `arqapp/global.json`, `arqapp/Directory.Build.props`, `arqapp/Directory.Packages.props`, `arqapp/arqapp.slnx`
- Create: `arqapp/api/api.csproj`, `arqapp/api/Program.cs`
- Create: `arqapp/api.tests/api.tests.csproj`, `arqapp/api.tests/SaludTests.cs`
- Create: `arqapp/docker-compose.yml`, `arqapp/.env.example`
- Create: `arqapp/.github/workflows/ci.yml`
- Create: `arqapp/docs/adr/0000-plantilla.md` y `0001`…`0010` (ver paso 6)
- Create: `arqapp/README.md`
- Move: `Organizador/docs/superpowers/` → `arqapp/docs/superpowers/`
- Modify: `Organizador/CLAUDE.md`, `Organizador/PROYECTO.md`: actualizar la ruta del diseño a `arqapp/docs/superpowers/specs/2026-12-04-mvp-design.md`

**Interfaces:**
- Produces: `GET /api/salud` → `200 {"estado":"ok"}`. `public partial class Program` visible para `WebApplicationFactory<Program>`.

- [ ] **Step 1: `git init` en `arqapp/`, crear `global.json`, `Directory.Build.props` (`net11.0`, `Nullable` enable, `ImplicitUsings` enable, `TreatWarningsAsErrors` true), `Directory.Packages.props` (`ManagePackageVersionsCentrally` true), `.editorconfig`, `.gitignore`, la solución `arqapp.slnx` y los proyectos `api` (Sdk.Web) y `api.tests` (xUnit, referencia a `api`).**

- [ ] **Step 2: Escribir la prueba que falla**

```csharp
public class SaludTests(WebApplicationFactory<Program> f) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Salud_DevuelveOk()
    {
        var r = await f.CreateClient().GetFromJsonAsync<JsonObject>("/api/salud");
        Assert.Equal("ok", (string?)r!["estado"]);
    }
}
```

- [ ] **Step 3: Correr y verificar que falla**

Run: `dotnet test arqapp/arqapp.slnx`
Expected: FAIL (404 o error de compilación).

- [ ] **Step 4: Implementar `GET /api/salud` en `Program.cs`, con `AddOpenApi()`, `MapOpenApi()` y `MapScalarApiReference()` solo en Development.**

- [ ] **Step 5: Correr y verificar que pasa**

Run: `dotnet test arqapp/arqapp.slnx`
Expected: PASS.

- [ ] **Step 6: Escribir los ADR en formato corto (Contexto · Decisión · Consecuencias), uno por cada fila de la tabla «Enfoques considerados» (§4 del spec), con la opción elegida y las descartadas:**
  0001 carga del as-is por MCP · 0002 MCP remoto en la app · 0003 diseños en paralelo · 0004 copia completa por DEPLOY · 0005 la foto son las filas (sin snapshot) · 0006 catálogo global de piezas · 0007 Angular · 0008 sin PWA · 0009 la API sirve la SPA · 0010 parser Rust fuera del MVP.
  Agregar 0011 «Syncfusion Community: riesgo de licencia aceptado, maxGraph como plan B» (§3 del spec).

- [ ] **Step 7: `docker-compose.yml` con un servicio `postgres` (`postgres:17-alpine`, BD y usuario `arqapp`, contraseña `${POSTGRES_PASSWORD:-arqapp_local}`, puerto `5432`, volumen con nombre) y `.env.example` con `POSTGRES_PASSWORD=arqapp_local`.**

- [ ] **Step 8: `ci.yml`: en push y pull_request, `ubuntu-latest`, `actions/setup-dotnet` leyendo `global.json`, `dotnet build -c Release` y `dotnet test -c Release` (Docker ya viene en el runner).**

- [ ] **Step 9: `README.md` con qué es, cómo levantarlo (`docker compose up -d`, `dotnet run --project api`, Scalar en `/scalar`) y enlaces al spec y a `docs/adr/`. Mover `docs/superpowers/` al repo y actualizar las rutas en `CLAUDE.md` y `PROYECTO.md`.**

- [ ] **Step 10: Commit**

```bash
git -C arqapp add -A
git -C arqapp commit -m "paso 1: esqueleto del repo, CI y ADRs"
```

---

### Task 2: Modelo de datos con EF Core

**Files:**
- Create: `api/Datos/AppDbContext.cs`, `api/Datos/Entidades.cs`, `api/Datos/Enums.cs`, `api/Datos/JsonObjectConverter.cs`
- Create: `api/Datos/Migrations/*` (generado con `dotnet ef migrations add Inicial`)
- Modify: `api/Program.cs` (registrar `AppDbContext`, `TimeProvider.System`, migrar al arrancar en Development)
- Create: `api.tests/Infra/PostgresFixture.cs`, `api.tests/Infra/ApiFactory.cs`, `api.tests/ModeloTests.cs`

**Interfaces:**
- Produces, todo en el namespace `ArqApp.Datos`:
  - `enum OrigenProyecto { AsIs, Nuevo }`, `enum EstadoDeploy { Borrador, EnRevision, Aprobado, EnImplementacion, Desplegado }`, `enum EstadoCambio { Existente, Nuevo, Modificado, Baja }`, `enum ViaOperacion { UI, MCP }`, `enum TipoOperacion { Crear, Modificar, Eliminar }`
  - `class Usuario : IdentityUser<Guid> { string Nombre }`
  - `Proyecto { Guid Id; string Nombre; string? Descripcion; OrigenProyecto Origen; DateTimeOffset CreadoEn; Guid CreadoPor }`
  - `Pieza { Guid Id; string Tipo; Guid ProyectoDuenoId; DateTimeOffset CreadoEn }`
  - `Deploy { Guid Id; Guid ProyectoId; string? Codigo /*índice único*/; string Nombre; string? Objetivo; EstadoDeploy Estado; DateOnly Fecha; DateTimeOffset? DesplegadoEn; DateTimeOffset CreadoEn; Guid CreadoPor; uint Version }`
  - `Componente { Guid Id; Guid DeployId; Guid PiezaId; Guid? BaseId; Guid? ParentId; string Tipo; string Nombre; string? Descripcion; EstadoCambio EstadoCambio; JsonObject Props; Guid? AsignadoA; int Orden; Guid CreadoPor; Guid ModificadoPor; DateTimeOffset ModificadoEn; uint Version }`
  - `Relacion { Guid Id; Guid DeployId; Guid OrigenId; Guid DestinoId; string Tipo; int? Orden; JsonObject Props; EstadoCambio EstadoCambio; Guid CreadoPor; Guid ModificadoPor; DateTimeOffset ModificadoEn; uint Version }`
  - `Vista { Guid Id; Guid DeployId; Guid? ComponenteId; JsonObject Layout; uint Version }`
  - `Operacion { Guid Id; long Secuencia /*identidad generada por la BD; ordena las operaciones*/; Guid DeployId; Guid UsuarioId; Guid GrupoId; ViaOperacion Via; TipoOperacion Tipo; string Entidad; Guid EntidadId; JsonObject? Antes; JsonObject? Despues; bool Deshecha; DateTimeOffset CreadoEn }`
  - `TokenMcp { Guid Id; Guid UsuarioId; string Nombre; string Hash; DateTimeOffset CreadoEn; DateTimeOffset? ExpiraEn; DateTimeOffset? RevocadoEn }`
  - `class AppDbContext : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>` con un `DbSet` por entidad.
  - Pruebas: `PostgresFixture` (contenedor `postgres:17-alpine`, expone `ConnectionString`), `ApiFactory : WebApplicationFactory<Program>`, que usa esa cadena, reemplaza `TimeProvider` por un `FakeTimeProvider` público (`ApiFactory.Reloj`) y aplica las migraciones. Ambos en una colección xUnit `"api"`.

- [ ] **Step 1: Escribir las pruebas que fallan en `ModeloTests.cs`**
  - `Tablas_EnSnakeCase`: `db.Model.FindEntityType(typeof(Componente))!.GetTableName() == "componente"` y la columna de `ModificadoEn` es `"modificado_en"`.
  - `Componente_RoundTrip_ConPropsJson`: guarda un componente con `Props = {"framework":".NET 11","host":"srv-01"}`, lo relee en un contexto nuevo y `Props["host"]` es `"srv-01"`.
  - `Instantes_SeGuardanEnUtc`: guarda `CreadoEn = ApiFactory.Reloj.GetUtcNow()` (fijo en `2026-12-04T15:00:00Z`); al releer en un contexto nuevo, `Offset == TimeSpan.Zero` y el instante es el mismo.
  - `Deploy_CodigoDuplicado_Falla`: dos deploys con `Codigo = "DEPLOY-0012"` → `DbUpdateException`. Dos con `Codigo = null` → OK.
  - `Concurrencia_Xmin`: dos contextos cargan el mismo componente; el segundo `SaveChanges` → `DbUpdateConcurrencyException`.

- [ ] **Step 2: Correr y verificar que fallan**

Run: `dotnet test arqapp/arqapp.slnx --filter ModeloTests`
Expected: FAIL (tipos no definidos).

- [ ] **Step 3: Implementar entidades, enums y `AppDbContext`**
  - `UseNpgsql(...).UseSnakeCaseNamingConvention()`. Enums con `HasConversion<string>()`.
  - `JsonObject` ↔ `string` con un `ValueConverter` y un `ValueComparer` (compara con `JsonNode.DeepEquals`), más `HasColumnType("jsonb")`.
  - Todas las FK con `DeleteBehavior.Restrict` (no se borra en cascada en ningún lado).
  - Índice único en `Deploy.Codigo`; índices en `Componente.PiezaId`, `Componente.DeployId` y `Operacion (DeployId, UsuarioId, Secuencia)`.

- [ ] **Step 4: Generar la migración `Inicial` y registrar en `Program.cs` el contexto, `TimeProvider.System` y `Database.MigrateAsync()` solo en Development.**

- [ ] **Step 5: Correr y verificar que pasan**

Run: `dotnet test arqapp/arqapp.slnx`
Expected: PASS (las 5 de modelo + salud).

- [ ] **Step 6: Commit** — `paso 2: modelo de datos con EF Core y PostgreSQL`

---

### Task 3: Identity, cookie, roles y CSRF

**Files:**
- Create: `api/Auth/Roles.cs`, `api/Auth/AuthEndpoints.cs`, `api/Auth/UsuariosEndpoints.cs`, `api/Auth/CsrfHeaderMiddleware.cs`
- Modify: `api/Program.cs`
- Create: `api.tests/AuthTests.cs`, `api.tests/Infra/ClienteAutenticado.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `Usuario` (Task 2).
- Produces:
  - `static class Roles { const string Administrador, Editor, Revisor, Lector }`, sembrados al arrancar.
  - Políticas `"Editar"` (Administrador o Editor) y `"Administrar"` (Administrador).
  - Header CSRF: `X-ArqApp: 1`. Constante `CsrfHeaderMiddleware.Header = "X-ArqApp"`.
  - `POST /api/auth/primera-cuenta {email, nombre, password}` → 201 (rol Administrador) solo si no hay usuarios; si no, 409.
  - `POST /api/auth/login {email, password}` → 200 + cookie `arqapp.sesion`; 401 si las credenciales son malas; 423 con lockout (5 intentos).
  - `POST /api/auth/logout` → 204. `GET /api/auth/yo` → `{id, email, nombre, rol}` o 401.
  - `POST /api/usuarios {email, nombre, password, rol}` → 201, solo para Administrador.
  - En pruebas: `ApiFactory.ClienteComo(string rol)` devuelve un `HttpClient` con sesión iniciada y el header CSRF puesto.

- [ ] **Step 1: Escribir las pruebas que fallan en `AuthTests.cs`**
  - `PrimeraCuenta_CreaAdministrador`: 201, y `GET /api/auth/yo` después del login devuelve `rol == "Administrador"`.
  - `PrimeraCuenta_SegundaVez_Devuelve409`: la segunda llamada → 409 y `db.Users.Count() == 1`.
  - `Login_Cookie_EsHttpOnlyYStrict`: el `Set-Cookie` de `arqapp.sesion` contiene `httponly`, `samesite=strict` y `secure`.
  - `Login_Incorrecto_Devuelve401`, y tras 5 intentos fallidos → 423.
  - `Yo_SinSesion_Devuelve401` (no redirige a una página de login).
  - `Post_SinHeaderCsrf_Devuelve403`: cliente con sesión pero sin `X-ArqApp` → `POST /api/usuarios` → 403.
  - `CrearUsuario_ComoEditor_Devuelve403` y `CrearUsuario_ComoAdministrador_Devuelve201`.

- [ ] **Step 2: Correr y verificar que fallan**

Run: `dotnet test arqapp/arqapp.slnx --filter AuthTests`
Expected: FAIL.

- [ ] **Step 3: Implementar**
  - `AddIdentityCore<Usuario>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>().AddSignInManager()` con lockout habilitado (5 intentos).
  - Cookie: `HttpOnly`, `SecurePolicy = Always`, `SameSite = Strict`, nombre `arqapp.sesion`; `OnRedirectToLogin` → 401 y `OnRedirectToAccessDenied` → 403.
  - `CsrfHeaderMiddleware`: en métodos POST, PUT, PATCH y DELETE bajo `/api`, exige `X-ArqApp: 1` o responde 403. (El plan 3 exime a las requests con `Authorization: Bearer`.)
  - La "primera cuenta" se crea dentro de una transacción que vuelve a contar los usuarios antes de insertar, para no tener carrera.

- [ ] **Step 4: Correr y verificar que pasan**

Run: `dotnet test arqapp/arqapp.slnx`
Expected: PASS.

- [ ] **Step 5: Commit** — `paso 3: login local con Identity, roles y CSRF`

---

### Task 4: Operaciones firmadas, deshacer y rehacer

**Files:**
- Create: `api/Operaciones/ContextoOperacion.cs`, `api/Operaciones/RegistroOperaciones.cs`, `api/Operaciones/Deshacer.cs`
- Modify: `api/Datos/AppDbContext.cs` (override de `SaveChangesAsync`), `api/Program.cs`
- Create: `api.tests/OperacionesTests.cs`

**Interfaces:**
- Consumes: entidades (Task 2), `TimeProvider`.
- Produces:
  - `sealed class ContextoOperacion` (scoped): `Guid? UsuarioId`, `ViaOperacion Via = UI`, `Guid GrupoId`, `bool Suspendido`. `void NuevoGrupo()` genera un `GrupoId` nuevo. Un middleware lo llena desde el usuario autenticado; cada request es un grupo.
  - En `AppDbContext.SaveChangesAsync`: si `UsuarioId` tiene valor y no está `Suspendido`, por cada entrada `Added`, `Modified` o `Deleted` de `Componente`, `Relacion`, `Vista` o `Deploy`:
    - fija `CreadoPor`, `ModificadoPor` y `ModificadoEn` (con `TimeProvider`) donde existan;
    - agrega una `Operacion` con `Entidad` = `"componente" | "relacion" | "vista" | "deploy"`, `Antes` (valores originales, para Modified y Deleted), `Despues` (valores actuales, para Added y Modified), excluyendo `Version`.
    - Sin `UsuarioId`, una mutación de esas entidades lanza `InvalidOperationException` (ninguna mutación queda sin firma).
  - `sealed class Deshacer(AppDbContext db, ContextoOperacion ctx)`:
    - `Task<ResultadoDeshacer> DeshacerAsync(Guid deployId, Guid usuarioId)`
    - `Task<ResultadoDeshacer> RehacerAsync(Guid deployId, Guid usuarioId)`
  - `record ResultadoDeshacer(EstadoResultado Estado, string? Descripcion, string? BloqueadoPor)` con `enum EstadoResultado { Hecho, NadaQueHacer, Rechazado }`.

- [ ] **Step 1: Escribir las pruebas que fallan en `OperacionesTests.cs`** (sobre el contexto con Testcontainers, usuarios A y B, `FakeTimeProvider` fijo en `2026-12-04T15:00:00Z`)
  - `Mutacion_RegistraOperacionYAuditoria`: A crea un componente → una `Operacion` `Crear` con `Despues["nombre"] == "polizas-api"`; el componente tiene `ModificadoPor == A` y `ModificadoEn == 2026-12-04T15:00:00Z`.
  - `Mutacion_SinUsuario_Lanza`: sin `UsuarioId` → `InvalidOperationException`.
  - `Deshacer_Creacion_EliminaElComponente`: el componente ya no existe y la operación queda `Deshecha`.
  - `Deshacer_Modificacion_RestauraValores`: A cambia el nombre de `a` a `b`; al deshacer, vuelve a `a`.
  - `Deshacer_EntidadTocadaPorOtro_SeRechaza`: A modifica, B modifica la misma entidad y A deshace → `Rechazado`, `BloqueadoPor == nombre de B`, y el valor sigue siendo el de B.
  - `Deshacer_Grupo_SeDeshaceCompleto`: A crea dos componentes y una relación entre ellos en un mismo grupo; un `DeshacerAsync` elimina los tres sin error de FK.
  - `Rehacer_TrasDeshacer_Restaura` y `Rehacer_TrasNuevaOperacion_NadaQueHacer` (una operación nueva del usuario invalida su rehacer).
  - `Deshacer_NoSeRegistraComoOperacion`: el número de operaciones no cambia al deshacer; solo cambia `Deshecha`.

- [ ] **Step 2: Correr y verificar que fallan**

Run: `dotnet test arqapp/arqapp.slnx --filter OperacionesTests`
Expected: FAIL.

- [ ] **Step 3: Implementar el registro en `SaveChangesAsync` y `Deshacer`**

  Algoritmo de `DeshacerAsync`:

  ```text
  grupo = último GrupoId (por Secuencia máx.) con operaciones de usuarioId en deployId y Deshecha = false
  si no hay → NadaQueHacer
  si existe op no deshecha con Secuencia > max(grupo) sobre alguna EntidadId del grupo y UsuarioId ≠ usuarioId
      → Rechazado(BloqueadoPor = nombre de ese usuario)
  ctx.Suspendido = true
  por op del grupo, en Secuencia descendente:
      Crear → borrar la entidad · Eliminar → recrearla desde Antes · Modificar → asignar Antes
  marcar Deshecha = true; SaveChanges en una transacción; ctx.Suspendido = false → Hecho
  ```

  `RehacerAsync` es simétrico: toma el último grupo `Deshecha` del usuario, siempre que no exista ninguna operación no deshecha del mismo usuario con `Secuencia` mayor. Aplica `Despues` en `Secuencia` ascendente, hace la misma revisión contra otros usuarios y marca `Deshecha = false`.

- [ ] **Step 4: Correr y verificar que pasan**

Run: `dotnet test arqapp/arqapp.slnx`
Expected: PASS.

- [ ] **Step 5: Commit** — `paso 4: operaciones firmadas con deshacer y rehacer por usuario`

---

### Task 5: Catálogo de tipos en JSON

**Files:**
- Create: `catalog/tipos.json`
- Create: `api/Catalogo/Catalogo.cs`, `api/Catalogo/CatalogoEndpoints.cs`
- Modify: `api/api.csproj` (incluir `../catalog/tipos.json` como contenido que se copia a la salida), `api/Program.cs` (registrar `Catalogo` como singleton)
- Create: `api.tests/CatalogoTests.cs`

**Interfaces:**
- Produces:
  - `tipos.json`:
    ```json
    { "raiz": ["web","api","gateway","broker","job","mailing","db","externo"],
      "tipos": { "<tipo>": { "etiqueta": "", "color": "", "campoClave": "",
                 "campos": [{ "clave": "", "etiqueta": "", "control": "texto|area|opcion",
                              "opciones": [], "obligatorio": false }],
                 "hijos": [] } },
      "camposPorMotor": { "Oracle": [], "SQL Server": [], "PostgreSQL": [] } }
    ```
    Contenido: portar `T`, `PAL` y `DBF` de `prototipo.html` (líneas 183–229) tal cual, y agregar el campo `host` (texto, no obligatorio) a `web`, `api`, `gateway` y `job` (`broker` y las BD ya lo tienen).
  - `sealed class Catalogo`:
    - `static Catalogo Cargar(string ruta)`
    - `bool Existe(string tipo)`, `bool EsContenedor(string tipo)`
    - `IReadOnlyList<string> HijosPermitidos(string? tipoPadre)` (`null` = raíz)
    - `IReadOnlyList<string> Pendientes(string tipo, string nombre, JsonObject props)`: claves obligatorias vacías, más `"nombre"` si está en blanco. En `db` se suman los campos del motor de `props["motor"]`.
  - `GET /api/catalogo` → el JSON tal cual; requiere sesión, cualquier rol.

- [ ] **Step 1: Escribir las pruebas que fallan en `CatalogoTests.cs`**
  - `TodosLosHijos_SonTiposDefinidos`: cada tipo en `raiz` y en cada `hijos` existe en `tipos`.
  - `Pendientes_ApiVacia`: `Pendientes("api", "polizas-api", {})` es igual a `["framework","repo"]`.
  - `Pendientes_BdOracle`: `Pendientes("db", "aurora-db", {"motor":"Oracle"})` contiene `host`, `sid` y `esquema`.
  - `Pendientes_NombreVacio`: `Pendientes("endpoint", " ", {"method":"GET"})` es igual a `["nombre"]`.
  - `HijosPermitidos_Raiz_IncluyeApiYDb`.
  - `GetCatalogo_SinSesion_401` y `GetCatalogo_ComoLector_200`.

- [ ] **Step 2: Correr y verificar que fallan**

Run: `dotnet test arqapp/arqapp.slnx --filter CatalogoTests`
Expected: FAIL.

- [ ] **Step 3: Escribir `tipos.json` portando el prototipo e implementar `Catalogo` y el endpoint.**

- [ ] **Step 4: Correr toda la suite**

Run: `dotnet test arqapp/arqapp.slnx`
Expected: PASS, todas las pruebas.

- [ ] **Step 5: Verificación manual:** `docker compose up -d`, `dotnet run --project api`, abrir `/scalar` y ejecutar `primera-cuenta`, `login` y `GET /api/catalogo`.

- [ ] **Step 6: Commit** — `paso 5: catálogo de tipos en JSON`

---

## Lo que viene (planes siguientes, no se implementan aquí)

- **Plan 2 · Dominio:** proyectos, diseños, copia del mapa vigente, transiciones, catálogo global y búsqueda, agregar desde el catálogo con dependencias directas, disputas, duplicados, mezcla de tres vías, impacto, endpoints de deshacer y rehacer, semilla ficticia.
- **Plan 3 · MCP:** `/mcp`, tokens MCP con Bearer (y su exención del CSRF), herramientas y la receta `cargar-asis`.
- **Plan 4 · Angular:** spike de Syncfusion, editor, coordinación e impacto; la API sirve la SPA; `docker compose` completo.
- **Plan 5 · Paquete para la IA,** README final y `docs/trabajo-con-ia.md`.
