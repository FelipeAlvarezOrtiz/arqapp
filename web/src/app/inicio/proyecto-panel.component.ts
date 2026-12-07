import { Component, ElementRef, afterNextRender, computed, effect, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { apiProyectosIdBajaPut } from '../api/fn/api/api-proyectos-id-baja-put';
import { apiProyectosIdDelete } from '../api/fn/api/api-proyectos-id-delete';
import { apiProyectosIdMiembrosUsuarioIdDelete } from '../api/fn/api/api-proyectos-id-miembros-usuario-id-delete';
import { apiProyectosIdMiembrosUsuarioIdPut } from '../api/fn/api/api-proyectos-id-miembros-usuario-id-put';
import { apiProyectosIdObsolescenciaPut } from '../api/fn/api/api-proyectos-id-obsolescencia-put';
import { apiUsuariosPersonasGet } from '../api/fn/api/api-usuarios-personas-get';
import { MiembroResumen, Persona, ProyectoResumen } from '../api/models';
import { avisoProyecto, diaCorto, etiquetaEstado, fechaCorta } from '../core/estados';
import { dirigeProyecto, editaProyecto } from '../core/permisos';
import { SesionService, mensajeError } from '../core/sesion.service';
import { ConfirmarDialog } from '../editor/confirmar.dialog';
import { BorrarProyectoDialog } from './borrar-proyecto.dialog';
import { ParticipantesDialog } from './participantes.dialog';

/// Detalle de un proyecto a la derecha de la grilla, como el panel del editor: diseños, miembros, dependencias en retiro y ciclo de vida.
@Component({
  selector: 'app-proyecto-panel',
  imports: [RouterLink, ConfirmarDialog, BorrarProyectoDialog, ParticipantesDialog],
  host: { tabindex: '-1', role: 'region', '[attr.aria-label]': '"Detalle de " + proyecto().nombre', '(keydown.escape)': 'cerrar.emit()' },
  styles: `
    :host { display: flex; flex-direction: column; background: var(--surface); border: 1px solid var(--line); border-radius: 10px; overflow: auto; outline: none; }
    header { display: flex; align-items: flex-start; gap: 8px; padding: 16px 16px 12px; border-bottom: 1px solid var(--line); }
    header div { flex: 1; display: flex; flex-direction: column; gap: 6px; }
    h2 { margin: 0; font-size: 18px; line-height: 1.25; text-wrap: balance; }
    .chips { display: flex; gap: 6px; flex-wrap: wrap; }
    .x { flex: none; width: 32px; height: 32px; display: grid; place-items: center; border: 0; border-radius: 6px; background: none; color: var(--muted); }
    .x:hover { background: var(--soft); color: var(--ink); }
    section { padding: 14px 16px; display: flex; flex-direction: column; gap: 8px; }
    section + section { border-top: 1px solid var(--line); }
    h3 { margin: 0; font-size: 13px; font-weight: 600; color: var(--muted); }
    p { margin: 0; font-size: 13px; line-height: 1.5; color: var(--muted); }
    .vig { font-size: 14px; }
    .vig a, .ver { color: var(--accent); }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; }
    li a { display: flex; align-items: center; gap: 8px; padding: 6px 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); color: var(--ink); text-decoration: none; font-size: 14px; }
    li a:hover { border-color: var(--accent); }
    .cod { font-weight: 600; font-size: 13px; }
    .nom { flex: 1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .fila { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
    .dep { display: flex; gap: 8px; align-items: flex-start; font-size: 13px; color: var(--mod); background: var(--modbg); border-radius: 6px; padding: 8px 10px; }
    .dep svg { flex: none; margin-top: 2px; }
    .fecha { display: flex; gap: 8px; align-items: end; flex-wrap: wrap; }
    .fecha label { display: flex; flex-direction: column; gap: 4px; font-size: 13px; font-weight: 500; }
    .fecha input { min-height: 38px; padding: 6px 9px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-variant-numeric: tabular-nums; }
    .estado { font-size: 14px; color: var(--ink); }
    .estado.baja { color: var(--del); }
    .estado.proy { color: var(--mod); }
    .miembro { display: flex; align-items: center; gap: 8px; font-size: 14px; min-height: 32px; }
    .miembro .nom { flex: 1; }
    .sumar { display: flex; gap: 8px; flex-wrap: wrap; }
    .sumar select { flex: 1; min-width: 0; min-height: 38px; padding: 6px 9px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: inherit; }
  `,
  template: `
    @let p = proyecto();
    <header>
      <div>
        <h2>{{ p.nombre }}</h2>
        <span class="chips">
          <span class="chip">{{ p.origen === 'AsIs' ? 'As-is' : 'Sistema nuevo' }}</span>
          @if (p.baja) { <span class="chip baja">Dado de baja</span> } @else if (p.obsolescenciaEl) { <span class="chip retiro">Baja proyectada · {{ dia(p.obsolescenciaEl) }}</span> }
        </span>
      </div>
      <button class="x" type="button" aria-label="Cerrar detalle" (click)="cerrar.emit()">
        <svg width="16" height="16" viewBox="0 0 16 16" aria-hidden="true"><path d="M4 4l8 8M12 4l-8 8" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" /></svg>
      </button>
    </header>

    <section>
      <h3>Diseños</h3>
      <div class="vig">
        @if (p.vigente; as v) { Vigente: <a [routerLink]="['/disenos', v.id]">{{ v.codigo ?? 'sin código' }}</a> · {{ fecha(v.desplegadoEn) }} }
        @else { <span class="note">Sin nada desplegado todavía.</span> }
      </div>
      @if (p.abiertos.length) {
        <ul aria-label="Diseños en curso">
          @for (d of primeros(); track d.id) {
            <li><a [routerLink]="['/disenos', d.id]">
              <span class="cod mono">{{ d.codigo ?? 'Sin código' }}</span><span class="nom">{{ d.nombre }}</span>
              <span class="chip" [class]="d.estado">{{ estado(d.estado) }}</span>
            </a></li>
          }
        </ul>
      }
      <div class="fila">
        @if (editor() && !p.baja) { <button class="btn" type="button" (click)="nuevoDiseno.emit()">Nuevo diseño</button> }
        @if (p.abiertos.length + p.desplegados.length) {
          <button class="link ver" type="button" (click)="verDisenos.emit()">Ver los {{ p.abiertos.length + p.desplegados.length }} diseños</button>
        }
      </div>
    </section>

    <section>
      <h3>Miembros</h3>
      @for (m of p.miembros; track m.id) {
        <div class="miembro">
          <span class="nom">{{ m.nombre }}</span><span class="chip">{{ m.rol }}</span>
          @if (gestiona(m)) { <button class="link" type="button" [disabled]="ocupado()" [attr.aria-label]="'Quitar a ' + m.nombre" (click)="quitar(m)">Quitar</button> }
        </div>
      } @empty { <p>Sin miembros: solo Administración y Arquitectura lo editan.</p> }
      @if (candidatos().length) {
        <form class="sumar" (submit)="$event.preventDefault(); sumar(quien.value)">
          <select #quien aria-label="Persona para sumar al proyecto" required>
            @for (c of candidatos(); track c.id) { <option [value]="c.id">{{ c.nombre }} · {{ c.rol }}</option> }
          </select>
          <button class="btn" type="submit" [disabled]="ocupado()">Sumar</button>
        </form>
      }
      <p>JP y Dev editan solo los proyectos donde son miembros; el JP además aprueba, despliega y suma devs.</p>
      <div class="fila"><button class="link ver" type="button" (click)="verParticipantes.set(true)">Ver quiénes han participado</button></div>
    </section>

    @if (p.dependencias.length) {
      <section>
        <h3>Dependencias en retiro</h3>
        @for (dep of p.dependencias; track dep.id) {
          <div class="dep">
            <svg width="14" height="14" viewBox="0 0 16 16" aria-hidden="true"><path d="M8 1.8l6.6 11.7H1.4z" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" /><path d="M8 6.2v3.4M8 11.6v.1" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" /></svg>
            <span>Usa piezas de {{ aviso(dep) }}</span>
          </div>
        }
      </section>
    }

    <section>
      <h3>Ciclo de vida</h3>
      @if (p.baja; as b) {
        <div class="estado baja">Dado de baja el {{ fecha(b.en) }} por {{ b.por }}.</div>
        <p>Solo Administración y Arquitectura lo ven. Su historia se conserva.</p>
        @if (gobernar()) {
          <div class="fila">
            <button class="btn" type="button" [disabled]="ocupado()" (click)="baja(false)">Reactivar</button>
          </div>
        }
      } @else {
        @if (p.obsolescenciaEl) {
          <div class="estado proy">{{ aviso(p) }}</div>
        } @else { <div class="estado">Activo, sin baja programada.</div> }
        @if (gobernar()) {
          <div class="fecha">
            <label>Baja proyectada<input type="date" [value]="p.obsolescenciaEl ?? ''" [disabled]="ocupado()" (change)="programar(valor($event))" /></label>
            @if (p.obsolescenciaEl) { <button class="link" type="button" [disabled]="ocupado()" (click)="programar('')">Quitar fecha</button> }
          </div>
          <p>Avisa a quienes usan sus piezas, en el catálogo, sus diseños y la validación. No oculta el proyecto.</p>
          <div class="fila"><button class="btn danger" type="button" [disabled]="ocupado()" (click)="confirmar.set('baja')">Dar de baja ahora</button></div>
        }
      }
      @if (admin()) {
        <div class="fila"><button class="btn danger" type="button" [disabled]="ocupado()" (click)="confirmar.set('borrar')">Borrar para siempre</button></div>
      }
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    </section>

    @if (verParticipantes()) { <app-participantes [proyecto]="p" (cerrar)="verParticipantes.set(false)" /> }
    @if (confirmar() === 'baja') {
      <app-confirmar titulo="Dar de baja {{ p.nombre }}" boton="Dar de baja" (aceptar)="baja(true)" (cerrar)="confirmar.set(null)"
        texto="Deja de verse para todos salvo Administración y Arquitectura. Se conserva su historia y se puede reactivar." />
    } @else if (confirmar() === 'borrar') {
      <app-borrar-proyecto [nombre]="p.nombre" (seguir)="segundoPaso()" (cerrar)="confirmar.set(null)" />
    } @else if (confirmar() === 'borrar2') {
      <app-confirmar titulo="¿Borrar {{ p.nombre }} para siempre?" boton="Sí, borrar para siempre" (aceptar)="borrar()" (cerrar)="confirmar.set(null)"
        texto="Última confirmación. Al aceptar se borra todo de inmediato y no hay forma de recuperarlo." />
    }
  `,
})
export class ProyectoPanelComponent {
  private readonly api = inject(Api);
  readonly proyecto = input.required<ProyectoResumen>();
  readonly gobernar = input(false);
  readonly admin = input(false);
  readonly cerrar = output<void>();
  readonly cambiado = output<void>();
  readonly nuevoDiseno = output<void>();
  readonly verDisenos = output<void>();

  private readonly yo = inject(SesionService).usuario;
  readonly editor = computed(() => editaProyecto(this.yo(), this.proyecto().miembros));
  readonly dirige = computed(() => dirigeProyecto(this.yo(), this.proyecto().miembros));
  /// Personas activas para sumar: Administrador y Arquitecto asignan JP y Dev; el JP del proyecto, solo devs.
  private readonly personas = signal<Persona[]>([]);
  readonly candidatos = computed(() => {
    const ids = new Set(this.proyecto().miembros.map(m => m.id));
    const roles = this.gobernar() ? ['JP', 'Dev'] : this.dirige() ? ['Dev'] : [];
    return this.personas().filter(x => roles.includes(x.rol) && !ids.has(x.id));
  });
  readonly primeros = computed(() => this.proyecto().abiertos.slice(0, 3));
  readonly verParticipantes = signal(false);
  readonly confirmar = signal<'baja' | 'borrar' | 'borrar2' | null>(null);
  readonly ocupado = signal(false);
  readonly error = signal('');
  readonly estado = etiquetaEstado;
  readonly fecha = fechaCorta;
  readonly dia = diaCorto;
  readonly aviso = avisoProyecto;

  constructor() {
    const el = inject(ElementRef<HTMLElement>);
    afterNextRender(() => el.nativeElement.focus()); // el foco llega al panel al abrirlo
    effect(() => {
      if (this.dirige() && !this.proyecto().baja && !this.personas().length)
        this.api.invoke(apiUsuariosPersonasGet).then(l => this.personas.set(l), () => {});
    });
  }

  gestiona(m: MiembroResumen) { return !this.proyecto().baja && (this.gobernar() || (this.dirige() && m.rol === 'Dev')); }
  sumar(usuarioId: string) {
    if (usuarioId) void this.ejecutar(() => this.api.invoke(apiProyectosIdMiembrosUsuarioIdPut, { id: this.proyecto().id, usuarioId }));
  }
  quitar(m: MiembroResumen) { void this.ejecutar(() => this.api.invoke(apiProyectosIdMiembrosUsuarioIdDelete, { id: this.proyecto().id, usuarioId: m.id })); }

  valor(e: Event) { return (e.target as HTMLInputElement).value; }

  programar(fecha: string) { void this.ejecutar(() => this.api.invoke(apiProyectosIdObsolescenciaPut, { id: this.proyecto().id, body: { fecha: fecha || null } })); }
  baja(baja: boolean) { void this.ejecutar(() => this.api.invoke(apiProyectosIdBajaPut, { id: this.proyecto().id, body: { baja } })); }
  private segundoDesde = 0;
  segundoPaso() { this.segundoDesde = Date.now(); this.confirmar.set('borrar2'); }
  borrar() {
    if (Date.now() - this.segundoDesde < 800) return; // un doble clic en "Continuar" no debe aceptar también la confirmación final
    void this.ejecutar(() => this.api.invoke(apiProyectosIdDelete, { id: this.proyecto().id }));
  }

  private async ejecutar(accion: () => Promise<unknown>) {
    this.confirmar.set(null);
    this.ocupado.set(true);
    this.error.set('');
    try { await accion(); this.cambiado.emit(); }
    catch (e) { this.error.set(mensajeError(e)); }
    finally { this.ocupado.set(false); }
  }
}
