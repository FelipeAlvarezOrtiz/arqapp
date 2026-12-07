import { Component, inject, input, output, signal } from '@angular/core';
import { ModalDirective } from '../core/modal.directive';
import { FormsModule } from '@angular/forms';
import { Api } from '../api/api';
import { apiProyectosIdDisenosPost } from '../api/fn/api/api-proyectos-id-disenos-post';
import { ProyectoResumen } from '../api/models';
import { mensajeError } from '../core/sesion.service';

@Component({
  selector: 'app-nuevo-diseno',
  imports: [FormsModule, ModalDirective],
  template: `
    <dialog appModal #dlg class="modal sm" closedby="closerequest" aria-labelledby="nd-t" (close)="cerrar.emit()">
      <form (ngSubmit)="crear()">
        <div class="mh">
          <h1 id="nd-t">Nuevo diseño · {{ proyecto().nombre }}</h1>
          <p>{{ proyecto().vigente ? 'Copia el mapa vigente (' + (proyecto().vigente!.codigo ?? 'sin código') + '); todo parte como existente.' : 'El proyecto aún no tiene nada desplegado: el diseño parte vacío.' }}</p>
        </div>
        <div class="mb">
          <label><span class="req">Nombre</span><input autofocus name="nombre" [(ngModel)]="nombre" required placeholder="ej: Integración de pagos" /></label>
          @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        </div>
        <div class="mf">
          <button type="button" class="btn" (click)="dlg.close()">Cancelar</button>
          <button class="btn pri" [disabled]="ocupado() || !nombre.trim()">Crear diseño</button>
        </div>
      </form>
    </dialog>
  `,
})
export class NuevoDisenoDialog {
  private readonly api = inject(Api);
  readonly proyecto = input.required<ProyectoResumen>();
  readonly cerrar = output<void>();
  readonly creado = output<string>();

  nombre = '';
  readonly ocupado = signal(false);
  readonly error = signal('');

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
