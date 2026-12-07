import { Directive, ElementRef, afterNextRender, inject } from '@angular/core';

/// Abre un `<dialog>` como modal al aparecer (lo monta un @if). El navegador da el foco inicial (`autofocus`), Esc,
/// el fondo inerte y la vuelta del foco al cerrar. Esc no sigue hacia arriba: cierra el diálogo, no el panel que lo contiene.
@Directive({
  selector: 'dialog[appModal]',
  host: { '(keydown.escape)': '$event.stopPropagation()' },
})
export class ModalDirective {
  constructor() {
    const el = inject<ElementRef<HTMLDialogElement>>(ElementRef);
    afterNextRender(() => el.nativeElement.showModal());
  }
}
