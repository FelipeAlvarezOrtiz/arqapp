// Único archivo que importa Syncfusion (ADR 0013). Dibuja lo que entrega el traductor; nunca es la fuente de datos.
import { Component, ElementRef, computed, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import {
  AnnotationConstraints, ConnectorConstraints, ConnectorModel, DiagramComponent, DiagramConstraints, DiagramTools,
  ICollectionChangeEventArgs, IDoubleClickEventArgs, IDraggingEventArgs, IEndChangeEventArgs, IMouseEventArgs, ISelectionChangeEventArgs, ConnectorEditingService, ISegmentChangeEventArgs, OrthogonalSegmentModel,
  LineRouting, NodeConstraints, NodeModel, PointPortModel, PortConstraints, PortVisibility, SelectorConstraints, SnapConstraints,
} from '@syncfusion/ej2-angular-diagrams';
import { registerLicense } from '@syncfusion/ej2-base';
import { LICENCIA } from '../licencia.generated';
import { Etiquetas, Lado, ModoOrden, Posiciones, Puertos, Tramos, porCapas, separar } from './layout';
import { ConfirmarDialog } from './confirmar.dialog';
import { FlechaVista, NodoVista } from './traductor';

export interface Conexion { origen: string; destino: string }
/// Cursor de otra persona en el mismo nivel, en coordenadas del diagrama. `color`: 1..6 (--presencia-N).
export interface CursorRemoto { usuarioId: string; nombre: string; color: number; x: number; y: number }
// Syncfusion arma selectores CSS con el id: un GUID puede empezar con dígito, así que los nodos llevan prefijo.
const aDiagrama = (id: string) => (id.startsWith('f_') ? id : 'n_' + id);
const deDiagrama = (id: string) => (id.startsWith('n_') ? id.slice(2) : id);
interface Vista { x: number; y: number; z: number }
/// Puertos de lado (arriba, abajo, izquierda) donde se puede dejar el extremo de una flecha; 'p' es el de la derecha, que además dibuja.
const LADOS: { lado: Lado; x: number; y: number }[] = [{ lado: 't', x: 0.5, y: 0 }, { lado: 'b', x: 0.5, y: 1 }, { lado: 'l', x: 0, y: 0.5 }];
// Aquí y no en main.ts: así Syncfusion queda fuera del bundle inicial y solo baja con el editor.
if (LICENCIA) registerLicense(LICENCIA);

import { TemaService } from '../core/tema.service';
@Component({
  selector: 'app-diagrama',
  imports: [DiagramComponent, ConfirmarDialog],
  providers: [ConnectorEditingService],
  // contextmenu: el lienzo no tiene menú propio y el del navegador solo estorba al editar.
  host: { '(dragover)': '$event.preventDefault()', '(drop)': 'alSoltar($event)', '(contextmenu)': '$event.preventDefault()' },
  styles: `
    :host { position: relative; display: block; height: 100%; overflow: hidden; background-color: var(--bg); background-image: radial-gradient(var(--dots) 1px, transparent 1px); background-size: 20px 20px; }
    .nodo { box-sizing: border-box; height: 100%; overflow: hidden; background: var(--cbg, var(--surface)); border: 1.5px solid var(--c, var(--line)); border-radius: 8px; padding: 10px 12px; font: 12px/18px Geist, system-ui, sans-serif; color: var(--ink); box-shadow: 0 1px 0 var(--line); cursor: move; user-select: none; }
    .ro .nodo { cursor: pointer; }
    .nodo.disputa { box-shadow: 0 0 0 3px var(--color-disputa), 0 0 16px 2px var(--color-disputa); }
    /* El color es del tipo (ADR 0016); el estado va en la forma: punteado = nuevo, diagonal roja = baja. */
    .nodo.st-nuevo { border: 2px dashed var(--c, var(--line)); }
    .nodo.st-baja { position: relative; opacity: .65; }
    .nodo.st-baja::after { content: ''; position: absolute; inset: 0; pointer-events: none; background: linear-gradient(to top right, transparent calc(50% - 1.5px), var(--del) calc(50% - 1.5px) calc(50% + 1.5px), transparent calc(50% + 1.5px)); }
    .nodo.st-baja .nn { text-decoration: line-through; }
    .nh { height: 18px; display: flex; align-items: center; gap: 6px; color: var(--muted); white-space: nowrap; overflow: hidden; }
    .dot { width: 10px; height: 10px; border-radius: 3px; flex: none; background: var(--c); }
    .ico { width: 16px; height: 16px; flex: none; color: var(--c); fill: none; stroke: currentColor; stroke-width: 1.4; stroke-linecap: round; stroke-linejoin: round; }
    .cmp, .ajeno, .est { font-size: 11px; line-height: 16px; padding: 0 7px; border-radius: 999px; background: var(--soft); border: 1px solid var(--line); }
    .cmp { margin-left: auto; }
    .ajeno { color: var(--accent); background: var(--accentbg); border-color: transparent; }
    .est.nuevo { color: var(--new); background: var(--newbg); border-color: transparent; }
    .est.modificado { color: var(--mod); background: var(--modbg); border-color: transparent; }
    .nn { height: 22px; line-height: 22px; font-weight: 600; font-size: 15px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .nd, .ln { height: 18px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; color: var(--muted); }
    .ln.mono { color: var(--ink); }
    .ln.ext { color: var(--muted); border-top: 1px dashed var(--line); }
    .filas { margin-top: 6px; }
    .fila { height: 20px; line-height: 20px; padding: 0 6px; border-radius: 4px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .fila.st-nuevo { background: var(--newbg); color: var(--new); }
    .fila.st-modificado { background: var(--modbg); }
    .fila.st-baja { background: var(--delbg); color: var(--del); text-decoration: line-through; }
    .m { font-weight: 600; color: var(--muted); margin-right: 6px; }
    .m.GET { color: var(--m-get); } .m.POST { color: var(--m-post); } .m.PUT { color: var(--m-put); } .m.PATCH { color: var(--m-patch); } .m.DELETE { color: var(--m-delete); }
    .nodo.f-uml { padding: 0; }
    .uh { padding: 8px 12px; text-align: center; border-bottom: 1px solid var(--line); }
    .uh small { display: block; height: 16px; font-size: 11px; line-height: 16px; color: var(--muted); }
    .us { padding: 6px 12px; border-bottom: 1px solid var(--line); }
    .f-uml .ent { margin: 8px 12px 10px; }
    .tip { position: absolute; transform: translate(-50%, calc(-100% - 8px)); max-width: 320px; padding: 6px 10px; border-radius: 6px; background: var(--ink); color: var(--surface); font-size: 12px; line-height: 1.4; pointer-events: none; z-index: 3; }
    .ent { margin-top: 8px; height: 22px; line-height: 20px; padding: 0 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); color: var(--accent); white-space: nowrap; overflow: hidden; }
    .zoom { position: absolute; right: 12px; bottom: 12px; display: flex; gap: 4px; align-items: center; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; padding: 4px; z-index: 2; }
    .zoom button { min-width: 40px; min-height: 36px; border: 0; border-radius: 6px; background: none; font-size: 14px; }
    .zoom button:hover { background: var(--soft); }
    .zoom span { min-width: 52px; text-align: center; font-size: 13px; color: var(--muted); }
    /* Presencia en vivo: capa encima del lienzo, sin tomar el puntero. */
    .remotos { position: absolute; inset: 0; pointer-events: none; overflow: hidden; z-index: 1; }
    .cur { position: absolute; left: 0; top: 0; transition: transform 60ms linear; }
    .cur svg { display: block; filter: drop-shadow(0 0 1.5px var(--c)) drop-shadow(0 0 1.5px var(--c)); }
    .remotos span { position: absolute; padding: 1px 6px; border-radius: 4px; background: var(--c); color: var(--sobre-presencia); font: 600 11px Geist, sans-serif; white-space: nowrap; }
    .cur span { left: 14px; top: 18px; }
    .marco { position: absolute; left: 0; top: 0; border: 2px dashed var(--c); border-radius: 8px; }
    .marco.editando { border: 3px solid var(--c); }
    .marco span { left: -3px; bottom: calc(100% + 2px); }
    @media (prefers-reduced-motion: reduce) { .cur { transition: none; } }
    .hint { position: absolute; left: 12px; bottom: 12px; font-size: 12px; color: var(--muted); background: var(--surface); border: 1px solid var(--line); border-radius: 6px; padding: 4px 8px; z-index: 2; }
    .vacio { position: absolute; left: 50%; top: 40%; transform: translate(-50%, -50%); max-width: 420px; text-align: center; color: var(--muted); font-size: 15px; line-height: 1.6; background: var(--surface); border: 1px dashed var(--line); border-radius: 10px; padding: 20px 24px; pointer-events: none; z-index: 1; }
    .ordenando { position: absolute; inset: 0; display: grid; place-items: center; background: color-mix(in srgb, var(--bg) 70%, transparent); z-index: 4; }
    @media (max-width: 700px) { .hint { display: none; } }
  `,
  template: `
    <ejs-diagram #d width="100%" height="100%" [class.ro]="!ordenable()"
      [constraints]="restricciones" [tool]="herramientas" [snapSettings]="{ constraints: sinGrilla }"
      [pageSettings]="{ background: { color: 'transparent' } }" [scrollSettings]="{ scrollLimit: 'Infinity' }" [selectedItems]="{ constraints: editable() ? seleccionConExtremos : seleccionSinTiradores }"
      [getConnectorDefaults]="conectorEnDibujo" (sourcePointChange)="alMoverExtremo($event, 'o')" (targetPointChange)="alMoverExtremo($event, 'd')"
      (created)="listo.set(true)" (selectionChange)="alSeleccionar($event)" (doubleClick)="alDobleClic($event)"
      (positionChange)="alMover($event)" (segmentChange)="alMoverTramo($event)" (collectionChange)="alCambiarColeccion($event)" (scrollChange)="alDesplazar()"
      (mouseEnter)="alEntrar($event)" (mouseLeave)="tip.set(null)" (pointerup)="alSoltarEtiqueta()">
      <ng-template #nodeTemplate let-data>
        @let n = data.addInfo;
        <div class="nodo tipo-c f-{{ n.forma }} st-{{ n.estado }}" [style.--tipo]="n.color" [class.disputa]="!!n.disputa">
          @if (n.secciones) {
            <div class="uh"><small>«{{ n.etiquetaTipo.toLowerCase() }}»@if (n.estado === 'nuevo' || n.estado === 'modificado') { · {{ n.estado }}}@if (n.pendientes[0] < n.pendientes[1] && n.estado !== 'baja') { · {{ n.pendientes[0] }}/{{ n.pendientes[1] }}}</small><div class="nn mono">{{ n.nombre }}</div></div>
            @for (sec of n.secciones; track $index) {
              <div class="us">@for (l of sec; track $index) { <div class="ln {{ l.clase ?? '' }}">{{ l.texto }}</div> }</div>
            }
          } @else {
          <div class="nh">
            @if (n.icono) { <svg class="ico" viewBox="0 0 16 16" aria-hidden="true"><path [attr.d]="n.icono" /></svg> } @else { <span class="dot"></span> }{{ n.etiquetaTipo }}{{ n.clave ? ' · ' + n.clave : '' }}
            @if (n.estado === 'nuevo' || n.estado === 'modificado') { <span class="est {{ n.estado }}">{{ n.estado === 'nuevo' ? 'Nuevo' : 'Modificado' }}</span> }
            @if (n.ajeno) { <span class="ajeno">de {{ n.ajeno }}</span> }
            @if (n.pendientes[0] < n.pendientes[1] && n.estado !== 'baja') { <span class="cmp">{{ n.pendientes[0] }}/{{ n.pendientes[1] }}</span> }
          </div>
          <div class="nn mono">@if (n.metodo) {<span class="m {{ n.metodo }}">{{ n.metodo }}</span>}{{ n.nombre }}</div>
          @if (n.descripcion) { <div class="nd">{{ n.descripcion }}</div> }
          @if (n.filas.length) {
            <div class="filas mono">
              @for (f of n.filas; track f.id) { <div class="fila st-{{ f.estado }}">@if (f.metodo) {<span class="m {{ f.metodo }}">{{ f.metodo }}</span>}{{ f.texto }}</div> }
            </div>
          }
          @for (l of n.lineas; track $index) { <div class="ln {{ l.clase ?? '' }}">{{ l.texto }}</div> }
          }
          @if (n.contenedor) { <div class="ent">Entrar · {{ n.hijos }} {{ n.hijos === 1 ? 'elemento' : 'elementos' }} (doble clic)</div> }
        </div>
      </ng-template>
    </ejs-diagram>
    <div class="remotos" aria-hidden="true">
      @for (m of marcos(); track m.id + m.color) {
        <div class="marco" [class.editando]="!!m.editando" [style.--c]="'var(--presencia-' + m.color + ')'" [style.width.px]="m.w" [style.height.px]="m.h" [style.transform]="'translate(' + m.x + 'px,' + m.y + 'px)'">
          @if (m.editando) { <span>{{ m.editando }} editando</span> }
        </div>
      }
      @for (c of cursoresEnPantalla(); track c.usuarioId) {
        <div class="cur" [style.--c]="'var(--presencia-' + c.color + ')'" [style.transform]="'translate(' + c.x + 'px,' + c.y + 'px)'">
          <svg width="16" height="20" viewBox="0 0 16 20"><path d="M1 1v15l4-4 3 7 3-1-3-7h6z" fill="var(--cursor-relleno)" stroke="var(--c)" stroke-width="1.2" stroke-linejoin="round" /></svg>
          <span>{{ c.nombre }}</span>
        </div>
      }
    </div>
    @if (tip(); as t) { <div class="tip" role="tooltip" [style.left.px]="t.x" [style.top.px]="t.y">{{ t.texto }}</div> }
    @if (mensajeVacio() && !nodos().length) { <div class="vacio">{{ mensajeVacio() }}</div> }
    <div class="hint">Arrastra el fondo para moverte · Ctrl + rueda para zoom · doble clic en una caja para entrar</div>
    <div class="zoom" role="group" aria-label="Zoom">
      <button type="button" aria-label="Alejar" (click)="zoom(1 / 1.2)">−</button>
      <span>{{ porcentaje() }}%</span>
      <button type="button" aria-label="Acercar" (click)="zoom(1.2)">+</button>
      <button type="button" (click)="encuadrar()">Encuadrar</button>
      @if (ordenable() && nodos().length) {
        <button type="button" popovertarget="menu-orden" [disabled]="ordenando()">Ordenar <span aria-hidden="true">▾</span></button>
        <div id="menu-orden" class="menu-orden" popover="auto" #menuOrden>
          <button type="button" (click)="menuOrden.hidePopover(); ordenar()" title="Separa las cajas encimadas y recalcula las flechas para que ninguna pase por encima de una caja">Separar encimadas</button>
          <button type="button" (click)="menuOrden.hidePopover(); porOrdenar.set('columnas')">Por columnas</button>
          @if (contenedor() === null) { <button type="button" (click)="menuOrden.hidePopover(); porOrdenar.set('cebolla')">Cebolla</button> }
        </div>
      }
    </div>
    @if (porOrdenar(); as m) {
      <app-confirmar titulo="Ordenar por capas" texto="Reacomoda todas las cajas de este nivel; se pierde la posición que les diste a mano." boton="Ordenar"
        (aceptar)="porOrdenar.set(null); ordenar(m)" (cerrar)="porOrdenar.set(null)" />
    }
    @if (ordenando()) { <div class="ordenando" role="status" aria-label="Ordenando flechas"><span class="spinner"></span></div> }
  `,
})
export class DiagramaComponent {
  readonly nodos = input.required<NodoVista[]>();
  readonly flechas = input.required<FlechaVista[]>();
  readonly posiciones = input.required<Posiciones>();
  readonly editable = input(false);
  /// Arrastrar cajas y tramos de flecha (solo vista). Puede valer true aunque `editable` sea false.
  readonly ordenable = input(false);
  /// Tipo del contenedor del nivel (null = raíz): elige la tabla de capas; la cebolla es solo de la raíz.
  readonly contenedor = input<string | null>(null);
  /// Clave de la vista (pan y zoom) en localStorage: una por diseño y nivel.
  readonly claveVista = input.required<string>();
  readonly seleccionado = input<string | null>(null);
  readonly mensajeVacio = input('');
  /// Lado elegido para cada extremo de flecha en este nivel (vista.layout.puertos).
  readonly puertos = input<Puertos>({});
  /// Tramos movidos a mano por flecha (vista.layout.tramos). No dispara reconstrucción: se leen al construir.
  readonly tramos = input<Tramos>({});
  /// Posición de cada etiqueta a lo largo de su flecha (vista.layout.etiquetas). Como los tramos, se lee al construir.
  readonly etiquetas = input<Etiquetas>({});

  readonly seleccionar = output<{ tipo: 'nodo' | 'flecha'; id: string } | null>();
  readonly entrar = output<string>();
  readonly movido = output<Posiciones>();
  readonly tramosMovidos = output<Tramos>();
  readonly etiquetasMovidas = output<Etiquetas>();
  readonly conectar = output<Conexion>();
  /// El extremo de una flecha se dejó en otro lado de la misma caja.
  readonly moverExtremo = output<{ flecha: string; extremo: 'o' | 'd'; lado: Lado }>();
  /// Un tipo de la paleta soltado sobre el lienzo, en coordenadas del diagrama.
  readonly soltar = output<{ tipo: string; x: number; y: number }>();
  /// Se está arrastrando una caja (hasta que se guarda su posición): lo que llega de otras personas espera a que termine.
  readonly enArrastre = output<boolean>();
  /// Presencia en vivo: cursores y selección de otras personas en este nivel.
  readonly remotos = input<CursorRemoto[]>([]);
  /// `editando`: nombre de quien edita esa caja (marco sólido con etiqueta); null = solo la tiene seleccionada (punteado).
  readonly seleccionAjena = input<{ id: string; color: number; editando: string | null }[]>([]);
  /// Puntero propio y caja arrastrada, en coordenadas del diagrama (x, y: esquina superior izquierda de la caja).
  readonly cursor = output<{ x: number; y: number }>();
  readonly arrastre = output<{ id: string; x: number; y: number }>();

  /// Zoom y desplazamiento del lienzo; `cuadro` sube cuando las cajas se mueven, para recalcular los marcos.
  private readonly vista = signal({ z: 1, h: 0, v: 0 });
  private readonly cuadro = signal(0);
  readonly cursoresEnPantalla = computed(() => {
    const { z, h, v } = this.vista();
    return this.remotos().map(c => ({ ...c, x: c.x * z - h, y: c.y * z - v }));
  });
  readonly marcos = computed(() => {
    this.cuadro();
    const { z, h, v } = this.vista();
    if (!this.listo()) return [];
    const tabla = this.d().nameTable as Record<string, NodeModel>;
    return this.seleccionAjena().flatMap(s => {
      const n = tabla[aDiagrama(s.id)];
      if (n?.offsetX == null || n.offsetY == null || !n.width || !n.height) return [];
      return [{ id: s.id, color: s.color, editando: s.editando, x: (n.offsetX - n.width / 2) * z - h - 4, y: (n.offsetY - n.height / 2) * z - v - 4, w: n.width * z + 8, h: n.height * z + 8 }];
    });
  });

  private readonly d = viewChild.required<DiagramComponent>('d');
  private readonly host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
  private readonly tema = inject(TemaService);
  readonly listo = signal(false);
  readonly porcentaje = signal(100);
  readonly ordenando = signal(false);
  /// Modo por capas elegido en el menú Ordenar, a la espera de confirmación.
  readonly porOrdenar = signal<ModoOrden | null>(null);
  /// Aviso de disputa al pasar el mouse (en el panel también se ve, al seleccionar).
  readonly tip = signal<{ texto: string; x: number; y: number } | null>(null);

  readonly restricciones = DiagramConstraints.Default & ~DiagramConstraints.UndoRedo;
  readonly herramientas = DiagramTools.SingleSelect | DiagramTools.ZoomPan;
  readonly sinGrilla = SnapConstraints.None;
  // ResizeAll se deja: Syncfusion lo exige para arrastrar extremos y tramos de flecha. Las cajas esconden sus tiradores con HideThumbs.
  readonly seleccionConExtremos = SelectorConstraints.All & ~SelectorConstraints.Rotate;
  readonly seleccionSinTiradores = this.seleccionConExtremos & ~(SelectorConstraints.ConnectorSourceThumb | SelectorConstraints.ConnectorTargetThumb);

  private construyendo = false;
  private arrastrando = false;
  private claveActual = '';
  private pendientesMover: Posiciones = {};
  private moverT?: ReturnType<typeof setTimeout>;
  private vistaT?: ReturnType<typeof setTimeout>;

  constructor() {
    // Syncfusion no deja tomar etiquetas con el pan activo: se apaga solo mientras se presiona sobre una (fase de captura,
    // antes que el diagrama) y se vuelve a prender al soltar.
    this.host.addEventListener('pointermove', (e: PointerEvent) => {
      const r = this.host.getBoundingClientRect(), { z, h, v } = this.vista();
      this.cursor.emit({ x: Math.round((e.clientX - r.left + h) / z), y: Math.round((e.clientY - r.top + v) / z) });
    });
    this.host.addEventListener('pointerdown', (e: PointerEvent) => {
      const id = (e.target as Element).closest('[id^="f_"]')?.id ?? '';
      const enEtiqueta = this.ordenable() && this.d().connectors.some(c => c.annotations?.[0]?.id && id.startsWith(`${c.id}_${c.annotations[0].id}`));
      this.d().tool = enEtiqueta ? DiagramTools.SingleSelect : this.herramientas;
    }, { capture: true });
    effect(() => {
      const nodos = this.nodos(), flechas = this.flechas(), editable = this.editable(), clave = this.claveVista();
      this.puertos();
      this.ordenable();
      this.tema.tema(); // los colores se leen al construir: cambiar de tema redibuja
      if (!this.listo()) return;
      untracked(() => this.reconstruir());
    });
    effect(() => {
      const id = this.seleccionado();
      if (this.listo()) untracked(() => this.marcar(id));
    });
    // Posiciones que cambian sin reconstruir (lo que movió otra persona): se mueven las cajas en su lugar.
    effect(() => {
      const pos = this.posiciones();
      if (this.listo()) untracked(() => this.ubicar(pos));
    });
  }

  /// Redibuja desde el modelo (p. ej. tramos o etiquetas que movió otra persona, que no disparan reconstrucción).
  redibujar() { if (!this.arrastrando) this.reconstruir(); }

  private ubicar(pos: Posiciones) {
    if (this.arrastrando) return;
    for (const n of this.d().nodes) {
      const p = n.id ? pos[deDiagrama(n.id)] : undefined;
      if (!p) continue;
      const x = p.x + (n.width ?? 0) / 2, y = p.y + (n.height ?? 0) / 2;
      if (n.offsetX !== x || n.offsetY !== y) { n.offsetX = x; n.offsetY = y; }
    }
    this.d().dataBind();
    this.cuadro.update(c => c + 1);
  }

  /// Otra persona arrastra una caja: se la ve moverse. La posición final llega al guardar (posiciones).
  moverRemoto(id: string, x: number, y: number) {
    const n = this.listo() && !this.arrastrando ? (this.d().nameTable as Record<string, NodeModel>)[aDiagrama(id)] : undefined;
    if (!n) return;
    n.offsetX = x + (n.width ?? 0) / 2;
    n.offsetY = y + (n.height ?? 0) / 2;
    this.d().dataBind();
    this.cuadro.update(c => c + 1);
  }

  private reconstruir() { this.construir(this.nodos(), this.flechas(), this.posiciones(), this.editable(), this.claveVista()); }

  private construir(nodos: NodoVista[], flechas: FlechaVista[], pos: Posiciones, editable: boolean, clave: string) {
    const d = this.d();
    const c = this.colores();
    this.construyendo = true;
    this.tip.set(null);
    try {
      d.clearSelection();
      d.clear();
      for (const n of nodos) d.add(this.nodo(n, pos[n.id] ?? { x: 0, y: 0 }, editable, c));
      for (const f of flechas) d.add(this.flecha(f, c, editable));
    } finally {
      this.construyendo = false;
    }
    if (clave !== this.claveActual) {
      this.claveActual = clave;
      this.restaurarVista(clave);
    }
    this.marcar(this.seleccionado());
    this.cuadro.update(c => c + 1);
  }

  private nodo(n: NodoVista, p: { x: number; y: number }, editable: boolean, c: Record<string, string>): NodeModel {
    const conectar = editable ? PortConstraints.Default | PortConstraints.Draw : PortConstraints.None;
    const ports: PointPortModel[] = n.filas.map(f => ({
      id: 'e_' + f.id, offset: { x: 1, y: f.y / n.alto }, shape: 'Circle', width: 10, height: 10,
      visibility: editable ? PortVisibility.Visible : PortVisibility.Hidden, constraints: editable ? conectar : PortConstraints.Default,
      style: { fill: c['surface'], strokeColor: c['accent'], strokeWidth: 2 },
    }));
    ports.push({
      id: 'p_' + n.id, offset: { x: 1, y: n.filas.length ? (n.alto - 16) / n.alto : 0.5 }, shape: 'Circle', width: 16, height: 16,
      visibility: editable ? PortVisibility.Visible : PortVisibility.Hidden, constraints: conectar,
      style: { fill: c['surface'], strokeColor: c['accent'], strokeWidth: 2 },
    });
    // Solo aparecen al arrastrar el extremo de una flecha (o al pasar por encima), para no ensuciar la caja.
    for (const l of LADOS) ports.push({
      id: `${l.lado}_${n.id}`, offset: { x: l.x, y: l.y }, shape: 'Circle', width: 10, height: 10,
      visibility: editable ? PortVisibility.Connect | PortVisibility.Hover : PortVisibility.Hidden, constraints: PortConstraints.Default,
      style: { fill: c['surface'], strokeColor: c['accent'], strokeWidth: 2 },
    });
    return {
      id: aDiagrama(n.id), width: n.ancho, height: n.alto, offsetX: p.x + n.ancho / 2, offsetY: p.y + n.alto / 2,
      shape: { type: 'HTML' }, addInfo: n as unknown as object, ports,
      style: { fill: 'transparent', strokeWidth: 0 },
      constraints: NodeConstraints.Select | NodeConstraints.PointerEvents | NodeConstraints.InConnect | NodeConstraints.OutConnect | NodeConstraints.HideThumbs | (this.ordenable() ? NodeConstraints.Drag : 0),
    };
  }

  private flecha(f: FlechaVista, c: Record<string, string>, editable: boolean): ConnectorModel {
    const lados = this.puertos()[f.id] ?? {};
    const color = f.estado === 'nuevo' ? c['new'] : f.estado === 'baja' ? c['del'] : c['ink'];
    return {
      // Siempre a un puerto fijo (por defecto sale por la derecha y entra por la izquierda): sin puerto, Syncfusion
      // elige el lado más cercano y lo recalcula en cada movimiento. El lado solo cambia si el usuario arrastra el extremo.
      id: f.id, sourceID: aDiagrama(f.origen), sourcePortID: lados.o ? `${lados.o}_${f.origen}` : f.puertoOrigen ? 'e_' + f.puertoOrigen : 'p_' + f.origen,
      targetID: aDiagrama(f.destino), targetPortID: `${lados.d ?? 'l'}_${f.destino}`,
      type: 'Orthogonal', cornerRadius: 6, segments: this.tramos()[f.id]?.map(t => ({ type: 'Orthogonal', ...t }) as OrthogonalSegmentModel),
      style: { strokeColor: color, strokeWidth: 1.6, strokeDashArray: f.asincrona ? '6 5' : '' },
      targetDecorator: { shape: 'Arrow', width: 9, height: 9, style: { fill: color, strokeColor: color } },
      annotations: [{
        // Espacios duros: Syncfusion no da padding (ni borde) al fondo de la etiqueta.
        content: ` ${f.etiqueta} `, offset: this.etiquetas()[f.id]?.offset ?? 0.5,
        margin: { left: this.etiquetas()[f.id]?.x ?? 0, top: this.etiquetas()[f.id]?.y ?? 0 },
        // Con "ordenable" se arrastra libre (sin editar el texto): así se separan etiquetas encimadas.
        constraints: AnnotationConstraints.ReadOnly | (this.ordenable() ? AnnotationConstraints.Select | AnnotationConstraints.Drag : 0),
        style: { fontSize: 12, fontFamily: 'Geist, system-ui, sans-serif', color: c['ink'], fill: c['etiqueta'], textWrapping: 'NoWrap', textDecoration: f.estado === 'baja' ? 'LineThrough' : 'None' },
      }],
      constraints: ConnectorConstraints.Select | ConnectorConstraints.PointerEvents
        | (editable ? ConnectorConstraints.DragSourceEnd | ConnectorConstraints.DragTargetEnd : 0)
        | (this.ordenable() ? ConnectorConstraints.DragSegmentThumb : 0),
    };
  }

  /// Los tokens usan light-dark(): se resuelven a un color concreto pidiéndoselos a un elemento.
  private colores(): Record<string, string> {
    const el = document.createElement('span');
    this.host.appendChild(el);
    const out: Record<string, string> = {};
    for (const t of ['ink', 'new', 'del', 'surface', 'accent', 'etiqueta']) { el.style.color = `var(--${t})`; out[t] = getComputedStyle(el).color; }
    el.remove();
    return out;
  }

  private marcar(id: string | null) {
    const d = this.d();
    const obj = id ? (d.nameTable as Record<string, NodeModel | ConnectorModel>)[aDiagrama(id)] : undefined;
    const actual = [...(d.selectedItems.nodes ?? []), ...(d.selectedItems.connectors ?? [])].map(x => deDiagrama(x.id ?? ''));
    if (obj ? actual.length === 1 && actual[0] === id : !actual.length) return;
    this.construyendo = true;
    try { if (obj) d.select([obj]); else d.clearSelection(); } finally { this.construyendo = false; }
  }

  alSeleccionar(e: ISelectionChangeEventArgs) {
    if (this.construyendo || e.state !== 'Changed') return;
    const x = e.newValue[0] as (NodeModel & ConnectorModel) | undefined;
    if (!x?.id) { this.seleccionar.emit(null); return; }
    this.seleccionar.emit({ tipo: 'sourceID' in x ? 'flecha' : 'nodo', id: deDiagrama(x.id) });
  }

  alEntrar(e: IMouseEventArgs) {
    const n = e.actualObject as NodeModel | undefined;
    const texto = (n?.addInfo as NodoVista | undefined)?.disputa;
    if (!texto || n?.offsetX == null || n.offsetY == null) return;
    const s = this.d().scrollSettings, z = s.currentZoom ?? 1;
    this.tip.set({ texto, x: n.offsetX * z - (s.horizontalOffset ?? 0), y: (n.offsetY - (n.height ?? 0) / 2) * z - (s.verticalOffset ?? 0) });
  }

  alDobleClic(e: IDoubleClickEventArgs) {
    // Syncfusion marca "editando texto" en todo doble clic, aunque la etiqueta sea ReadOnly y no abra caja de texto:
    // sin esto el diagrama queda esperando una edición que nunca llega.
    const d = this.d();
    if (d.textEditing && !document.getElementById(d.element.id + '_editBox')) d.textEditing = false;
    const s = e.source as { id?: string; nodes?: NodeModel[] };
    const id = deDiagrama(s.nodes?.[0]?.id ?? s.id ?? '');
    if (id && this.nodos().some(n => n.id === id)) this.entrar.emit(id);
  }

  alMover(e: IDraggingEventArgs) {
    const d = this.d();
    if (e.state === 'Start' && !this.arrastrando) { this.arrastrando = true; this.enArrastre.emit(true); }
    // En Progress, newValue trae solo el centro; el tamaño sale de la caja (source es el selector o la caja misma).
    const s = e.newValue, n = (e.source?.nodes?.length === 1 ? e.source.nodes[0] : e.source) as NodeModel | undefined;
    if (e.state === 'Progress' && n?.id?.startsWith('n_') && s?.offsetX != null && s.offsetY != null)
      this.arrastre.emit({ id: deDiagrama(n.id), x: Math.round(s.offsetX - (n.width ?? 0) / 2), y: Math.round(s.offsetY - (n.height ?? 0) / 2) });
    this.cuadro.update(c => c + 1);
    if (e.state !== 'Completed') return;
    for (const n of d.nodes) {
      if (!n.id || n.offsetX == null || n.offsetY == null) continue;
      const x = Math.round(n.offsetX - (n.width ?? 0) / 2), y = Math.round(n.offsetY - (n.height ?? 0) / 2);
      const id = deDiagrama(n.id), antes = this.posiciones()[id];
      if (!antes || antes.x !== x || antes.y !== y) this.pendientesMover[id] = { x, y };
    }
    clearTimeout(this.moverT);
    this.moverT = setTimeout(() => {
      const p = this.pendientesMover;
      this.pendientesMover = {};
      if (Object.keys(p).length) this.movido.emit(p);
      // Al mover una caja Syncfusion ajusta los tramos de sus flechas a mano: se guardan como quedaron.
      const t: Tramos = {};
      for (const id of Object.keys(this.tramos())) { const c = this.d().getObject(id) as ConnectorModel | undefined; if (c) t[id] = this.tramosDe(c); }
      if (Object.keys(t).length) this.tramosMovidos.emit(t);
      this.arrastrando = false;
      this.enArrastre.emit(false);
    }, 500);
  }

  alMoverTramo(e: ISegmentChangeEventArgs) {
    if (e.state === 'Completed' && e.source.id) this.tramosMovidos.emit({ [e.source.id]: this.tramosDe(e.source) });
  }

  /// Syncfusion no avisa al soltar una etiqueta: al levantar el puntero se compara cada una con lo guardado.
  alSoltarEtiqueta() {
    if (this.d().tool !== this.herramientas) this.d().tool = this.herramientas;
    if (!this.ordenable()) return;
    const guardadas = this.etiquetas(), t: Etiquetas = {};
    for (const c of this.d().connectors) {
      const a = c.annotations?.[0];
      if (!c.id || typeof a?.offset !== 'number') continue;
      const e = { offset: Math.round(a.offset * 1000) / 1000, x: Math.round(a.margin?.left ?? 0), y: Math.round(a.margin?.top ?? 0) };
      const g = guardadas[c.id] ?? { offset: 0.5, x: 0, y: 0 };
      if (e.offset !== g.offset || e.x !== g.x || e.y !== g.y) t[c.id] = e;
    }
    if (Object.keys(t).length) this.etiquetasMovidas.emit(t);
  }

  private tramosDe(c: ConnectorModel) {
    return ((c.segments ?? []) as OrthogonalSegmentModel[]).map(s => ({ direction: s.direction!, length: s.length ?? null }));
  }

  /// Un conector dibujado desde un puerto se traduce en "conectar" y se quita: lo dibuja de nuevo la recarga.
  /// Cualquier otra alta que no haga el código (pegar, por ejemplo) se cancela.
  alCambiarColeccion(e: ICollectionChangeEventArgs) {
    if (this.construyendo || e.type !== 'Addition') return;
    const c = e.element as ConnectorModel;
    const esConector = 'sourceID' in c || 'targetID' in c;
    if (!esConector) { if (e.state === 'Changing') e.cancel = true; return; }
    if (e.state !== 'Changed') return;
    const origen = c.sourcePortID?.startsWith('e_') ? c.sourcePortID.slice(2) : c.sourceID && deDiagrama(c.sourceID);
    const destino = c.targetID && deDiagrama(c.targetID);
    setTimeout(() => { this.construyendo = true; try { this.d().remove(c); } finally { this.construyendo = false; } });
    if (origen && destino && origen !== destino) this.conectar.emit({ origen, destino });
  }

  /// La flecha que se dibuja desde un puerto nace negra por defecto (invisible en modo oscuro): se pinta con el acento.
  readonly conectorEnDibujo = (obj: ConnectorModel): ConnectorModel => {
    if (obj.id?.startsWith('f_')) return obj;
    const c = this.colores()['accent'];
    return { style: { strokeColor: c, strokeWidth: 1.6 }, targetDecorator: { shape: 'Arrow', style: { fill: c, strokeColor: c } } };
  };

  /// Extremo de flecha soltado: si quedó en un lado de la misma caja se guarda ese lado; si no (otra caja, el vacío),
  /// se descarta. Siempre se redibuja desde el modelo: la flecha nunca cambia de origen ni de destino desde aquí.
  alMoverExtremo(e: IEndChangeEventArgs, extremo: 'o' | 'd') {
    if (e.state !== 'Completed' || !e.connector.id) return;
    // Al arrastrar una caja seleccionada Syncfusion avisa también el cambio de extremo de sus flechas: solo cuenta si la
    // flecha es la seleccionada (sus extremos solo se arrastran así). Si no, el redibujo deshacía el arrastre de la caja.
    if (!this.d().selectedItems.connectors?.some(c => c.id === e.connector.id)) return;
    const f = this.flechas().find(x => x.id === e.connector.id);
    const caja = f && (extremo === 'o' ? f.origen : f.destino);
    const m = /^([tblp])_(.+)$/.exec(e.targetPort ?? '');
    if (f && m && m[2] === caja) this.moverExtremo.emit({ flecha: f.id, extremo, lado: m[1] as Lado });
    setTimeout(() => this.reconstruir());
  }

  alSoltar(e: DragEvent) {
    const tipo = e.dataTransfer?.getData('text/arq-tipo');
    if (!tipo) return;
    e.preventDefault();
    const r = this.host.getBoundingClientRect(), s = this.d().scrollSettings;
    const z = s.currentZoom ?? 1;
    this.soltar.emit({ tipo, x: Math.round((e.clientX - r.left + (s.horizontalOffset ?? 0)) / z), y: Math.round((e.clientY - r.top + (s.verticalOffset ?? 0)) / z) });
  }

  /// Centro visible del lienzo en coordenadas del diagrama (para crear sin arrastrar). En pantalla = diagrama × zoom − offset.
  centro(): { x: number; y: number } {
    const s = this.d().scrollSettings, z = s.currentZoom ?? 1;
    return { x: Math.round((this.host.clientWidth / 2 + (s.horizontalOffset ?? 0)) / z), y: Math.round((this.host.clientHeight / 2 + (s.verticalOffset ?? 0)) / z) };
  }

  zoom(f: number) { this.d().zoom(f); }

  /// Separa las cajas encimadas (lo mínimo), re-traza todas las flechas esquivando las cajas y centra sus etiquetas; lo guarda todo.
  /// Se llama al enrutador a mano, una vez: dejar LineRouting activo en el diagrama cambiaría cómo se mueven las flechas.
  /// Con `modo`, primero reacomoda todo el nivel por capas (sin mirar lo guardado) y sigue igual.
  async ordenar(modo?: ModoOrden) {
    if (this.ordenando() || !this.ordenable()) return;
    this.ordenando.set(true);
    // El enrutado es síncrono y bloquea: se deja pintar el spinner antes de empezar.
    await new Promise(r => requestAnimationFrame(() => setTimeout(r, 30)));
    const inicio = performance.now();
    try {
      const d = this.d(), lr = new LineRouting(), t: Tramos = {}, et: Etiquetas = {};
      // Posiciones tal como están en el lienzo (puede haber movimientos aún sin guardar).
      const actual: Posiciones = modo ? porCapas(this.nodos(), this.flechas(), modo, this.contenedor()) : {};
      if (!modo) for (const n of d.nodes) if (n.id && n.offsetX != null && n.offsetY != null) actual[deDiagrama(n.id)] = { x: Math.round(n.offsetX - (n.width ?? 0) / 2), y: Math.round(n.offsetY - (n.height ?? 0) / 2) };
      const movidas = separar(this.nodos(), actual);
      const aplicar = { ...(modo ? actual : {}), ...movidas };
      for (const [id, q] of Object.entries(aplicar)) {
        const n = d.getObject(aDiagrama(id)) as NodeModel | undefined;
        if (n) { n.offsetX = q.x + (n.width ?? 0) / 2; n.offsetY = q.y + (n.height ?? 0) / 2; }
      }
      if (Object.keys(aplicar).length) d.dataBind();
      // Se guarda todo lo que difiere de lo guardado (incluye un arrastre recién hecho, cuyo guardado diferido se cancela).
      clearTimeout(this.moverT);
      this.pendientesMover = {};
      const guardadas = this.posiciones(), cambios: Posiciones = {};
      for (const [id, q] of Object.entries({ ...actual, ...movidas })) if (q.x !== guardadas[id]?.x || q.y !== guardadas[id]?.y) cambios[id] = q;
      if (Object.keys(cambios).length) this.movido.emit(cambios);
      for (const c of d.connectors) {
        if (!c.id) continue;
        lr.renderVirtualRegion(d, true);
        // El 4.º argumento fuerza el enrutado aunque el diagrama no tenga LineRouting en sus restricciones.
        lr.refreshConnectorSegments(d, c as never, true, true);
        t[c.id] = this.tramosDe(c);
        // Orden general: la etiqueta vuelve al centro de su flecha.
        const a = c.annotations?.[0];
        if (a) { a.offset = 0.5; a.margin = { left: 0, top: 0 }; et[c.id] = { offset: 0.5, x: 0, y: 0 }; }
      }
      d.dataBind();
      if (Object.keys(t).length) this.tramosMovidos.emit(t);
      if (Object.keys(et).length) this.etiquetasMovidas.emit(et);
    } finally {
      // Mínimo visible para que el spinner no sea un parpadeo.
      setTimeout(() => this.ordenando.set(false), Math.max(0, 350 - (performance.now() - inicio)));
    }
  }

  encuadrar() {
    if (!this.nodos().length) return;
    this.d().fitToPage({ mode: 'Page', region: 'Content', margin: { left: 56, right: 56, top: 56, bottom: 56 }, canZoomIn: false });
  }

  alDesplazar() {
    const s = this.d().scrollSettings;
    this.vista.set({ z: s.currentZoom ?? 1, h: s.horizontalOffset ?? 0, v: s.verticalOffset ?? 0 });
    this.tip.set(null);
    this.porcentaje.set(Math.round((s.currentZoom ?? 1) * 100));
    clearTimeout(this.vistaT);
    const clave = this.claveActual;
    this.vistaT = setTimeout(() => {
      if (clave !== this.claveActual) return;
      const v: Vista = { x: s.horizontalOffset ?? 0, y: s.verticalOffset ?? 0, z: s.currentZoom ?? 1 };
      try { localStorage.setItem(clave, JSON.stringify(v)); } catch { /* sin espacio: no es un dato */ }
    }, 300);
  }

  /// Pan y zoom del nivel desde localStorage (lo único que se guarda ahí); sin vista guardada, encuadra.
  private restaurarVista(clave: string) {
    let v: Vista | null = null;
    try { v = JSON.parse(localStorage.getItem(clave) ?? 'null'); } catch { v = null; }
    const d = this.d();
    d.reset();
    if (v && Number.isFinite(v.z) && v.z > 0) { d.zoom(v.z, { x: 0, y: 0 }); d.pan(v.x, v.y); }
    else setTimeout(() => this.encuadrar());
  }
}
