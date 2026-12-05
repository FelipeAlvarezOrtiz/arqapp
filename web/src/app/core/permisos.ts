export type Rol = 'Administrador' | 'Arquitecto' | 'Editor' | 'Revisor' | 'Lector';

/// Solo ayuda visual: la API es la que hace cumplir los permisos.
export const puedeEditar = (rol: string | null | undefined) => rol === 'Administrador' || rol === 'Arquitecto' || rol === 'Editor';
export const esAdmin = (rol: string | null | undefined) => rol === 'Administrador';
/// Baja, obsolescencia y borrado de proyectos.
export const puedeGobernar = (rol: string | null | undefined) => rol === 'Administrador' || rol === 'Arquitecto';
