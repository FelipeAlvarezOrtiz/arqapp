# 0003. Diseños en paralelo: avisos en vivo, bloqueo y actualizar a pedido

Fecha: 2026-12-04 · Estado: aceptada

## Contexto

En Andina hay varios DEPLOYs activos a la vez, incluso de distintos sistemas, que tocan las mismas piezas sin saberlo.

## Decisión

(A) Brillo amarillo en las piezas que otro diseño abierto también modifica (candado blando). Un diseño con piezas desactualizadas no puede pasar a Desplegado. "Actualizar" hace una mezcla de tres vías por pieza y lista los conflictos para que una persona elija.

## Consecuencias

Los choques se ven mientras se diseña, no al desplegar. Descartadas: (B) actualizar automáticamente al desplegar, que cambia trabajo ajeno sin aviso; (C) guardar los diseños como diferencias, que hace que cada lectura sea una mezcla. Costo: la mezcla de tres vías es la parte más delicada y lleva pruebas propias.
