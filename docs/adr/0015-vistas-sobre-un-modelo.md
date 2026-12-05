# 0015. Un proyecto, varias vistas sobre el mismo modelo

Fecha: 2026-12-05 · Estado: aceptada (sin implementar; después del MVP)

## Contexto

Hoy la app dibuja un solo tipo de diagrama: componentes. Surgió la necesidad de crecer hacia otros diagramas, en especial infraestructura (servidores físicos con IIS y balanceadores F5 como en Andina, y también Azure, GCP o AWS, con carga de Terraform a futuro), además de un modelo de BD y un modelo lógico. Aparte, las piezas necesitan registrar URL y servidores por ambiente (por ejemplo, `api-qa` detrás de un balanceador que reparte entre `vsqa01` y `vsqa02`), información que casi siempre está en el `README.md` de cada repo.

Para Andina la infraestructura cloud no tiene valor hoy (todo es on-premise). Sí lo tiene para el uso personal y el portfolio, donde se hacen diagramas de infraestructura y luego de componentes.

## Decisión

Cada proyecto tiene **un solo modelo** de piezas y relaciones, y **varias vistas** sobre él, que se muestran como pestañas en el editor (el enfoque de C4 y Structurizr: modelo + vistas):

- **Componentes:** la vista actual.
- **Modelo de BD:** no necesita datos nuevos. Las tablas ya viven dentro de la pieza `db` y las relaciones `fk` ya existen; la vista las dibuja como diagrama entidad-relación.
- **Infraestructura:** tipos nuevos en el catálogo (servidor, balanceador, IIS, App Service…) y una relación "se despliega en" desde las piezas de componentes. Aquí se modelan las URL y los servidores por ambiente, en vez de agregar campos de ambiente a cada API.
- **Modelo lógico:** queda por definir qué muestra antes de construirla.

Cada vista define qué tipos muestra y cómo se dibujan. Las piezas, la coordinación entre diseños, las operaciones firmadas y el ciclo de vida del DEPLOY no cambian: son los mismos para todas las vistas.

Descartado: **un tipo por proyecto** (Componentes o Infraestructura). Obligaba a crear "AURORA" y "AURORA infra" como proyectos separados y a enlazar piezas entre ellos para decir en qué servidor corre cada API.

## Consecuencias

- Hoy no se toca código. Un campo "vista" con un único valor no ahorra nada: cuando se construya, la migración es igual de simple porque todo lo existente queda en Componentes.
- Orden sugerido: BD (los datos ya están), infraestructura (absorbe URL y servidores por ambiente) y lógica.
- La infraestructura extiende el MCP: la receta `cargar-asis` debe leer los `README.md` para extraer URL y servidores por ambiente, y `cargar_lote` debe aceptar los tipos nuevos. No hace falta otro servidor MCP.
- El diseño del MVP deja "ambientes como dato" fuera de alcance; esta vista es donde entran cuando se retome.
