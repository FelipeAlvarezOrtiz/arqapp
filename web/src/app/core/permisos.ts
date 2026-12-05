export type Rol = 'Administrador' | 'Editor' | 'Revisor' | 'Lector';

/// Solo ayuda visual: la API es la que hace cumplir los permisos.
export const puedeEditar = (rol: string | null | undefined) => rol === 'Administrador' || rol === 'Editor';
export const esAdmin = (rol: string | null | undefined) => rol === 'Administrador';
