# 0014. Roles corporativos y miembros por proyecto

Fecha: 2026-12-05 · Estado: aceptada (partes 1 y 2 hechas)

## Contexto

Hasta ahora el permiso dependía solo del rol: Administrador y Editor editaban todo; Revisor y Lector solo leían. En una célula real el permiso también depende del proyecto: un JP o un dev trabajan en algunos sistemas, no en todos. Además, dar de baja un sistema rara vez es inmediato: se proyecta con meses de anticipación, y quienes dependen de él deben enterarse.

## Decisión

Roles:

| Rol | Ve | Edita | Otros |
|---|---|---|---|
| Administrador | Todo, incluidos los dados de baja | Todo | Administra cuentas |
| Arquitecto | Todo, incluidos los dados de baja | Todo | Baja, obsolescencia y borrado de proyectos; no administra cuentas |
| JP | Todos, en lectura | Los proyectos donde es miembro | Aprueba y despliega en sus proyectos; suma o quita devs en ellos |
| Dev | Todos, en lectura | Los diseños de los proyectos donde es miembro | Envía a revisión; no aprueba |
| QA | Todos, en lectura | Nada | |

- La pertenencia es **por proyecto** (tabla usuario ↔ proyecto), no por diseño: no hay que reasignar en cada sprint.
- Admin y Arquitecto asignan el JP de cada proyecto; el JP administra los devs de sus proyectos.
- **Obsolescencia programada** (`ObsolescenciaEl`, un día de calendario): solo avisa. La baja sigue siendo un acto manual (fecha y autor); un proyecto nunca desaparece del mapa solo porque llegó la fecha. Vencida la fecha sin baja, el aviso cambia a "estaba proyectada para…".
- Los avisos se muestran donde el equipo ya mira: el catálogo, el banner del diseño, la validación de arquitectura (un hallazgo que no bloquea) y la tarjeta del proyecto en Inicio. Sin un sistema de notificaciones por ahora.

## Consecuencias

- **Parte 1 (hecha):** rol Arquitecto (política `Gobernar`), baja con autor y fecha, borrado físico solo de proyectos dados de baja y sin piezas usadas por otros, obsolescencia y avisos.
- **Parte 2 (hecha el 2026-12-07):** miembros por proyecto; JP, Dev y QA reemplazan a Editor, Revisor y Lector. Cada endpoint que modifica datos deja de depender solo del rol y consulta la pertenencia (incluido el MCP, que actúa con los permisos del dueño del token). Hay que migrar las cuentas y la semilla de la demo.
  - Decisiones al implementarla: JP y Dev pueden crear proyectos y quedan como miembros (un Dev carga el as-is de su sistema por MCP sin esperar a nadie); el Dev también confirma el as-is (Borrador → Desplegado sin nada desplegado antes); las cuentas Editor pasaron a Dev miembro de todos los proyectos existentes y Revisor y Lector a QA, para que nadie perdiera lo que podía hacer.
  - La pertenencia la revisa un servicio (`Acceso`) dentro de cada caso de uso, no un filtro de endpoint, para que el MCP quede cubierto por el mismo código.
