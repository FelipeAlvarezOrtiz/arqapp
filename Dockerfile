# syntax=docker/dockerfile:1
# Imagen única: Angular compilado dentro de wwwroot de la API.
# Licencia Syncfusion: docker build --secret id=syncfusion,env=SYNCFUSION_LICENSE .
# (solo como build secret; sin ella queda el aviso de prueba).

FROM node:24 AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN --mount=type=secret,id=syncfusion,required=false \
    SYNCFUSION_LICENSE="$(cat /run/secrets/syncfusion 2>/dev/null || true)" npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS publish
WORKDIR /src
COPY . .
COPY --from=web /src/web/dist ./web/dist
RUN dotnet publish api/api.csproj -c Release -o /out -p:SkipWeb=true

FROM mcr.microsoft.com/dotnet/aspnet:11.0
RUN apt-get update && apt-get install -y --no-install-recommends tzdata && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=publish /out .
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "api.dll"]
