import { MiembroResumen } from '../api/models';

export type Rol = 'Administrador' | 'Arquitecto' | 'JP' | 'Dev' | 'QA';
export const ROLES: readonly Rol[] = ['Administrador', 'Arquitecto', 'JP', 'Dev', 'QA'];

type Rol_ = string | null | undefined;
interface Yo { id: string; rol?: string | null }

/// Solo ayuda visual: la API es la que hace cumplir los permisos (ADR 0014).
/// Edita en algún proyecto (y puede crear proyectos): todos menos QA.
export const puedeEditar = (rol: Rol_) => rol === 'Administrador' || rol === 'Arquitecto' || rol === 'JP' || rol === 'Dev';
export const esAdmin = (rol: Rol_) => rol === 'Administrador';
/// Baja, obsolescencia y borrado de proyectos; asigna los JP de cada proyecto.
export const puedeGobernar = (rol: Rol_) => rol === 'Administrador' || rol === 'Arquitecto';

const esMiembro = (yo: Yo, miembros: readonly MiembroResumen[]) => miembros.some(m => m.id === yo.id);
/// Edita los diseños del proyecto: Administrador, Arquitecto, o JP/Dev miembro.
export const editaProyecto = (yo: Yo | null, miembros: readonly MiembroResumen[]) =>
  !!yo && (puedeGobernar(yo.rol) || ((yo.rol === 'JP' || yo.rol === 'Dev') && esMiembro(yo, miembros)));
/// Además aprueba, despliega y suma devs: Administrador, Arquitecto, o JP miembro.
export const dirigeProyecto = (yo: Yo | null, miembros: readonly MiembroResumen[]) =>
  !!yo && (puedeGobernar(yo.rol) || (yo.rol === 'JP' && esMiembro(yo, miembros)));
