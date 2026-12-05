// Layout puro: posiciones (esquina superior izquierda) de los nodos de un nivel.
// Los que ya tienen posición guardada no se mueven; los nuevos se ordenan por capas debajo de ellos.
import { FlechaVista, NodoVista } from './traductor';

export interface Punto { x: number; y: number }
export type Posiciones = Record<string, Punto>;
/// Lado de la caja donde se fija un extremo de flecha: arriba, abajo, izquierda o el puerto de la derecha.
export type Lado = 't' | 'b' | 'l' | 'p';
/// Por id de flecha del nivel: lado del origen (o) y del destino (d). Sin entrada, sale por 'p' y entra por 'l'.
export type Puertos = Record<string, { o?: Lado; d?: Lado }>;
/// Por id de flecha: tramos ortogonales que la persona movió a mano, tal como los da Syncfusion. Sin entrada, ruta automática.
export type Tramos = Record<string, { direction: 'Top' | 'Bottom' | 'Left' | 'Right'; length: number | null }[]>;

/// Por id de flecha: dónde quedó su etiqueta, tal como la deja Syncfusion al arrastrarla: punto a lo largo de la flecha
/// (0 = origen, 1 = destino) más un desplazamiento libre desde ahí. Sin entrada, al centro de la flecha.
export type Etiquetas = Record<string, { offset: number; x: number; y: number }>;

const MARGEN = 60, SEP_X = 80, SEP_Y = 80;

export function posiciones(nodos: NodoVista[], flechas: FlechaVista[], guardado: Posiciones): { posiciones: Posiciones; nuevas: string[] } {
  const out: Posiciones = {};
  const sin: NodoVista[] = [];
  for (const n of nodos) {
    const g = guardado[n.id];
    if (g && Number.isFinite(g.x) && Number.isFinite(g.y)) out[n.id] = { x: g.x, y: g.y };
    else sin.push(n);
  }
  if (!sin.length) return { posiciones: out, nuevas: [] };

  // Profundidad = camino más largo desde un nodo que solo origina relaciones (con tope contra ciclos).
  const ids = new Set(nodos.map(n => n.id));
  const entrantes = new Map<string, string[]>();
  for (const f of flechas) if (ids.has(f.origen) && ids.has(f.destino)) (entrantes.get(f.destino) ?? entrantes.set(f.destino, []).get(f.destino)!).push(f.origen);
  const prof = new Map<string, number>();
  const profundidad = (id: string, visitando: Set<string>): number => {
    if (prof.has(id)) return prof.get(id)!;
    if (visitando.has(id)) return 0;
    visitando.add(id);
    const d = Math.max(-1, ...(entrantes.get(id) ?? []).map(o => profundidad(o, visitando))) + 1;
    visitando.delete(id);
    prof.set(id, d);
    return d;
  };

  const capas = new Map<number, NodoVista[]>();
  for (const n of sin) { const d = profundidad(n.id, new Set()); (capas.get(d) ?? capas.set(d, []).get(d)!).push(n); }

  // Debajo de lo que ya está ubicado, para no superponer.
  const altoDe = new Map(nodos.map(n => [n.id, n.alto]));
  let y = Math.max(MARGEN, ...Object.entries(out).map(([id, q]) => q.y + (altoDe.get(id) ?? 0) + SEP_Y));
  const ancho = Math.max(...sin.map(n => n.ancho));
  for (const d of [...capas.keys()].sort((a, b) => a - b)) {
    const fila = capas.get(d)!;
    fila.forEach((n, i) => (out[n.id] = { x: MARGEN + i * (ancho + SEP_X), y }));
    y += Math.max(...fila.map(n => n.alto)) + SEP_Y;
  }
  return { posiciones: out, nuevas: sin.map(n => n.id) };
}
