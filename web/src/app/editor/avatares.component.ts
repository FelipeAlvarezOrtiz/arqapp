import { Component, computed, inject } from '@angular/core';
import { DisenoStore } from './diseno.store';
import { nombreVisible } from './traductor';

/// Quién más tiene abierto el diseño: inicial con el halo de su color; clic = ir a su nivel.
@Component({
  selector: 'app-avatares',
  styles: `
    :host { display: flex; gap: 4px; align-items: center; }
    button { --c: var(--presencia-1); width: 32px; height: 32px; border-radius: 50%; border: 2px solid var(--surface); background: var(--soft); color: var(--ink);
      font-size: 13px; font-weight: 600; box-shadow: 0 0 0 2px var(--c); padding: 0; }
    button.mira { opacity: .6; }
  `,
  template: `
    @for (p of lista(); track p.usuarioId) {
      <button type="button" [style.--c]="'var(--presencia-' + p.color + ')'" [class.mira]="!p.edita" [title]="p.titulo" [attr.aria-label]="p.titulo + '. Ir a su nivel'" (click)="store.irANivel(p.nivel)">{{ p.inicial }}</button>
    }
  `,
})
export class AvataresComponent {
  readonly store = inject(DisenoStore);
  readonly lista = computed(() => {
    const por = this.store.por();
    return this.store.presencia.presentes().map(p => {
      const nivel = p.nivel ? por.get(p.nivel) : undefined;
      return { ...p, inicial: p.nombre.trim().charAt(0).toUpperCase(), titulo: `${p.nombre} · ${nivel ? nombreVisible(nivel) : 'Arquitectura'}${p.edita ? '' : ' (mirando)'}` };
    });
  });
}
