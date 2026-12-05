import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiDeploysIdDisputasGet } from '../api/fn/api/api-deploys-id-disputas-get';
import { apiDeploysIdGet } from '../api/fn/api/api-deploys-id-get';
import { apiDeploysIdVistasPut } from '../api/fn/api/api-deploys-id-vistas-put';
import { apiDeploysIdComponentesPost } from '../api/fn/api/api-deploys-id-componentes-post';
import { apiDeploysIdDuplicadosGet } from '../api/fn/api/api-deploys-id-duplicados-get';
import { apiDeploysIdDesdeCatalogoPost } from '../api/fn/api/api-deploys-id-desde-catalogo-post';
import { apiComponentesIdPatch } from '../api/fn/api/api-componentes-id-patch';
import { apiComponentesIdDelete } from '../api/fn/api/api-componentes-id-delete';
import { apiDeploysIdRelacionesPost } from '../api/fn/api/api-deploys-id-relaciones-post';
import { apiRelacionesIdPatch } from '../api/fn/api/api-relaciones-id-patch';
import { apiRelacionesIdDelete } from '../api/fn/api/api-relaciones-id-delete';
import { apiDeploysIdDeshacerPost } from '../api/fn/api/api-deploys-id-deshacer-post';
import { apiDeploysIdRehacerPost } from '../api/fn/api/api-deploys-id-rehacer-post';
import { apiUsuariosPersonasGet } from '../api/fn/api/api-usuarios-personas-get';
import { apiDeploysIdEstadoPost } from '../api/fn/api/api-deploys-id-estado-post';
import { apiDeploysIdPaqueteGet } from '../api/fn/api/api-deploys-id-paquete-get';
import {
  BloqueoAprobacion, ComponenteDto, CrearComponenteCommand, DisenoDetalle, EstadoDeploy, Disputa, EditarComponenteCommand, EditarRelacionCommand, JsonObject,
  PiezaCatalogo, RelacionDto, ResultadoDeshacer,
} from '../api/models';
import { CatalogoService, esContenedor } from '../core/catalogo.service';
import { estaAbierto, etiquetaEstado } from '../core/estados';
import { puedeEditar } from '../core/permisos';
import { SesionService, mensajeError } from '../core/sesion.service';
import { Posiciones, Punto } from './layout';
import { DBO, esDescendiente, indice, listaPendientes, nombreVisible, traducir } from './traductor';

/// `vista.layout`: {nodos:{<componente_id>:{x,y}}, …} (spec §5.2). Se conservan las demás claves.
export type Layout = { nodos?: Posiciones; [k: string]: unknown };
export interface Creacion { cmd: CrearComponenteCommand; pos?: Punto }
export interface Persona { id: string; nombre: string }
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
    try {
      const nuevas = await this.api.invoke(apiDeploysIdDisputasGet, { id: d.deploy.id });
      // Solo si cambió: asignar reconstruye el diagrama.
      if (JSON.stringify(nuevas) !== JSON.stringify(this.disputas())) this.disputas.set(nuevas);
    } catch { /* el brillo no bloquea nada */ }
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

  // ---------- edición (Task 6): cada mutación llama a la API y recarga el diseño ----------

  /// Coincidencias del catálogo al crear: el editor muestra el diálogo y no se crea hasta elegir.
  readonly duplicados = signal<{ candidatas: PiezaCatalogo[]; creacion: Creacion } | null>(null);
  /// Borrado que pide confirmación (subárbol con más de un elemento).
  readonly porBorrar = signal<{ id: string; nombre: string; cuantos: number; heredado: boolean } | null>(null);
  /// Personas para "Asignado a" (GET /api/usuarios/personas: cualquier sesión, solo id y nombre).
  readonly personas = signal<Persona[]>([]);

  async cargarPersonas() {
    const yo = this.sesion.usuario();
    try { this.personas.set(await this.api.invoke(apiUsuariosPersonasGet)); }
    catch { this.personas.set(yo ? [{ id: yo.id, nombre: yo.nombre }] : []); }
  }

  /// Llama a la API; pase lo que pase, recarga. Un error se muestra con el texto de la API.
  private async mutar<T>(fn: (deployId: string) => Promise<T>): Promise<T | undefined> {
    const d = this.diseno();
    if (!d) return undefined;
    try {
      const r = await fn(d.deploy.id);
      await this.recargar();
      return r;
    } catch (e) {
      let m = mensajeError(e);
      if ((e as { status?: number }).status === 409 && m.startsWith('Otra persona')) m = 'Otra persona modificó esto; se recargó.';
      await this.recargar();
      this.avisar(m);
      return undefined;
    }
  }

  /// Descarga el zip para la IA (solo desde Aprobado): el cliente lo pide como blob y un <a download> temporal lo guarda.
  async descargarPaquete() {
    const d = this.diseno();
    if (!d) return;
    try {
      const zip = new Blob([await this.api.invoke(apiDeploysIdPaqueteGet, { id: d.deploy.id })], { type: 'application/zip' });
      const a = document.createElement('a');
      a.href = URL.createObjectURL(zip);
      a.download = `${d.deploy.codigo ?? `diseno-${d.deploy.id}`}.zip`;
      a.click();
      setTimeout(() => URL.revokeObjectURL(a.href), 60_000); // margen para que la descarga empiece antes de liberar el blob
    } catch (e) { this.avisar(mensajeError(e)); }
  }

  /// Transición de ciclo de vida. Devuelve el 422 de aprobación (pendientes) para que la barra lo muestre; otros errores van al toast.
  async cambiarEstado(estado: EstadoDeploy): Promise<BloqueoAprobacion | null> {
    const d = this.diseno();
    if (!d) return null;
    try {
      await this.api.invoke(apiDeploysIdEstadoPost, { id: d.deploy.id, body: { estado } });
      await this.recargar();
      void this.cargarDisputas();
      return null;
    } catch (e) {
      const err = e as { status?: number; error?: { detalle?: BloqueoAprobacion } };
      await this.recargar();
      if (err.status === 422 && err.error?.detalle) return err.error.detalle;
      this.avisar(mensajeError(e));
      return null;
    }
  }

  /// Crear: antes se consultan duplicados en el catálogo; si hay, se abre el diálogo.
  async crear(cmd: CrearComponenteCommand, pos?: Punto) {
    const d = this.diseno();
    if (!d) return;
    try {
      const candidatas = await this.api.invoke(apiDeploysIdDuplicadosGet, {
        id: d.deploy.id, tipo: cmd.tipo, nombre: cmd.nombre, parentId: cmd.parentId ?? undefined,
        method: cmd.tipo === 'endpoint' ? String((cmd.props as Record<string, unknown> | null)?.['method'] ?? 'GET') : undefined,
      });
      if (candidatas.length) { this.duplicados.set({ candidatas, creacion: { cmd, pos } }); return; }
    } catch { /* si la consulta falla, se crea igual: la API valida */ }
    await this.crearIgual({ cmd, pos });
  }

  async crearIgual({ cmd, pos }: Creacion) {
    this.duplicados.set(null);
    const r = await this.mutar(async id => {
      const c = await this.api.invoke(apiDeploysIdComponentesPost, { id, body: cmd });
      if (pos) await this.guardarPosiciones(cmd.parentId, { [c.id]: pos });
      return c;
    });
    if (r) this.seleccion.set({ tipo: 'nodo', id: r.id });
  }

  async usarExistente(piezaId: string) {
    this.duplicados.set(null);
    const r = await this.mutar(id => this.api.invoke(apiDeploysIdDesdeCatalogoPost, { id, body: { piezaId } }));
    if (r) this.ir(r.componenteId);
  }

  /// PATCH con la versión que se tiene; null = sin cambio.
  editar(c: ComponenteDto, cambios: Partial<EditarComponenteCommand>) {
    const body: EditarComponenteCommand = { version: c.version, nombre: null, descripcion: null, props: null, asignadoA: null, estadoCambio: null, ...cambios };
    return this.mutar(() => this.api.invoke(apiComponentesIdPatch, { id: c.id, body }));
  }

  editarRelacion(r: RelacionDto, cambios: Partial<EditarRelacionCommand>) {
    const body: EditarRelacionCommand = { version: r.version, orden: null, props: null, estadoCambio: null, ...cambios };
    return this.mutar(() => this.api.invoke(apiRelacionesIdPatch, { id: r.id, body }));
  }

  /// El tipo lo infiere la API. Si es acceso a datos, parte con SELECT y el acceso por defecto de la API dueña.
  async conectar(origenId: string, destinoId: string, orden?: number) {
    if (!this.editable()) return;
    const por = this.por(), destino = por.get(destinoId);
    let props: JsonObject | null = null;
    if (destino && (DBO.has(destino.tipo) || destino.tipo === 'db')) {
      let raiz = por.get(origenId);
      while (raiz?.parentId) raiz = por.get(raiz.parentId);
      const exec = destino.tipo === 'function' || destino.tipo === 'procedure';
      props = { op: exec ? 'EXEC' : 'SELECT', acc: String((raiz?.props as Record<string, unknown>)?.['acceso'] ?? 'EF Core') } as JsonObject;
    }
    await this.mutar(id => this.api.invoke(apiDeploysIdRelacionesPost, { id, body: { origenId, destinoId, tipo: null, orden: orden ?? null, props } }));
  }

  borrarRelacion(id: string) { return this.mutar(() => this.api.invoke(apiRelacionesIdDelete, { id })); }

  /// Supr / botón Eliminar: pide confirmación si el subárbol tiene más de un elemento.
  pedirBorrar(id: string) {
    const d = this.diseno(), c = this.por().get(id);
    if (!d || !c || !this.editable()) return;
    const cuantos = d.componentes.filter(x => esDescendiente(x.id, id, this.por())).length;
    if (cuantos > 1) this.porBorrar.set({ id, nombre: nombreVisible(c), cuantos, heredado: !!c.baseId });
    else void this.borrar(id);
  }

  async borrar(id: string) {
    this.porBorrar.set(null);
    const heredado = !!this.por().get(id)?.baseId;
    await this.mutar(() => this.api.invoke(apiComponentesIdDelete, { id }));
    if (this.seleccion()?.id === id && !this.por().has(id)) this.seleccion.set(null);
    if (heredado) this.avisar('Quedó dado de baja en este diseño (se muestra en rojo tachado).');
  }

  deshacer() { return this.deshacerORehacer(apiDeploysIdDeshacerPost, 'Deshecho', 'No hay cambios tuyos para deshacer.'); }
  rehacer() { return this.deshacerORehacer(apiDeploysIdRehacerPost, 'Rehecho', 'No hay cambios para rehacer.'); }

  private async deshacerORehacer(fn: typeof apiDeploysIdDeshacerPost, hecho: string, nada: string) {
    if (!this.editable()) return;
    const r: ResultadoDeshacer | undefined = await this.mutar(id => this.api.invoke(fn, { id }));
    if (!r) return; // Rechazado llega como 409 y mutar ya mostró la descripción de la API
    this.avisar(r.descripcion || (r.estado === 'Hecho' ? hecho + '.' : nada));
  }

  avisar(texto: string) {
    this.aviso.set(texto);
    clearTimeout(this.avisoT);
    this.avisoT = setTimeout(() => this.aviso.set(''), 4000);
  }
  private avisoT?: ReturnType<typeof setTimeout>;
}

export const clave = (nivel: string | null | undefined) => nivel ?? 'raiz';
