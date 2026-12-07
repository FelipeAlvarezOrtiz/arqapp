# Cómo se usa

## El flujo de un sprint

1. **Proyecto.** Cada sistema (Emisión, Siniestros…) es un proyecto. Se crea desde Inicio, o lo crea la IA al cargar el as-is por MCP.
2. **Diseño.** Un diseño es un DEPLOY en preparación: arranca como copia completa de lo vigente. En Inicio, "Nuevo diseño desde…" lo crea sobre el último desplegado.
3. **Editar.** En el editor se agregan, modifican o dan de baja piezas. Doble clic en una caja entra a su nivel (los endpoints de una API, las tablas de una BD). Lo que falta completar aparece en **Pendientes**.
4. **Revisión.** "Enviar a revisión" deja el diseño listo para que lo miren.
5. **Aprobación.** Aprobar exige el código del DEPLOY y los campos obligatorios completos.
6. **Paquete para la IA.** Con el diseño aprobado se descarga un zip con el README, las tareas, el OpenAPI y el DDL por pieza.
7. **Desplegado.** Al desplegar, el diseño pasa a ser la foto vigente y queda de solo lectura.

## Confirmar un as-is

Un as-is cargado por MCP describe lo que ya está en producción, así que no necesita el ciclo completo. Mientras el proyecto no tenga nada desplegado, el Borrador del as-is muestra **Confirmar as-is**: con el código del DEPLOY y los campos obligatorios completos, pasa directo a Desplegado y sus piezas entran al catálogo para que otros sistemas las usen. Revísalo antes de confirmarlo.

## Colores del diagrama

| Estado | Cómo se ve |
|---|---|
| Existente | Normal |
| Nuevo | Verde, borde punteado |
| Modificado | Ámbar |
| Baja | Rojo tachado |

Un **brillo ámbar** alrededor de una pieza significa que otro diseño abierto también la toca (una disputa).

## Actualizar

Si otro diseño llega a producción mientras trabajas, aparece la banda *"Otro diseño llegó a producción. Actualiza antes de desplegar."* y desplegar queda bloqueado. **Actualizar** hace una mezcla de tres vías por pieza: lo que no choca se trae solo, y lo que ambos cambiaron queda como conflicto para que elijas qué versión queda.

## Deshacer

Cada cambio queda firmado por quien lo hizo. Cada persona deshace y rehace solo sus propios cambios. Mover cajas, flechas o etiquetas solo ordena el dibujo: no queda en el historial, pero Ctrl+Z también lo deshace mientras no recargues la página. Si otra persona movió esa caja después, no se toca y te avisa.

## Trabajar con otras personas a la vez

Si alguien más abre el mismo diseño, su inicial aparece arriba con un color; al hacer clic vas al nivel donde está. En tu mismo nivel ves su cursor con su nombre, la caja que tiene seleccionada (con un marco de su color) y las cajas que arrastra. Mientras alguien edita una caja en el panel, la ves con un marco sólido y su nombre, y su panel se te muestra en solo lectura hasta que termine. Cuando guarda un cambio, tu diseño se recarga solo. Pueden editar hasta 6 personas a la vez; desde la séptima se entra en solo lectura hasta que se libera un cupo.

**Pantalla completa** (o la tecla `F`) deja solo el lienzo, la paleta y la ruta de niveles. `Esc` para salir.
