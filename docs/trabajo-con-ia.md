# Cómo se construyó: la IA como co-worker

Este MVP se construyó con Claude Code como co-worker. La regla fue simple: **el humano decide, revisa y aprueba; la IA propone, implementa y verifica**. Este documento cuenta el método, qué decidió cada uno y qué atrapó la revisión. Cada afirmación remite a un commit, un ADR o una prueba del repo.

## El método

1. **Diseño conversado.** Una sesión de brainstorming donde la IA planteaba opciones con sus costos y el humano elegía. El resultado es el [diseño del MVP](superpowers/specs/2026-12-04-mvp-design.md), con una tabla de decisiones (§3) que deja escritas las alternativas descartadas.
2. **Spec aprobado** antes de escribir código. Es el documento rector: ante una contradicción con la visión original (`PROYECTO.md`), manda el diseño.
3. **Cinco planes de construcción** ([docs/superpowers/plans/](superpowers/plans/)), cada uno con pasos numerados, archivos que toca, interfaces que produce y un "Review Focus" con los casos que más importa que estén bien.
4. **Ejecución por pasos**, un commit por paso (`paso N: …`), para que el historial sea auditable.
5. **Revisión independiente** en los planes 1 y 2: un revisor (otro agente, sin el contexto del implementador) revisaba cada tarea y el plan completo al cierre. Sus hallazgos quedaron como commits propios (`paso 5b`, `paso 12b`, `paso 14b`).
6. **Verificación manual** del humano sobre la app levantada.
7. **Decisiones registradas** como ADR ([docs/adr/](adr/)): trece, cada una con su contexto, la decisión y sus consecuencias.

### El cambio de régimen después del plan 2

Los planes 1 y 2 (fundación y dominio) se hicieron con TDD estricto y revisión por tarea: hoy son 142 pruebas de la API, contra PostgreSQL real con Testcontainers. Al cerrar el plan 2, el humano decidió **no escribir más pruebas ni lanzar revisores** en los planes 3 a 5 (MCP, Angular y paquete para la IA). Desde entonces cada paso se verificó compilando (`dotnet build`, `npm run build`) y probándolo a mano.

La razón fue de costo: llegar al MVP gastando menos uso de la IA, con el humano como validador. Es un trade-off consciente y tiene precio. El dominio, que es donde están las reglas difíciles (deshacer, vigencia, mezcla de tres vías), quedó cubierto. La capa MCP, la interfaz y el paquete no lo están, y las brechas de la interfaz quedaron listadas al final del [plan 4](superpowers/plans/2026-12-04-plan-4-angular.md) en vez de esconderse.

## Qué decidió el humano y qué propuso la IA

| Decisión | De quién | Dónde consta |
|---|---|---|
| **Catálogo global de piezas** con un sistema dueño, en vez de proyectos aislados | El humano, a partir de un dolor real: APIs como `ObtienePoliza` se reutilizan entre sistemas y nadie sabe si algo ya existe | [ADR 0006](adr/0006-catalogo-global-de-piezas.md), diseño §3 |
| **Candado blando** (brillo ámbar) en vez de bloquear la pieza que otro diseño edita | El humano, entre las opciones que planteó la IA: avisar sin bloquear, con "Actualizar" a pedido | [ADR 0003](adr/0003-disenos-en-paralelo.md) |
| **MCP como puente local**: el dev corre Claude Code sobre sus repos y la app solo recibe el grafo | El humano, entre las opciones que planteó la IA (el ADR deja escritas las descartadas): la app no guarda API keys ni paga tokens, y el código no sale del equipo | [ADR 0001](adr/0001-carga-asis-por-mcp.md), [ADR 0002](adr/0002-mcp-remoto-en-la-app.md) |
| **El portfolio como objetivo**, no aprender lenguajes | El humano. Por eso el parser de PL/SQL en Rust salió del MVP y se eligió Angular por demanda laboral | [ADR 0010](adr/0010-parser-rust-fuera-del-mvp.md), [ADR 0007](adr/0007-angular.md) |
| **CQRS por casos de uso sin MediatR**, con `Result<T>` | El humano, para seguir el estilo de sus otros proyectos (commit `8c97a96` ajustó los planes) | [ADR 0012](adr/0012-cqrs-sin-mediatr.md) |
| **Spike de Syncfusion antes del editor**, con maxGraph como plan B | Exigido por el plan 4 antes de construir el editor, para no apostarlo a una librería sin probarla | [ADR 0011](adr/0011-licencia-syncfusion.md), [ADR 0013](adr/0013-resultado-spike-syncfusion.md) |
| **Sin pruebas desde el plan 3** | El humano (ver arriba) | Commits del 15 al 31 |

## Lo que la revisión atrapó

Hallazgos reales de la revisión independiente, cada uno con su commit y la prueba que lo fija:

- **La truncación a microsegundos** habría roto el deshacer en producción. PostgreSQL guarda `timestamptz` con precisión de microsegundos, pero `TimeProvider.System` entrega fracciones menores. La foto que guarda cada operación no coincidía con la fila releída de la base, y deshacer exige que la entidad esté tal como la operación la dejó. Commit `0a11692` (paso 5b); prueba `Deshacer_ConRelojDeAltaPrecision_Funciona`, que avanza el reloj 1 234 567 ticks.
- **El rehacer ajeno revivía cambios deshechos.** Ana renombra, Beto edita la descripción, los dos deshacen y luego Beto rehace: su foto incluía el nombre de Ana y lo revivía. Commit `0a11692`; prueba `Deshacer_NoReviveCambioDeshechoPorRehacerAjeno`.
- **Una dependencia ajena daba 500**: deshacer la creación de algo que otro ya referenciaba chocaba con la FK. Ahora se rechaza con un mensaje. Commit `0a11692`; prueba `Deshacer_ConDependienteAjeno_SeRechaza`.
- **Actualizar borraba pasos propios** hacia una pieza que otro DEPLOY retiró al desplegar. Commit `aa41874` (paso 12b); prueba `Actualizar_RetiradaEnDesplegado_NoBorraSiTengoPasosHaciaElla`.
- **La revisión final del plan 2** dejó una lista de correcciones en el commit `fd3d713` (paso 14b). Entre ellas: dar de baja en cascada igual que borrar, no restaurar bajo un padre dado de baja, impedir que deshacer revierta cambios de estado del diseño y evitar fallas con props que no son texto.

## Dónde la IA se equivocó

- **Los cuatro hallazgos anteriores son errores de la IA implementadora**, que la revisión de otra IA atrapó antes de que llegaran a `main`. El patrón se repite: la implementación cubría el camino feliz y la prueba que ella misma escribió no tenía el dato incómodo (un reloj con fracciones, dos usuarios intercalados).
- **Las herramientas MCP exigían parámetros opcionales:** sin valores por defecto, el cliente MCP los marcaba como obligatorios. Se corrigió en `0521633` (paso 18b), dándoles valores por defecto. Es un problema del contrato que ve el cliente, no de la lógica.
- **La descarga del paquete (plan 5)** no se pudo probar con el navegador automatizado, que cancelaba cualquier descarga de blob, incluso una mínima de prueba. En vez de dar el botón por bueno, se verificó interceptando el `<a download>` y leyendo el blob (`DEPLOY-0103.zip`, 2951 bytes, `application/zip`).
- **Dos pruebas quedaron rotas sin que nadie lo notara.** El fallback de la SPA agregado en el paso 19 (`fbf395a`) atrapaba toda ruta fuera de `/api` y `/mcp`, incluidas las rutas `/test/...` que usan `Result_SeTraduceAProblemDetails` y `Concurrencia_SeTraduceA409`. Como desde el plan 3 no se corrían las pruebas, el rojo apareció recién en la verificación final del MVP (paso 31), que movió esas rutas bajo `/api/test/...`. Es exactamente el costo del cambio de régimen.
- **Las pantallas de los pasos 25 a 27 no se recorrieron en el navegador** al cerrar el plan 4. Quedó escrito como brecha, no como hecho.

## Límites de este modo de trabajo

- **La IA no detecta lo que no se le pide verificar.** Los errores de arriba los encontró una revisión con otro contexto, no la implementadora. Sin revisores (planes 3 a 5), esa red desapareció, y es razonable suponer que hay errores del mismo tipo sin descubrir en el código MCP y en la interfaz.
- **El volumen engaña.** La IA produce mucho código correcto rápido, y eso invita a revisar menos. El costo real se movió de escribir a revisar.
- **Lo visual necesita ojos.** Las brechas del editor (flechas que cruzan cajas, el fondo de las etiquetas en tema oscuro) solo aparecieron mirando la pantalla.

**Qué haría distinto:** mantener las pruebas en el dominio y en el contrato MCP aunque se salten en la interfaz, y conservar al menos una revisión independiente por plan (no por tarea), que es donde aparecieron los hallazgos más caros.

## Prueba real del paquete para la IA

**Pendiente.** El plan 5 (Task 1, Step 5) pide descomprimir el paquete de DEPLOY-0103, darle a Claude Code, en una sesión limpia, la instrucción *"implementa polizas-api según este paquete"* sobre `samples/andina/polizas-api` y anotar aquí qué entendió bien y qué le faltó al paquete. Todavía no se hace.
