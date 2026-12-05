import { Component, output } from '@angular/core';
import { BuscadorComponent } from '../catalogo/buscador.component';

/// Agrega al diseño una pieza que ya existe en el catálogo (llega con su API y su función de BD, nada más).
@Component({
  selector: 'app-agregar-catalogo',
  imports: [BuscadorComponent],
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  template: `
    <div class="ov" (click)="$event.target === $event.currentTarget && cerrar.emit()">
      <div class="modal" style="width:min(760px,100%)" role="dialog" aria-modal="true" aria-labelledby="ac-t">
        <div class="mh"><h2 id="ac-t">Agregar del catálogo</h2><p>Busca una pieza que ya existe en otro sistema y úsala aquí en vez de duplicarla.</p></div>
        <div class="mb"><app-buscador accion="Agregar" (elegir)="agregar.emit($event)" /></div>
        <div class="mf"><button type="button" class="btn" (click)="cerrar.emit()">Cerrar</button></div>
      </div>
    </div>
  `,
})
export class AgregarCatalogoDialog {
  readonly agregar = output<string>();
  readonly cerrar = output<void>();
}
