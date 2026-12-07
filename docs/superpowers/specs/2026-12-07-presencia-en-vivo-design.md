# Presencia en vivo y lienzo a pantalla completa

**Estado:** aprobado el 2026-12-07, sin código. Anotado en `docs/pendientes.md`.
**Relación:** es el nivel 2 de PROYECTO.md §12 sin el bloqueo suave, que se descartó: las ediciones simultáneas se resuelven con la versión que ya existe. También deja el canal para las disputas en tiempo real.

## Por qué

Hoy, si dos personas editan el mismo diseño, cada una ve aparecer o moverse cajas sin saber por qué. Hace falta un feedback claro de que hay alguien más, de quién es y de qué está haciendo, como en el modo compartido de draw.io. Cada caja que se mueve tiene que verse movida por un cursor con nombre.

## Objetivos

- Ver quién más está en el diseño, en qué nivel y dónde tiene el cursor.
- Ver en vivo lo que hace la otra persona: su cursor, la caja que tiene seleccionada y el arrastre mientras ocurre.
- Hasta **6 personas editando** el mismo diseño. Desde la séptima, solo lectura.
- Que varias personas moviendo cajas no se pisen el layout.
- Un modo de **lienzo a pantalla completa** (parte 2).

## Fuera de alcance

- Bloquear una caja mientras otra persona la tiene seleccionada. Si dos personas editan lo mismo, la versión ya responde 409 ("Otra persona modificó esto; se recargó") y no se pierde nada.
- Edición simultánea del mismo texto (nivel 3 de §12), comentarios y chat.
- Redis o varias instancias de la API. Si algún día se necesitan, se agrega el backplane de Redis de SignalR.
- Cursores de cambios que llegan por MCP: no tienen cursor, solo provocan el aviso de "cambió el diseño".

## Antiobjetivos

- Que una caja se mueva sin un cursor o un aviso que lo explique.
- Que la presencia se guarde en la base o en la tabla `operacion`. Es efímera.
- Que alguien sin permiso sobre el proyecto reciba la presencia o los cambios de un diseño.

## Enfoques considerados

| Enfoque | Qué cambia | Decisión |
|---|---|---|
| **Hub de SignalR con presencia efímera** en la API, grupo por diseño | SignalR viene en ASP.NET Core; el front suma `@microsoft/signalr`. Los cursores no tocan la base | **Elegido**: es lo que PROYECTO.md §12 ya anticipaba |
| Consultar cada 1 o 2 s (polling) | Sin dependencia nueva | Descartado: los cursores a saltos no dan el feedback buscado y cargan la API |
| CRDT (Yjs) o la colaboración de Syncfusion | Sincroniza el dibujo | Descartado: el modelo propio y sus operaciones firmadas son la fuente de verdad, no el dibujo (§12) |

## Parte 1 · Presencia

### Lo que se ve

```
┌ Editor · DEPLOY-0103 ─────────────── (A)(B)(R) ┐  ← avatares con halo de su color
│                                                │
│   ┌─────────────┐                              │
│   │ polizas-api │  ▲ Beto                      │  ← cursor blanco, halo azul, nombre
│   └─────────────┘                              │
│              ┌──────────┐                      │
│              │ emision  │╍╍ marco ámbar (Rita) │  ← selección de otra persona
│              └──────────┘                      │
└────────────────────────────────────────────────┘
```

- **Avatares** en la barra del editor: uno por persona conectada al diseño (sin contarse a uno mismo), con su inicial y un halo de su color. El tooltip muestra el nombre y el nivel. Al hacer clic se navega al nivel donde está esa persona.
- **Cursor:** puntero blanco con el halo del color de la persona y una etiqueta con su nombre. Solo se dibuja si la persona está en el mismo nivel que uno.
- **Selección ajena:** la caja que otra persona tiene seleccionada lleva un marco de su color. Sirve solo de aviso: se puede editar igual.
- **Arrastre en vivo:** mientras otra persona arrastra una caja, se la ve moverse junto con su cursor. Al soltar, llega la posición final.
- **Cambios ajenos:** cuando otra persona guarda un cambio, el diseño se recarga como hoy (`recargar()` del store). Si uno está arrastrando algo, la recarga espera a que suelte.
- **Colores:** 6 tokens CSS con `light-dark()` (`--presencia-1` … `--presencia-6`). A cada persona le toca el primer color libre al entrar al diseño, así que no se repiten entre las presentes. Ningún color va fijo en los componentes (PROYECTO.md §2).
- **Desde la séptima persona:** entra en solo lectura, ve a todas las demás y un aviso dice "Ya hay 6 personas editando este diseño; entraste en solo lectura". Cuando se libera un cupo, se avisa y se puede pasar a editar.
- **Sin botón de "modo colaboración":** la presencia se activa sola cuando dos personas abren el mismo diseño. El hub está siempre arriba y no cuesta nada sin conexiones.

### Servidor

- **Hub** `/hubs/diseno`, con autenticación por la misma cookie `HttpOnly` del mismo origen. No usa tokens en la URL ni en `localStorage`.
- **Unirse a un diseño** (`Entrar(deployId)`): revisa con `Acceso` que la persona pueda ver el diseño y decide si edita o solo lee. Para editar hacen falta el permiso de edición y un cupo libre de los 6. El diseño en `Desplegado` es solo lectura para todas.
- **Estado de presencia en memoria:** un singleton con un diccionario concurrente por diseño (conexión → usuario, nombre, color, nivel, si edita). Se pierde al reiniciar la API y los clientes se vuelven a unir solos al reconectar.
- **Mensajes efímeros** que se reenvían al grupo sin pasar por la base:
  - `Cursor(nivel, x, y)` en coordenadas del diagrama, no de la pantalla, porque cada persona tiene su propio zoom y desplazamiento. El cliente lo manda como máximo unas 20 veces por segundo.
  - `Nivel(componenteId?)` al navegar entre niveles.
  - `Seleccion(ids[])`.
  - `Arrastre(componenteId, x, y)` mientras se arrastra, con el mismo límite de frecuencia.
- **Aviso de cambios:** después de un `SaveChangesAsync` que registró operaciones (`AppDbContext.RegistrarOperaciones`), se avisa `Cambio(deployId, usuarioId)` al grupo de cada DEPLOY afectado. Así cubre la web, el MCP y deshacer/rehacer sin tocar cada endpoint. El emisor no recarga su propio aviso.
- **Sesión y permisos:** una conexión larga no pasa por la validación del sello de seguridad cada minuto. Por eso:
  - el logout cierra las conexiones del usuario;
  - quitar a alguien de un proyecto o cambiarle el rol lo saca de los grupos afectados, o lo pasa a solo lectura;
  - el hub vuelve a revisar el sello de seguridad cada minuto, igual que la cookie.

### Layout sin pisarse (requisito)

Hoy `GuardarVista` recibe el layout completo del nivel y gana el último (`diseno.store.ts`, `guardarLayout`). Con 6 personas, una borraría las posiciones de otra. El guardado pasa a ser **por caja**: el cliente envía solo las posiciones y etiquetas que cambió, y el servidor las mezcla en `vista.layout` dentro de la misma transacción, reintentando si choca la versión (`xmin`). La forma exacta del comando (un `PATCH` aparte o `GuardarVista` con mezcla) la decide quien construya. La cola del cliente (`colaLayout`) deja de hacer falta para evitar el 409.

### Despliegue

- IIS necesita la característica **WebSocket Protocol** activada, y el F5 tiene que dejar pasar el upgrade a WebSocket. Si no, SignalR cae a long polling, que funciona pero es más lento.
- La CSP actual (`connect-src 'self'`) ya permite `wss:` del mismo origen en los navegadores actuales. Hay que verificarlo en el navegador.
- Una sola instancia. Con más de una hacen falta sesiones pegajosas en el F5 o Redis.

## Parte 2 · Lienzo a pantalla completa

**Detalle por confirmar al tomarla:** se habló como idea, sin cerrar el detalle.

Un botón en el editor (y una tecla, por ejemplo `F`) pone el lienzo a pantalla completa con la Fullscreen API del navegador (`requestFullscreen()` sobre el contenedor del editor), como F11 pero solo el lienzo. Se ocultan la cabecera, el panel lateral y las listas. Queda una barra mínima con: agregar cajas (la paleta compacta y Ctrl+K), zoom, la ruta de niveles y los avatares de presencia. Con Esc se sale. Si el navegador no permite la pantalla completa, se usa el mismo modo dentro de la ventana.

Por decidir al tomarla: si en este modo se permite editar propiedades (doble clic) o solo agregar cajas, mover y navegar.

## Lo que queda a quien construya

- Los nombres de los métodos del hub y del archivo (siguiendo `api/Negocio/<Tema>/`).
- Cómo se dibujan los cursores sobre el diagrama de Syncfusion: una capa HTML encima que convierta coordenadas del diagrama a pantalla con `scrollSettings` (pantalla = diagrama × zoom − offset, como `diagrama.component.ts` ya hace para el centro visible).
- La animación de los cursores (interpolar entre mensajes) y cuándo se oculta un cursor inactivo.
- El orden de construcción, con esta sugerencia: 1) layout por caja; 2) hub, avatares y aviso de cambios; 3) cursores, selección y arrastre; 4) límite de 6; 5) pantalla completa.

## Hecho cuando

Con tres navegadores y tres cuentas en el mismo diseño:

- cada persona ve los avatares de las otras dos;
- ve sus cursores con nombre cuando están en el mismo nivel, ve la caja que seleccionan y ve moverse la caja que arrastran;
- mover cajas a la vez no pisa las posiciones de nadie;
- un cambio por MCP recarga el diseño de todas;
- al quitar a una persona del proyecto, deja de recibir la presencia;
- una séptima persona entra en solo lectura con el aviso.
