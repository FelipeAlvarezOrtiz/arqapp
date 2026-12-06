import { Component, computed, inject, signal } from '@angular/core';
import { BloqueoAprobacion, EstadoDeploy } from '../api/models';
import { puedeEditar } from '../core/permisos';
import { ConfirmarDialog } from './confirmar.dialog';
import { DisenoStore } from './diseno.store';

interface Transicion { a: EstadoDeploy; texto: string; pri?: boolean }

/// Transiciones que ofrece la API (CambiarEstado). La API decide; esto solo evita ofrecer lo imposible.
const TRANSICIONES: Record<EstadoDeploy, Transicion[]> = {
  Borrador: [{ a: 'EnRevision', texto: 'Enviar a revisión', pri: true }],
  EnRevision: [{ a: 'Aprobado', texto: 'Aprobar', pri: true }, { a: 'Borrador', texto: 'Volver a borrador' }],
  Aprobado: [{ a: 'EnImplementacion', texto: 'Pasar a implementación', pri: true }, { a: 'Borrador', texto: 'Reabrir' }],
  EnImplementacion: [{ a: 'Desplegado', texto: 'Desplegar', pri: true }, { a: 'Borrador', texto: 'Reabrir' }],
  Desplegado: [],
};

/// Botones del ciclo de vida del diseño. Un 422 al aprobar lista lo que falta y un clic lleva a cada pendiente.
@Component({
  selector: 'app-estado',
  imports: [ConfirmarDialog],
  styles: `
    :host { display: contents; }
    .bloqueo { flex-basis: 100%; background: var(--modbg); border-radius: 6px; padding: 8px 12px; font-size: 13px; display: flex; flex-direction: column; gap: 6px; }
    .bloqueo ul { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 6px; }
    .bloqueo .cod { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
    .bloqueo .cod input { min-height: 32px; margin-left: 6px; padding: 0 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: inherit; }
    .bloqueo li button { min-height: 32px; padding: 0 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-size: 13px; }
  `,
  template: `
    @if (visible()) {
      @for (t of transiciones(); track t.a) {
        <button type="button" class="btn" [class.pri]="t.pri" [disabled]="ocupado() || (t.a === 'Desplegado' && desactualizado())"
          [title]="t.a === 'Desplegado' && desactualizado() ? 'Otro diseño llegó a producción: actualiza antes de desplegar.' : ''"
          (click)="pedir(t)">{{ t.texto }}</button>
      }
    }
    @if (bloqueo(); as b) {
      <div class="bloqueo" role="alert">
        <span>No se puede aprobar todavía.{{ b.sinCodigo ? ' Falta el código del diseño (DEPLOY-xxxx).' : '' }}{{ store.pendientes().length ? ' Faltan campos obligatorios:' : '' }}</span>
        @if (b.sinCodigo) {
          <form class="cod" (submit)="$event.preventDefault(); guardarCodigo(codigo.value)">
            <label>Código <input #codigo class="mono" required placeholder="DEPLOY-0104" autocomplete="off" /></label>
            <button class="btn pri" type="submit" [disabled]="ocupado()">Guardar y aprobar</button>
          </form>
        }
        <ul>
          @for (p of store.pendientes(); track $index) { <li><button type="button" (click)="store.ir(p.id)">{{ p.texto }}</button></li> }
        </ul>
        <button class="link" type="button" style="align-self:flex-start" (click)="bloqueo.set(null)">Cerrar</button>
      </div>
    }
    @if (confirmar(); as t) {
      <app-confirmar titulo="Desplegar el diseño" boton="Desplegar" (aceptar)="ejecutar(t)" (cerrar)="confirmar.set(null)"
        texto="El diseño pasa a Desplegado: queda en solo lectura y su mapa se vuelve el vigente del proyecto. No se puede deshacer." />
    }
  `,
})
export class EstadoComponent {
  readonly store = inject(DisenoStore);
  readonly bloqueo = signal<BloqueoAprobacion | null>(null);
  readonly confirmar = signal<Transicion | null>(null);
  readonly ocupado = signal(false);
  readonly visible = computed(() => puedeEditar(this.store.rol()));
  readonly transiciones = computed(() => TRANSICIONES[this.store.diseno()?.deploy.estado ?? 'Desplegado']);
  readonly desactualizado = computed(() => !!this.store.diseno()?.desactualizado);

  pedir(t: Transicion) {
    if (t.a === 'Desplegado') this.confirmar.set(t); else void this.ejecutar(t);
  }

  async ejecutar(t: Transicion) {
    this.confirmar.set(null);
    this.bloqueo.set(null);
    this.ocupado.set(true);
    try { this.bloqueo.set(await this.store.cambiarEstado(t.a)); } finally { this.ocupado.set(false); }
  }

  async guardarCodigo(codigo: string) {
    if (!codigo.trim() || !(await this.store.ponerCodigo(codigo.trim()))) return;
    await this.ejecutar({ a: 'Aprobado', texto: 'Aprobar' });
  }
}
