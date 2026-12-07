# Roles

| Rol | Ve | Edita | Además |
|---|---|---|---|
| **Administrador** | Todo, incluidos los dados de baja | Todo | Administra las cuentas y es el único que borra un proyecto para siempre. |
| **Arquitecto** | Todo, incluidos los dados de baja | Todo | Da de baja proyectos, programa su obsolescencia, asigna los JP de cada proyecto y edita esta wiki. |
| **JP** | Todos los proyectos, en lectura | Los proyectos donde es miembro | Aprueba, pasa a implementación, despliega y reabre en sus proyectos; suma o quita devs en ellos. |
| **Dev** | Todos los proyectos, en lectura | Los diseños de los proyectos donde es miembro | Envía a revisión, la devuelve a borrador y confirma el as-is; no aprueba. |
| **QA** | Todos los proyectos, en lectura | Nada | |

## Miembros de un proyecto

La pertenencia es **por proyecto**, no por diseño: no hay que reasignar en cada sprint. Se ve y se cambia en el detalle del proyecto, en Inicio (sección *Miembros*). El Administrador y el Arquitecto suman JP y Dev; el JP de un proyecto suma o quita devs.

Quien crea un proyecto (un JP o un Dev, también al cargar un as-is por MCP) queda como miembro. Por MCP se actúa con los permisos del dueño del token.

La wiki la leen todos; la editan el Administrador y el Arquitecto.
