# ArqApp: el mapa compartido de piezas y dependencias

Varios equipos diseñan sprints que tocan las mismas APIs, tablas y colas sin saber qué crea, modifica o da de baja el otro. ArqApp es un **mapa vivo de las piezas de software de la organización y de sus dependencias**: cada sprint se diseña sobre él, la herramienta avisa cuando dos diseños tocan la misma pieza, responde "¿quién usa esta API?" y, al llegar a producción, el diseño queda como la foto del DEPLOY. Desde un diseño aprobado se descarga la especificación que una IA implementa.

![Recorrido: proyectos, diseño con una pieza en disputa, quién usa un endpoint y paquete para la IA](docs/img/recorrido.gif)

## Probarlo en 2 minutos

Requisito: Docker Desktop.

```bash
docker compose up --build     # PostgreSQL + app en http://localhost:8080
```

La app corre en Development a propósito: migra y siembra datos ficticios de "Aseguradora Andina" (solo para uso local). Cuentas, todas con la contraseña `Demo-Andina1`:

| Cuenta | Rol |
|---|---|
| `admin@andina.demo` | Administrador |
| `ana@andina.demo` | JP de Emisión y Siniestros (edita, aprueba y despliega) |
| `beto@andina.demo` | Dev de Siniestros (edita; no aprueba) |
| `rita@andina.demo` | QA (solo lee) |

Qué mirar: entra como Ana a **DEPLOY-0103**. `GET /polizas/{id}` brilla en ámbar porque Siniestros también lo modifica en DEPLOY-0104. Luego, en **Catálogo**, busca `polizas` y abre "Quién la usa". Aprueba 0103 y descarga el **Paquete para la IA**. El guion completo está en [docs/demo.md](docs/demo.md).

Con licencia de Syncfusion: `SYNCFUSION_LICENSE=<clave> docker compose up --build` (entra como build secret y no queda en la imagen). Sin ella, el diagrama muestra el aviso de prueba.

## Arquitectura

```mermaid
flowchart LR
  dev["Dev con los repos<br/>en su equipo"] --> claude["Claude Code<br/>(local)"]
  claude -->|"MCP · token Bearer"| api
  navegador["Navegador"] -->|"cookie HttpOnly"| api
  subgraph app["Una sola app (imagen Docker)"]
    api["ASP.NET Core .NET 11<br/>minimal APIs + /mcp"]
    spa["Angular + Syncfusion Diagram<br/>(servido desde wwwroot)"]
  end
  api --> pg[("PostgreSQL 17<br/>EF Core")]
  navegador --- spa
```

El modelo en cinco líneas:

- Una **pieza** tiene identidad global y un sistema dueño. Cualquier sistema puede usarla.
- Un **DEPLOY** (diseño) es una copia completa del mapa vigente. Cada **componente** es la versión de una pieza dentro de ese DEPLOY: `Existente`, `Nuevo`, `Modificado` o `Baja`.
- Las **relaciones** se guardan al nivel más fino (endpoint → tabla) y se agregan hacia arriba al dibujar.
- La versión **vigente** de una pieza es la del último DEPLOY desplegado que la tocó, de cualquier sistema. La foto del DEPLOY son sus filas.
- Cada cambio es una **operación** firmada por su usuario, que solo puede deshacer sus propios cambios.

## Decisiones

| ADR | Decisión | Por qué |
|---|---|---|
| [0001](docs/adr/0001-carga-asis-por-mcp.md) | El as-is se carga con la IA vía MCP | Poblar el as-is a mano es el trabajo que nadie hace; el código no sale del equipo, solo viaja el grafo, y una persona revisa el Borrador |
| [0002](docs/adr/0002-mcp-remoto-en-la-app.md) | Servidor MCP dentro de la misma API | Un solo despliegue, autenticado con un token personal cuyo hash se guarda |
| [0003](docs/adr/0003-disenos-en-paralelo.md) | Diseños en paralelo con candado blando | Brillo ámbar en lugar de bloquear; "Actualizar" hace una mezcla de tres vías |
| [0004](docs/adr/0004-copia-completa-por-deploy.md) | Cada diseño es una copia completa | Unos cientos de filas por DEPLOY y cada consulta toca un solo diseño, sin reconstruir deltas |
| [0005](docs/adr/0005-la-foto-son-las-filas.md) | La foto del DEPLOY son sus filas | Sin columna snapshot que se desincronice; lo desplegado es inmutable |
| [0006](docs/adr/0006-catalogo-global-de-piezas.md) | Catálogo global de piezas | Las APIs se reutilizan entre sistemas y modificarlas puede romper a otro |
| [0007](docs/adr/0007-angular.md) | Angular (standalone + signals) | Demanda laboral y cliente generado desde el OpenAPI |
| [0008](docs/adr/0008-sin-pwa.md) | Sin PWA | Editar sin conexión es enterarse tarde de un choque; instalarla no aporta en una herramienta interna |
| [0009](docs/adr/0009-api-sirve-la-spa.md) | La API sirve el Angular compilado | Mismo origen para la cookie `HttpOnly`, sin CORS y un solo sitio en IIS |
| [0010](docs/adr/0010-parser-rust-fuera-del-mvp.md) | Parser de PL/SQL fuera del MVP | Claude lee los DDL vía MCP; el parser queda como trabajo futuro |
| [0011](docs/adr/0011-licencia-syncfusion.md) | Syncfusion Community, riesgo aceptado | Para adoptarlo hay que comprar la licencia o migrar a maxGraph (plan B) |
| [0012](docs/adr/0012-cqrs-sin-mediatr.md) | CQRS por casos de uso, sin MediatR | Un archivo por caso con `Handler` y `Result<T>`; sin dependencia ni magia |
| [0013](docs/adr/0013-resultado-spike-syncfusion.md) | Resultado del spike: se usa Syncfusion | Cumplió los requisitos del diagrama; el ruteo automático queda apagado por rendimiento |

El diseño completo del MVP está en [docs/superpowers/specs/2026-12-04-mvp-design.md](docs/superpowers/specs/2026-12-04-mvp-design.md), y los cinco planes de construcción, en [docs/superpowers/plans/](docs/superpowers/plans/).

## Calidad

- **142 pruebas de la API** (xUnit) sobre los planes 1 y 2: modelo, operaciones con deshacer y rehacer, ciclo de vida, edición, catálogo global, disputas, mezcla de tres vías, impacto, autenticación y CSRF, y el contrato OpenAPI. Las de integración corren contra PostgreSQL real con Testcontainers.
- **Los planes 3 a 5** (MCP, Angular y paquete para la IA) se implementaron **sin pruebas automáticas**, por decisión explícita: se verificaron compilando y a mano. Es la principal deuda técnica, y [docs/trabajo-con-ia.md](docs/trabajo-con-ia.md) explica el porqué.
- **CI** ([.github/workflows/ci.yml](.github/workflows/ci.yml)): compila, corre las pruebas, falla si el contrato OpenAPI o el cliente generado de Angular cambian sin commitearse, compila el front y construye la imagen Docker.

## Cargar un as-is con Claude

Un token personal (Perfil → Tokens MCP) conecta Claude Code al servidor `/mcp`, y la receta `cargar-asis` carga un sistema completo en una sola llamada (`cargar_lote`, idempotente y validada antes de escribir). Hay repos ficticios en `samples/andina/`. Los pasos están en [docs/mcp.md](docs/mcp.md).

## Desarrollo local

Requisitos: .NET SDK 11.0.100, Node 24 y Docker Desktop.

```bash
cp .env.example .env          # contraseña del PostgreSQL local
docker compose up -d postgres # PostgreSQL 17 en el puerto 5433
dotnet run --project api      # API; referencia en /scalar
cd web && npm start           # Angular en http://localhost:4200 (proxy a la API)
dotnet test arqapp.slnx       # pruebas de la API (usan Docker)
```

Si la semilla falla a medias, no se reintenta (ya hay proyectos): `docker compose down -v` borra la base local.

## Límites conocidos y después del MVP

- **Sin tiempo real:** las disputas se consultan al abrir un diseño y al seleccionar una pieza, no por push.
- **Sin detección de cambios incompatibles:** la regla "campos nuevos opcionales y nullables" se pide en el paquete, pero no se verifica.
- **Sin fusión de externos:** un `externo` dibujado no se fusiona con la pieza real que representa (ver [docs/mcp.md](docs/mcp.md)).
- **Licencia de Syncfusion:** la versión Community no sirve para uso corporativo (ADR 0011).
- **Brechas de la interfaz** del plan 4: flechas sin ruteo automático que pueden cruzar cajas, y tooltips nativos. La lista completa está al final de [plan 4](docs/superpowers/plans/2026-12-04-plan-4-angular.md).
- **Sin pruebas** desde el plan 3 (ver Calidad).

## Cómo se construyó

Con Claude Code como co-worker: el humano decide y aprueba, y la IA propone, implementa y verifica. El método, qué decidió cada uno y qué atrapó la revisión están en [docs/trabajo-con-ia.md](docs/trabajo-con-ia.md).
