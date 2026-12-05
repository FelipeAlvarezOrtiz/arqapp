// Traductor puro: modelo del servidor → lo que se dibuja en un nivel. No importa Syncfusion (ADR 0013).
// Port de visAnc, groups, groupLabel, relLabel y grpStatus de prototipo.html.
import { ComponenteDto, DisenoDetalle, Disputa, RelacionDto } from '../api/models';
import { Catalogo, camposDe, esContenedor } from '../core/catalogo.service';

export type Estado = 'existente' | 'nuevo' | 'modificado' | 'baja';
export type Forma = 'box' | 'tbl' | 'uml' | 'ep';

export interface Linea { texto: string; clase?: 'mono' | 'note' | 'ext' }
export interface FilaVista { id: string; metodo?: string; texto: string; estado: Estado; y: number }
export interface NodoVista {
  id: string; tipo: string; etiquetaTipo: string; forma: Forma; nombre: string; descripcion: string; clave: string; metodo?: string;
  estado: Estado; color: string; ancho: number; alto: number;
  /// Trazo SVG (viewBox 16×16) de los tipos de arquitectura; los demás llevan el punto de color.
  icono?: string;
  filas: FilaVista[]; lineas: Linea[]; contenedor: boolean; hijos: number;
  ajeno?: string; disputa?: string; pendientes: [number, number];
  /// Solo en forma UML: compartimentos bajo la cabecera «tipo» (atributos, métodos y lo demás).
  secciones?: Linea[][];
}
export interface FlechaVista {
  id: string; origen: string; destino: string; puertoOrigen?: string;
  estado: Estado; etiqueta: string; asincrona: boolean; relaciones: string[];
}

export const KINDS: Record<string, string | undefined> = {
  rest: 'REST (síncrona)', datos: 'Acceso a datos', publica: 'Publica mensaje', consume: 'Consume de cola', correo: 'Envía correo', usa: 'Dependencia (UML)', fk: 'Llave foránea',
};
/// Iconos de los tipos de arquitectura (catálogo `raiz`): presentación pura, por eso viven aquí y no en el catálogo.
export const ICONOS: Record<string, string | undefined> = {
  web: 'M2 3h12v10H2zM2 6h12M4 4.5h1M6 4.5h1',
  api: 'M6 3C4 3 5 8 3 8c2 0 1 5 3 5M10 3c2 0 1 5 3 5-2 0-1 5-3 5',
  gateway: 'M2 8h4M10 8h4M6 4h4v8H6zM12 6l2 2-2 2',
  broker: 'M2 4h12v3H2zM2 9h12v3H2zM4 5.5h1M4 10.5h1',
  job: 'M8 2a6 6 0 1 0 0 12A6 6 0 0 0 8 2zM8 5v3l2 2',
  mailing: 'M2 4h12v8H2zM2 4l6 5 6-5',
  cache: 'M3 4h10v3H3zM3 9h10v3H3zM5 5.5h1M5 10.5h1M10 5.5l1 1M10 10.5l1 1',
  db: 'M3 4c0-2.7 10-2.7 10 0v8c0 2.7-10 2.7-10 0zM3 4c0 2.7 10 2.7 10 0M3 8c0 2.7 10 2.7 10 0',
  externo: 'M8 2a6 6 0 1 0 0 12A6 6 0 0 0 8 2zM2 8h12M8 2c-3 3-3 9 0 12M8 2c3 3 3 9 0 12',
};
const ASYNC = new Set(['publica', 'consume', 'correo']);
export const DBO = new Set(['tabla', 'vista', 'procedure', 'function', 'package', 'dbjob', 'secuencia', 'trigger']);

// Medidas de la plantilla HTML (diagrama.component.ts usa las mismas alturas por línea).
export const MEDIDAS = { pad: 24, cab: 18, nombre: 22, linea: 18, fila: 20, filasPad: 6, entrar: 30, umlCab: 55, umlSec: 13, umlEntrar: 40 };
const ANCHO: Record<Forma, number> = { box: 250, tbl: 220, uml: 230, ep: 270 };

type Props = Record<string, unknown>;
const p = (c: { props: unknown }) => (c.props ?? {}) as Props;
const s = (v: unknown) => (v == null ? '' : String(v));
const lineas = (v: unknown) => s(v).split('\n').map(x => x.trim()).filter(Boolean);
export const estadoDe = (e: string): Estado => e.toLowerCase() as Estado;

const VERBO = /^(GET|POST|PUT|PATCH|DELETE)\s+/i;
/// Método y texto de un endpoint o una ruta. Manda el método de props; si el nombre ya empieza con un verbo
/// (así los guarda la carga por MCP, y las rutas no tienen campo de método), se toma de ahí y no se repite en el texto.
function conMetodo(tipo: string, nombre: string, props: Props): { metodo?: string; texto: string } {
  const v = VERBO.exec(nombre), texto = v ? nombre.slice(v[0].length) : nombre;
  if (tipo === 'endpoint') return { metodo: (s(props['method']) || v?.[1] || 'GET').toUpperCase(), texto };
  if (tipo === 'ruta') return { metodo: v?.[1].toUpperCase(), texto };
  return { texto: nombre };
}

export const nombreVisible = (c: ComponenteDto) => (c.tipo === 'endpoint' ? `${s(p(c)['method']) || 'GET'} ${c.nombre}` : c.nombre);

/// Índice por id del diseño, para no recorrer la lista en cada consulta.
export const indice = (d: DisenoDetalle) => new Map(d.componentes.map(c => [c.id, c]));

/// Ancestro de `id` que se ve en el nivel (hijo directo de `nivel`), o null si está fuera.
export function visAnc(id: string, nivel: string | null, por: Map<string, ComponenteDto>): string | null {
  let c = por.get(id);
  while (c) {
    if (c.parentId === nivel) return c.id;
    c = c.parentId ? por.get(c.parentId) : undefined;
  }
  return null;
}

export function esDescendiente(id: string, ancestro: string, por: Map<string, ComponenteDto>) {
  let c = por.get(id);
  while (c) { if (c.id === ancestro) return true; c = c.parentId ? por.get(c.parentId) : undefined; }
  return false;
}

const raizDe = (id: string, por: Map<string, ComponenteDto>) => {
  let c = por.get(id);
  while (c?.parentId) c = por.get(c.parentId);
  return c;
};

/// Ruta de nombres desde la arquitectura: ["polizas-api", "GET /polizas/{id}"].
export function rutaDe(id: string, por: Map<string, ComponenteDto>): string[] {
  const r: string[] = [];
  let c = por.get(id);
  while (c) { r.unshift(nombreVisible(c)); c = c.parentId ? por.get(c.parentId) : undefined; }
  return r;
}

export function relLabel(r: RelacionDto, por: Map<string, ComponenteDto>): string {
  const b = por.get(r.destinoId);
  if (!b) return 'sin destino';
  const rp = p(r);
  switch (r.tipo) {
    case 'rest': return b.tipo === 'endpoint' ? nombreVisible(b) : s(p(b)['protocolo']) || 'REST';
    case 'datos': return `${s(rp['op']) || '?'} ${b.nombre}` + (rp['acc'] ? ` · ${s(rp['acc'])}` : '');
    case 'publica': return 'publica' + (b.tipo === 'cola' ? ' ' + b.nombre : '');
    case 'consume': return 'consume';
    case 'correo': return 'envía' + (b.tipo === 'plantilla' ? ' ' + b.nombre : '');
    case 'usa': return s(rp['uml']) || 'usa';
    case 'fk': return 'FK ' + s(rp['col']);
    default: return r.tipo;
  }
}

export function groupLabel(rs: RelacionDto[], por: Map<string, ComponenteDto>): string {
  if (rs.length === 1) return relLabel(rs[0], por);
  if (rs.every(r => r.tipo === 'datos')) {
    const acc = [...new Set(rs.map(r => s(p(r)['acc'])).filter(Boolean))];
    return `${rs.length} ops` + (acc.length ? ` · ${acc.join(', ')}` : '');
  }
  if (rs.every(r => r.tipo === 'rest')) return new Set(rs.map(r => r.destinoId)).size === 1 ? relLabel(rs[0], por) : `${rs.length} llamadas`;
  return `${rs.length} relaciones`;
}

/// "nuevo" si alguna relación lo es; "baja" solo si todas lo son.
export function grpStatus(rs: RelacionDto[]): Estado {
  if (rs.some(r => r.estadoCambio === 'Nuevo')) return 'nuevo';
  if (rs.every(r => r.estadoCambio === 'Baja')) return 'baja';
  return 'existente';
}

export const textoDisputa = (d: Disputa) =>
  `También en edición en ${d.otroCodigo ?? d.otroNombre} · ${d.otroProyecto}${d.asignadoA ? ` (asignada a ${d.asignadoA})` : ''}`;

const porOrden = (a: ComponenteDto, b: ComponenteDto) => Number(a.orden) - Number(b.orden) || a.nombre.localeCompare(b.nombre);

export function traducir(diseno: DisenoDetalle, nivel: string | null, cat: Catalogo, disputas: Disputa[]): { nodos: NodoVista[]; flechas: FlechaVista[] } {
  const por = indice(diseno);
  const hijos = new Map<string, ComponenteDto[]>();
  for (const c of diseno.componentes) if (c.parentId) (hijos.get(c.parentId) ?? hijos.set(c.parentId, []).get(c.parentId)!).push(c);

  // Grupos de relaciones por par de ancestros visibles (prototipo: groups()).
  const grupos = new Map<string, { a: string; b: string; rels: RelacionDto[] }>();
  for (const r of diseno.relaciones) {
    if (!por.has(r.origenId) || !por.has(r.destinoId)) continue;
    const a = visAnc(r.origenId, nivel, por), b = visAnc(r.destinoId, nivel, por);
    if (!a || !b || a === b) continue;
    const k = `f_${a}_${b}`;
    (grupos.get(k) ?? grupos.set(k, { a, b, rels: [] }).get(k)!).rels.push(r);
  }

  const nodos = diseno.componentes.filter(c => c.parentId === nivel).sort(porOrden).map(c => nodo(c));
  const filasDe = new Map(nodos.map(n => [n.id, new Set(n.filas.map(f => f.id))]));

  const flechas: FlechaVista[] = [...grupos].map(([id, g]) => {
    const origenes = new Set(g.rels.map(r => r.origenId));
    const unico = origenes.size === 1 ? [...origenes][0] : undefined;
    return {
      id, origen: g.a, destino: g.b,
      puertoOrigen: unico && filasDe.get(g.a)?.has(unico) ? unico : undefined,
      estado: grpStatus(g.rels), etiqueta: groupLabel(g.rels, por),
      asincrona: g.rels.every(r => ASYNC.has(r.tipo)), relaciones: g.rels.map(r => r.id),
    };
  });
  return { nodos, flechas };

  function nodo(c: ComponenteDto): NodoVista {
    const t = cat.tipos[c.tipo];
    const props = p(c);
    const forma: Forma = (t?.forma as Forma) ?? 'box';
    const ks = (hijos.get(c.id) ?? []).sort(porOrden);
    const ls: Linea[] = [];
    let filas: FilaVista[] = [];

    if (c.tipo === 'db') {
      const conn = [props['host'] ?? props['servidor'], props['sid'] ?? props['basedatos'], props['esquema']].filter(Boolean).map(s).join(' / ');
      if (conn) ls.push({ texto: conn, clase: 'mono' });
    }
    if (forma === 'tbl') {
      const cols = lineas(props['columnas']);
      ls.push(...cols.slice(0, 8).map(x => ({ texto: x, clase: 'mono' as const })));
      if (cols.length > 8) ls.push({ texto: `y ${cols.length - 8} más`, clase: 'note' });
    }
    // Como el prototipo: un compartimento por campo que el tipo tenga, con aviso si está vacío.
    const secciones = forma !== 'uml' ? undefined : camposDe(cat, c.tipo, props).filter(f => f.clave === 'atributos' || f.clave === 'metodos').map((f): Linea[] => {
      const xs = lineas(props[f.clave]);
      return xs.length
        ? xs.map(x => ({ texto: (f.clave === 'metodos' ? '+ ' : '') + x, clase: 'mono' as const }))
        : [{ texto: 'sin ' + f.etiqueta.toLowerCase().replace(/ \(.*\)/, ''), clase: 'note' as const }];
    });
    if (ks.length) {
      if (c.tipo === 'api' || c.tipo === 'gateway') {
        filas = ks.filter(k => k.tipo === 'endpoint' || k.tipo === 'ruta').slice(0, 8)
          .map(k => ({ id: k.id, ...conMetodo(k.tipo, k.nombre, p(k)), estado: estadoDe(k.estadoCambio), y: 0 }));
        if (ks.length > filas.length) ls.push({ texto: `y ${ks.length - filas.length} elementos más`, clase: 'note' });
      } else {
        const cuenta = new Map<string, number>();
        for (const k of ks) cuenta.set(k.tipo, (cuenta.get(k.tipo) ?? 0) + 1);
        ls.push({ texto: [...cuenta].map(([ty, v]) => `${v} ${v === 1 ? (cat.tipos[ty]?.etiqueta ?? ty).toLowerCase() : cat.tipos[ty]?.plural ?? ty}`).join(' · ') });
      }
    }
    if (nivel !== null) ls.push(...externos(c.id));
    if (secciones && ls.length) secciones.push(ls.splice(0));

    const contenedor = esContenedor(cat, c.tipo);
    const descripcion = c.descripcion ?? '';
    const M = MEDIDAS;
    const antesDeFilas = M.pad / 2 + M.cab + M.nombre + (descripcion ? M.linea : 0);
    filas.forEach((f, i) => (f.y = antesDeFilas + M.filasPad + i * M.fila + M.fila / 2));
    const alto = secciones ? M.umlCab + secciones.reduce((a, x) => a + M.umlSec + x.length * M.linea, 0) + (contenedor ? M.umlEntrar : 0) : M.pad + M.cab + M.nombre + (descripcion ? M.linea : 0) + (filas.length ? M.filasPad + filas.length * M.fila : 0)
      + ls.length * M.linea + (contenedor ? M.entrar : 0);

    const obligatorios = camposDe(cat, c.tipo, props).filter(f => f.obligatorio).length + 1;
    const faltan = diseno.pendientes[c.id]?.length ?? 0;
    const disputa = disputas.find(d => d.componenteId === c.id);
    const { metodo, texto } = conMetodo(c.tipo, c.nombre, props);
    return {
      id: c.id, tipo: c.tipo, etiquetaTipo: t?.etiqueta ?? c.tipo, forma, nombre: texto, descripcion,
      clave: t?.campoClave ? s(props[t.campoClave]) : '', metodo,
      estado: estadoDe(c.estadoCambio), color: t?.color ?? '', ancho: ANCHO[forma], alto, icono: ICONOS[c.tipo],
      filas, lineas: ls, contenedor, hijos: ks.length,
      ajeno: c.proyectoDueno.id !== diseno.deploy.proyectoId ? c.proyectoDueno.nombre : undefined,
      disputa: disputa ? textoDisputa(disputa) : undefined,
      pendientes: [obligatorios - faltan, obligatorios], secciones,
    };
  }

  /// Relaciones que salen o llegan desde fuera del nivel visto (prototipo: ext()).
  function externos(id: string): Linea[] {
    const sale = new Map<string, number>(), llega = new Map<string, number>();
    for (const r of diseno.relaciones) {
      if (!por.has(r.origenId) || !por.has(r.destinoId)) continue;
      if (esDescendiente(r.origenId, id, por) && !visAnc(r.destinoId, nivel, por)) { const t = raizDe(r.destinoId, por)!.nombre; sale.set(t, (sale.get(t) ?? 0) + 1); }
      if (esDescendiente(r.destinoId, id, por) && !visAnc(r.origenId, nivel, por)) { const t = raizDe(r.origenId, por)!.nombre; llega.set(t, (llega.get(t) ?? 0) + 1); }
    }
    const f = (m: Map<string, number>) => [...m].map(([k, v]) => `${k} (${v})`).join(' · ');
    return [...(sale.size ? [{ texto: '→ ' + f(sale), clase: 'ext' as const }] : []), ...(llega.size ? [{ texto: '← ' + f(llega), clase: 'ext' as const }] : [])];
  }
}

/// Lista de Pendientes del diseño (desde `diseno.pendientes`, que calcula la API): texto y componente al que lleva.
export function listaPendientes(diseno: DisenoDetalle, cat: Catalogo): { texto: string; id: string }[] {
  const por = indice(diseno);
  const out: { texto: string; id: string }[] = [];
  for (const [id, claves] of Object.entries(diseno.pendientes ?? {})) {
    const c = por.get(id);
    if (!c) continue;
    const campos = camposDe(cat, c.tipo, p(c));
    for (const k of claves) {
      if (k === 'nombre') { out.push({ texto: `${cat.tipos[c.tipo]?.etiqueta ?? c.tipo} sin nombre`, id }); continue; }
      const et = (campos.find(f => f.clave === k)?.etiqueta ?? k).toLowerCase().replace(/ \(.*\)/, '');
      out.push({ texto: `${nombreVisible(c)}: falta ${et}`, id });
    }
  }
  return out;
}
