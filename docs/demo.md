# Guion de la demo (10 minutos)

Presentación de ArqApp a la célula de desarrollo. Todos los datos son ficticios ("Aseguradora Andina"): ningún nombre, repo ni host es real.

**Antes de empezar:** `docker compose down -v && docker compose up -d --build` (base limpia con la semilla) y abrir `http://localhost:8080` en dos ventanas: una con `ana@andina.demo` y otra con `beto@andina.demo` (contraseña `Demo-Andina1`). Si se va a mostrar la carga por MCP, tener Claude Code ya conectado según [mcp.md](mcp.md).

## 1. El dolor (30 s)

- En un sprint varios devs tocan las mismas APIs y tablas sin saber qué crea, modifica o da de baja el otro, y los choques aparecen tarde.
- Para saber si ya existe una API que haga X hay que preguntarle a varias personas o buscar en GitHub, y modificar una API ajena puede romper a otro sistema.
- Nadie tiene el mapa completo: qué está en uso, qué depende de qué ni qué se rompe al migrarlo.

## 2. Cargar el as-is con Claude (2 min)

En Claude Code, abierto en `samples/andina/`:

> usa el prompt cargar-asis para cargar el proyecto Andina Demo

Claude lee los repos (controllers, clientes HTTP, `DbContext`, scripts DDL), consulta el catálogo para no duplicar piezas y envía un solo `cargar_lote`. El resultado llega como diseño en **Borrador** para que una persona lo revise. El código no sale del equipo: solo viaja el grafo.

*Si el tiempo aprieta:* mostrar el proyecto Emisión, que ya viene cargado (DEPLOY-0101).

## 3. Dos diseños en paralelo: el brillo (2 min)

- Ana abre **DEPLOY-0103 · Endosos de pólizas** (Emisión). `GET /polizas/{id}` brilla en ámbar porque Beto también lo modifica en **DEPLOY-0104 · Alertas de siniestros** (Siniestros). El aviso dice en qué diseño y de qué sistema.
- Se muestran los niveles: doble clic en `polizas-api` para ver sus endpoints, y luego en `emision-db` para ver sus tablas y el package.
- Verde punteado es nuevo, ámbar es modificado y rojo tachado es baja: `GET /polizas/legacy` se retira en 0103.
- No bloquea a nadie: es un candado blando ([ADR 0003](adr/0003-disenos-en-paralelo.md)).

## 4. "¿Ya existe una API que obtenga pólizas?" (1 min)

**Catálogo** → buscar `polizas`. Aparecen los endpoints, el package `PCK_POLIZAS` y `polizas-api`, cada uno con su sistema dueño y el DEPLOY donde está vigente. Desde el editor, "Agregar del catálogo" trae la pieza a otro sistema sin copiarla: es la misma pieza ([ADR 0006](adr/0006-catalogo-global-de-piezas.md)).

## 5. "¿Quién usa esta API?" (1 min)

En el catálogo, **Quién la usa** sobre `/polizas/{id}`: la usa `siniestros-api`, de Siniestros, por REST. Con "Incluir indirectos" aparecen también los dependientes transitivos. Esta es la pregunta que hoy nadie puede responder antes de modificar o migrar algo.

## 6. Desplegar uno, actualizar el otro (2 min)

1. Ana lleva 0103 por el ciclo de vida: **Enviar a revisión → Aprobar → Pasar a implementación → Desplegar**. Aprobar exige el código y los campos obligatorios completos.
2. Beto recarga 0104: aparece la banda *"Otro diseño llegó a producción. Actualiza antes de desplegar."*. Beto es Dev de Siniestros: puede actualizar y enviar a revisión, pero aprobar y desplegar es de Ana, su JP. En Emisión, donde no es miembro, Beto solo lee.
3. **Actualizar** hace una mezcla de tres vías por pieza. Lo que no choca se trae solo, y `GET /polizas/{id}`, que ambos modificaron, queda como conflicto para que Beto elija cuál versión queda.
4. La foto de 0103 queda inmutable: es la historia de arquitectura por DEPLOY.

## 7. Paquete para la IA (1 min)

Con un diseño **Aprobado** (o posterior), el botón **Paquete para la IA** descarga un zip:

- `README.md`: objetivo, tabla de cambios, diagrama Mermaid e instrucciones para la IA.
- `polizas-api/tasks.md` y `polizas-api/openapi.yaml`: qué crear, modificar o eliminar, con pasos y criterios de aceptación. El endpoint dado de baja no está en el contrato.
- `emision-db/ddl.sql`: `POLIZA_HIST` modificada, con la columna nueva y el DDL completo comentado para escribir el `ALTER`.

Se abre en Claude Code y se pide: *"implementa polizas-api según este paquete"*.

## 8. Riesgos y costos para adoptarlo (30 s)

- **Licencia del diagrama:** Syncfusion Community no cubre uso corporativo. Las opciones son comprar la licencia o migrar a maxGraph (Apache-2.0), que es el plan B ([ADR 0011](adr/0011-licencia-syncfusion.md)).
- **Base de datos:** corre en PostgreSQL, pero todo el acceso es por LINQ con EF Core, sin SQL escrito a mano ni funciones propias del motor. Pasar a Oracle es cambiar el proveedor y validar.
- **Hosting:** es una sola app (la API sirve el Angular), así que se publica como un solo sitio en IIS ([ADR 0009](adr/0009-api-sirve-la-spa.md)). La presencia en vivo usa SignalR (`/hubs/diseno`): en IIS hay que activar **WebSocket Protocol** y el F5 debe dejar pasar el upgrade a WebSocket (si no, cae a long polling, más lento). Una sola instancia; con más, sesiones pegajosas en el F5 o el backplane de Redis.
- **Cuentas:** el login es local (Identity) con roles. Integrarlo con Entra ID es trabajo pendiente.
- **Calidad:** el dominio tiene 142 pruebas, pero el MCP y la interfaz no tienen pruebas automáticas.

## 9. Qué se necesitaría para un piloto (30 s)

- Un sistema real y acotado para cargar su as-is con Claude, y un sprint para diseñarlo encima.
- Dos o tres devs que lo usen en paralelo durante ese sprint.
- Un servidor (IIS o contenedor) con PostgreSQL u Oracle, y la decisión sobre la licencia del diagrama.
- Al cierre: ¿aparecieron choques antes que de costumbre? ¿Alguien encontró en el catálogo una pieza que iba a duplicar?
