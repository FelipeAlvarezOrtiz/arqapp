import { Component, DestroyRef, ElementRef, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { apiProyectosGet } from '../api/fn/api/api-proyectos-get';
import { ProyectoResumen } from '../api/models';
import { avisoProyecto, estaAbierto, etiquetaEstado } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { ConfirmarDialog } from './confirmar.dialog';
import { CrearDialog, NuevoElemento } from './crear.dialog';
import { AgregarCatalogoDialog } from './agregar-catalogo.dialog';
import { AvataresComponent } from './avatares.component';
import { Conexion, DiagramaComponent } from './diagrama.component';
import { EstadoComponent } from './estado.component';
import { DuplicadoDialog } from './duplicado.dialog';
import { PaletaComponent } from './paleta.component';
import { PanelComponent } from './panel.component';
import { PendientesComponent } from './pendientes.component';
import { DisenoStore } from './diseno.store';
import { Posiciones, Punto, posiciones } from './layout';
import { nombreVisible } from './traductor';

const NIVELES = ['Arquitectura', 'Interior del componente', 'Detalle'];

@Component({
  selector: 'app-editor',
  imports: [RouterLink, DiagramaComponent, PaletaComponent, PanelComponent, PendientesComponent, CrearDialog, DuplicadoDialog, ConfirmarDialog, EstadoComponent, AgregarCatalogoDialog, AvataresComponent],
  providers: [DisenoStore],
  host: { '[class.pc]': 'pantallaCompleta()' },
  styles: `
    :host { display: flex; flex-direction: column; height: 100%; }
    .barra { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 8px 16px; background: var(--surface); border-bottom: 1px solid var(--line); }
    .barra h1 { margin: 0; font-size: 16px; font-weight: 600; }
    .sp { flex: 1; }
    .tg { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; color: var(--muted); cursor: pointer; }
    /* shortcut: switch nativo solo en Safari; en Chrome/Firefox queda como checkbox. Sumar input-switch-polyfill si se quiere el slide en todos. */
    .tg input { accent-color: var(--accent); margin: 0; }
    .dep { font-weight: 600; font-size: 14px; min-height: 36px; padding: 4px 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); }
    .crumbs { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; padding: 8px 16px; background: var(--soft); border-bottom: 1px solid var(--line); font-size: 14px; min-height: 52px; }
    .back { display: inline-flex; align-items: center; gap: 6px; min-height: 36px; padding: 0 12px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-weight: 500; margin-right: 6px; }
    .c { background: none; border: 0; padding: 6px 4px; color: var(--accent); font-size: 14px; }
    .c.cur { color: var(--ink); font-weight: 600; cursor: default; }
    .s, .lvl { color: var(--muted); }
    .lvl { margin-left: auto; font-size: 12px; }
    .ro, .asis { padding: 8px 16px; background: var(--modbg); border-bottom: 1px solid var(--line); font-size: 13px; display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .asis { background: var(--accentbg); }
    .app { display: flex; flex: 1; min-height: 0; }
    @media (max-width: 900px) { .app { flex-wrap: wrap; overflow: auto; } }
    .mid { flex: 1; display: flex; flex-direction: column; min-height: 0; }
    app-diagrama { flex: 1; min-height: 0; }
    /* Lienzo a pantalla completa: solo migas (con avatares y salir), paleta y lienzo. */
    :host(.pc) { background: var(--bg); }
    :host(.pc) .barra, :host(.pc) .ro, :host(.pc) .asis, :host(.pc) app-panel, :host(.pc) app-pendientes { display: none; }
    .crumbs app-avatares { margin-left: 8px; }
    .hallazgos { position: fixed; right: 16px; bottom: 16px; z-index: 30; width: min(420px, 92vw); max-height: 60vh; overflow: auto; display: flex; flex-direction: column; gap: 6px; }
    .hcab { display: flex; justify-content: space-between; align-items: center; padding: 6px 12px; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; font-size: 13px; }
    .hall { display: flex; gap: 8px; align-items: flex-start; padding: 10px 12px; background: var(--ink); color: var(--surface); border-radius: 8px; font-size: 13px; line-height: 1.4; }
    .hall > :first-child { flex: 1; text-align: left; color: inherit; }
    .hall .x { background: none; border: 0; color: inherit; font-size: 16px; line-height: 1; min-width: 24px; min-height: 24px; }
  `,
  template: `
    @if (store.error()) {
      <p class="error" role="alert" style="margin:16px">{{ store.error() }} <a routerLink="/">Volver al inicio</a></p>
    } @else if (store.diseno(); as d) {
      <div class="barra">
        @if (versiones().length > 1) {
          <select class="dep mono" aria-label="Cambiar de DEPLOY del proyecto" (change)="irA($any($event.target).value)">
            @for (v of versiones(); track v.id) { <option [value]="v.id" [selected]="v.id === d.deploy.id">{{ v.texto }}</option> }
          </select>
        } @else { <span class="mono" style="font-weight:600">{{ d.deploy.codigo ?? 'Sin código' }}</span> }
        <h1>{{ d.deploy.nombre }}</h1>
        <span class="chip" [class]="d.deploy.estado">{{ estado(d.deploy.estado) }}</span>
        <span class="sp"></span>
        <app-avatares />
        <label class="tg"><input type="checkbox" switch [checked]="store.ocultarBaja()" (change)="store.ocultarBaja.set($any($event.target).checked)" /> Esconder borrados</label>
        <app-estado />
        <button class="btn" type="button" title="Solo el lienzo, a pantalla completa (F). Esc para salir." (click)="alternarPantallaCompleta()">Pantalla completa</button>
        <button class="btn" type="button" title="Revisa datos mínimos y reglas (endpoints sin pasos, colas sin consumidor…). Solo informa: no bloquea." (click)="store.validar()">Validar arquitectura</button>
        <!-- aria-disabled y no disabled: sigue enfocable y el tooltip explica por qué no se puede -->
        <button class="btn" type="button" [attr.aria-disabled]="!conPaquete()"
          [title]="conPaquete() ? 'Descarga la especificación (README, tareas, OpenAPI y DDL) para que una IA la implemente' : 'Aprueba el diseño para generar el paquete'"
          (click)="conPaquete() && store.descargarPaquete()">Paquete para la IA</button>
        @if (puedeEditar()) {
          <button class="btn" type="button" [disabled]="!store.editable()" (click)="catalogo.set(true)">Agregar del catálogo</button>
          <button class="btn" type="button" title="Deshacer (Ctrl+Z)" aria-label="Deshacer" [disabled]="!store.ordenable()" (click)="deshacer()">↶ Deshacer</button>
          <button class="btn" type="button" title="Rehacer (Ctrl+Y)" aria-label="Rehacer" [disabled]="!store.ordenable()" (click)="rehacer()">↷ Rehacer</button>
        }
      </div>
      <nav class="crumbs" aria-label="Niveles">
        @if (store.nivel()) {
          <button class="back" type="button" (click)="store.subir()">
            <svg width="14" height="14" viewBox="0 0 16 16" aria-hidden="true"><path d="M10 3L5 8l5 5" stroke="currentColor" stroke-width="1.8" fill="none" /></svg>
            Volver a {{ store.ruta().length > 1 ? nombre(store.ruta()[store.ruta().length - 2]) : 'la arquitectura' }}
          </button>
        }
        <button class="c" type="button" [class.cur]="!store.nivel()" (click)="store.irANivel(null)">{{ d.deploy.codigo ?? d.deploy.nombre }}</button>
        @for (c of store.ruta(); track c.id; let ultimo = $last) {
          <span class="s">›</span><button class="c mono" type="button" [class.cur]="ultimo" (click)="store.irANivel(c.id)">{{ nombre(c) }}</button>
        }
        <span class="lvl">{{ nivelTexto() }}</span>
        @if (pantallaCompleta()) {
          <app-avatares />
          <button class="back" type="button" title="Esc" (click)="alternarPantallaCompleta()">Salir de pantalla completa</button>
        }
      </nav>
      @if (d.desactualizado) {
        <div class="ro">Otro diseño llegó a producción. Actualiza antes de desplegar.
          @if (puedeEditar()) { <a class="btn pri" style="display:inline-flex;align-items:center" [routerLink]="['/disenos', d.deploy.id, 'actualizar']">Actualizar</a> }
        </div>
      }
      @for (a of avisos(); track a) { <div class="ro" role="status">⚠ {{ a }}</div> }
      @if (store.motivoSoloLectura()) { <div class="ro">{{ store.motivoSoloLectura() }}</div> }
      @if (store.presencia.cupoLibre()) {
        <div class="ro" role="status">Se liberó un cupo. <button class="btn" type="button" (click)="pasarAEditar()">Pasar a editar</button></div>
      }
      @if (asis()) {
        <div class="asis">
          Proyecto as-is: puedes cargar lo que hoy está en producción con Claude vía MCP (crea un token en <a routerLink="/perfil">tu perfil</a> y sigue docs/mcp.md), o dibujarlo a mano.
          <button class="link" type="button" (click)="asis.set(false)">Entendido</button>
        </div>
      }
      <div class="app">
        @if (store.editable()) { <app-paleta (elegir)="abrirCrear($event)" /> }
        <div class="mid">
          <app-diagrama [nodos]="store.vista().nodos" [flechas]="store.vista().flechas" [contenedor]="store.tipoNivel()" [posiciones]="layout().posiciones"
            [editable]="store.editable()" [ordenable]="store.ordenable()" [claveVista]="claveVista()" [seleccionado]="store.seleccion()?.id ?? null" [mensajeVacio]="vacio()" [puertos]="store.puertosGuardados()" [tramos]="store.tramosGuardados()" [etiquetas]="store.etiquetasGuardadas()"
            (seleccionar)="store.seleccion.set($event)" (entrar)="store.entrar($event)" (movido)="mover($event)" (tramosMovidos)="store.guardarTramos(store.nivel(), $event)" (etiquetasMovidas)="store.guardarEtiquetas(store.nivel(), $event)"
            (conectar)="conectar($event)" (moverExtremo)="store.guardarPuerto(store.nivel(), $event.flecha, $event.extremo, $event.lado)" (soltar)="abrirCrear($event.tipo, { x: $event.x - 125, y: $event.y - 30 })" (enArrastre)="enArrastre($event)"
            [remotos]="remotos()" [seleccionAjena]="seleccionAjena()" (cursor)="store.presencia.cursor($event.x, $event.y)" (arrastre)="store.presencia.arrastre($event.id, $event.x, $event.y)" />
          <app-pendientes />
        </div>
        <app-panel />
      </div>
      @if (crear(); as c) {
        <app-crear [catalogo]="store.catalogo()!" [tipo]="c.tipo" [permitidos]="permitidos()" [bdId]="store.nivel()" (cerrar)="crear.set(null)" (crearElemento)="crearElemento($event)" (irA)="crear.set(null); store.entrar($event)" />
      }
      @if (store.duplicados(); as dup) {
        <app-duplicado [candidatas]="dup.candidatas" (usar)="store.usarExistente($event)" (crearIgual)="store.crearIgual(dup.creacion)" (cerrar)="store.duplicados.set(null)" />
      }
      @if (catalogo()) {
        <app-agregar-catalogo (agregar)="agregarDelCatalogo($event)" (cerrar)="catalogo.set(false)" />
      }
      @if (store.porBorrar(); as b) {
        <app-confirmar titulo="Eliminar {{ b.nombre }}" [texto]="textoBorrar(b)" (aceptar)="store.borrar(b.id)" (cerrar)="store.porBorrar.set(null)" />
      }
    } @else { <p class="empty" style="margin:16px">Cargando…</p> }
    @if (store.aviso()) { <div class="toast" role="status">{{ store.aviso() }}</div> }
    @if (store.toasts().length) {
      <section class="hallazgos" role="status" aria-label="Validación de arquitectura"
        (mouseenter)="store.pausarToasts()" (mouseleave)="store.reanudarToasts()" (focusin)="store.pausarToasts()" (focusout)="store.reanudarToasts()">
        <div class="hcab"><b>Validación · {{ store.hallazgos().length }}</b><button class="link" type="button" (click)="store.toasts.set([])">Cerrar</button></div>
        @for (h of store.toasts(); track $index) {
          <div class="hall">
            @if (h.componenteId; as cid) { <button class="link" type="button" title="Ir al componente" (click)="store.ir(cid)">{{ h.texto }}</button> }
            @else { <span>{{ h.texto }}</span> }
            <button class="x" type="button" aria-label="Cerrar" (click)="cerrarToast($index)">×</button>
          </div>
        }
        @if (masHallazgos(); as n) {
          <div class="hcab">+{{ n }} más<button class="link" type="button" (click)="verTodas()">Ver todas</button></div>
        }
      </section>
    }
  `,
})
export class EditorComponent {
  readonly store = inject(DisenoStore);
  private readonly migas = inject(MigasService);
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly proyectos = signal<ProyectoResumen[]>([]);
  readonly id = input.required<string>();

  readonly estado = etiquetaEstado;
  readonly nombre = nombreVisible;
  readonly asis = signal(!!(history.state as { asis?: boolean } | null)?.asis);
  readonly nivelTexto = computed(() => NIVELES[Math.min(this.store.ruta().length, 2)]);
  readonly claveVista = computed(() => `arq-vista-${this.id()}-${this.store.nivel() ?? 'raiz'}`);
  readonly layout = computed(() => posiciones(this.store.vista().nodos, this.store.vista().flechas, this.store.posicionesGuardadas(),
    // Raíz: solo con el orden que dejó una carga por MCP. Niveles internos recién abiertos: siempre por columnas.
    this.store.nivel() === null ? this.store.layouts()['raiz']?.orden : 'columnas', this.store.tipoNivel()));
  readonly vacio = computed(() => {
    const nivel = this.store.ruta().at(-1);
    if (!this.store.editable()) return 'Este diseño no tiene contenido en este nivel.';
    return `${nivel ? nombreVisible(nivel) + ' está vacío' : 'El diseño está vacío'}: arrastra un elemento desde la paleta para empezar.`;
  });
  readonly puedeEditar = computed(() => this.store.permisos().editar);
  /// Proyectos dueños de piezas vivas del diseño que están dados de baja o con obsolescencia programada.
  readonly avisos = computed(() => {
    const vivos = (this.store.diseno()?.componentes ?? []).filter(c => c.estadoCambio !== 'Baja');
    return [...new Set(vivos.map(c => avisoProyecto(c.proyectoDueno)).filter(a => a !== null))];
  });
  readonly conPaquete = computed(() => !estaAbierto(this.store.diseno()?.deploy.estado));
  /// Diálogo de creación abierto: tipo (null = alta rápida Ctrl+K) y dónde soltarlo.
  readonly catalogo = signal(false);
  readonly crear = signal<{ tipo: string | null; pos?: Punto } | null>(null);
  readonly permitidos = computed(() => {
    const cat = this.store.catalogo(), n = this.store.ruta().at(-1);
    return cat ? (n ? cat.tipos[n.tipo]?.hijos ?? [] : cat.raiz) : [];
  });
  private readonly diagrama = viewChild(DiagramaComponent);
  /// DEPLOYs del proyecto para el selector: el vigente y los abiertos (lo que lista GET /api/proyectos).
  readonly versiones = computed(() => {
    const p = this.proyectos().find(x => x.id === this.store.diseno()?.deploy.proyectoId);
    if (!p) return [];
    return [
      ...(p.vigente ? [{ id: p.vigente.id, texto: `${p.vigente.codigo ?? 'Sin código'} · vigente` }] : []),
      ...p.abiertos.map(a => ({ id: a.id, texto: `${a.codigo ?? 'Sin código'} · ${etiquetaEstado(a.estado).toLowerCase()}` })),
    ];
  });
  private readonly ahora = signal(Date.now());
  /// Presencia en vivo: solo lo de las personas que están en el mismo nivel.
  private readonly enMiNivel = computed(() => this.store.presencia.presentes().filter(p => p.nivel === this.store.nivel()));
  readonly remotos = computed(() => {
    const cur = this.store.presencia.cursores(), ahora = this.ahora();
    return this.enMiNivel().flatMap(p => { const c = cur[p.usuarioId]; return c && ahora - c.t < 15_000 ? [{ usuarioId: p.usuarioId, nombre: p.nombre, color: p.color, x: c.x, y: c.y }] : []; });
  });
  /// Selección de otras personas (marco punteado) y la caja que editan (marco sólido con su nombre).
  readonly seleccionAjena = computed(() => this.enMiNivel().flatMap(p => [
    ...p.seleccion.filter(id => id !== p.editando).map(id => ({ id, color: p.color, editando: null as string | null })),
    ...(p.editando ? [{ id: p.editando, color: p.color, editando: p.nombre }] : []),
  ]));
  /// Lienzo a pantalla completa (Fullscreen API sobre el editor; si el navegador no lo permite, el mismo modo dentro de la ventana).
  readonly pantallaCompleta = signal(false);
  private readonly host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
  /// Componentes cuya posición calculada ya se guardó en esta apertura (se guarda una sola vez).
  private readonly ordenados = new Set<string>();

  constructor() {
    // En captura: Syncfusion procesa Supr/Ctrl+Z dentro del lienzo (y limpia la selección) antes de que la tecla llegue al documento.
    const tecla = (e: KeyboardEvent) => this.tecla(e);
    document.addEventListener('keydown', tecla, true);
    inject(DestroyRef).onDestroy(() => document.removeEventListener('keydown', tecla, true));
    // Esc del navegador (o F11) también saca de la pantalla completa.
    const alSalir = () => { if (!document.fullscreenElement) this.pantallaCompleta.set(false); };
    document.addEventListener('fullscreenchange', alSalir);
    inject(DestroyRef).onDestroy(() => { document.removeEventListener('fullscreenchange', alSalir); if (document.fullscreenElement === this.host) void document.exitFullscreen(); });
    effect(() => { const id = this.id(); untracked(() => { this.store.nivel.set(null); this.store.seleccion.set(null); void this.store.cargar(id); void this.store.cargarPersonas(); void this.store.presencia.entrar(id); }); });
    // Presencia en vivo: lo que hacen las demás personas llega por el hub.
    const p = this.store.presencia;
    p.alCambio = () => this.store.alCambio();
    p.alMovido = (nivel, cambios) => { if (this.store.alMovido(nivel, cambios)) this.diagrama()?.redibujar(); };
    p.alArrastre = (_u, id, x, y) => this.diagrama()?.moverRemoto(id, x, y);
    // Un cursor sin mensajes por 15 s se oculta: se revisa cada 5 s.
    const reloj = setInterval(() => this.ahora.set(Date.now()), 5000);
    inject(DestroyRef).onDestroy(() => { clearInterval(reloj); p.alCambio = p.alMovido = p.alArrastre = () => undefined; void p.salir(); });
    effect(() => { const n = this.store.nivel(); untracked(() => p.nivel(n)); });
    effect(() => { const s = this.store.seleccion(); untracked(() => p.seleccion(s ? [s.id] : [])); });
    // El estado de los DEPLOY cambia al aprobar o desplegar: se relee con cada diseño cargado.
    effect(() => { if (this.store.diseno()?.deploy.estado) untracked(() => this.api.invoke(apiProyectosGet).then(ps => this.proyectos.set(ps), () => undefined)); });
    effect(() => { const s = this.store.seleccion(); if (s?.tipo === 'nodo') untracked(() => void this.store.cargarDisputas()); });
    effect(() => { const d = this.store.diseno(); this.migas.migas.set(d ? [d.deploy.codigo ?? d.deploy.nombre] : []); });
    effect(() => {
      const { posiciones: pos, nuevas } = this.layout();
      if (!this.store.ordenable()) return;
      const sinGuardar = nuevas.filter(id => !this.ordenados.has(id));
      if (!sinGuardar.length) return;
      sinGuardar.forEach(id => this.ordenados.add(id));
      const nivel = untracked(this.store.nivel);
      void this.store.guardarPosiciones(nivel, Object.fromEntries(sinGuardar.map(id => [id, pos[id]])), false); // calculadas por la app: no se deshacen
    });
  }

  readonly masHallazgos = computed(() => Math.max(0, this.store.hallazgos().length - DisenoStore.MAX_TOASTS));
  cerrarToast(i: number) { this.store.toasts.update(hs => hs.filter((_, j) => j !== i)); }
  verTodas() { this.store.toasts.set([]); this.store.franja.set('validacion'); document.getElementById('validacion')?.focus(); }

  irA(id: string) { void this.router.navigate(['/disenos', id]); }

  mover(p: Posiciones) { void this.store.guardarPosiciones(this.store.nivel(), p); }

  enArrastre(si: boolean) {
    if (si) this.store.arrastrando.set(true);
    else if (this.store.soltar()) this.diagrama()?.redibujar();
  }

  async alternarPantallaCompleta() {
    if (this.pantallaCompleta()) {
      this.pantallaCompleta.set(false);
      if (document.fullscreenElement) await document.exitFullscreen().catch(() => undefined);
      return;
    }
    this.pantallaCompleta.set(true);
    await this.host.requestFullscreen?.().catch(() => undefined); // sin permiso o sin soporte: queda el modo dentro de la ventana
  }

  async deshacer() { if (await this.store.deshacer()) this.diagrama()?.redibujar(); }
  async rehacer() { if (await this.store.rehacer()) this.diagrama()?.redibujar(); }

  async pasarAEditar() { if (!(await this.store.presencia.pasarAEditar())) this.store.avisar('Ya no hay cupo libre.'); }

  abrirCrear(tipo: string | null, pos?: Punto) {
    if (!this.store.editable()) return;
    if (!pos) { const c = this.diagrama()?.centro(); if (c) pos = { x: c.x - 125 + Math.round(Math.random() * 60), y: c.y - 60 + Math.round(Math.random() * 60) }; }
    this.crear.set({ tipo, pos });
  }

  crearElemento(e: NuevoElemento) {
    const pos = this.crear()?.pos;
    this.crear.set(null);
    void this.store.crear({ tipo: e.tipo, nombre: e.nombre, descripcion: null, parentId: this.store.nivel(), props: e.props }, pos);
  }

  async agregarDelCatalogo(piezaId: string) {
    this.catalogo.set(false);
    await this.store.usarExistente(piezaId);
  }

  conectar(c: Conexion) { void this.store.conectar(c.origen, c.destino); }

  textoBorrar(b: { cuantos: number; heredado: boolean }) {
    return `Se eliminarán ${b.cuantos} elementos (el componente y todo su interior), con sus relaciones.`
      + (b.heredado ? ' Lo heredado del mapa vigente queda dado de baja (rojo tachado); lo nuevo se borra.' : '') + ' Puedes deshacerlo.';
  }

  borrarSeleccion() {
    const s = this.store.seleccion();
    if (!s || !this.store.editable()) return;
    if (s.tipo === 'nodo') { this.store.pedirBorrar(s.id); return; }
    const f = this.store.vista().flechas.find(x => x.id === s.id);
    const r = f?.relaciones.length === 1 ? this.store.diseno()?.relaciones.find(x => x.id === f.relaciones[0]) : undefined;
    if (r && f && r.origenId === f.origen && r.destinoId === f.destino) void this.store.borrarRelacion(r.id);
    else this.store.avisar('Esta flecha resume relaciones de niveles interiores: se eliminan donde nacen.');
  }

  tecla(e: KeyboardEvent) {
    if (document.querySelector('dialog:modal') || (e.target as HTMLElement | null)?.closest?.('input,textarea,select')) return;
    const k = e.key.toLowerCase(), ctrl = e.ctrlKey || e.metaKey;
    if (ctrl && (k === 'z' || k === 'y')) { e.preventDefault(); e.stopPropagation(); if (k === 'y' || e.shiftKey) void this.rehacer(); else void this.deshacer(); return; }
    if (ctrl && k === 'k') { e.preventDefault(); this.abrirCrear(null); return; }
    if (e.key === 'Delete' || e.key === 'Supr') { e.stopPropagation(); this.borrarSeleccion(); return; }
    if (k === 'f' && !ctrl && !e.altKey) { e.preventDefault(); void this.alternarPantallaCompleta(); return; }
    if (e.key === 'Escape' && this.pantallaCompleta() && !document.fullscreenElement) { this.pantallaCompleta.set(false); return; }
    if (e.key === 'Escape' && this.store.nivel()) this.store.subir();
  }
}
