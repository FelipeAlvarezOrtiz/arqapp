import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiPiezasPiezaIdDependientesGet } from '../api/fn/api/api-piezas-pieza-id-dependientes-get';
import { Dependiente } from '../api/models';
import { mensajeError } from '../core/sesion.service';

/// Agrupa por sistema (proyecto) conservando el orden en que llegan.
export function agruparPorSistema(ds: Dependiente[]): { proyecto: string; items: Dependiente[] }[] {
  const m = new Map<string, Dependiente[]>();
  for (const d of ds) (m.get(d.proyecto) ?? m.set(d.proyecto, []).get(d.proyecto)!).push(d);
  return [...m].map(([proyecto, items]) => ({ proyecto, items }));
}

/// Quién usa una pieza, por sistema, con interruptor de indirectos. `deploy` suma lo dibujado en un diseño abierto.
@Component({
  selector: 'app-dependientes',
  styles: `
    :host { display: flex; flex-direction: column; gap: 8px; font-size: 13px; }
    h3 { margin: 0; font-size: 13px; }
    ul { margin: 0; padding-left: 18px; }
    label { display: flex; flex-direction: row; gap: 6px; align-items: center; font-weight: 400; }
  `,
  template: `
    <label><input type="checkbox" style="width:auto;min-height:0" [checked]="transitivo()" (change)="transitivo.set(!transitivo())" /> Incluir indirectos</label>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @for (g of grupos(); track g.proyecto) {
      <div>
        <h3>{{ g.proyecto }}</h3>
        <ul>
          @for (d of g.items; track d.piezaId) {
            <li><span class="mono">{{ d.nombre }}</span> <span class="note">{{ d.tipo }} · {{ d.nivel === 1 ? 'directo' : 'nivel ' + d.nivel }}{{ d.tipos.length ? ' · ' + d.tipos.join(', ') : '' }}</span></li>
          }
        </ul>
      </div>
    } @empty { @if (!cargando() && !error()) { <p class="empty">Nadie la usa todavía.</p> } }
    @if (cargando()) { <p class="note">Cargando…</p> }
  `,
})
export class DependientesComponent {
  readonly piezaId = input.required<string>();
  readonly deploy = input<string | undefined>(undefined);
  private readonly api = inject(Api);
  readonly transitivo = signal(false);
  readonly lista = signal<Dependiente[]>([]);
  readonly cargando = signal(false);
  readonly error = signal('');
  readonly grupos = computed(() => agruparPorSistema(this.lista()));

  constructor() {
    effect(() => {
      const piezaId = this.piezaId(), transitivo = this.transitivo(), deploy = this.deploy();
      this.cargando.set(true); this.error.set('');
      this.api.invoke(apiPiezasPiezaIdDependientesGet, { piezaId, transitivo, deploy })
        .then(ds => { if (piezaId === this.piezaId()) this.lista.set(ds); })
        .catch(e => this.error.set(mensajeError(e)))
        .finally(() => this.cargando.set(false));
    });
  }
}
