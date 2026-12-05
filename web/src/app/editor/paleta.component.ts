import { Component, computed, inject, output } from '@angular/core';
import { DisenoStore } from './diseno.store';
import { ICONOS, nombreVisible } from './traductor';

/// Tipos que se pueden crear en el nivel visto (catálogo: `raiz` o `hijos` del contenedor). Arrastrar o clic.
@Component({
  selector: 'app-paleta',
  styles: `
    :host { flex: 0 0 190px; padding: 14px; background: var(--surface); border-right: 1px solid var(--line); display: flex; flex-direction: column; gap: 6px; overflow: auto; }
    h2 { margin: 0 0 4px; font-size: 13px; font-weight: 600; color: var(--muted); }
    .ctx { font-size: 12px; color: var(--muted); margin: -2px 0 6px; }
    .pi { display: flex; align-items: center; gap: 10px; min-height: 42px; padding: 0 10px; border: 1px solid var(--c, var(--line)); border-radius: 6px; background: var(--cbg, var(--soft)); font-size: 14px; text-align: left; cursor: grab; }
    .dot { width: 10px; height: 10px; border-radius: 3px; flex: none; background: var(--c); }
    .ico { width: 16px; height: 16px; flex: none; color: var(--c); fill: none; stroke: currentColor; stroke-width: 1.4; stroke-linecap: round; stroke-linejoin: round; }
    p { font-size: 12px; color: var(--muted); margin: 8px 0 0; }
  `,
  template: `
    <h2>Arrastra al lienzo</h2>
    <div class="ctx">{{ contexto() }}</div>
    @for (t of tipos(); track t.clave) {
      <button class="pi tipo-c" type="button" [style.--tipo]="t.color" draggable="true" (dragstart)="$event.dataTransfer?.setData('text/arq-tipo', t.clave)" (click)="elegir.emit(t.clave)">
        @if (t.icono) { <svg class="ico" viewBox="0 0 16 16" aria-hidden="true"><path [attr.d]="t.icono" /></svg> } @else { <span class="dot"></span> }{{ t.etiqueta }}
      </button>
    }
    <p>También puedes hacer clic en un tipo, o usar Ctrl+K para agregar escribiendo.</p>
  `,
})
export class PaletaComponent {
  private readonly store = inject(DisenoStore);
  readonly elegir = output<string>();

  readonly tipos = computed(() => {
    const cat = this.store.catalogo(), nivel = this.store.ruta().at(-1);
    if (!cat) return [];
    return (nivel ? cat.tipos[nivel.tipo]?.hijos ?? [] : cat.raiz).map(k => ({ clave: k, etiqueta: cat.tipos[k]?.etiqueta ?? k, color: cat.tipos[k]?.color ?? '', icono: ICONOS[k] }));
  });
  readonly contexto = computed(() => {
    const n = this.store.ruta().at(-1);
    if (!n) return 'Componentes de arquitectura';
    const motor = n.tipo === 'db' ? (n.props as Record<string, unknown>)['motor'] : null;
    return `Dentro de ${nombreVisible(n)}${motor ? ` (${motor})` : ''}`;
  });
}
