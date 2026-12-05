import { Component, input, output } from '@angular/core';
import { PiezaCatalogo } from '../api/models';
import { avisoProyecto } from '../core/estados';

/// Antes de crear, si el catálogo ya tiene una pieza igual: usar la existente o crear igual.
@Component({
  selector: 'app-duplicado',
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  styles: `
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 8px; }
    li { border: 1px solid var(--line); border-radius: 8px; padding: 10px 12px; display: flex; flex-direction: column; gap: 4px; font-size: 14px; }
    .ruta { font-size: 12px; color: var(--muted); }
  `,
  template: `
    <div class="ov" (click)="$event.target === $event.currentTarget && cerrar.emit()">
      <div class="modal" role="dialog" aria-modal="true" aria-labelledby="dup-t">
        <div class="mh"><h2 id="dup-t">Ya existe en el catálogo</h2><p>Usar la pieza existente evita duplicarla y deja visible a quién le pegan los cambios.</p></div>
        <div class="mb">
          <ul>
            @for (p of candidatas(); track p.piezaId) {
              <li>
                <b class="mono">{{ p.nombre }}</b>
                <span class="ruta mono">{{ p.ruta.join(' › ') }}</span>
                <span class="note">De {{ p.proyectoDueno.nombre }}{{ p.deploy?.codigo ? ' · vigente en ' + p.deploy!.codigo : '' }}{{ p.descripcion ? ' · ' + p.descripcion : '' }}</span>
                @if (aviso(p.proyectoDueno); as a) { <span class="note" role="note">⚠ {{ a }}</span> }
                <div><button class="btn pri" type="button" (click)="usar.emit(p.piezaId)">Usar la existente</button></div>
              </li>
            }
          </ul>
        </div>
        <div class="mf">
          <button type="button" class="btn" (click)="cerrar.emit()">Cancelar</button>
          <button type="button" class="btn" (click)="crearIgual.emit()">Crear igual</button>
        </div>
      </div>
    </div>
  `,
})
export class DuplicadoDialog {
  readonly candidatas = input.required<PiezaCatalogo[]>();
  readonly usar = output<string>();
  readonly crearIgual = output<void>();
  readonly cerrar = output<void>();
  readonly aviso = avisoProyecto;
}
