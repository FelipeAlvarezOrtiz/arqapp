# Orden por capas del nivel raíz (columnas y cebolla)

Estado: aprobado, 2026-12-05. Origen: la prueba de punta a punta con AURORA (`docs/mcp.md`).

## Por qué

La carga por MCP de un sistema real (AURORA, unas decenas de piezas) deja las cajas en una fila larga: `posiciones()` arma capas por profundidad del grafo, como filas horizontales sin quiebre. Para leer un as-is recién cargado hace falta un orden por capas que muestre la arquitectura de un vistazo. Después de la carga, el usuario acomoda las cajas como quiera.

## Objetivos

- Dos modos de orden para el **nivel raíz**:
  - **Columnas** (por defecto): de izquierda a derecha, web | gateway y externo | API | broker · job · mailing | cache | BD. El externo va en la columna del gateway, debajo de los gateways: es solo una referencia, y al final del diagrama sus flechas cruzarían todo. Una columna con más de 6 cajas se parte en subcolumnas de 6, una al lado de la otra.
  - **Cebolla**: la web al centro y anillos hacia afuera en el mismo orden: gateway y externo, API, broker · job · mailing, cache y BD. Cada anillo crece lo justo para que sus cajas no se toquen. Se saltan los anillos vacíos.
- `cargar_lote` recibe un parámetro opcional `orden` (`"columnas"` o `"cebolla"`, por defecto `"columnas"`).
- Nuevo tipo **cache** en el nivel raíz (PROYECTO.md §4): para que Redis y similares tengan caja y columna propias, en vez de quedar como `externo`.
- El botón **Ordenar** del editor pasa a ofrecer tres opciones: separar las encimadas (lo de hoy), por columnas o cebolla.

## Fuera de alcance

- Los niveles internos (contenido de una API, de una BD, etc.) siguen con el orden actual. En ellos, Ordenar solo ofrece separar.
- No se reordena nada solo: después de la carga, el orden por capas se aplica únicamente con el botón.

## Enfoques considerados

- **A · El MCP deja el modo en la vista y el editor calcula al abrir (elegido).** El tamaño de las cajas solo lo conoce el front (`traductor.ts`). El algoritmo vive en un único lugar.
- B · El servidor calcula las posiciones en `cargar_lote`. Descartado: duplica el algoritmo en C# y el servidor no conoce el tamaño de las cajas.
- C · Sin parámetro en el MCP; el usuario ordena a mano después de cargar. Descartado: el usuario pidió el parámetro.

## Diseño

1. **API, `CargarLote`:** `LoteCarga` suma `string? Orden`. La herramienta MCP `cargar_lote` expone el parámetro. Si viene un valor distinto de `columnas`/`cebolla`, se rechaza con error de validación, como el resto del lote. Al terminar la carga, si la vista raíz del diseño no tiene posiciones guardadas (`layout.nodos` vacío o ausente), se escribe `layout.orden = <modo>` en esa vista. La vista se crea si no existe. Es presentación: va en el `jsonb`, sin operación firmada, igual que `GuardarVista`.
2. **Front, `layout.ts`:** `posiciones()` recibe el modo (`'columnas' | 'cebolla' | undefined`). En el nivel raíz, si **ninguna** caja tiene posición guardada y hay modo, ubica todo con ese modo. En cualquier otro caso, se comporta como hoy: las cajas nuevas van debajo, por profundidad. Dentro de una columna, las cajas se ordenan por la posición promedio de sus vecinos en la columna anterior (una pasada, para cruzar menos flechas); si no tienen vecinos, por nombre. El tipo de cada caja sale de `NodoVista`.
3. **Front, editor:** `layout()` pasa `layouts()['raiz']?.orden` cuando el nivel es la raíz. El guardado automático de las posiciones nuevas no cambia: después de ese primer guardado, el diseño queda libre.
4. **Front, Ordenar:** el botón pasa a ser un menú con tres opciones. "Por columnas" y "Cebolla" piden confirmación (`confirmar.dialog.ts`: "Reacomoda todas las cajas de este nivel"). Luego calculan las posiciones de todas las cajas con el modo, sin mirar las guardadas, y siguen el camino de hoy: separar, re-trazar las flechas y guardar.
5. **Tipo cache:** en `catalog/tipos.json`, `cache` se suma a `raiz` con los campos producto (opción Redis, Memcached u Otro, obligatorio), host (texto) y notas (texto: prefijos de claves, TTL), sin hijos. `TipoRelacion.Inferir` devuelve `datos` cuando el destino es `cache`. En `traductor.ts`, `ICONOS` suma un icono para `cache`. En `cargar-asis`, el paso 2 pide registrar el uso de Redis o caché (cadena de conexión sin credenciales, `IDistributedCache`, `StackExchange.Redis`) como pieza `cache`.
6. **Docs:** en `docs/mcp.md`, el parámetro `orden` en Herramientas y el punto movido a "Resuelto". En `cargar-asis` (`PromptsArq.cs`), el paso 7 menciona `orden` si el usuario pidió cebolla.

## Decisiones tomadas por la IA (revisar)

- Tope de 6 cajas por subcolumna, como constante.
- Columna propia para broker · job · mailing, entre las APIs y la cache; cache justo antes de la BD.
- Campos de cache: TTL y prefijos van juntos en un solo campo de notas, no como campos separados.
- El modo de la carga solo se aplica si el nivel raíz no tiene ninguna posición guardada (carga inicial). En una recarga sobre un diseño ya ordenado, las piezas nuevas caen debajo como hoy, y el usuario usa Ordenar si quiere.
- Sin pruebas nuevas (según la regla vigente): basta con que `dotnet build`, `npm run build` y las pruebas existentes queden en verde.

## Para EmisionesPorIA

Ya tiene sus posiciones guardadas: se ordena con Ordenar → Por columnas.
