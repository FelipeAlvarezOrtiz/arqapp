import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiDeploysIdDisputasGet } from '../api/fn/api/api-deploys-id-disputas-get';
import { apiDeploysIdGet } from '../api/fn/api/api-deploys-id-get';
import { apiDeploysIdVistasPut } from '../api/fn/api/api-deploys-id-vistas-put';
import { ComponenteDto, DisenoDetalle, Disputa, JsonObject } from '../api/models';
import { CatalogoService, esContenedor } from '../core/catalogo.service';
import { estaAbierto, etiquetaEstado } from '../core/estados';
import { puedeEditar } from '../core/permisos';
import { SesionService, mensajeError } from '../core/sesion.service';
import { Posiciones } from './layout';
import { indice, listaPendientes, traducir } from './traductor';

/// `vista.layout`: {nodos:{<componente_id>:{x,y}}, …} (spec §5.2). Se conservan las demás claves.
export type Layout = { nodos?: Posiciones; [k: string]: unknown };
export type Seleccion = { tipo: 'nodo'; id: string } | { tipo: 'flecha'; id: string };

/// Estado del editor: el modelo es el del servidor (GET /api/deploys/{id}); cada mutación llama a la API y recarga.
/// Se provee en EditorComponent, así cada apertura parte limpia.
@Injectable()
export class DisenoStore {
  private readonly api = inject(Api);
  private readonly sesion = inject(SesionService);
  private readonly catalogoSrv = inject(CatalogoService);
  readonly catalogo = this.catalogoSrv.catalogo;

  readonly diseno = signal<DisenoDetalle | null>(null);
  readonly nivel = signal<string | null>(null);
  readonly seleccion = signal<Seleccion | null>(null);
  readonly disputas = signal<Disputa[]>([]);
  /// Error al cargar (la pantalla no se puede mostrar).
  readonly error = signal('');
  /// Aviso pasajero (toast): conflicto de versión, deshacer rechazado, etc.
  readonly aviso = signal('');
  /// Layout guardado por nivel (clave: id del contenedor o 'raiz'), en el formato de `vista.layout`.
  readonly layouts = signal<Record<string, Layout>>({});

  readonly por = computed(() => { const d = this.diseno(); return d ? indice(d) : new Map<string, ComponenteDto>(); });
  readonly hijosDelNivel = computed(() => this.diseno()?.componentes.filter(c => c.parentId === this.nivel()) ?? []);
  /// Contenedores desde la arquitectura hasta el nivel visto (migas).
  readonly ruta = computed(() => {
    const por = this.por(), r: ComponenteDto[] = [];
    let c = this.nivel() ? por.get(this.nivel()!) : undefined;
    while (c) { r.unshift(c); c = c.parentId ? por.get(c.parentId) : undefined; }
    return r;
  });
  readonly pendientes = computed(() => { const d = this.diseno(), cat = this.catalogo(); return d && cat ? listaPendientes(d, cat) : []; });
  readonly vista = computed(() => {
    const d = this.diseno(), cat = this.catalogo();
    return d && cat ? traducir(d, this.nivel(), cat, this.disputas()) : { nodos: [], flechas: [] };
  });
  readonly posicionesGuardadas = computed<Posiciones>(() => this.layouts()[clave(this.nivel())]?.nodos ?? {});

  readonly rol = computed(() => this.sesion.usuario()?.rol ?? '');
  readonly editable = computed(() => puedeEditar(this.rol()) && estaAbierto(this.diseno()?.deploy.estado));
  /// Por qué no se puede editar (barra de solo lectura), o '' si se puede.
  readonly motivoSoloLectura = computed(() => {
    const d = this.diseno();
    if (!d) return '';
    if (!puedeEditar(this.rol())) return `Tu rol es ${this.rol()}: puedes navegar y revisar todos los niveles, pero no editar.`;
    const e = d.deploy.estado;
    if (e === 'Desplegado') return 'Este diseño ya está desplegado y se muestra en solo lectura. Para proponer cambios, crea un diseño nuevo desde el inicio.';
    if (!estaAbierto(e)) return `Diseño ${etiquetaEstado(e).toLowerCase()}: reábrelo para editar.`;
    return '';
  });

  async cargar(id: string) {
    this.error.set('');
    try {
      const [d] = await Promise.all([this.api.invoke(apiDeploysIdGet, { id }), this.catalogoSrv.cargar()]);
      this.aplicar(d);
      void this.cargarDisputas();
    } catch (e) {
      this.error.set(mensajeError(e));
    }
  }

  async recargar() {
    const d = this.diseno();
    if (!d) return;
    try { this.aplicar(await this.api.invoke(apiDeploysIdGet, { id: d.deploy.id })); }
    catch (e) { this.avisar(mensajeError(e)); }
  }

  async cargarDisputas() {
    const d = this.diseno();
    if (!d) return;
    try { this.disputas.set(await this.api.invoke(apiDeploysIdDisputasGet, { id: d.deploy.id })); } catch { /* el brillo no bloquea nada */ }
  }

  private aplicar(d: DisenoDetalle) {
    this.diseno.set(d);
    this.layouts.set(Object.fromEntries(d.vistas.map(v => [clave(v.componenteId), v.layout as Layout])));
    const por = indice(d);
    if (this.nivel() && !por.has(this.nivel()!)) this.nivel.set(null);
    const s = this.seleccion();
    if (s?.tipo === 'nodo' && !por.has(s.id)) this.seleccion.set(null);
  }

  /// Entra a un contenedor; en una hoja no cambia de nivel.
  entrar(id: string) {
    const c = this.por().get(id), cat = this.catalogo();
    if (!c || !cat || !esContenedor(cat, c.tipo)) return;
    this.nivel.set(id);
    this.seleccion.set(null);
  }

  /// Sube un nivel y deja seleccionado el contenedor del que se salió. En la arquitectura no hace nada.
  subir() {
    const actual = this.nivel();
    if (!actual) return;
    this.nivel.set(this.por().get(actual)?.parentId ?? null);
    this.seleccion.set({ tipo: 'nodo', id: actual });
  }

  /// Navega al nivel de un componente y lo selecciona (Pendientes, "Ir al origen").
  ir(id: string) {
    const c = this.por().get(id);
    if (!c) return;
    this.nivel.set(c.parentId);
    this.seleccion.set({ tipo: 'nodo', id });
  }

  irANivel(id: string | null) { this.nivel.set(id); this.seleccion.set(null); }

  /// Guarda posiciones del nivel en `vista.layout.nodos` (mezcla con lo ya guardado). Sin permiso, no hace nada.
  async guardarPosiciones(nivel: string | null, pos: Posiciones) {
    const d = this.diseno();
    if (!d || !this.editable()) return;
    const k = clave(nivel);
    const previo = this.layouts()[k] ?? {};
    const layout: Layout = { ...previo, nodos: { ...(previo.nodos ?? {}), ...pos } };
    this.layouts.update(l => ({ ...l, [k]: layout }));
    try { await this.api.invoke(apiDeploysIdVistasPut, { id: d.deploy.id, body: { componenteId: nivel, layout: layout as JsonObject } }); }
    catch (e) { this.avisar(mensajeError(e)); }
  }

  avisar(texto: string) {
    this.aviso.set(texto);
    clearTimeout(this.avisoT);
    this.avisoT = setTimeout(() => this.aviso.set(''), 4000);
  }
  private avisoT?: ReturnType<typeof setTimeout>;
}

export const clave = (nivel: string | null | undefined) => nivel ?? 'raiz';
