import { Component, computed, input, output, signal } from '@angular/core';
import { ModalDirective } from '../core/modal.directive';

/// Primer paso del borrado: hay que escribir el nombre exacto del proyecto. El segundo paso es app-confirmar.
@Component({
  selector: 'app-borrar-proyecto',
  imports: [ModalDirective],
  styles: `
    .campo input { width: 100%; }
    .nombre { font-weight: 600; color: var(--ink); }
  `,
  template: `
    <dialog appModal #dlg class="modal sm" closedby="closerequest" role="alertdialog" aria-labelledby="bp-t" aria-describedby="bp-d" (close)="cerrar.emit()">
      <form (submit)="$event.preventDefault(); coincide() && seguir.emit()">
        <div class="mh"><h1 id="bp-t">Borrar {{ nombre() }}</h1></div>
        <div class="mb">
          <p id="bp-d" class="empty">Se borran el proyecto, sus diseños, sus piezas y toda su historia. En otros proyectos se borra lo que use sus piezas. No se puede deshacer.</p>
          <label class="campo">
            <span>Escribe <span class="nombre">{{ nombre() }}</span> para confirmar</span>
            <input autofocus name="confirmacion" autocomplete="off" spellcheck="false" [value]="escrito()" (input)="escrito.set(valor($event))" />
          </label>
        </div>
        <div class="mf">
          <button type="button" class="btn" (click)="dlg.close()">Cancelar</button>
          <button type="submit" class="btn danger" [disabled]="!coincide()">Continuar</button>
        </div>
      </form>
    </dialog>
  `,
})
export class BorrarProyectoDialog {
  readonly nombre = input.required<string>();
  readonly seguir = output<void>();
  readonly cerrar = output<void>();
  readonly escrito = signal('');
  readonly coincide = computed(() => this.escrito().trim() === this.nombre());

  valor(e: Event) { return (e.target as HTMLInputElement).value; }
}
