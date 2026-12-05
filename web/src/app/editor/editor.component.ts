import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { etiquetaEstado } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { DiagramaComponent } from './diagrama.component';
import { DisenoStore } from './diseno.store';
import { Posiciones, posiciones } from './layout';
import { nombreVisible } from './traductor';

const NIVELES = ['Arquitectura', 'Interior del componente', 'Detalle'];

@Component({
  selector: 'app-editor',
  imports: [RouterLink, DiagramaComponent],
  providers: [DisenoStore],
  host: { '(document:keydown)': 'tecla($event)' },
  styles: `
    :host { display: flex; flex-direction: column; height: 100%; }
    .barra { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 8px 16px; background: var(--surface); border-bottom: 1px solid var(--line); }
    .barra h1 { margin: 0; font-size: 16px; font-weight: 600; }
    .sp { flex: 1; }
    .crumbs { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; padding: 8px 16px; background: var(--soft); border-bottom: 1px solid var(--line); font-size: 14px; min-height: 52px; }
    .back { display: inline-flex; align-items: center; gap: 6px; min-height: 36px; padding: 0 12px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-weight: 500; margin-right: 6px; }
    .c { background: none; border: 0; padding: 6px 4px; color: var(--accent); font-size: 14px; }
    .c.cur { color: var(--ink); font-weight: 600; cursor: default; }
    .s, .lvl { color: var(--muted); }
    .lvl { margin-left: auto; font-size: 12px; }
    .ro, .asis { padding: 8px 16px; background: var(--modbg); border-bottom: 1px solid var(--line); font-size: 13px; display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .asis { background: var(--accentbg); }
    .app { display: flex; flex: 1; min-height: 0; }
    .mid { flex: 1; display: flex; flex-direction: column; min-height: 0; }
    app-diagrama { flex: 1; min-height: 0; }
  `,
  template: `
    @if (store.error()) {
      <p class="error" role="alert" style="margin:16px">{{ store.error() }} <a routerLink="/">Volver al inicio</a></p>
    } @else if (store.diseno(); as d) {
      <div class="barra">
        <span class="mono" style="font-weight:600">{{ d.deploy.codigo ?? 'Sin código' }}</span>
        <h1>{{ d.deploy.nombre }}</h1>
        <span class="chip" [class]="d.deploy.estado">{{ estado(d.deploy.estado) }}</span>
        <span class="sp"></span>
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
      </nav>
      @if (store.motivoSoloLectura()) { <div class="ro">{{ store.motivoSoloLectura() }}</div> }
      @if (asis()) {
        <div class="asis">
          Proyecto as-is: puedes cargar lo que hoy está en producción con Claude vía MCP (crea un token en <a routerLink="/perfil">tu perfil</a> y sigue docs/mcp.md), o dibujarlo a mano.
          <button class="link" type="button" (click)="asis.set(false)">Entendido</button>
        </div>
      }
      <div class="app">
        <div class="mid">
          <app-diagrama [nodos]="store.vista().nodos" [flechas]="store.vista().flechas" [posiciones]="layout().posiciones"
            [editable]="store.editable()" [claveVista]="claveVista()" [seleccionado]="store.seleccion()?.id ?? null" [mensajeVacio]="vacio()"
            (seleccionar)="store.seleccion.set($event)" (entrar)="store.entrar($event)" (movido)="mover($event)" />
        </div>
      </div>
    } @else { <p class="empty" style="margin:16px">Cargando…</p> }
    @if (store.aviso()) { <div class="toast" role="status">{{ store.aviso() }}</div> }
  `,
})
export class EditorComponent {
  readonly store = inject(DisenoStore);
  private readonly migas = inject(MigasService);
  readonly id = input.required<string>();

  readonly estado = etiquetaEstado;
  readonly nombre = nombreVisible;
  readonly asis = signal(!!(history.state as { asis?: boolean } | null)?.asis);
  readonly nivelTexto = computed(() => NIVELES[Math.min(this.store.ruta().length, 2)]);
  readonly claveVista = computed(() => `arq-vista-${this.id()}-${this.store.nivel() ?? 'raiz'}`);
  readonly layout = computed(() => posiciones(this.store.vista().nodos, this.store.vista().flechas, this.store.posicionesGuardadas()));
  readonly vacio = computed(() => {
    const nivel = this.store.ruta().at(-1);
    if (!this.store.editable()) return 'Este diseño no tiene contenido en este nivel.';
    return `${nivel ? nombreVisible(nivel) + ' está vacío' : 'El diseño está vacío'}: arrastra un elemento desde la paleta para empezar.`;
  });
  /// Componentes cuya posición calculada ya se guardó en esta apertura (se guarda una sola vez).
  private readonly ordenados = new Set<string>();

  constructor() {
    effect(() => { const id = this.id(); untracked(() => { this.store.nivel.set(null); this.store.seleccion.set(null); void this.store.cargar(id); }); });
    effect(() => { const d = this.store.diseno(); this.migas.migas.set(d ? [d.deploy.codigo ?? d.deploy.nombre] : []); });
    effect(() => {
      const { posiciones: pos, nuevas } = this.layout();
      if (!this.store.editable()) return;
      const sinGuardar = nuevas.filter(id => !this.ordenados.has(id));
      if (!sinGuardar.length) return;
      sinGuardar.forEach(id => this.ordenados.add(id));
      const nivel = untracked(this.store.nivel);
      void this.store.guardarPosiciones(nivel, Object.fromEntries(sinGuardar.map(id => [id, pos[id]])));
    });
  }

  mover(p: Posiciones) { void this.store.guardarPosiciones(this.store.nivel(), p); }

  tecla(e: KeyboardEvent) {
    if ((e.target as HTMLElement | null)?.closest?.('input,textarea,select,.ov')) return;
    if (e.key === 'Escape' && this.store.nivel()) this.store.subir();
  }
}
