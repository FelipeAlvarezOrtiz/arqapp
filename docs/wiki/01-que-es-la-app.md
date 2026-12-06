# Qué es la app

ArqApp es el **mapa compartido de las piezas de software y sus dependencias**: APIs, endpoints, bases de datos, tablas, colas, gateways y webs de todos los sistemas, y quién usa a quién.

Sirve para tres cosas:

1. **Diseñar el *to-be* de cada sprint** sobre ese mapa, en un diagrama por niveles (sistema → API → endpoint; BD → tablas y packages).
2. **Coordinar a varios devs y diseños en paralelo**: si dos diseños tocan la misma pieza, la app lo avisa con un brillo ámbar, sin bloquear a nadie.
3. **Responder antes de cambiar algo**: "¿ya existe una API que haga X?" y "¿quién usa esta API?", desde el **Catálogo**.

Cuando un diseño llega a producción queda como la **foto del DEPLOY**: la historia de la arquitectura, DEPLOY por DEPLOY. Desde un diseño aprobado se descarga el **Paquete para la IA**, la especificación que la IA de cada dev implementa.

## Lo que no es

- No reemplaza al repositorio de código: el código no sale del equipo del dev; solo viaja el grafo de piezas.
- No es un diagrama libre: cada caja es una pieza con tipo y campos del catálogo de tipos.

Sigue con [Cómo se usa](/ayuda/como-se-usa) y el [Glosario](/ayuda/glosario).
