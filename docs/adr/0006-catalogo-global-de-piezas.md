# 0006. Catálogo global de piezas con identidad compartida

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

En Andina las APIs se reutilizan entre sistemas (por ejemplo, `ObtienePoliza` de AURORA). Nadie sabe si algo ya existe, y modificar una API ajena puede romper a otro sistema.

## Decisión

Tabla `pieza` con identidad global y un sistema dueño. Los componentes son versiones de una pieza dentro de un DEPLOY. La versión vigente es la del último DEPLOY desplegado que la tocó, de cualquier sistema. Al reutilizar una pieza ajena se traen la pieza, sus padres y sus dependencias directas.

## Consecuencias

Disputas, impacto, historia y búsqueda cruzan sistemas. Descartadas: (A) un proyecto como ecosistema completo, que no refleja cómo se organiza Andina; (B) cruzar por nombre, que falla con nombres distintos. Costo: la mezcla toma bases de distintos DEPLOYs.
