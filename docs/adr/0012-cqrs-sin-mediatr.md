# 0012. CQRS por casos de uso, sin MediatR

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

La API tiene muchos casos de uso (crear diseño, editar pieza, actualizar, desplegar…) y conviene que cada uno sea un archivo corto y fácil de ubicar. MediatR es el patrón habitual, pero desde la v13 tiene licencia comercial, despacha por reflexión y con él F12 llega a la interfaz y no al código.

## Decisión

Cada caso de uso es una clase en `api/Negocio/<Tema>/<Caso>.cs` con su `…Command` o `…Query`, su `…Response` y su `Handler` anidados: la forma de MediatR, sin MediatR. Los handlers se registran solos (escaneo del ensamblado) y el endpoint recibe el handler inyectado. Los handlers devuelven `Result<T>`, que `ToHttp` convierte en ProblemDetails, como en los otros proyectos del autor.

## Consecuencias

Sin dependencia ni licencia, sin despacho por reflexión y con F12 directo al handler. El precio es que el endpoint conoce el tipo concreto del handler (acoplamiento aceptado) y que no hay pipeline de comportamientos transversales: lo transversal vive en middleware y en `Negocio/Comun/`.
