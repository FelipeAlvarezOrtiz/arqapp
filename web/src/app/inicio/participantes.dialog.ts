import { Component, inject, input, output, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiProyectosIdMiembrosGet } from '../api/fn/api/api-proyectos-id-miembros-get';
import { Participante, ProyectoResumen } from '../api/models';
import { fechaCorta } from '../core/estados';
import { ModalDirective } from '../core/modal.directive';
import { mensajeError } from '../core/sesion.service';

/// Quiénes han sido miembros del proyecto, activos o no: para que quien llega sepa a quién pedir ayuda. Lo ven todos.
@Component({
  selector: 'app-participantes',
  imports: [ModalDirective],
  styles: `
    .mb { min-height: 0; }
    .tabla { overflow: auto; container-type: inline-size; border-radius: 6px; }
    .tabla:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
    table { width: 100%; border-collapse: separate; border-spacing: 0; font-size: 14px; }
    thead { position: sticky; inset-block-start: 0; z-index: 1; background: var(--surface); }
    thead th { text-align: start; font-size: 12px; font-weight: 600; color: var(--muted); padding: 0 8px 6px; }
    tbody th { text-align: start; font-weight: 500; }
    tbody th, td { padding: 8px; border-block-start: 1px solid var(--line); }
    .f { font-size: 13px; color: var(--muted); font-variant-numeric: tabular-nums; white-space: nowrap; }
    .inactivo th, .inactivo td { color: var(--muted); }
    /* Angosto: cada persona como tarjeta, con la etiqueta de cada dato antes del valor. */
    @container (width < 480px) {
      table, thead, tbody, tr, th, td { display: block; }
      thead { display: none; }
      tr { border: 1px solid var(--line); border-radius: 6px; margin-block-end: 8px; }
      tbody th, td { border: 0; padding: 4px 10px; }
      tbody th { padding-block-start: 8px; }
      td[data-l]::before { content: attr(data-l) ": "; color: var(--muted); font-size: 12px; }
    }
  `,
  template: `
    <dialog appModal class="modal" style="width:min(640px,calc(100% - 32px))" closedby="any" aria-labelledby="pt-t" (close)="cerrar.emit()">
      <div class="mh">
        <h1 id="pt-t">Quiénes han participado en {{ proyecto().nombre }}</h1>
        <p>Personas que han sido miembros del proyecto. Si necesitas ayuda, quienes ya no están activos también conocen su historia.</p>
      </div>
      <div class="mb">
        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        @else if (participantes(); as lista) {
          @if (lista.length) {
            <div class="tabla" tabindex="0" role="region" aria-labelledby="pt-t">
              <table>
                <thead><tr><th scope="col">Persona</th><th scope="col">Rol</th><th scope="col">Desde</th><th scope="col">Hasta</th><th scope="col">Estado</th></tr></thead>
                <tbody>
                  @for (p of lista; track p.id) {
                    <tr [class.inactivo]="!p.activo">
                      <th scope="row">{{ p.nombre }}</th>
                      <td data-l="Rol"><span class="chip">{{ p.rol }}</span></td>
                      <td data-l="Desde" class="f">{{ fecha(p.desde) }}</td>
                      <td data-l="Hasta" class="f">{{ p.hasta ? fecha(p.hasta) : '—' }}</td>
                      <td data-l="Estado">@if (p.activo) { <span class="chip Aprobado">Activo</span> } @else { <span class="chip">Inactivo</span> }</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else { <p class="empty">Nadie ha sido miembro todavía: solo Administración y Arquitectura lo han editado.</p> }
        } @else { <p class="empty">Cargando…</p> }
      </div>
      <form method="dialog" class="mf"><button class="btn" autofocus>Cerrar</button></form>
    </dialog>
  `,
})
export class ParticipantesDialog {
  private readonly api = inject(Api);
  readonly proyecto = input.required<ProyectoResumen>();
  readonly cerrar = output<void>();
  readonly participantes = signal<Participante[] | null>(null);
  readonly error = signal('');
  readonly fecha = fechaCorta;
  ngOnInit() {
    this.api.invoke(apiProyectosIdMiembrosGet, { id: this.proyecto().id })
      .then(l => this.participantes.set(l), e => this.error.set(mensajeError(e)));
  }
}
