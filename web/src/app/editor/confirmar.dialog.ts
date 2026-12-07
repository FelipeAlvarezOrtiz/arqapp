import { Component, input, output } from '@angular/core';
import { ModalDirective } from '../core/modal.directive';

/// Confirmación propia (nunca confirm()).
@Component({
  selector: 'app-confirmar',
  imports: [ModalDirective],
  template: `
    <dialog appModal #dlg class="modal sm" closedby="any" role="alertdialog" aria-labelledby="cf-t" aria-describedby="cf-d" (close)="cerrar.emit()">
      <div class="mh"><h1 id="cf-t">{{ titulo() }}</h1></div>
      <div class="mb"><p id="cf-d" class="empty">{{ texto() }}</p></div>
      <div class="mf">
        <button type="button" class="btn" autofocus (click)="dlg.close()">Cancelar</button>
        <button type="button" class="btn danger" (click)="aceptar.emit()">{{ boton() }}</button>
      </div>
    </dialog>
  `,
})
export class ConfirmarDialog {
  readonly titulo = input.required<string>();
  readonly texto = input.required<string>();
  readonly boton = input('Eliminar');
  readonly aceptar = output<void>();
  readonly cerrar = output<void>();
}
