import { Component, computed, inject, signal } from '@angular/core';
import { BloqueoAprobacion, EstadoDeploy } from '../api/models';
import { ConfirmarDialog } from './confirmar.dialog';
import { DisenoStore } from './diseno.store';

interface Transicion { a: EstadoDeploy; texto: string; pri?: boolean; dirigir?: boolean }

/// Transiciones que ofrece la API (CambiarEstado). La API decide; esto solo evita ofrecer lo imposible.
/// `dirigir`: solo el JP del proyecto (o Administrador y Arquitecto).
const TRANSICIONES: Record<EstadoDeploy, Transicion[]> = {
  Borrador: [{ a: 'EnRevision', texto: 'Enviar a revisión', pri: true }],
  EnRevision: [{ a: 'Aprobado', texto: 'Aprobar', pri: true, dirigir: true }, { a: 'Borrador', texto: 'Volver a borrador' }],
  Aprobado: [{ a: 'EnImplementacion', texto: 'Pasar a implementación', pri: true, dirigir: true }, { a: 'Borrador', texto: 'Reabrir', dirigir: true }],
  EnImplementacion: [{ a: 'Desplegado', texto: 'Desplegar', pri: true, dirigir: true }, { a: 'Borrador', texto: 'Reabrir', dirigir: true }],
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
        <span>No se puede {{ ultima().a === 'Desplegado' ? 'confirmar el as-is' : 'aprobar' }} todavía.{{ b.sinCodigo ? ' Falta el código del diseño (DEPLOY-xxxx).' : '' }}{{ store.pendientes().length ? ' Faltan campos obligatorios:' : '' }}</span>
        @if (b.sinCodigo) {
          <form class="cod" (submit)="$event.preventDefault(); guardarCodigo(codigo.value)">
            <label>Código <input #codigo class="mono" required placeholder="DEPLOY-0104" autocomplete="off" /></label>
            <button class="btn pri" type="submit" [disabled]="ocupado()">Guardar y {{ ultima().a === 'Desplegado' ? 'confirmar' : 'aprobar' }}</button>
          </form>
        }
        <ul>
          @for (p of store.pendientes(); track $index) { <li><button type="button" (click)="store.ir(p.id)">{{ p.texto }}</button></li> }
        </ul>
        <button class="link" type="button" style="align-self:flex-start" (click)="bloqueo.set(null)">Cerrar</button>
      </div>
    }
    @if (confirmar(); as t) {
      @if (asIs()) {
        <app-confirmar titulo="Confirmar el as-is" boton="Confirmar" (aceptar)="ejecutar(t)" (cerrar)="confirmar.set(null)"
          texto="El as-is pasa directo a Desplegado, sin revisión: queda en solo lectura, su mapa se vuelve el vigente del proyecto y sus piezas entran al catálogo para que otros sistemas las usen. Revísalo antes. No se puede deshacer." />
      } @else {
        <app-confirmar titulo="Desplegar el diseño" boton="Desplegar" (aceptar)="ejecutar(t)" (cerrar)="confirmar.set(null)"
          texto="El diseño pasa a Desplegado: queda en solo lectura y su mapa se vuelve el vigente del proyecto. No se puede deshacer." />
      }
    }
  `,
})
export class EstadoComponent {
  readonly store = inject(DisenoStore);
  readonly bloqueo = signal<BloqueoAprobacion | null>(null);
  readonly confirmar = signal<Transicion | null>(null);
  readonly ocupado = signal(false);
  readonly visible = computed(() => this.store.permisos().editar);
  /// As-is de un proyecto sin nada desplegado: se puede confirmar directo (la API valida lo mismo que al aprobar).
  readonly asIs = computed(() => !!this.store.diseno()?.asIsPorConfirmar);
  readonly transiciones = computed(() => this.asIs()
    ? [{ a: 'Desplegado', texto: 'Confirmar as-is', pri: true } as Transicion, { ...TRANSICIONES.Borrador[0], pri: false }]
    : TRANSICIONES[this.store.diseno()?.deploy.estado ?? 'Desplegado'].filter(t => !t.dirigir || this.store.permisos().dirigir));
  /// La última transición pedida: si la bloquea el código faltante, "Guardar y …" la reintenta.
  readonly ultima = signal<Transicion>({ a: 'Aprobado', texto: 'Aprobar' });
  readonly desactualizado = computed(() => !!this.store.diseno()?.desactualizado);

  pedir(t: Transicion) {
    if (t.a === 'Desplegado') this.confirmar.set(t); else void this.ejecutar(t);
  }

  async ejecutar(t: Transicion) {
    this.confirmar.set(null);
    this.bloqueo.set(null);
    this.ultima.set(t);
    this.ocupado.set(true);
    try { this.bloqueo.set(await this.store.cambiarEstado(t.a)); } finally { this.ocupado.set(false); }
  }

  async guardarCodigo(codigo: string) {
    if (!codigo.trim() || !(await this.store.ponerCodigo(codigo.trim()))) return;
    await this.ejecutar(this.ultima());
  }
}
