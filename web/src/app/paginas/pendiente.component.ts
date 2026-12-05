import { Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';

/// Marcador de las pantallas de las tareas 4 a 9; cada una lo reemplaza por la suya.
@Component({
  selector: 'app-pendiente',
  template: `<p style="padding:16px;color:var(--muted)">{{ titulo }}: pendiente de construir.</p>`,
})
export class PendienteComponent {
  readonly titulo = inject(ActivatedRoute).snapshot.data['titulo'] ?? '';
}
