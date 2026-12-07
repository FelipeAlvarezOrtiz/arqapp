import { Component, output } from '@angular/core';
import { ModalDirective } from '../core/modal.directive';
import { BuscadorComponent } from '../catalogo/buscador.component';

/// Agrega al diseño una pieza que ya existe en el catálogo (llega con su API y su función de BD, nada más).
@Component({
  selector: 'app-agregar-catalogo',
  imports: [BuscadorComponent, ModalDirective],
  template: `
    <dialog appModal #dlg class="modal" style="width:min(760px,calc(100% - 32px))" closedby="any" aria-labelledby="ac-t" (close)="cerrar.emit()">
      <div class="mh"><h1 id="ac-t">Agregar del catálogo</h1><p>Busca una pieza que ya existe en otro sistema y úsala aquí en vez de duplicarla.</p></div>
      <div class="mb"><app-buscador accion="Agregar" (elegir)="agregar.emit($event)" /></div>
      <div class="mf"><button type="button" class="btn" (click)="dlg.close()">Cerrar</button></div>
    </dialog>
  `,
})
export class AgregarCatalogoDialog {
  readonly agregar = output<string>();
  readonly cerrar = output<void>();
}
