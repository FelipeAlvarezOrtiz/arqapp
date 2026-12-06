# Sugerencias de arquitectura

Criterios para diseñar sobre el mapa. Los Arquitectos completan esta página con los patrones de Andina.

## Antes de crear

- **Busca en el Catálogo** antes de crear una API, un endpoint o una tabla: si ya existe, tráela con "Agregar del catálogo" en vez de duplicarla.
- **Mira "Quién la usa"** antes de modificar o dar de baja una pieza de otro sistema; con "Incluir indirectos" ves los dependientes transitivos.

## Al cambiar contratos

- Los campos nuevos de un DTO van **opcionales y nullables**, para no romper a quien ya consume.
- Retirar un endpoint es una **baja** en el diseño, no un borrado: así queda en la historia y en el paquete para la IA.
- Si un brillo ámbar aparece sobre una pieza que vas a tocar, **coordina con el otro diseño** antes de seguir.

## Al dibujar

- Dibuja las relaciones al nivel más fino (endpoint → tabla o package); la app las agrega hacia arriba.
- Los sistemas de terceros van como `externo`.
- No guardes secretos en los campos: ni contraseñas, ni tokens, ni cadenas de conexión.
