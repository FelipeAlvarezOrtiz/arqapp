import { posiciones } from './layout';
import { FlechaVista, NodoVista } from './traductor';

const nodo = (id: string, alto = 100): NodoVista => ({
  id, tipo: 'api', etiquetaTipo: 'API', forma: 'box', nombre: id, descripcion: '', clave: '', estado: 'existente', color: '',
  ancho: 250, alto, filas: [], lineas: [], contenedor: false, hijos: 0, pendientes: [1, 1],
});
const flecha = (origen: string, destino: string): FlechaVista =>
  ({ id: `f_${origen}_${destino}`, origen, destino, estado: 'existente', etiqueta: '', asincrona: false, relaciones: [] });

describe('layout', () => {
  it('no mueve los nodos con posición guardada', () => {
    const r = posiciones([nodo('a')], [], { a: { x: 7, y: 9 } });
    expect(r).toEqual({ posiciones: { a: { x: 7, y: 9 } }, nuevas: [] });
  });

  it('ordena los nuevos por capas siguiendo las flechas', () => {
    const r = posiciones([nodo('c'), nodo('b'), nodo('a')], [flecha('a', 'b'), flecha('b', 'c')], {});
    expect(r.nuevas).toEqual(['c', 'b', 'a']);
    expect(r.posiciones['a'].y).toBeLessThan(r.posiciones['b'].y);
    expect(r.posiciones['b'].y).toBeLessThan(r.posiciones['c'].y);
  });

  it('pone los nuevos debajo de lo ya ubicado, sin superponer', () => {
    const r = posiciones([nodo('viejo', 300), nodo('nuevo')], [], { viejo: { x: 60, y: 60 } });
    expect(r.posiciones['nuevo'].y).toBeGreaterThanOrEqual(60 + 300);
  });

  it('un ciclo no se cuelga y una posición inválida se recalcula', () => {
    const r = posiciones([nodo('a'), nodo('b')], [flecha('a', 'b'), flecha('b', 'a')], { a: { x: NaN, y: 0 } });
    expect(r.nuevas.sort()).toEqual(['a', 'b']);
  });
});
