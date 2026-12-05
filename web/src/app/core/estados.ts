import { EstadoDeploy, ProyectoRef } from '../api/models';

const ETIQUETAS: Record<EstadoDeploy, string> = {
  Borrador: 'Borrador', EnRevision: 'En revisión', Aprobado: 'Aprobado', EnImplementacion: 'En implementación', Desplegado: 'Desplegado',
};

export const etiquetaEstado = (e: EstadoDeploy) => ETIQUETAS[e] ?? e;
/// Abierto = se edita (Borrador, En revisión). Ayuda visual: la API decide.
export const estaAbierto = (e: EstadoDeploy | undefined) => e === 'Borrador' || e === 'EnRevision';
export const fechaCorta = (iso: string | null | undefined) => (iso ? new Date(iso).toLocaleDateString('es-CL') : '');
/// Día de calendario 'AAAA-MM-DD' sin pasar por Date (que lo correría por la zona horaria).
export const diaCorto = (dia: string | null | undefined) => (dia ? dia.split('-').reverse().join('-') : '');

/// Aviso para quien usa piezas de un proyecto dado de baja o con obsolescencia programada; null si no aplica.
export const avisoProyecto = (p: ProyectoRef): string | null => {
  if (p.dadoDeBajaEn) return `${p.nombre} está dado de baja.`;
  if (!p.obsolescenciaEl) return null;
  const hoy = new Date().toLocaleDateString('sv'); // AAAA-MM-DD local
  return p.obsolescenciaEl < hoy
    ? `La baja de ${p.nombre} estaba proyectada para el ${diaCorto(p.obsolescenciaEl)}.`
    : `${p.nombre} se proyecta dar de baja el ${diaCorto(p.obsolescenciaEl)}.`;
};
