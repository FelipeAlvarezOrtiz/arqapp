# Glosario

**DEPLOY.** Una entrega a producción, identificada por su código (por ejemplo `DEPLOY-0103`). En la app, cada diseño es un DEPLOY en preparación.

**Diseño.** Copia completa del mapa vigente donde se dibuja el *to-be* de un sprint. Tiene un ciclo de vida (ver abajo).

**Pieza** y **`piezaId`.** La identidad global de algo (una API, un endpoint, una tabla), con un sistema dueño. Cualquier sistema puede usarla. El `piezaId` es igual en todos los diseños donde aparece.

**Componente.** La versión de una pieza dentro de un diseño, con su estado de cambio y sus campos.

**Catálogo global.** Todas las piezas vigentes de todos los sistemas. Se busca antes de crear algo que podría existir, y desde el editor "Agregar del catálogo" trae la misma pieza, no una copia.

**Vigente.** La versión de una pieza que está en producción: la del último DEPLOY desplegado que la tocó.

**`externo`.** Un sistema de fuera que se dibuja como caja (un servicio de un tercero, por ejemplo).

**Estados de cambio.**
- *Existente:* ya está en producción y el diseño no la cambia.
- *Nuevo:* la crea este diseño.
- *Modificado:* el diseño la cambia.
- *Baja:* el diseño la retira.

**Disputa.** Dos diseños abiertos tocan la misma pieza. Se ve como brillo ámbar y no bloquea: es un candado blando.

**Tipos de relación.** Se infieren de las piezas que unen:
- `rest`: llamada a un endpoint, API, gateway o externo.
- `datos`: acceso a una BD, tabla, package o caché.
- `publica` / `consume`: mensajes hacia o desde una cola, exchange o broker.
- `correo`: envío por mailing o plantilla.
- `fk`: llave foránea entre tablas.
- `usa`: cualquier otro uso.

**Ciclo de vida.** Borrador → En revisión → Aprobado → En implementación → Desplegado. Lo desplegado es de solo lectura.

**Operación.** Cada cambio, firmado con el usuario, la fecha y la vía (pantalla o MCP).
