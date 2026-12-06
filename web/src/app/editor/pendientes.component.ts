import { Component, inject, signal } from '@angular/core';
import { DisenoStore } from './diseno.store';

/// Franja de abajo con dos pestañas: lo que falta para aprobar (campos obligatorios del catálogo) y, si se validó,
/// las observaciones de "Validar arquitectura". Clic → lleva al elemento. Expandible hacia arriba para listas largas.
@Component({
  selector: 'app-pendientes',
  host: { '[class.exp]': 'expandida()' },
  styles: `
    :host { display: flex; flex-direction: column; background: var(--surface); border-top: 1px solid var(--line); max-height: 180px; min-height: 0; }
    :host(.exp) { max-height: 60vh; }
    .cab { display: flex; align-items: center; gap: 16px; padding: 8px 16px 6px; }
    .tabs { display: flex; gap: 4px; flex-wrap: wrap; flex: 1; }
    .tabs button { min-height: 32px; padding: 0 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-size: 13px; }
    .tabs button[aria-selected=true] { background: var(--accentbg); color: var(--accent); border-color: transparent; font-weight: 600; }
    .cuerpo { overflow: auto; padding: 4px 16px 10px; }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 6px; }
    li > button, li > span { display: inline-flex; align-items: center; min-height: 34px; padding: 0 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); font-size: 13px; text-align: left; }
    .vacio { margin: 0; font-size: 13px; color: var(--muted); }
  `,
  template: `
    <div class="cab">
      <div class="tabs" role="tablist" aria-label="Revisión del diseño">
        <button type="button" role="tab" [attr.aria-selected]="store.franja() === 'pendientes'" (click)="store.franja.set('pendientes')">
          Pendientes · {{ store.pendientes().length }}</button>
        @if (store.hallazgos().length) {
          <button id="validacion" type="button" role="tab" [attr.aria-selected]="store.franja() === 'validacion'" (click)="store.franja.set('validacion')">
            Validación · {{ store.hallazgos().length }}</button>
        }
      </div>
      @if (store.franja() === 'validacion') {
        <button class="link" type="button" (click)="cerrarValidacion()">Cerrar validación</button>
      }
      <button class="link" type="button" [attr.aria-expanded]="expandida()" (click)="expandida.set(!expandida())">{{ expandida() ? 'Contraer ▾' : 'Expandir ▴' }}</button>
    </div>
    <!-- aria-live solo en Pendientes: la validación ya se anuncia en los toasts y leer 50 observaciones de nuevo sobra -->
    <div class="cuerpo" role="tabpanel" [attr.aria-live]="store.franja() === 'pendientes' ? 'polite' : null">
      @if (store.franja() === 'validacion') {
        <ul>
          @for (h of store.hallazgos(); track $index) {
            <li>
              @if (h.componenteId; as cid) { <button type="button" title="Ir al componente" (click)="store.ir(cid)">{{ h.texto }}</button> }
              @else { <span>{{ h.texto }}</span> }
            </li>
          }
        </ul>
      } @else if (store.pendientes().length) {
        <ul>
          @for (p of store.pendientes(); track $index) { <li><button type="button" (click)="store.ir(p.id)">{{ p.texto }}</button></li> }
        </ul>
      } @else { <p class="vacio">Sin pendientes: el diseño tiene los datos mínimos para aprobar.</p> }
    </div>
  `,
})
export class PendientesComponent {
  readonly store = inject(DisenoStore);
  readonly expandida = signal(false);

  cerrarValidacion() { this.store.hallazgos.set([]); this.store.toasts.set([]); this.store.franja.set('pendientes'); }
}
