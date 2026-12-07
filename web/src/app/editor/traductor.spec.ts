import { ComponenteDto, DisenoDetalle, EstadoCambio, RelacionDto } from '../api/models';
import { Catalogo, TipoCatalogo } from '../core/catalogo.service';
import { groupLabel, grpStatus, indice, listaPendientes, rutaDe, traducir, visAnc } from './traductor';

const tipo = (etiqueta: string, extra: Partial<TipoCatalogo> = {}): TipoCatalogo =>
  ({ etiqueta, plural: etiqueta.toLowerCase() + 's', color: '#000', campoClave: null, forma: null, campos: [], hijos: [], ...extra });

const cat: Catalogo = {
  raiz: ['api', 'db'],
  tipos: {
    api: tipo('API', { hijos: ['endpoint', 'dto'], campos: [{ clave: 'repo', etiqueta: 'Repositorio', control: 'texto', opciones: [], obligatorio: true }] }),
    endpoint: tipo('Endpoint', { forma: 'ep' }),
    dto: tipo('DTO', { forma: 'uml', campos: [{ clave: 'atributos', etiqueta: 'Atributos', control: 'area', opciones: [], obligatorio: false }] }),
    db: tipo('Base de datos', { hijos: ['tabla'] }),
    tabla: tipo('Tabla', { forma: 'tbl', plural: 'tablas' }),
  },
  camposPorMotor: {},
};

const PROY = { id: 'p1', nombre: 'Emisión' };
let orden = 0;
const comp = (id: string, tipo: string, nombre: string, parentId: string | null = null, props: Record<string, unknown> = {}, estadoCambio: EstadoCambio = 'Existente', proyectoDueno = PROY): ComponenteDto =>
  ({ id, tipo, nombre, parentId, props, estadoCambio, proyectoDueno, orden: orden++, asignadoA: null, baseId: null, descripcion: null, piezaId: 'pz-' + id, version: 1 });
const rel = (id: string, tipo: string, origenId: string, destinoId: string, estadoCambio: EstadoCambio = 'Existente', props: Record<string, unknown> = {}): RelacionDto =>
  ({ id, tipo, origenId, destinoId, estadoCambio, props, orden: null, version: 1 });

const diseno = (componentes: ComponenteDto[], relaciones: RelacionDto[] = [], pendientes: Record<string, string[]> = {}): DisenoDetalle => ({
  componentes, relaciones, pendientes, vistas: [], desactualizado: false, asIsPorConfirmar: false, permisos: { editar: true, dirigir: true },
  deploy: { id: 'd1', proyectoId: 'p1', codigo: 'DEPLOY-1', nombre: 'D', estado: 'Borrador', fecha: '2026-12-04', desplegadoEn: null, objetivo: null, version: 1 },
});

// Arquitectura: web → polizas-api (dos endpoints) → emision-db (dos tablas).
const base = () => diseno(
  [
    comp('web', 'api', 'aurora-web'),
    comp('api', 'api', 'polizas-api', null, { repo: 'org/polizas' }),
    comp('post', 'endpoint', '/polizas', 'api', { method: 'POST' }, 'Nuevo'),
    comp('get', 'endpoint', '/polizas/{id}', 'api', {}, 'Baja'),
    comp('db', 'db', 'emision-db'),
    comp('t1', 'tabla', 'POLIZA', 'db', { columnas: 'ID NUMBER PK\nRUT VARCHAR2(12)' }),
    comp('t2', 'tabla', 'ENDOSO', 'db'),
  ],
  [
    rel('r1', 'rest', 'web', 'post', 'Nuevo'),
    rel('r2', 'datos', 'post', 't1', 'Existente', { op: 'INSERT', acc: 'EF Core' }),
    rel('r3', 'datos', 'get', 't2', 'Baja', { op: 'SELECT' }),
  ],
);

describe('traductor', () => {
  it('visAnc sube hasta el hijo directo del nivel visto, o null si está fuera', () => {
    const por = indice(base());
    expect(visAnc('t1', null, por)).toBe('db');
    expect(visAnc('t1', 'db', por)).toBe('t1');
    expect(visAnc('post', 'db', por)).toBeNull();
    expect(rutaDe('post', por)).toEqual(['polizas-api', 'POST /polizas']);
  });

  it('en la arquitectura agrega las relaciones finas en una flecha por par de contenedores', () => {
    const { nodos, flechas } = traducir(base(), null, cat, []);
    expect(nodos.map(n => n.id)).toEqual(['web', 'api', 'db']);

    const apiDb = flechas.find(f => f.origen === 'api' && f.destino === 'db')!;
    expect(apiDb.relaciones).toEqual(['r2', 'r3']);
    expect(apiDb.etiqueta).toBe('2 ops · EF Core');
    expect(apiDb.estado).toBe('existente');
    expect(apiDb.puertoOrigen).toBeUndefined(); // salen de dos endpoints distintos

    const webApi = flechas.find(f => f.origen === 'web')!;
    expect(webApi).toMatchObject({ destino: 'api', estado: 'nuevo', etiqueta: 'POST /polizas', asincrona: false });
  });

  it('una flecha que sale de un solo endpoint se ancla en su fila', () => {
    const d = base();
    d.relaciones = d.relaciones.filter(r => r.id !== 'r3');
    const apiDb = traducir(d, null, cat, []).flechas.find(f => f.origen === 'api')!;
    expect(apiDb.puertoOrigen).toBe('post');
  });

  it('la API lista sus endpoints como filas con método y estado', () => {
    const api = traducir(base(), null, cat, []).nodos.find(n => n.id === 'api')!;
    expect(api.filas.map(f => [f.metodo, f.texto, f.estado])).toEqual([['POST', '/polizas', 'nuevo'], ['GET', '/polizas/{id}', 'baja']]);
    expect(api.contenedor).toBe(true);
    const db = traducir(base(), null, cat, []).nodos.find(n => n.id === 'db')!;
    expect(db.lineas[0].texto).toBe('2 tablas');
  });

  it('dentro de un contenedor muestra las columnas y las relaciones que llegan desde fuera', () => {
    const { nodos, flechas } = traducir(base(), 'db', cat, []);
    const poliza = nodos.find(n => n.id === 't1')!;
    expect(poliza.forma).toBe('tbl');
    expect(poliza.lineas).toContainEqual({ texto: 'ID NUMBER PK', clase: 'mono' });
    expect(poliza.lineas).toContainEqual({ texto: '← polizas-api (1)', clase: 'ext' });
    expect(flechas).toEqual([]);
  });

  it('marca la pieza ajena y la disputa', () => {
    const d = base();
    d.componentes.push(comp('ext', 'api', 'siniestros-api', null, {}, 'Existente', { id: 'p2', nombre: 'Siniestros' }));
    const disputa = { componenteId: 'api', piezaId: 'pz-api', otroCodigo: 'DEPLOY-9', otroNombre: 'X', otroProyecto: 'Siniestros', otroDeployId: 'd9', asignadoA: 'Beto' };
    const nodos = traducir(d, null, cat, [disputa]).nodos;
    expect(nodos.find(n => n.id === 'ext')!.ajeno).toBe('Siniestros');
    expect(nodos.find(n => n.id === 'api')!.disputa).toBe('También en edición en DEPLOY-9 · Siniestros (asignada a Beto)');
  });

  it('el DTO es caja UML con un compartimento de atributos, o un aviso si está vacío', () => {
    const d = diseno([comp('api', 'api', 'a'), comp('dto', 'dto', 'PolizaDto', 'api', { atributos: 'id long\nrut string' }), comp('vacio', 'dto', 'Vacio', 'api')]);
    const [dto, vacio] = traducir(d, 'api', cat, []).nodos;
    expect(dto.secciones).toEqual([[{ texto: 'id long', clase: 'mono' }, { texto: 'rut string', clase: 'mono' }]]);
    expect(vacio.secciones).toEqual([[{ texto: 'sin atributos', clase: 'note' }]]);
  });

  it('grpStatus: nuevo si alguna es nueva; baja solo si todas lo son', () => {
    expect(grpStatus([rel('a', 'rest', 'x', 'y', 'Baja'), rel('b', 'rest', 'x', 'y', 'Nuevo')])).toBe('nuevo');
    expect(grpStatus([rel('a', 'rest', 'x', 'y', 'Baja'), rel('b', 'rest', 'x', 'y', 'Existente')])).toBe('existente');
    expect(grpStatus([rel('a', 'rest', 'x', 'y', 'Baja')])).toBe('baja');
  });

  it('groupLabel cuenta llamadas REST a destinos distintos', () => {
    const por = indice(base());
    expect(groupLabel([rel('a', 'rest', 'web', 'post'), rel('b', 'rest', 'web', 'get')], por)).toBe('2 llamadas');
    expect(groupLabel([rel('a', 'rest', 'web', 'post'), rel('b', 'publica', 'web', 'get')], por)).toBe('2 relaciones');
  });

  it('listaPendientes traduce las claves faltantes a texto', () => {
    const d = base();
    d.pendientes = { api: ['repo'], post: ['nombre'] };
    expect(listaPendientes(d, cat)).toEqual([
      { texto: 'polizas-api: falta repositorio', id: 'api' },
      { texto: 'Endpoint sin nombre', id: 'post' },
    ]);
  });
});
