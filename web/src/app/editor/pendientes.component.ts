import { Component, inject } from '@angular/core';
import { DisenoStore } from './diseno.store';

/// Lo que falta para aprobar (campos obligatorios del catálogo, calculados por la API). Clic → lleva al elemento.
@Component({
  selector: 'app-pendientes',
  host: { 'aria-live': 'polite' },
  styles: `
    :host { display: block; background: var(--surface); border-top: 1px solid var(--line); padding: 10px 16px; max-height: 120px; overflow: auto; }
    h2 { margin: 0 0 8px; font-size: 14px; }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 6px; }
    button { min-height: 34px; padding: 0 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); font-size: 13px; }
  `,
  template: `
    <h2>{{ store.pendientes().length ? 'Pendientes del diseño · ' + store.pendientes().length : 'Sin pendientes' }}</h2>
    <ul>
      @for (p of store.pendientes(); track $index) { <li><button type="button" (click)="store.ir(p.id)">{{ p.texto }}</button></li> }
    </ul>
  `,
})
export class PendientesComponent {
  readonly store = inject(DisenoStore);
}
