import { Component, input, output } from '@angular/core';

/// Confirmación propia (nunca confirm()).
@Component({
  selector: 'app-confirmar',
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  template: `
    <div class="ov" (click)="$event.target === $event.currentTarget && cerrar.emit()">
      <div class="modal sm" role="alertdialog" aria-modal="true" aria-labelledby="cf-t">
        <div class="mh"><h2 id="cf-t">{{ titulo() }}</h2></div>
        <div class="mb"><p class="empty">{{ texto() }}</p></div>
        <div class="mf">
          <button type="button" class="btn" (click)="cerrar.emit()">Cancelar</button>
          <button type="button" class="btn danger" (click)="aceptar.emit()">{{ boton() }}</button>
        </div>
      </div>
    </div>
  `,
})
export class ConfirmarDialog {
  readonly titulo = input.required<string>();
  readonly texto = input.required<string>();
  readonly boton = input('Eliminar');
  readonly aceptar = output<void>();
  readonly cerrar = output<void>();
}
