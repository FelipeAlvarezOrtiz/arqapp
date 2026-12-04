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
