import { Component, input, output } from '@angular/core';
import { Diagnostico } from './validador';

/// Lista de diagnósticos del validador; el clic en uno lo emite para marcarlo en el texto.
@Component({
  selector: 'app-lista-diagnosticos',
  styles: `
    ol { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; max-height: 60vh; overflow: auto; }
    button { display: grid; grid-template-columns: auto 1fr; gap: 2px 8px; width: 100%; text-align: left; padding: 6px 8px; border: 1px solid transparent; border-radius: 6px;
      background: none; color: var(--ink); font-size: 13px; cursor: pointer; }
    button:hover, button:focus-visible { background: var(--soft); border-color: var(--line); }
    .cod { font-family: 'Geist Mono', ui-monospace, monospace; font-weight: 500; }
    .error .cod { color: var(--del); }
    .warning .cod { color: var(--mod); }
    .pos { color: var(--muted); font-size: 12px; }
    .msg { grid-column: 1 / -1; }
  `,
  template: `
    <ol>
      @for (d of diagnosticos(); track $index) {
        <li><button type="button" [class]="d.severity" (click)="elegir.emit(d)">
          <span class="cod">{{ d.code }}</span><span class="pos">{{ d.severity === 'error' ? 'Error' : 'Advertencia' }} · línea {{ d.line }}, columna {{ d.col }}</span>
          <span class="msg">{{ d.message }}</span>
        </button></li>
      }
    </ol>
  `,
})
export class ListaDiagnosticos {
  readonly diagnosticos = input.required<Diagnostico[]>();
  readonly elegir = output<Diagnostico>();
}
