import { Component, ElementRef, afterNextRender, computed, inject, input, output, signal } from '@angular/core';

/// Primer paso del borrado: hay que escribir el nombre exacto del proyecto. El segundo paso es app-confirmar.
@Component({
  selector: 'app-borrar-proyecto',
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  styles: `
    .campo input { width: 100%; }
    .nombre { font-weight: 600; color: var(--ink); }
  `,
  template: `
    <div class="ov" (click)="$event.target === $event.currentTarget ? cerrar.emit() : null">
      <form class="modal sm" role="alertdialog" aria-modal="true" aria-labelledby="bp-t" aria-describedby="bp-d" (submit)="$event.preventDefault(); coincide() && seguir.emit()">
        <div class="mh"><h2 id="bp-t">Borrar {{ nombre() }}</h2></div>
        <div class="mb">
          <p id="bp-d" class="empty">Se borran el proyecto, sus diseños, sus piezas y toda su historia. En otros proyectos se borra lo que use sus piezas. No se puede deshacer.</p>
          <label class="campo">
            <span>Escribe <span class="nombre">{{ nombre() }}</span> para confirmar</span>
            <input name="confirmacion" autocomplete="off" spellcheck="false" [value]="escrito()" (input)="escrito.set(valor($event))" />
          </label>
        </div>
        <div class="mf">
          <button type="button" class="btn" (click)="cerrar.emit()">Cancelar</button>
          <button type="submit" class="btn danger" [disabled]="!coincide()">Continuar</button>
        </div>
      </form>
    </div>
  `,
})
export class BorrarProyectoDialog {
  readonly nombre = input.required<string>();
  readonly seguir = output<void>();
  readonly cerrar = output<void>();
  readonly escrito = signal('');
  readonly coincide = computed(() => this.escrito().trim() === this.nombre());

  constructor() {
    const el = inject(ElementRef<HTMLElement>);
    afterNextRender(() => el.nativeElement.querySelector('input')?.focus());
  }

  valor(e: Event) { return (e.target as HTMLInputElement).value; }
}
