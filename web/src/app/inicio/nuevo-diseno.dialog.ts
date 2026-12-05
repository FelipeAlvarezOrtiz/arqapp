import { Component, ElementRef, afterNextRender, inject, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../api/api';
import { apiProyectosIdDisenosPost } from '../api/fn/api/api-proyectos-id-disenos-post';
import { ProyectoResumen } from '../api/models';
import { mensajeError } from '../core/sesion.service';

@Component({
  selector: 'app-nuevo-diseno',
  imports: [FormsModule],
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  template: `
    <div class="ov" (click)="$event.target === $event.currentTarget && cerrar.emit()">
      <form class="modal sm" (ngSubmit)="crear()" role="dialog" aria-modal="true" aria-labelledby="nd-t">
        <div class="mh">
          <h2 id="nd-t">Nuevo diseño · {{ proyecto().nombre }}</h2>
          <p>{{ proyecto().vigente ? 'Copia el mapa vigente (' + (proyecto().vigente!.codigo ?? 'sin código') + '); todo parte como existente.' : 'El proyecto aún no tiene nada desplegado: el diseño parte vacío.' }}</p>
        </div>
        <div class="mb">
          <label><span class="req">Nombre</span><input #nombreEl name="nombre" [(ngModel)]="nombre" required placeholder="ej: Integración de pagos" /></label>
          @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        </div>
        <div class="mf">
          <button type="button" class="btn" (click)="cerrar.emit()">Cancelar</button>
          <button class="btn pri" [disabled]="ocupado() || !nombre.trim()">Crear diseño</button>
        </div>
      </form>
    </div>
  `,
})
export class NuevoDisenoDialog {
  private readonly api = inject(Api);
  readonly proyecto = input.required<ProyectoResumen>();
  readonly cerrar = output<void>();
  readonly creado = output<string>();
  private readonly nombreEl = viewChild<ElementRef<HTMLInputElement>>('nombreEl');

  nombre = '';
  readonly ocupado = signal(false);
  readonly error = signal('');

  constructor() { afterNextRender(() => this.nombreEl()?.nativeElement.focus()); }

  async crear() {
    this.ocupado.set(true);
    this.error.set('');
    try {
      const r = await this.api.invoke(apiProyectosIdDisenosPost, { id: this.proyecto().id, body: { nombre: this.nombre.trim() } });
      this.creado.emit(r.disenoId);
    } catch (e) {
      this.error.set(mensajeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
