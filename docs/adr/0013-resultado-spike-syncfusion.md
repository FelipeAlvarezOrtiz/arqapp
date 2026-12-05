# 0013. Resultado del spike de Syncfusion Diagram

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

El plan 4 pide un spike antes de construir el editor: ¿sirve `@syncfusion/ej2-angular-diagrams` (Community, ADR 0011) para dibujar el modelo? Se armó una página desechable con datos de mentira y se probó en el navegador (`ng serve`, Chrome). Versiones: Angular 21.2 (Angular 22 exige Node ≥ 24.15 y el equipo tiene 24.11), `@syncfusion/ej2-angular-diagrams` 35.2.12 y el tema `@syncfusion/ej2-tailwind3-theme` 35.2.15 (desde la v35 el CSS viene en paquetes de tema aparte; solo se importa `styles/diagram/diagram.css`, 10 KB).

## Resultado

| Pregunta | Resultado |
|---|---|
| 1. Caja HTML con un puerto por endpoint | **Funciona.** Un `<ng-template #nodeTemplate let-data>` dentro de `<ejs-diagram>` dibuja la cabecera y una fila por endpoint (nodos con `shape: { type: 'HTML' }`, el modelo va en `addInfo`). Cada endpoint es un `PointPortModel` con `offset: { x: 1, y: fracción }`; los conectores nacen en `sourcePortID` y llegan a la BD. `addPorts(nodo, [puerto])` agrega puertos en tiempo de ejecución. |
| 2. Segmentos ortogonales | **Funciona.** `type: 'Orthogonal'` y `constraints: ConnectorConstraints.Default \| ConnectorConstraints.DragSegmentThumb` (requiere `ConnectorEditingService`) muestran los tiradores de cada segmento al seleccionar el conector. El ruteo automático que esquiva cajas existe (`DiagramConstraints.LineRouting` + `LineRoutingService`), pero **con 80 nodos y 150 conectores tarda ~1,4 s**, sobre el límite de 1 s. |
| 3. Reconstruir un nivel | **Funciona.** `diagram.clear()` y luego `diagram.add(nodo)` / `diagram.add(conector)` en bucle: 80 nodos y 150 conectores en **~150 ms** sin line routing. |

Decisión: **se usa Syncfusion.** No hace falta maxGraph.

## Rodeos

- **Line routing apagado por defecto** (no incluir `DiagramConstraints.LineRouting` ni `LineRoutingService` en el editor, o activarlo solo en niveles pequeños y como opción). Las flechas se dibujan ortogonales sin esquivar cajas y la persona ajusta segmentos a mano.
  - *Actualización 2026-12-04:* se activa en niveles de hasta 40 cajas (`MAX_RUTEO`); 40 cajas y 75 flechas se reconstruyen en ~300 ms. Los conectores necesitan `ConnectorConstraints.InheritLineRouting`.
  - *Actualización 2026-12-05:* se apaga del todo. Recalculaba en cada movimiento al arrastrar una caja y el lag se notaba; se prioriza la fluidez y la persona arregla a mano si una caja tapa una flecha. Además, cada extremo de flecha queda fijo en un puerto (derecha → izquierda por defecto) y solo cambia si se arrastra.
- **La plantilla no se re-renderiza** si se muta `addInfo` de un nodo existente (al agregar un endpoint, el puerto aparece pero la fila no). Para cambiar el contenido de un nodo, hay que borrarlo y volver a agregarlo (`remove` + `add`), o reconstruir el nivel. El traductor ya reconstruye el nivel entero, así que es natural.
- Sin `registerLicense`, se muestra el aviso de prueba (aceptado en CI y en desarrollo; ADR 0011).
- Con muchos conectores, `fitToPage()` deja las cajas pequeñas: el editor debe guardar y restaurar su propia vista por nivel.

## API de Angular verificada (la que usan las tareas 5 y 6)

- Importaciones: todo sale de `@syncfusion/ej2-angular-diagrams` (reexporta `@syncfusion/ej2-diagrams`). **Ese es el único paquete de Syncfusion que se importa, y solo desde `DiagramaComponent`.** `registerLicense` viene de `@syncfusion/ej2-base` y se llama en `DiagramaComponent` al cargar el módulo (en `main.ts` metía ~165 kB de Syncfusion en el bundle inicial; cambiado el 2026-12-04).
- Componente standalone: `DiagramModule` (o `DiagramComponent`), selector `<ejs-diagram>`; servicios como `providers` del componente: `ConnectorEditingService`, `UndoRedoService`, `SnappingService`, `LineRoutingService`.
- Plantilla de nodo: `<ng-template #nodeTemplate let-data>` (`data` es el nodo: `data.width`, `data.height`, `data.addInfo`).
- Nodos: `NodeModel { id, offsetX, offsetY, width, height, shape: { type: 'HTML' }, addInfo, ports }`. Puertos: `PointPortModel { id, offset, visibility: PortVisibility.Visible, shape, width, height, style, constraints: PortConstraints.Default }`.
- Conectores: `ConnectorModel { id, sourceID, sourcePortID, targetID, targetPortID, type: 'Orthogonal', cornerRadius, style, targetDecorator, segments, constraints }`.
- Carga manual (no `dataSourceSettings`): `clear()`, `add(nodoOConector)`, `remove(...)`, `addPorts(nodo, puertos)`, `select([...])`, `fitToPage()`. `SaveDiagram()` no se usa.
- Eventos (outputs de `<ejs-diagram>`): `(created)`, `(connectionChange)` con `IConnectionChangeEventArgs { connector, oldValue, newValue, connectorEnd: 'ConnectorSourceEnd' | 'ConnectorTargetEnd', state: 'Changing' | 'Changed', cancel }` (nace un enlace o se re-engancha un extremo), `(collectionChange)` con `ICollectionChangeEventArgs { element, state, type, cause }` (alta o baja de nodos y conectores, también los que hace el código: filtrar por `cause`), `(positionChange)` y `(segmentChange)` para persistir layout, `(selectionChange)`, `(click)`, `(doubleClick)`, `(keyDown)`.
- Restricciones: `DiagramConstraints.Default` (más `LineRouting` solo si se decide), `NodeConstraints`, `ConnectorConstraints.DragSegmentThumb`, `PortConstraints`.

## Estilo

El tema trae CSS fijo (claro). El editor lo ajusta con CSS sobre los tokens (`light-dark()`), y los colores de nodos y conectores se leen de las variables CSS al construir el modelo. La plantilla HTML usa clases del propio proyecto, no estilos fijos.

## Consecuencias

El motor de dibujo queda aislado en `DiagramaComponent`: si más adelante Syncfusion estorba, se reemplaza esa capa por maxGraph sin tocar traductor, store ni pantallas.
