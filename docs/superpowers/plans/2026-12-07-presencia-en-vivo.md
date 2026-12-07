# Presencia en vivo y lienzo a pantalla completa · Plan de implementación

> **Para agentes:** sub-skill requerida: superpowers:subagent-driven-development (recomendada) o superpowers:executing-plans, tarea por tarea. Los pasos usan casillas (`- [ ]`).
> **Sin pruebas nuevas** (decisión del usuario desde el 2026-12-04): cada tarea se cierra con que compile y con las pruebas existentes en verde; se ajustan solo las que este cambio rompe. El usuario valida en el navegador. En el front se invocan `modern-web-guidance`, `angular-developer` y `typescript-advanced-types`.

**Objetivo:** que varias personas editen el mismo diseño viéndose (avatares, cursores con nombre, selección y arrastre en vivo), sin pisarse el layout, con tope de 6 editando; y un modo de lienzo a pantalla completa.

**Arquitectura:** un Hub de SignalR (`/hubs/diseno`) con presencia efímera en un singleton en memoria, un grupo por diseño. El aviso `Cambio` se junta durante la request (`AvisoCambios`, scoped) desde `AppDbContext.RegistrarOperaciones` y lo envía un middleware al terminar la request, ya confirmada la transacción; así cubre la web y el MCP. El layout se guarda por entrada (mezcla tipo JSON Merge Patch por sección) y sale del historial de operaciones.

**Stack:** ASP.NET Core .NET 11 (SignalR incluido), EF Core + PostgreSQL 17, Angular (signals) + `@microsoft/signalr`, Syncfusion Diagram.

**Spec:** `docs/superpowers/specs/2026-12-07-presencia-en-vivo-design.md`

## Restricciones globales

- La presencia **nunca** se guarda en la base ni en `operacion`. Es efímera.
- Hub autenticado con la misma cookie `HttpOnly` del mismo origen; sin tokens en la URL ni en `localStorage`.
- Tope: **6 personas editando** por diseño; cupo y color **por usuario**, no por conexión.
- Colores: tokens `--presencia-1` … `--presencia-6` con `light-dark()` en `web/src/styles.css`; ningún color fijo en componentes.
- `Cursor` y `Arrastre` en coordenadas del diagrama, a lo más ~20 por segundo (50 ms) desde el cliente.
- Filtro del emisor de `Cambio` y `Movido` **por conexión**: header `X-Conexion` con el id de conexión de SignalR. Sin header (MCP), avisa a todas.
- Interfaz en español (es-CL). Textos fijos del spec: *"Ya hay 6 personas editando este diseño; entraste en solo lectura"*.
- EF Core sin SQL a mano; fechas con `TimeProvider`.

## Foco de revisión

1. **Recarga a mitad de arrastre:** llega `Cambio` o `Movido` mientras uno arrastra → se aplica al soltar, nunca salta la caja bajo el mouse (Task 2 y 3: `store.arrastrando`).
2. **Dos pestañas de la misma persona:** un solo avatar y un solo cupo; cerrar una no libera el cupo; la otra pestaña sí recibe `Cambio` (Task 2: presencia por usuario, filtro por conexión).
3. **Reinicio de la API o corte de red:** el cliente se reconecta solo y vuelve a llamar `Entrar`; mientras está desconectado, edita según `permisos` como hoy (Task 2: `presencia.edita()` vale `true` hasta que el hub diga otra cosa).
4. **Deshacer con operaciones de vista viejas en la base:** se ignoran; nunca un `KeyNotFoundException` por `Tipos["vista"]` (Task 1).
5. **Primer guardado simultáneo de la vista de un nivel:** dos `Vista` para el mismo nivel no pueden existir; el segundo reintenta y mezcla (Task 1: índice único con `NULLS NOT DISTINCT` + reintento).

---

### Task 1: Layout por entrada y fuera del historial

**Archivos:**
- Modificar: `api/Negocio/Edicion/GuardarVista.cs`, `api/Negocio/Edicion/EdicionEndpoints.cs:36` (PUT → PATCH)
- Modificar: `api/Operaciones/RegistroOperaciones.cs` (quitar `Vista` de `Auditadas`), `api/Operaciones/Deshacer.cs` (ignorar `Entidad == "vista"`)
- Modificar: `api/Datos/AppDbContext.cs` (índice único de `Vista`) + migración `VistaUnica`
- Modificar: `web/src/app/editor/layout.ts` (`mezclarLayout`), `web/src/app/editor/diseno.store.ts` (`guardarLayout`, quitar `colaLayout`), cliente generado (`npm run api`)
- Ajustar: `api.tests/EdicionTests.cs:241` (`GuardarVista_Upsert`)

**Interfaces:**
- Produce: `PATCH /api/deploys/{id}/vistas` con `GuardarVistaCommand(Guid? ComponenteId, JsonObject Cambios)`.
  Semántica de `Cambios` (la misma en servidor y cliente): para cada clave de primer nivel, si el valor es objeto y la sección guardada también, se mezcla entrada por entrada, y una entrada con valor `null` se **borra**; si no es objeto (p. ej. `orden`), se reemplaza; `null` en primer nivel borra la clave.
- Produce (front): `mezclarLayout(previo: Layout, cambios: Partial<Record<keyof Layout, unknown>>): Layout` en `layout.ts`; `store.guardarLayout(nivel: string | null, cambios: Layout)` envía solo `cambios`.
- Produce (para Task 2): `GuardarVista.Handler.Handle` devuelve `Result<Unit>` y deja disponible lo enviado para reenviarlo como `Movido` (Task 2 lo conecta).

- [ ] **Step 1:** `GuardarVista.Handler`: leer o crear la `Vista`, aplicar la mezcla sobre `Layout` (método estático `Mezclar(JsonObject layout, JsonObject cambios)` en el mismo archivo; clonar nodos con `DeepClone()` antes de asignarlos), `SaveChangesAsync`. Ante `DbUpdateConcurrencyException` (xmin) o `DbUpdateException` con `SqlState == PostgresErrorCodes.UniqueViolation`: `db.ChangeTracker.Clear()` y reintentar, hasta 3 intentos; el cuarto falla con `Result.Conflict("No se pudo guardar el orden; vuelve a intentar.")`. Mantener `NoEditaDisenoAsync` (ordenar se permite en cualquier estado).
- [ ] **Step 2:** Índice único en `Vista` sobre `(DeployId, ComponenteId)` con `.AreNullsDistinct(false)`; `dotnet ef migrations add VistaUnica` en `api/`. Si la base local tiene vistas duplicadas, la migración falla: anotarlo y borrar los duplicados a mano antes (no SQL en la migración).
- [ ] **Step 3:** Sacar `[typeof(Vista)] = "vista"` de `RegistroOperaciones.Auditadas`. En `Deshacer.DeshacerAsync` y `RehacerAsync`, agregar `&& o.Entidad != "vista"` a la búsqueda de la última/siguiente operación **y** a la carga del grupo (en `CargarLote` la vista y los componentes comparten grupo).
- [ ] **Step 4:** Ajustar `GuardarVista_Upsert` a `PATCH` con la mezcla: primer PATCH `{nodos:{a:{x:1}}}`, segundo `{nodos:{b:{x:2}}}` → quedan `a` y `b`; tercero `{nodos:{a:null}}` → queda solo `b`; y que no se creó ninguna `Operacion` con `Entidad == "vista"`.
- [ ] **Step 5:** Front: `npm run api`; `mezclarLayout` en `layout.ts`; `guardarLayout(nivel, cambios)` aplica `mezclarLayout` sobre `layouts()[k]` en local y manda solo `cambios`, sin cola. `guardarPuerto` envía `{ puertos: { [flecha]: {...previo, [extremo]: lado} }, tramos: { [flecha]: null } }`. Los demás `guardar*` envían su sección.
- [ ] **Step 6:** Verificar: `dotnet build arqapp.slnx`, `dotnet test arqapp.slnx` (171 en verde), `cd web && npm run build && npx ng test --watch=false` (14). En el navegador: mover una caja, recargar la página → queda donde se dejó; Ctrl+Z no deshace movimientos y sí una creación.
- [ ] **Step 7:** Commit `Layout por entrada (PATCH con mezcla) y fuera del historial de operaciones`.

### Task 2: Hub, presencia, avatares y aviso de cambios

**Archivos:**
- Crear: `api/Negocio/Presencia/DisenoHub.cs`, `api/Negocio/Presencia/Presencia.cs` (singleton), `api/Negocio/Presencia/AvisoCambios.cs` (scoped)
- Modificar: `api/Program.cs` (`AddSignalR`, singletons/scoped, `MapHub<DisenoHub>("/hubs/diseno").RequireAuthorization()`, middleware de envío del aviso tras `next`, excluir `hubs` del fallback de la SPA), `api/Datos/AppDbContext.cs` (inyecta `AvisoCambios`; `RegistrarOperaciones` marca los `DeployId` de cada operación), `api/Negocio/Disenos/DeshacerCambio.cs` y `RehacerCambio.cs` (marcan el deploy cuando el resultado es `Hecho`), `api/Negocio/Edicion/GuardarVista.cs` (reenvía `Movido`)
- Crear: `web/src/app/editor/presencia.service.ts` (`providedIn: 'root'`), `web/src/app/editor/avatares.component.ts`
- Modificar: `web/src/app/core/csrf.interceptor.ts` (agrega `X-Conexion` si hay conexión), `web/proxy.conf.json` (`"/hubs": { target, secure: false, ws: true }`), `web/src/styles.css` (tokens `--presencia-1..6`), `web/src/app/editor/diseno.store.ts`, `web/src/app/editor/editor.component.ts`, `web/package.json` (`@microsoft/signalr`)

**Interfaces:**
- Servidor → cliente:
  - `Presentes(Presente[] lista)` al grupo en cada entrada, salida, cambio de nivel o selección. `record Presente(Guid UsuarioId, string Nombre, int Color, Guid? Nivel, bool Edita, Guid[] Seleccion)`; una fila por usuario (si tiene varias pestañas, nivel y selección de la última que habló).
  - `Cambio(Guid deployId)`: el diseño cambió; recargar.
  - `Movido(Guid? nivel, JsonObject cambios)`: cambios de layout ya guardados (Task 1); aplicar con `mezclarLayout`.
- Cliente → servidor (en `DisenoHub`, una sola conexión = un diseño):
  - `Task<Entrada> Entrar(Guid deployId)` → `record Entrada(int Color, bool Edita, bool SinCupo)`.
  - `Task Nivel(Guid? componenteId)`, `Task Seleccion(Guid[] ids)`.
- `Presencia` (singleton, un `lock` para entradas/salidas; los mensajes de alta frecuencia solo leen): `Entrada Entrar(string conexion, HubCallerContext ctx, Guid deployId, Guid usuarioId, string nombre, Guid proyectoId, bool puedeEditar)`, `Guid? Salir(string conexion)`, `IReadOnlyList<Presente> Presentes(Guid deployId)`, `Guid? DeployDe(string conexion)`, `void Nivel(string conexion, Guid? nivel)`, `void Seleccion(string conexion, Guid[] ids)`. Guarda el `HubCallerContext` para poder abortar (Task 5) y el `proyectoId` para reevaluar.
- Color: el menor `1..6` que no usa ningún presente; si están los 6, `((cantidad) % 6) + 1`.
- `puedeEditar` en Task 2 = `Acceso.EditaAsync(proyectoId)` (en el hub, con `ContextoOperacion.UsuarioId` = el usuario de `Context.UserIdentifier`). El tope de 6 llega en Task 4.
- `AvisoCambios`: `void Marcar(Guid deployId)`, `Task EnviarAsync(string? conexionOrigen)` → `Clients.GroupExcept("diseno:" + id, conexionOrigen)` o `Clients.Group(...)` si no hay origen.
- Front `PresenciaService`: signals `presentes: Presente[]` (sin uno mismo), `conexionId: string | null`, `edita: boolean` (por defecto `true`), `color: number`; métodos `entrar(deployId)`, `salir()`, `nivel(id)`, `seleccion(ids)`; callbacks `alCambio`, `alMovido` que registra el editor.

- [ ] **Step 1:** `npm i @microsoft/signalr` en `web/`.
- [ ] **Step 2:** `Presencia`, `AvisoCambios` y `DisenoHub` como en Interfaces. `OnDisconnectedAsync` → `Salir` y `Presentes` al grupo. El nombre sale de `Usuario.Nombre` (una consulta al entrar). `Entrar` en un `deployId` inexistente → `HubException("El diseño no existe.")`.
- [ ] **Step 3:** `AppDbContext`: al agregar cada `Operacion`, `aviso.Marcar(deployId)`. Middleware en `Program.cs` después de `UseAuthorization`: `await next(ctx); if (ctx.Response.StatusCode < 400) await aviso.EnviarAsync(ctx.Request.Headers["X-Conexion"])`. `DeshacerCambio`/`RehacerCambio` marcan el deploy si `Hecho`. `GuardarVista` envía `Movido(componenteId, cambios)` con `GroupExcept` por `X-Conexion` (recibe `IHubContext<DisenoHub>` y `IHttpContextAccessor`).
- [ ] **Step 4:** Front: `PresenciaService` con `HubConnectionBuilder().withUrl('/hubs/diseno').withAutomaticReconnect()`; en `onreconnected`, volver a `Entrar`. El interceptor agrega `X-Conexion` cuando `conexionId()` existe. El editor llama `entrar` al cargar y `salir` en `ngOnDestroy`; `nivel` y `seleccion` con `effect` sobre `store.nivel()`/`store.seleccion()`.
- [ ] **Step 5:** Store: `ordenable = permisos.editar && presencia.edita()`, `editable` igual. `alCambio` → `recargar()`; `alMovido` → `layouts.update` con `mezclarLayout`. Ambos esperan si `arrastrando()` es `true` (signal nueva del store, alimentada por el output nuevo `enArrastre = output<boolean>()` del diagrama: `true` en `positionChange` `Start`, `false` en `Completed`; al apagarse se aplica lo pendiente).
- [ ] **Step 6:** `AvataresComponent` en la `.barra` del editor: una inicial por presente con halo `var(--presencia-N)`, `title` = "Nombre · nivel" (nombre del contenedor o "Arquitectura"), `<button>` que llama `store.irANivel(p.nivel)`. Tokens `--presencia-1..6` en `styles.css` con `light-dark()`.
- [ ] **Step 7:** Verificar build + pruebas (171 y 14). Con dos navegadores (Ana y Beto, misma demo): se ven los avatares; Ana crea una caja y a Beto se le recarga; Ana mueve una caja y Beto la ve moverse al soltar sin recargar; un deshacer de Ana recarga a Beto. En la consola, que el WebSocket conecta (no long polling) y la CSP no lo bloquea.
- [ ] **Step 8:** Commit `Presencia: hub de SignalR, avatares y aviso de cambios`.

### Task 3: Cursores, selección ajena y arrastre en vivo

**Archivos:**
- Modificar: `api/Negocio/Presencia/DisenoHub.cs` (`Cursor`, `Arrastre`)
- Modificar: `web/src/app/editor/diagrama.component.ts` (capa de remotos, outputs de cursor y arrastre, `moverRemoto`), `web/src/app/editor/presencia.service.ts`, `web/src/app/editor/editor.component.ts`

**Interfaces:**
- Cliente → servidor: `Task Cursor(double x, double y)`, `Task Arrastre(Guid componenteId, double x, double y)` (x, y = esquina superior izquierda en coordenadas del diagrama, como `Posiciones`). El hub los reenvía con `OthersInGroup` sin pasar por `lock` ni base.
- Servidor → cliente: `Cursor(Guid usuarioId, double x, double y)`, `Arrastre(Guid usuarioId, Guid componenteId, double x, double y)`. El nivel de cada uno ya está en `Presentes`.
- `DiagramaComponent`: input `remotos: { usuarioId: string; nombre: string; color: number; x: number; y: number }[]` (solo los del mismo nivel, los filtra el editor), input `seleccionAjena: { id: string; color: number }[]`; outputs `cursor: {x,y}` y `arrastre: {id,x,y}`; método `moverRemoto(id: string, x: number, y: number)` que cambia `offsetX/offsetY` del nodo de Syncfusion sin reconstruir.
- `PresenciaService`: signal `cursores: Record<usuarioId, {x,y,t}>`; `cursor(x,y)` y `arrastre(id,x,y)` limitados a uno cada 50 ms (el último gana); callback `alArrastre`.

- [ ] **Step 1:** Hub: `Cursor` y `Arrastre` como en Interfaces, solo si la conexión entró a un diseño (`DeployDe`); `Arrastre` solo si la conexión edita.
- [ ] **Step 2:** Diagrama: `mousemove` en el host → coordenadas del diagrama (misma cuenta que `alSoltar`) → `cursor`. `positionChange` en estado `Progress` → `arrastre` con la posición de la caja.
- [ ] **Step 3:** Diagrama: una capa `div.remotos` encima (`position:absolute; inset:0; pointer-events:none`) que dibuja cada cursor (puntero SVG blanco con `filter: drop-shadow(0 0 2px var(--presencia-N))` y etiqueta con el nombre en fondo de su color) y un marco por cada `seleccionAjena` (borde 2px `var(--presencia-N)` sobre los límites del nodo). Posición en pantalla = diagrama × zoom − offset, con una signal de vista `{z, h, v}` actualizada en `alDesplazar`. Interpolación con `transition: transform 60ms linear`. Un cursor sin mensajes por 15 s se oculta.
- [ ] **Step 4:** Editor: filtra `remotos` y `seleccionAjena` por `nivel === store.nivel()`; `alArrastre` → `diagrama.moverRemoto` (si la caja es del nivel visible).
- [ ] **Step 5:** Verificar build + pruebas. Tres navegadores: cada uno ve los cursores con nombre de los otros en el mismo nivel y no en otro; la caja seleccionada por otro lleva su marco; la caja que arrastra otro se mueve en vivo; mover cajas distintas a la vez no pisa ninguna posición.
- [ ] **Step 6:** Commit `Presencia: cursores, selección ajena y arrastre en vivo`.

### Task 4: Tope de 6 editando

**Archivos:**
- Modificar: `api/Negocio/Presencia/Presencia.cs`, `api/Negocio/Presencia/DisenoHub.cs`
- Modificar: `web/src/app/editor/presencia.service.ts`, `web/src/app/editor/editor.component.ts`, `web/src/app/editor/diseno.store.ts` (`motivoSoloLectura`)

**Interfaces:**
- `Presencia.MaxEditando = 6`. En `Entrar`, `Edita = puedeEditar && (el usuario ya edita en otra pestaña || usuarios editando < 6)`; `SinCupo = puedeEditar && !Edita`.
- Cliente → servidor: `Task<bool> PasarAEditar()` (revisa permiso y cupo de nuevo).
- Servidor → cliente: `CupoLibre()` a las conexiones con `SinCupo` del grupo cuando un editor se va del todo.

- [ ] **Step 1:** Servidor como en Interfaces; `Arrastre` de quien mira se ignora.
- [ ] **Step 2:** Front: con `SinCupo`, `edita = false` y `motivoSoloLectura` devuelve el texto fijo del spec. Con `CupoLibre`, el aviso cambia a "Se liberó un cupo." con un botón "Pasar a editar" que llama `PasarAEditar`.
- [ ] **Step 3:** Verificar build + pruebas. Con `MaxEditando` bajado a 2 temporalmente (y vuelto a 6): la tercera persona entra en solo lectura con el aviso; al cerrar una, aparece "Pasar a editar" y funciona.
- [ ] **Step 4:** Commit `Presencia: tope de 6 editando, el resto mira`.

### Task 5: Sesión y permisos en las conexiones abiertas

**Archivos:**
- Crear: `api/Negocio/Presencia/RevisarSesiones.cs` (`BackgroundService`)
- Modificar: `api/Negocio/Presencia/Presencia.cs`, `api/Auth/AuthEndpoints.cs:49` (logout), `api/Negocio/Proyectos/Miembros.cs` (quitar), `api/Auth/UsuariosEndpoints.cs:60` (rol o bloqueo), `api/Program.cs`

**Interfaces:**
- `Presencia.Cerrar(Guid usuarioId)`: aborta (`HubCallerContext.Abort()`) todas las conexiones del usuario.
- `Presencia.ReevaluarAsync(Guid usuarioId, CancellationToken ct)`: por cada conexión del usuario, en un scope nuevo con `ContextoOperacion.UsuarioId = usuarioId`, recalcula `Acceso.EditaAsync(proyectoId)`; si ya no edita, pasa a mirar (`Edita = false`), libera el cupo, envía `Presentes` al grupo, `CupoLibre` si corresponde, y `Rol(false)` a esas conexiones para que el front se ponga en solo lectura.
- `RevisarSesiones`: cada 1 minuto (`PeriodicTimer`, `TimeProvider`), por cada conexión, `SignInManager<Usuario>.ValidateSecurityStampAsync(ctx.User)`; si da `null`, `Abort()`.

- [ ] **Step 1:** Logout: antes de `SignOutAsync`, `presencia.Cerrar(u.Id)`. Bloquear una cuenta (`Bloqueado == true`) también cierra.
- [ ] **Step 2:** Quitar miembro y cambiar rol → `ReevaluarAsync`.
- [ ] **Step 3:** `RevisarSesiones` registrado con `AddHostedService`.
- [ ] **Step 4:** Front: `Rol(false)` → `edita = false` con el motivo de siempre (no miembro o QA); al cerrarse la conexión por logout, el editor ya navega a `/login`.
- [ ] **Step 5:** Verificar build + pruebas. Con dos navegadores: Ana quita a Beto del proyecto → Beto pasa a solo lectura sin recargar y su cupo queda libre; Beto hace logout en otra pestaña → su avatar desaparece del navegador de Ana.
- [ ] **Step 6:** Commit `Presencia: logout, permisos y sello de seguridad en las conexiones abiertas`.

### Task 6: Lienzo a pantalla completa

**Archivos:**
- Modificar: `web/src/app/editor/editor.component.ts` (botón, tecla `F`, clase `pantalla-completa`), `web/src/app/editor/paleta.component.ts` (variante compacta si hace falta)

**Interfaces:**
- `editor.pantallaCompleta = signal(false)`; `alternarPantallaCompleta()` llama `requestFullscreen()` sobre el contenedor del editor; si falla o no existe, solo prende la clase (modo dentro de la ventana). `fullscreenchange` sincroniza la signal; Esc sale (lo da el navegador; en modo ventana, `keydown` Esc).

**Decisión por defecto** (el spec la dejó abierta): en este modo se agregan cajas (paleta compacta y Ctrl+K), se mueve, se navega y se hace zoom; el panel de propiedades no se muestra, así que no se editan propiedades. El doble clic sigue entrando al nivel.

- [ ] **Step 1:** Con `pantallaCompleta()`, se ocultan cabecera, panel lateral y franjas; queda una barra mínima con paleta compacta, migas, zoom y avatares. La tecla `F` no actúa dentro de inputs ni diálogos.
- [ ] **Step 2:** Verificar build + pruebas. En el navegador: `F` entra, Esc sale; se puede agregar una caja con Ctrl+K y moverla; los cursores remotos se siguen viendo.
- [ ] **Step 3:** Commit `Editor: lienzo a pantalla completa`.

### Cierre

- [ ] Recorrer el "Hecho cuando" del spec con tres navegadores.
- [ ] `docs/pendientes.md`: marcar el punto; nota de despliegue (WebSocket Protocol en IIS, upgrade en el F5, una sola instancia) en `docs/` donde vaya el despliegue; página de la wiki si cambió algo visible para el usuario (Ctrl+Z ya no deshace movimientos).
