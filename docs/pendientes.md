# Pendientes después del MVP

Estado al 2026-12-05: los cinco planes del MVP están en `main`. Los planes 3 a 5 (MCP, Angular y paquete para la IA) se hicieron sin pruebas automáticas. Cada punto se puede tomar en una sesión limpia: trae el contexto que necesita y dice cuándo está hecho. Se hacen en orden; al cerrar uno, se marca `[x]`.

Para levantar la app en local: `docker compose up -d postgres`, luego `dotnet run --project api --launch-profile https` y `cd web && npm start` (http://localhost:4200). Las cuentas de la demo usan la contraseña `Demo-Andina1`: `ana@andina.demo` y `beto@andina.demo` (Editor), `rita@andina.demo` (Revisor) y `admin@andina.demo`.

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
  - Admin sin edición de nombre ni reseteo de contraseña: cerrado el 2026-12-05 (`PATCH /api/usuarios/{id}` acepta `nombre` y `password`; la contraseña se valida antes de quitar la actual). Sin prueba automática ni recorrido en el navegador.
- [ ] **Miembros por proyecto y roles JP, Dev y QA** (ADR 0014, parte 2). Tabla usuario ↔ proyecto; JP edita, aprueba y despliega en sus proyectos y suma devs; Dev edita los diseños de sus proyectos y lee todo; QA lee todo. Reemplazan a Editor, Revisor y Lector: migrar cuentas, semilla de la demo y `docs/demo.md`. Toca la autorización de cada endpoint que modifica datos y del MCP.
- [ ] **Vistas por proyecto** (ADR 0015): pestañas en el editor sobre el mismo modelo. En orden: modelo de BD (dibuja como entidad-relación las tablas y `fk` que ya existen), infraestructura (tipos nuevos, relación "se despliega en", URL y servidores por ambiente leídos del `README.md` por `cargar-asis`) y modelo lógico (por definir). La infraestructura cloud y Terraform son para uso personal; en Andina todo es on-premise (IIS y F5).
- [ ] **Seguridad de la sesión** (`docs/superpowers/specs/2026-12-05-seguridad-sesion.md`). Hecho el 2026-12-05 (171/171; recorrido en el navegador con la SPA servida por la API): límite de 10 intentos por minuto por IP (429), logout que invalida la cookie (sello de seguridad, validación cada 1 min, cookie de 8 h), cabeceras con CSP (sin `inlineCritical` en el build, porque su `onload` choca con `script-src 'self'`), HTTPS/HSTS y contraseñas de 12 caracteres. De paso: el login ahora muestra el `detail` de los errores (antes siempre decía "No se pudo completar la acción.", porque el cliente generado los recibe como texto). Queda:
  - 2.4, la enumeración de cuentas por el 423: **a decidir** si se quiere perder el aviso de bloqueo en la interfaz.
  - 2.5, las claves de Data Protection: solo para el despliegue.
  - Detrás de IIS/F5: `UseForwardedHeaders` con `KnownProxies`, o el límite pasa a ser global.
- [ ] **Tiempo real** para las disputas (hoy se consultan al abrir un diseño y al seleccionar una pieza).
- [ ] **Fase 2 · colaboración entre equipos** (PROYECTO.md §12): SignalR para cambios y presencia en vivo y control por versión para los choques. Sin RabbitMQ para esto (decidido el 2026-12-05).
- [ ] **Detección de cambios incompatibles** en DTO de otros sistemas (hoy el paquete solo pide que los campos nuevos sean opcionales y nullables).
- [ ] **Fusión de un `externo`** con la pieza real que representa.
- [ ] **Licencia del diagrama** si Andina lo adopta: Syncfusion comercial o maxGraph (ADR 0011).

## Limpieza menor

- [x] Borrar las ramas ya fusionadas: `git branch -d plan-3-mcp plan-4-angular plan-5-paquete-ia`.
- [x] Borrar el respaldo `C:\Users\Felipe\AppData\Local\Temp\claude\s\513026526401\scratchpad\arqapp-antes-de-reescribir.bundle`, que tiene el correo corporativo.
