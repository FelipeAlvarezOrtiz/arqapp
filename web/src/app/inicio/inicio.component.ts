import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { apiProyectosGet } from '../api/fn/api/api-proyectos-get';
import { ProyectoResumen } from '../api/models';
import { etiquetaEstado, fechaCorta } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { puedeEditar } from '../core/permisos';
import { SesionService, mensajeError } from '../core/sesion.service';
import { NuevoDisenoDialog } from './nuevo-diseno.dialog';
import { NuevoProyectoDialog } from './nuevo-proyecto.dialog';

@Component({
  selector: 'app-inicio',
  imports: [RouterLink, NuevoProyectoDialog, NuevoDisenoDialog],
  styles: `
    :host { display: block; padding: 20px 16px; max-width: 1100px; margin: 0 auto; }
    .cab { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin-bottom: 16px; }
    h1 { margin: 0; font-size: 22px; }
    .sp { flex: 1; }
    .lista { display: grid; grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); gap: 12px; }
    .proy { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 14px 16px; display: flex; flex-direction: column; gap: 10px; }
    .proy h2 { margin: 0; font-size: 17px; display: flex; align-items: center; gap: 8px; }
    .vig { font-size: 13px; color: var(--muted); }
    .vig a { color: var(--accent); }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; }
    li a { display: flex; align-items: center; gap: 8px; padding: 6px 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); color: var(--ink); text-decoration: none; font-size: 14px; }
    li a:hover { border-color: var(--accent); }
    .cod { font-weight: 600; }
    .nom { flex: 1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .guia { background: var(--surface); border: 1px dashed var(--line); border-radius: 10px; padding: 20px 24px; }
    .guia ol { margin: 8px 0 0; padding-left: 20px; display: flex; flex-direction: column; gap: 6px; }
    .asis { background: var(--accentbg); border-radius: 8px; padding: 10px 12px; font-size: 14px; margin-bottom: 12px; display: flex; gap: 10px; align-items: center; flex-wrap: wrap; }
  `,
  template: `
    <div class="cab">
      <h1>Proyectos</h1>
      <span class="sp"></span>
      @if (editor()) { <button class="btn pri" type="button" (click)="dialogo.set('proyecto')">Nuevo proyecto</button> }
    </div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (proyectos(); as lista) {
      @if (!lista.length) {
        <section class="guia">
          <b>Así se usa, en cuatro pasos</b>
          <ol>
            <li>Crea un proyecto por sistema. Si ya existe en producción, levanta su as-is (a mano o con Claude vía MCP).</li>
            <li>Lleva ese diseño inicial hasta Desplegado: queda como línea base.</li>
            <li>Para cada sprint, crea un nuevo diseño: copia el mapa vigente y solo marcas lo que cambia.</li>
            <li>Complétalo hasta cero pendientes, apruébalo y entrégalo a la IA para implementarlo.</li>
          </ol>
          @if (!editor()) { <p class="note">Tu rol solo puede revisar: pide a un Editor que cree el primer proyecto.</p> }
        </section>
      }
      <div class="lista">
        @for (p of lista; track p.id) {
          <article class="proy">
            <h2>{{ p.nombre }} <span class="chip">{{ p.origen === 'AsIs' ? 'As-is' : 'Sistema nuevo' }}</span></h2>
            <div class="vig">
              @if (p.vigente; as v) {
                Vigente: <a [routerLink]="['/disenos', v.id]">{{ v.codigo ?? 'sin código' }}</a> · desplegado el {{ fecha(v.desplegadoEn) }}
              } @else { Sin nada desplegado todavía }
            </div>
            @if (p.abiertos.length) {
              <ul aria-label="Diseños en curso">
                @for (d of p.abiertos; track d.id) {
                  <li><a [routerLink]="['/disenos', d.id]">
                    <span class="cod mono">{{ d.codigo ?? 'Sin código' }}</span><span class="nom">{{ d.nombre }}</span>
                    <span class="chip" [class]="d.estado">{{ estado(d.estado) }}</span>
                  </a></li>
                }
              </ul>
            } @else { <p class="note">Sin diseños en curso.</p> }
            @if (editor()) { <div><button class="btn" type="button" (click)="paraDiseno.set(p); dialogo.set('diseno')">Nuevo diseño</button></div> }
          </article>
        }
      </div>
    } @else if (!error()) { <p class="empty">Cargando…</p> }

    @if (dialogo() === 'proyecto') {
      <app-nuevo-proyecto (cerrar)="dialogo.set(null)" (creado)="proyectoCreado($event.disenoId, $event.origen === 'AsIs')" />
    }
    @if (dialogo() === 'diseno' && paraDiseno(); as p) {
      <app-nuevo-diseno [proyecto]="p" (cerrar)="dialogo.set(null)" (creado)="abrir($event)" />
    }
  `,
})
export class InicioComponent {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly sesion = inject(SesionService);

  readonly proyectos = signal<ProyectoResumen[] | null>(null);
  readonly error = signal('');
  readonly dialogo = signal<'proyecto' | 'diseno' | null>(null);
  readonly paraDiseno = signal<ProyectoResumen | null>(null);
  readonly editor = computed(() => puedeEditar(this.sesion.usuario()?.rol));
  readonly estado = etiquetaEstado;
  readonly fecha = fechaCorta;

  constructor() {
    inject(MigasService).migas.set([]);
    void this.cargar();
  }

  async cargar() {
    try { this.proyectos.set(await this.api.invoke(apiProyectosGet)); }
    catch (e) { this.error.set(mensajeError(e)); }
  }

  proyectoCreado(disenoId: string, asis: boolean) {
    void this.router.navigate(['/disenos', disenoId], { state: { asis } });
  }

  abrir(disenoId: string) { void this.router.navigate(['/disenos', disenoId]); }
}
