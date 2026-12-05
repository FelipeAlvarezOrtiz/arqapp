# 0016. El color de la caja dice el tipo; el estado va en la forma

Fecha: 2026-12-05 · Estado: aceptada

## Contexto

Al cargar un sistema real por MCP (AURORA), el diagrama se lee a 27–39 % de zoom. Hoy el color del tipo solo pinta el icono de la cabecera, y todas las cajas se ven iguales. Además, los colores del catálogo son un solo hex por tipo y en modo oscuro 6 de los 9 tipos de la raíz quedan con un contraste menor a 3:1. Web y API son casi el mismo azul.

El usuario quiere que, de un vistazo, el color diga qué hay ("mucho verde: muchas APIs; rojo: BD"). Eso choca con la línea visual de PROYECTO.md §2, donde verde = nuevo y rojo = baja.

## Decisión

- **El color dice el tipo.** La caja va teñida: el fondo lleva un 12 % del color del tipo sobre `--surface` y el borde va en el color pleno. Los tipos internos siguen la familia de su contenedor, con matices.

| Familia | Color | Internos |
|---|---|---|
| Web | celeste | páginas, componentes UI, servicios web, modelos |
| Gateway | índigo | rutas |
| API | verde | endpoints, controllers, servicios, repositorios, DTO, entidades, clientes, workers |
| Broker | naranjo | exchanges, colas |
| Job | violeta | — |
| Mailing | rosado | plantillas |
| Cache | turquesa | — |
| BD | rojo | tablas, vistas, procedures, packages, functions, jobs de BD, secuencias, triggers |
| Externo | gris | — |

- **El estado va en la forma, no en el color.**
  - Nuevo: borde punteado y etiqueta "Nuevo".
  - Modificado: etiqueta "Modificado".
  - Baja: línea roja diagonal que cruza la caja, caja atenuada y nombre tachado.

  Las filas internas de una caja (endpoints, columnas) siguen usando los colores de estado, porque ahí no compiten con el tipo.
- **Caja incompleta:** se indica solo con el contador `n/m`. Ya no usa borde punteado, que ahora significa "nuevo".
- **Compatible con los temas sin cambiar el catálogo:** cada tipo conserva un solo color base en `catalog/tipos.json`, que también lee el MCP. El CSS deriva la variante del tema con `light-dark()` y `color-mix()`: en el tema oscuro, el color se aclara mezclándolo con blanco.

## Consecuencias

- PROYECTO.md §2 cambia: los colores verde, ámbar y rojo dejan de marcar el estado de la caja completa.
- Un tema nuevo puede ajustar cuánto se tiñe la caja o cuánto se aclara el color, pero no el color de cada tipo, que vive en el catálogo.
- `prototipo.html` queda con la convención anterior; es referencia histórica en este punto.
