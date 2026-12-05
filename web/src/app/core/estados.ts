import { EstadoDeploy } from '../api/models';

const ETIQUETAS: Record<EstadoDeploy, string> = {
  Borrador: 'Borrador', EnRevision: 'En revisión', Aprobado: 'Aprobado', EnImplementacion: 'En implementación', Desplegado: 'Desplegado',
};

export const etiquetaEstado = (e: EstadoDeploy) => ETIQUETAS[e] ?? e;
/// Abierto = se edita (Borrador, En revisión). Ayuda visual: la API decide.
export const estaAbierto = (e: EstadoDeploy | undefined) => e === 'Borrador' || e === 'EnRevision';
export const fechaCorta = (iso: string | null | undefined) => (iso ? new Date(iso).toLocaleDateString('es-CL') : '');
