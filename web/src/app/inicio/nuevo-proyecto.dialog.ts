import { Component, inject, output, signal } from '@angular/core';
import { ModalDirective } from '../core/modal.directive';
import { FormsModule } from '@angular/forms';
import { Api } from '../api/api';
import { apiProyectosPost } from '../api/fn/api/api-proyectos-post';
import { CrearProyectoResponse, OrigenProyecto } from '../api/models';
import { mensajeError } from '../core/sesion.service';

@Component({
  selector: 'app-nuevo-proyecto',
  imports: [FormsModule, ModalDirective],
  template: `
    <dialog appModal #dlg class="modal sm" closedby="closerequest" aria-labelledby="np-t" (close)="cerrar.emit()">
      <form (ngSubmit)="crear()">
        <div class="mh"><h1 id="np-t">Nuevo proyecto</h1><p>Un proyecto es un sistema (Emisión, Siniestros…).</p></div>
        <div class="mb">
          <label><span class="req">Nombre</span><input autofocus name="nombre" [(ngModel)]="nombre" required /></label>
          <label>Descripción<textarea name="descripcion" [(ngModel)]="descripcion" rows="2"></textarea></label>
          <fieldset style="border:0;padding:0;margin:0;display:flex;flex-direction:column;gap:6px">
            <legend style="font-size:13px;font-weight:500;margin-bottom:4px">¿Tiene sistema actual (as-is) o es un sistema nuevo?</legend>
            <label class="opcion"><input type="radio" name="origen" value="AsIs" [(ngModel)]="origen" /> Tiene sistema actual (as-is)</label>
            <label class="opcion"><input type="radio" name="origen" value="Nuevo" [(ngModel)]="origen" /> Es un sistema nuevo</label>
          </fieldset>
          <p class="note">{{ origen === 'AsIs' ? 'Se crea un diseño inicial vacío para levantar lo que hoy está en producción.' : 'El primer diseño parte vacío.' }}</p>
          @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        </div>
        <div class="mf">
          <button type="button" class="btn" (click)="dlg.close()">Cancelar</button>
          <button class="btn pri" [disabled]="ocupado() || !nombre.trim()">Crear</button>
        </div>
      </form>
    </dialog>
  `,
})
export class NuevoProyectoDialog {
  private readonly api = inject(Api);
  readonly cerrar = output<void>();
  readonly creado = output<CrearProyectoResponse & { origen: OrigenProyecto }>();

  nombre = '';
  descripcion = '';
  origen: OrigenProyecto = 'AsIs';
  readonly ocupado = signal(false);
  readonly error = signal('');

  async crear() {
    this.ocupado.set(true);
    this.error.set('');
    try {
      const r = await this.api.invoke(apiProyectosPost, { body: { nombre: this.nombre.trim(), descripcion: this.descripcion.trim() || null, origen: this.origen } });
      this.creado.emit({ ...r, origen: this.origen });
    } catch (e) {
      this.error.set(mensajeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
