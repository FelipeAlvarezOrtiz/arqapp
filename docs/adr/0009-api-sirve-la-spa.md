# 0009. La API sirve el Angular compilado

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

La sesión va por cookie `HttpOnly` y exige el mismo origen.

## Decisión

Una sola app desplegable: ASP.NET Core sirve el build de Angular desde `wwwroot`.

## Consecuencias

Mismo origen sin configurar CORS y un solo sitio en IIS. En desarrollo se usa el proxy de Angular.
