# Sistema X (nombre de trabajo)

Mapa compartido y vivo de las piezas de software de una organización (APIs, endpoints, bases de datos, colas, gateways) y de sus dependencias. Cada sprint se diseña sobre ese mapa, varios equipos coordinan qué crean, modifican o dan de baja, y al llegar a producción el diseño queda como la foto del DEPLOY.

- **Diseño del MVP:** [docs/superpowers/specs/2026-12-04-mvp-design.md](docs/superpowers/specs/2026-12-04-mvp-design.md)
- **Decisiones (ADR):** [docs/adr/](docs/adr/)
- **Planes de construcción:** [docs/superpowers/plans/](docs/superpowers/plans/)

## Stack

ASP.NET Core (.NET 11) · EF Core + PostgreSQL · ASP.NET Core Identity · servidor MCP · Angular + Syncfusion Diagram (por venir).

## Levantarlo en local

Requisitos: .NET SDK 11.0.100 y Docker Desktop.

```bash
cp .env.example .env          # contraseña del PostgreSQL local
docker compose up -d          # PostgreSQL 17 en el puerto 5433
dotnet run --project api      # API; en desarrollo, la referencia de la API está en /scalar
dotnet test arqapp.slnx       # pruebas (las de integración usan Docker)
```

## Levantar todo (imagen única)

```bash
docker compose up --build     # PostgreSQL + app en http://localhost:8080
```

La app corre en Development a propósito (migra y siembra la demo; solo uso local). Con la licencia de Syncfusion: `SYNCFUSION_LICENSE=<clave> docker compose up --build` (entra como build secret, no queda en la imagen); sin ella la interfaz muestra el aviso de prueba. Cuentas de la demo abajo.

## Demo

En Development, la API siembra al arrancar (si no hay proyectos) datos ficticios de "Aseguradora Andina": proyectos Emisión y Siniestros, DEPLOY-0101 y 0102 desplegados, 0103 y 0104 abiertos. Se desactiva con `Semilla:Activa=false`. Si la semilla falla a medias, no se reintenta en el siguiente arranque (ya hay proyectos): se recupera con `docker compose down -v` (borra la base local) y `docker compose up -d`.

Cuentas (contraseña `Demo-Andina1`, solo en Development): `admin@andina.demo` (Administrador), `ana@andina.demo` y `beto@andina.demo` (Editor), `rita@andina.demo` (Revisor).

Qué mostrar, desde `/scalar`: las disputas del DEPLOY-0103 (`GET /polizas/{id}` también lo toca Siniestros en 0104), la búsqueda `polizas` en el catálogo global, y los dependientes de `polizas-api` (incluye `siniestros-api`).

## Cargar un as-is con Claude Code

Un token personal conecta Claude Code al servidor MCP (`/mcp`) y la receta `cargar-asis` carga un sistema completo en una sola llamada. Hay repos ficticios en `samples/andina/`. Pasos en [docs/mcp.md](docs/mcp.md).
