# Observaciones de validación

Anotaciones del usuario durante la validación del MVP. Se revisan en otro sprint.

- [x] Click derecho dentro del container abre el menú del navegador: desactivarlo solo en el layout de edición de componentes. *(El lienzo del editor anula el menú contextual.)*
- [x] Poder mover los extremos de una conexión (ej. sale del top de la caja → llevarla a otro punto) para reordenar. *(Cada caja tiene puertos arriba, abajo, izquierda y derecha; el lado elegido se guarda en `vista.layout.puertos`. Soltar el extremo en otra caja no cambia la relación.)*
- [x] Toggle/slide "Esconder componentes borrados". *(Interruptor en la barra del editor; oculta componentes y relaciones de baja.)*
- [x] Validar qué aporta asignar el controller y unirlo al endpoint si no completa la documentación automáticamente. *(Se mantiene: una API puede tener varios controllers con N endpoints. El paquete usa la unión: cada endpoint lleva el tag de su controller en `openapi.yaml` y su tarea dice "Acción del controller X (ruta base …)".)*
- [x] Modo oscuro: la flecha de preview (buscando caja destino) es oscura y no se ve; usar un color más claro. *(Se dibuja con el color de acento.)*
- [x] Conexión hacia motor de BD: indicar el método de acceso (ODP, Dapper o EF Core). *(ODP.NET agregado al catálogo; la etiqueta de la flecha muestra el acceso.)*
- [x] Agregar componente de arquitectura WCF / ASMX, o un campo "tipo de API" en la API a la que se conecta. *(Campo "Tipo de API" en la API: REST, WCF, ASMX o gRPC; la flecha hacia esa API lo muestra.)*
- [x] Iconos representativos para los componentes de arquitectura. *(En las cajas y en la paleta.)*
- [x] Falta select de DEPLOYs del proyecto para cambiar entre versiones. *(Selector en la barra con el vigente y los abiertos; los desplegados anteriores no están porque `GET /api/proyectos` no los entrega.)*
- [x] Botón "Validar arquitectura" (además de los pendientes del diseño abajo): revisa datos mínimos y reglas tipo "este EP no conecta a ninguna BD". Decidir si va en la web o en la API. *(En la API: `GET /api/deploys/{id}/validacion`. La web lo muestra como toasts informativos que no bloquean; cada uno lleva al componente.)*

- [x] Estilo de la API (Controllers o Minimal API) y más reglas para "Validar arquitectura". *(Campo "Estilo" en la API. Reglas nuevas: endpoint sin controller en una API de controllers, API de controllers sin controllers, Minimal API con controllers, POST/PUT/PATCH sin DTO de entrada, API que accede a datos sin acceso por defecto, controller sin endpoints, verbos PUT/PATCH/DELETE en una API SOAP. Al crear un endpoint en una API de controllers sin controllers sale un aviso. Todo informa; nada bloquea.)*
