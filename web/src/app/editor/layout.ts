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

/// Orden por capas del nivel raíz: columnas de izquierda a derecha, o anillos desde el centro (cebolla).
export type ModoOrden = 'columnas' | 'cebolla';
/// Capas por nivel, de izquierda a derecha (en la raíz, también del centro hacia afuera). Clave: tipo del contenedor, o 'raiz'.
/// Dentro de una capa, primero el orden de la lista. Un tipo que no está va a una capa final.
const CAPAS: Record<string, string[][]> = {
  raiz: [['web'], ['gateway', 'externo'], ['api'], ['broker', 'job', 'mailing'], ['cache'], ['db']],
  web: [['pagina', 'componenteui'], ['servicioweb'], ['modelo']],
  api: [['controller', 'endpoint'], ['servicio'], ['repositorio', 'cliente'], ['entidad', 'dto'], ['worker']],
  db: [['package', 'procedure', 'function', 'dbjob', 'trigger'], ['vista'], ['tabla', 'secuencia']],
  gateway: [['ruta']],
  broker: [['exchange'], ['cola']],
};
const POR_COLUMNA = 6, SEP_CAPA = 160;

/// Cajas agrupadas por capa (sin capas vacías; tipos desconocidos al final), cada capa ya ordenada:
/// tipo dentro del grupo, luego cercanía a sus vecinos en las capas ya ubicadas (cruza menos flechas), luego nombre.
function capasDe(nodos: NodoVista[], flechas: FlechaVista[], tabla: string[][]): NodoVista[][] {
  const grupo = (t: string) => { const i = tabla.findIndex(g => g.includes(t)); return i < 0 ? tabla.length : i; };
  const sub = (t: string) => Math.max(0, tabla[grupo(t)]?.indexOf(t) ?? 0);
  const vecinos = new Map<string, string[]>();
  const unir = (a: string, b: string) => (vecinos.get(a) ?? vecinos.set(a, []).get(a)!).push(b);
  for (const f of flechas) { unir(f.origen, f.destino); unir(f.destino, f.origen); }

  const grupos: NodoVista[][] = Array.from({ length: tabla.length + 1 }, () => []);
  for (const n of nodos) grupos[grupo(n.tipo)].push(n);
  const rango = new Map<string, number>(); // posición relativa (0..1) dentro de su capa, de las ya ubicadas
  const capas: NodoVista[][] = [];
  for (const g of grupos.filter(g => g.length)) {
    const bari = new Map(g.map(n => {
      const rs = (vecinos.get(n.id) ?? []).filter(v => rango.has(v)).map(v => rango.get(v)!);
      return [n.id, rs.length ? rs.reduce((a, b) => a + b, 0) / rs.length : Infinity] as const;
    }));
    // Infinity − Infinity da NaN (falso): sin vecinos en ambos, desempata el nombre.
    g.sort((a, b) => sub(a.tipo) - sub(b.tipo) || bari.get(a.id)! - bari.get(b.id)! || a.nombre.localeCompare(b.nombre, 'es'));
    g.forEach((n, i) => rango.set(n.id, (i + 0.5) / g.length));
    capas.push(g);
  }
  return capas;
}

/// Posiciones de todas las cajas del nivel por capas, sin mirar lo guardado. `contenedor`: tipo del nivel (null = raíz).
export function porCapas(nodos: NodoVista[], flechas: FlechaVista[], modo: ModoOrden, contenedor: string | null = null): Posiciones {
  const out: Posiciones = {};
  const capas = capasDe(nodos, flechas, CAPAS[contenedor ?? 'raiz'] ?? []);
  if (!capas.length) return out;

  if (modo === 'columnas') {
    // Cada capa se parte en subcolumnas de POR_COLUMNA; cada subcolumna se centra en vertical respecto de la más alta.
    const cols: { x: number; cajas: NodoVista[] }[] = [];
    let x = MARGEN;
    capas.forEach((capa, k) => {
      if (k) x += SEP_CAPA;
      for (let i = 0; i < capa.length; i += POR_COLUMNA) {
        if (i) x += SEP_X;
        const cajas = capa.slice(i, i + POR_COLUMNA);
        cols.push({ x, cajas });
        x += Math.max(...cajas.map(n => n.ancho));
      }
    });
    const alto = (c: NodoVista[]) => c.reduce((s, n) => s + n.alto, 0) + SEP_Y * (c.length - 1);
    const max = Math.max(...cols.map(c => alto(c.cajas)));
    for (const c of cols) {
      let y = MARGEN + (max - alto(c.cajas)) / 2;
      for (const n of c.cajas) { out[n.id] = { x: c.x, y: Math.round(y) }; y += n.alto + SEP_Y; }
    }
    return out;
  }

  // Cebolla: la primera capa al centro (sola o en su propio anillo) y un anillo por capa hacia afuera.
  // El radio crece lo justo para que las cajas del anillo no se toquen ni pisen el anillo anterior.
  const centros: { n: NodoVista; x: number; y: number }[] = [];
  let r = 0, dPrev = 0;
  capas.forEach((capa, k) => {
    const d = Math.max(...capa.map(n => Math.hypot(n.ancho, n.alto)));
    const minimo = k ? r + dPrev / 2 + d / 2 + SEP_CAPA / 2 : 0;
    r = k === 0 && capa.length === 1 ? 0 : Math.max(minimo, (capa.length * (d + SEP_X)) / (2 * Math.PI));
    capa.forEach((n, i) => {
      const a = (2 * Math.PI * i) / capa.length - Math.PI / 2;
      centros.push({ n, x: r * Math.cos(a), y: r * Math.sin(a) });
    });
    dPrev = d;
  });
  const minX = Math.min(...centros.map(c => c.x - c.n.ancho / 2)), minY = Math.min(...centros.map(c => c.y - c.n.alto / 2));
  for (const c of centros) out[c.n.id] = { x: Math.round(c.x - c.n.ancho / 2 - minX + MARGEN), y: Math.round(c.y - c.n.alto / 2 - minY + MARGEN) };
  return out;
}

/// Con `modo` y ningún nodo ubicado (carga inicial por MCP o nivel interno recién abierto), ordena todo por capas;
/// si no, los nuevos van debajo por profundidad.
export function posiciones(nodos: NodoVista[], flechas: FlechaVista[], guardado: Posiciones, modo?: ModoOrden, contenedor: string | null = null): { posiciones: Posiciones; nuevas: string[] } {
  const out: Posiciones = {};
  const sin: NodoVista[] = [];
  for (const n of nodos) {
    const g = guardado[n.id];
    if (g && Number.isFinite(g.x) && Number.isFinite(g.y)) out[n.id] = { x: g.x, y: g.y };
    else sin.push(n);
  }
  if (!sin.length) return { posiciones: out, nuevas: [] };
  if (modo && sin.length === nodos.length) return { posiciones: porCapas(nodos, flechas, modo, contenedor), nuevas: nodos.map(n => n.id) };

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

/// Separa las cajas que se tocan o se encima (menos de `sep` entre ellas) con el menor movimiento posible:
/// cada par se aparta por el eje en que menos se superpone, mitad y mitad. Devuelve solo las que cambiaron.
export function separar(cajas: { id: string; ancho: number; alto: number }[], pos: Posiciones, sep = 30): Posiciones {
  const p = new Map(cajas.map(c => [c.id, { ...(pos[c.id] ?? { x: 0, y: 0 }) }]));
  for (let vuelta = 0; vuelta < 200; vuelta++) {
    let movio = false;
    for (let i = 0; i < cajas.length; i++) for (let j = i + 1; j < cajas.length; j++) {
      const a = cajas[i], b = cajas[j], pa = p.get(a.id)!, pb = p.get(b.id)!;
      const ox = Math.min(pa.x + a.ancho, pb.x + b.ancho) - Math.max(pa.x, pb.x) + sep;
      const oy = Math.min(pa.y + a.alto, pb.y + b.alto) - Math.max(pa.y, pb.y) + sep;
      if (ox <= 0 || oy <= 0) continue;
      movio = true;
      // Hacia el lado donde ya está b; con centros iguales, b va a la derecha / abajo.
      if (ox <= oy) { const s = pb.x + b.ancho / 2 >= pa.x + a.ancho / 2 ? 1 : -1, m = Math.ceil(ox / 2); pa.x -= s * m; pb.x += s * m; }
      else { const s = pb.y + b.alto / 2 >= pa.y + a.alto / 2 ? 1 : -1, m = Math.ceil(oy / 2); pa.y -= s * m; pb.y += s * m; }
    }
    if (!movio) break;
  }
  const out: Posiciones = {};
  for (const [id, q] of p) if (q.x !== pos[id]?.x || q.y !== pos[id]?.y) out[id] = q;
  return out;
}

const esObjeto = (v: unknown): v is Record<string, unknown> => typeof v === 'object' && v !== null && !Array.isArray(v);

/// Mezcla cambios de layout como lo hace la API (PATCH /vistas): por sección, una entrada en null se borra;
/// lo que no es objeto se reemplaza y null en primer nivel borra la clave.
export function mezclarLayout<T extends Record<string, unknown>>(previo: T, cambios: Record<string, unknown>): T {
  const r: Record<string, unknown> = { ...previo };
  for (const [k, v] of Object.entries(cambios)) {
    if (v === null) delete r[k];
    else if (esObjeto(v)) {
      const seccion = { ...(esObjeto(r[k]) ? r[k] : {}) };
      for (const [id, e] of Object.entries(v)) { if (e === null) delete seccion[id]; else seccion[id] = e; }
      r[k] = seccion;
    } else r[k] = v;
  }
  return r as T;
}

/// Los cambios que devuelven `previo` a como estaba antes de aplicar `cambios` (lo que no existía vuelve como null = borrar).
export function inversoLayout(previo: Record<string, unknown>, cambios: Record<string, unknown>): Record<string, unknown> {
  const r: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(cambios)) {
    const sec = esObjeto(previo[k]) ? previo[k] : {};
    r[k] = esObjeto(v) ? Object.fromEntries(Object.keys(v).map(id => [id, sec[id] ?? null])) : previo[k] ?? null;
  }
  return r;
}

/// ¿El layout sigue mostrando lo que dejaron estos cambios? Si otra persona movió algo de eso después, no.
export function coincideLayout(layout: Record<string, unknown>, cambios: Record<string, unknown>): boolean {
  const igual = (a: unknown, b: unknown) => JSON.stringify(a ?? null) === JSON.stringify(b ?? null);
  return Object.entries(cambios).every(([k, v]) => {
    const sec = esObjeto(layout[k]) ? layout[k] : {};
    return esObjeto(v) ? Object.entries(v).every(([id, e]) => igual(sec[id], e)) : igual(layout[k], v);
  });
}

/// Une dos cambios de layout por sección; ante la misma entrada gana `b`.
export function unirCambios(a: Record<string, unknown>, b: Record<string, unknown>): Record<string, unknown> {
  const r: Record<string, unknown> = { ...a };
  for (const [k, v] of Object.entries(b)) r[k] = esObjeto(v) && esObjeto(r[k]) ? { ...r[k], ...v } : v;
  return r;
}
