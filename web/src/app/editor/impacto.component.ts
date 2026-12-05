import { Component, effect, inject, input, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiCatalogoHostHostGet } from '../api/fn/api/api-catalogo-host-host-get';
import { apiPiezasPiezaIdHistoriaGet } from '../api/fn/api/api-piezas-pieza-id-historia-get';
import { ComponenteDto, PasoHistoria, PiezaCatalogo } from '../api/models';
import { DependientesComponent } from '../catalogo/dependientes.component';
import { etiquetaEstado, fechaCorta } from '../core/estados';
import { mensajeError } from '../core/sesion.service';
import { DisenoStore } from './diseno.store';

type Pestana = 'dependientes' | 'host' | 'historia';

/// Impacto de la pieza seleccionada: quién la usa, qué más vive en su host y cómo cambió DEPLOY a DEPLOY.
@Component({
  selector: 'app-impacto',
  imports: [DependientesComponent],
  styles: `
    :host { display: flex; flex-direction: column; gap: 10px; border-top: 1px solid var(--line); padding-top: 12px; }
    h2 { margin: 0; font-size: 13px; font-weight: 600; color: var(--muted); }
    .tabs { display: flex; gap: 4px; flex-wrap: wrap; }
    .tabs button { min-height: 32px; padding: 0 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-size: 13px; }
    .tabs button[aria-selected=true] { background: var(--accentbg); color: var(--accent); border-color: transparent; font-weight: 600; }
    ol { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; font-size: 13px; }
    ol li { border-left: 3px solid var(--line); padding-left: 8px; display: flex; flex-direction: column; }
    ul { margin: 0; padding-left: 18px; font-size: 13px; }
  `,
  template: `
    <h2>Impacto</h2>
    <div class="tabs" role="tablist">
      <button type="button" role="tab" [attr.aria-selected]="pestana() === 'dependientes'" (click)="pestana.set('dependientes')">Dependientes</button>
      @if (host()) { <button type="button" role="tab" [attr.aria-selected]="pestana() === 'host'" (click)="pestana.set('host')">Mismo host</button> }
      <button type="button" role="tab" [attr.aria-selected]="pestana() === 'historia'" (click)="pestana.set('historia')">Historia</button>
    </div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @switch (pestana()) {
      @case ('dependientes') { <app-dependientes [piezaId]="c().piezaId" [deploy]="store.diseno()?.deploy?.id" /> }
      @case ('host') {
        <ul>
          @for (p of mismoHost(); track p.piezaId) { <li><span class="mono">{{ p.nombre }}</span> <span class="note">{{ p.tipo }} · {{ p.proyectoDueno.nombre }}</span></li> }
          @empty { <li class="empty" style="list-style:none">Nada más en {{ host() }}.</li> }
        </ul>
      }
      @case ('historia') {
        <ol>
          @for (h of historia(); track h.deployId) {
            <li><span><b class="mono">{{ h.codigo ?? h.nombre }}</b> · {{ h.estadoCambio }}</span>
              <span class="note">{{ h.proyecto }} · {{ etiqueta(h.estadoDeploy) }} · {{ fecha(h.desplegadoEn ?? h.fecha) }}</span></li>
          } @empty { <li class="empty">Sin historia todavía.</li> }
        </ol>
      }
    }
    <p class="note">Según lo dibujado o cargado, no según el tráfico real.</p>
  `,
})
export class ImpactoComponent {
  readonly c = input.required<ComponenteDto>();
  readonly store = inject(DisenoStore);
  private readonly api = inject(Api);
  readonly pestana = signal<Pestana>('dependientes');
  readonly historia = signal<PasoHistoria[]>([]);
  readonly mismoHost = signal<PiezaCatalogo[]>([]);
  readonly error = signal('');
  readonly etiqueta = etiquetaEstado;
  readonly fecha = fechaCorta;

  host() { const h = (this.c().props as Record<string, unknown>)['host']; return typeof h === 'string' ? h : ''; }

  constructor() {
    effect(() => {
      const piezaId = this.c().piezaId, host = this.host(), p = this.pestana();
      this.error.set('');
      if (p === 'historia') {
        this.api.invoke(apiPiezasPiezaIdHistoriaGet, { piezaId }).then(h => { if (this.c().piezaId === piezaId) this.historia.set(h); }).catch(e => this.error.set(mensajeError(e)));
      } else if (p === 'host' && host) {
        this.api.invoke(apiCatalogoHostHostGet, { host }).then(r => { if (this.host() === host) this.mismoHost.set(r.filter(x => x.piezaId !== piezaId)); }).catch(e => this.error.set(mensajeError(e)));
      }
    });
    // Si la pieza elegida no tiene host, la pestaña Mismo host deja de existir.
    effect(() => { if (this.pestana() === 'host' && !this.host()) this.pestana.set('dependientes'); });
  }
}
