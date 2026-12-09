import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiDeploysIdDisputasGet } from '../api/fn/api/api-deploys-id-disputas-get';
import { apiDeploysIdGet } from '../api/fn/api/api-deploys-id-get';
import { apiDeploysIdPatch } from '../api/fn/api/api-deploys-id-patch';
import { apiDeploysIdVistasPatch } from '../api/fn/api/api-deploys-id-vistas-patch';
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
import { apiDeploysIdValidacionGet } from '../api/fn/api/api-deploys-id-validacion-get';
import { cargarValidador } from '../plsql/validador';
import {
  BloqueoAprobacion, ComponenteDto, Hallazgo, CrearComponenteCommand, DisenoDetalle, EstadoDeploy, Disputa, EditarComponenteCommand, EditarRelacionCommand, JsonObject,
  PiezaCatalogo, RelacionDto, ResultadoDeshacer,
} from '../api/models';
import { CatalogoService, esContenedor } from '../core/catalogo.service';
import { estaAbierto, etiquetaEstado } from '../core/estados';
import { SesionService, mensajeError, problema } from '../core/sesion.service';
import { Etiquetas, Lado, ModoOrden, Posiciones, Puertos, Punto, Tramos, coincideLayout, inversoLayout, mezclarLayout, unirCambios } from './layout';
import { DBO, esDescendiente, indice, listaPendientes, nombreVisible, traducir } from './traductor';
import { PresenciaService } from './presencia.service';

const SIN_PUERTOS: Puertos = {};
/// `vista.layout`: {nodos:{<componente_id>:{x,y}}, …} (spec §5.2). Se conservan las demás claves.
export type Layout = { nodos?: Posiciones; puertos?: Puertos; tramos?: Tramos; etiquetas?: Etiquetas; orden?: ModoOrden; [k: string]: unknown };
export interface Creacion { cmd: CrearComponenteCommand; pos?: Punto }
export interface Persona { id: string; nombre: string }
export type Seleccion = { tipo: 'nodo'; id: string } | { tipo: 'flecha'; id: string };
/// Paso de la pila local de deshacer: un cambio de layout (se revierte aquí) o la marca de un cambio del modelo (lo deshace el servidor).
type Paso = { tipo: 'layout'; nivel: string | null; antes: Record<string, unknown>; despues: Record<string, unknown>; t?: number } | { tipo: 'modelo' };

/// Estado del editor: el modelo es el del servidor (GET /api/deploys/{id}); cada mutación llama a la API y recarga.
/// Se provee en EditorComponent, así cada apertura parte limpia.
@Injectable()
export class DisenoStore {
  private readonly api = inject(Api);
  private readonly sesion = inject(SesionService);
  private readonly catalogoSrv = inject(CatalogoService);
  readonly presencia = inject(PresenciaService);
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
  /// Ocultar lo dado de baja (componentes y relaciones) en el lienzo. Solo cambia lo que se ve.
  readonly ocultarBaja = signal(false);

  readonly por = computed(() => { const d = this.diseno(); return d ? indice(d) : new Map<string, ComponenteDto>(); });
  /// Tipo del contenedor que se está viendo (null en la arquitectura).
  readonly tipoNivel = computed(() => (this.nivel() ? this.por().get(this.nivel()!)?.tipo : null) ?? null);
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
    if (!d || !cat) return { nodos: [], flechas: [] };
    const visible = this.ocultarBaja()
      ? { ...d, componentes: d.componentes.filter(c => c.estadoCambio !== 'Baja'), relaciones: d.relaciones.filter(r => r.estadoCambio !== 'Baja') }
      : d;
    return traducir(visible, this.nivel(), cat, this.disputas());
  });
  readonly posicionesGuardadas = computed<Posiciones>(() => this.layouts()[clave(this.nivel())]?.nodos ?? {});
  // Vacío fijo: el diagrama se redibuja cuando cambian los puertos, y un `{}` nuevo en cada guardado lo redibujaba sin motivo.
  readonly puertosGuardados = computed<Puertos>(() => this.layouts()[clave(this.nivel())]?.puertos ?? SIN_PUERTOS);
  readonly tramosGuardados = computed<Tramos>(() => this.layouts()[clave(this.nivel())]?.tramos ?? {});
  readonly etiquetasGuardadas = computed<Etiquetas>(() => this.layouts()[clave(this.nivel())]?.etiquetas ?? {});

  readonly rol = computed(() => this.sesion.usuario()?.rol ?? '');
  /// Lo calcula la API según el rol y la pertenencia al proyecto (ADR 0014).
  readonly permisos = computed(() => this.diseno()?.permisos ?? { editar: false, dirigir: false });
  /// `presencia.edita()`: con 6 personas editando, la séptima mira (spec de presencia en vivo).
  readonly editable = computed(() => this.permisos().editar && this.presencia.edita() && estaAbierto(this.diseno()?.deploy.estado));
  /// Mover cajas y flechas solo cambia la vista: se permite aunque el diseño esté cerrado o desplegado.
  readonly ordenable = computed(() => this.permisos().editar && this.presencia.edita());
  /// Por qué no se puede editar (barra de solo lectura), o '' si se puede.
  readonly motivoSoloLectura = computed(() => {
    const d = this.diseno();
    if (!d) return '';
    if (!this.permisos().editar) return this.rol() === 'QA'
      ? 'Tu rol es QA: puedes navegar y revisar todos los niveles, pero no editar.'
      : 'No eres miembro de este proyecto: puedes navegar y revisar todos los niveles, pero no editar. Pide a su JP que te sume.';
    if (this.presencia.sinCupo()) return 'Ya hay 6 personas editando este diseño; entraste en solo lectura';
    const e = d.deploy.estado;
    if (e === 'Desplegado') return 'Este diseño ya está desplegado y se muestra en solo lectura: puedes mover las cajas para ordenarlo, pero no cambiar su contenido. Para proponer cambios, crea un diseño nuevo desde el inicio.';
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

  /// Se arrastra una caja: lo que llega de otras personas (recarga, posiciones) espera a que suelte.
  readonly arrastrando = signal(false);
  private recargaPendiente = false;
  private movidosPendientes: [string | null, Record<string, unknown>][] = [];

  /// Otra persona guardó un cambio del modelo (o llegó por MCP).
  alCambio() {
    if (this.arrastrando()) this.recargaPendiente = true;
    else void this.recargar().then(() => this.cargarDisputas());
  }

  /// Otra persona ordenó cajas, flechas o etiquetas: se aplica sin recargar.
  /// Devuelve si hay que redibujar el nivel visto (tramos y etiquetas solo se leen al construir el diagrama).
  alMovido(nivel: string | null, cambios: Record<string, unknown>): boolean {
    if (this.arrastrando()) { this.movidosPendientes.push([nivel, cambios]); return false; }
    this.aplicarLayout(nivel, cambios);
    return nivel === this.nivel() && ('tramos' in cambios || 'etiquetas' in cambios);
  }

  /// Terminó el arrastre propio: se aplica lo que llegó mientras tanto. Devuelve si hay que redibujar.
  soltar(): boolean {
    this.arrastrando.set(false);
    const movidos = this.movidosPendientes;
    this.movidosPendientes = [];
    const redibujar = movidos.map(([n, c]) => this.alMovido(n, c)).some(Boolean);
    if (this.recargaPendiente) { this.recargaPendiente = false; this.alCambio(); }
    return redibujar;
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

  /// Guarda posiciones del nivel en `vista.layout.nodos` (solo las que cambiaron). Sin rol de edición, no hace nada.
  /// `deshacible`: false para las posiciones que calcula la app (cajas nuevas), que no son un movimiento del usuario.
  guardarPosiciones(nivel: string | null, pos: Posiciones, deshacible = true) { return this.guardarLayout(nivel, { nodos: pos }, deshacible); }

  /// Guarda el lado de la caja donde queda un extremo de flecha (`vista.layout.puertos`).
  guardarPuerto(nivel: string | null, flecha: string, extremo: 'o' | 'd', lado: Lado) {
    // Con otro lado, los tramos guardados ya no calzan: se borran y la flecha vuelve a la ruta automática.
    const previo = this.layouts()[clave(nivel)]?.puertos?.[flecha];
    return this.guardarLayout(nivel, { puertos: { [flecha]: { ...previo, [extremo]: lado } }, tramos: { [flecha]: null } });
  }

  /// Guarda los tramos movidos a mano de una o más flechas (`vista.layout.tramos`).
  guardarTramos(nivel: string | null, tramos: Tramos) { return this.guardarLayout(nivel, { tramos }); }

  /// Guarda dónde quedó la etiqueta de una o más flechas (`vista.layout.etiquetas`).
  guardarEtiquetas(nivel: string | null, etiquetas: Etiquetas) { return this.guardarLayout(nivel, { etiquetas }); }

  /// Aplica en local y envía solo lo que cambió: la API lo mezcla con lo guardado, así nadie pisa lo que ordenó otra persona.
  private async guardarLayout(nivel: string | null, cambios: Record<string, unknown>, deshacible = true) {
    const d = this.diseno();
    if (!d || !this.ordenable()) return;
    if (deshacible) this.anotar({ tipo: 'layout', nivel, antes: inversoLayout(this.layouts()[clave(nivel)] ?? {}, cambios), despues: cambios });
    this.aplicarLayout(nivel, cambios);
    try { await this.api.invoke(apiDeploysIdVistasPatch, { id: d.deploy.id, body: { componenteId: nivel, cambios: cambios as JsonObject } }); }
    catch (e) { this.avisar(mensajeError(e)); }
  }

  private aplicarLayout(nivel: string | null, cambios: Record<string, unknown>) {
    const k = clave(nivel);
    this.layouts.update(l => ({ ...l, [k]: mezclarLayout(l[k] ?? {}, cambios) }));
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
  private async mutar<T>(fn: (deployId: string) => Promise<T>, marcar = true): Promise<T | undefined> {
    const d = this.diseno();
    if (!d) return undefined;
    try {
      const r = await fn(d.deploy.id);
      if (marcar) this.anotar({ tipo: 'modelo' });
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

  /// Código del DEPLOY (DEPLOY-xxxx): obligatorio para aprobar. Devuelve si se guardó (un código repetido llega como 409 al toast).
  async ponerCodigo(codigo: string): Promise<boolean> {
    const d = this.diseno();
    if (!d) return false;
    try {
      await this.api.invoke(apiDeploysIdPatch, { id: d.deploy.id, body: { codigo, nombre: null, objetivo: null, fecha: null } });
      this.anotar({ tipo: 'modelo' });
      await this.recargar();
      return true;
    } catch (e) { this.avisar(mensajeError(e)); return false; }
  }

  /// Transición de ciclo de vida. Devuelve el 422 de aprobación (pendientes) para que la barra lo muestre; otros errores van al toast.
  async cambiarEstado(estado: EstadoDeploy): Promise<BloqueoAprobacion | null> {
    const d = this.diseno();
    if (!d) return null;
    try {
      await this.api.invoke(apiDeploysIdEstadoPost, { id: d.deploy.id, body: { estado } });
      this.anotar({ tipo: 'modelo' });
      await this.recargar();
      void this.cargarDisputas();
      return null;
    } catch (e) {
      const detalle = problema<BloqueoAprobacion>(e)?.detalle;
      await this.recargar();
      if ((e as { status?: number }).status === 422 && detalle) return detalle;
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
      if (pos) await this.guardarPosiciones(cmd.parentId, { [c.id]: pos }, false); // es parte de crear
      return c;
    });
    if (r) this.seleccion.set({ tipo: 'nodo', id: r.id });
    // Solo informa (como "Validar arquitectura"): una API de controllers debería tener uno antes de sus endpoints.
    const api = cmd.parentId ? this.por().get(cmd.parentId) : undefined;
    if (r && cmd.tipo === 'endpoint' && api && (api.props as Record<string, unknown>)['estilo'] === 'Controllers'
      && !this.diseno()?.componentes.some(c => c.parentId === api.id && c.tipo === 'controller'))
      this.avisar(`${api.nombre} es de controllers: agrega un controller y asocia el endpoint.`);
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
    const t = this.presencia.tomadaPor(id);
    if (t) { this.avisar(`${t.nombre} está editando esta caja; espera a que termine para eliminarla.`); return; }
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

  // ---------- deshacer: pila local (como draw.io) para el layout; el modelo lo deshace el servidor ----------

  /// shortcut: la pila vive en la pestaña; al recargar, los movimientos anteriores ya no se deshacen (el modelo sí, en el servidor).
  private pilaDeshacer: Paso[] = [];
  private pilaRehacer: Paso[] = [];

  private anotar(p: Paso) {
    this.pilaRehacer = [];
    // Un mismo gesto (soltar una caja guarda posiciones y luego tramos) es un solo paso: se une con el anterior si llegó enseguida.
    const ultimo = this.pilaDeshacer.at(-1), ahora = Date.now();
    if (p.tipo === 'layout' && ultimo?.tipo === 'layout' && ultimo.nivel === p.nivel && ahora - (ultimo.t ?? 0) < 1000) {
      ultimo.antes = unirCambios(p.antes, ultimo.antes);
      ultimo.despues = unirCambios(ultimo.despues, p.despues);
      ultimo.t = ahora;
      return;
    }
    if (p.tipo === 'layout') p.t = ahora;
    this.pilaDeshacer.push(p);
    if (this.pilaDeshacer.length > 200) this.pilaDeshacer.shift();
  }

  /// Devuelve si hay que redibujar el diagrama (tramos o etiquetas revertidos en el nivel visto).
  deshacer() { return this.paso(this.pilaDeshacer, this.pilaRehacer, true); }
  rehacer() { return this.paso(this.pilaRehacer, this.pilaDeshacer, false); }

  private async paso(desde: Paso[], hacia: Paso[], deshacer: boolean): Promise<boolean> {
    const p = desde.at(-1);
    if (p?.tipo === 'layout') {
      if (!this.ordenable()) return false;
      desde.pop();
      const [aplicar, esperado] = deshacer ? [p.antes, p.despues] : [p.despues, p.antes];
      // Solo si sigue como uno lo dejó: si otra persona lo movió después, revertir pisaría su cambio.
      if (!coincideLayout(this.layouts()[clave(p.nivel)] ?? {}, esperado)) {
        this.avisar(`Otra persona movió eso después; no se ${deshacer ? 'deshace' : 'rehace'}.`);
        return false;
      }
      if (p.nivel !== this.nivel()) this.irANivel(p.nivel);
      await this.guardarLayout(p.nivel, aplicar, false);
      hacia.push(p);
      return 'tramos' in aplicar || 'etiquetas' in aplicar;
    }
    if (!this.editable()) return false;
    const fn = deshacer ? apiDeploysIdDeshacerPost : apiDeploysIdRehacerPost;
    const r: ResultadoDeshacer | undefined = await this.mutar(id => this.api.invoke(fn, { id }), false);
    if (!r) return false; // Rechazado llega como 409 y mutar ya mostró la descripción de la API
    if (r.estado === 'Hecho' && p) { desde.pop(); hacia.push(p); }
    this.avisar(r.descripcion || (r.estado === 'Hecho' ? (deshacer ? 'Deshecho.' : 'Rehecho.') : deshacer ? 'No hay cambios tuyos para deshacer.' : 'No hay cambios para rehacer.'));
    return false;
  }

  /// Observaciones de "Validar arquitectura" (GET /api/deploys/{id}/validacion): la lista completa queda en la franja de abajo hasta validar de nuevo o cerrarla.
  readonly hallazgos = signal<Hallazgo[]>([]);
  /// Las primeras observaciones como toasts; se van solas a los 8 s (en pausa mientras el puntero o el foco están encima).
  readonly toasts = signal<Hallazgo[]>([]);
  static readonly MAX_TOASTS = 5;
  /// Pestaña visible en la franja de abajo.
  readonly franja = signal<'pendientes' | 'validacion'>('pendientes');

  async validar() {
    const d = this.diseno();
    if (!d) return;
    try {
      const hs = [...await this.api.invoke(apiDeploysIdValidacionGet, { id: d.deploy.id }), ...await this.columnasConError()];
      this.hallazgos.set(hs);
      this.toasts.set(hs.slice(0, DisenoStore.MAX_TOASTS));
      this.franja.set(hs.length ? 'validacion' : 'pendientes');
      this.reanudarToasts();
      if (!hs.length) this.avisar('Sin observaciones: la arquitectura cumple las reglas.');
    } catch (e) { this.avisar(mensajeError(e)); }
  }

  /// Tablas cuyas columnas tienen errores de sintaxis según el lexer (solo en la web: la API no tiene el WASM).
  private async columnasConError(): Promise<Hallazgo[]> {
    const v = await cargarValidador().catch(() => null), d = this.diseno();
    if (!v || !d) return [];
    return d.componentes.filter(c => c.tipo === 'tabla' && c.estadoCambio !== 'Baja').flatMap(c => {
      const e = v.validar(String((c.props as Record<string, unknown>)['columnas'] ?? '')).find(x => x.severity === 'error');
      return e ? [{ componenteId: c.id, texto: `${c.nombre}: columnas con error de sintaxis (línea ${e.line}: ${e.message})` }] : [];
    });
  }

  pausarToasts() { clearTimeout(this.toastsT); }
  reanudarToasts() { clearTimeout(this.toastsT); this.toastsT = setTimeout(() => this.toasts.set([]), 8000); }
  private toastsT?: ReturnType<typeof setTimeout>;

  avisar(texto: string) {
    this.aviso.set(texto);
    clearTimeout(this.avisoT);
    this.avisoT = setTimeout(() => this.aviso.set(''), 4000);
  }
  private avisoT?: ReturnType<typeof setTimeout>;
}

export const clave = (nivel: string | null | undefined) => nivel ?? 'raiz';
