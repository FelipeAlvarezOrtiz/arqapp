import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { apiProyectosGet } from '../api/fn/api/api-proyectos-get';
import { ProyectoResumen } from '../api/models';
import { diaCorto, etiquetaEstado, fechaCorta } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { esAdmin, puedeEditar, puedeGobernar } from '../core/permisos';
import { SesionService, mensajeError } from '../core/sesion.service';
import { DisenosDialog } from './disenos.dialog';
import { NuevoDisenoDialog } from './nuevo-diseno.dialog';
import { NuevoProyectoDialog } from './nuevo-proyecto.dialog';
import { ProyectoPanelComponent } from './proyecto-panel.component';

@Component({
  selector: 'app-inicio',
  imports: [RouterLink, NuevoProyectoDialog, NuevoDisenoDialog, DisenosDialog, ProyectoPanelComponent],
  host: { '(document:click)': 'clicFuera($event)' },
  styles: `
    :host { display: block; padding: 20px 16px; max-width: 1100px; margin: 0 auto; }
    /* El panel flota sobre la grilla: abrirlo no mueve las tarjetas, así el segundo clic cae en la misma. */
    app-proyecto-panel { position: fixed; inset: 0 0 0 auto; width: min(420px, 100%); border-radius: 0; z-index: 5; box-shadow: -12px 0 32px color-mix(in srgb, var(--ink) 22%, transparent); }
    .entra { animation: panel .18s ease-out; }
    .sale { animation: panel .15s ease-in reverse; }
    @keyframes panel { from { opacity: 0; transform: translateX(24px); } }
    @media (prefers-reduced-motion: reduce) { .entra, .sale { animation: none; } }
    .cab { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; margin-bottom: 16px; }
    h1 { margin: 0; font-size: 22px; }
    .sp { flex: 1; }
    .lista { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 12px; }
    .proy { position: relative; background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 14px 16px; display: flex; flex-direction: column; gap: 10px; transition: border-color .15s ease-out, background-color .15s ease-out; }
    .proy:hover { border-color: color-mix(in srgb, var(--accent) 45%, var(--line)); }
    .proy.sel { border-color: var(--accent); background: color-mix(in srgb, var(--accentbg) 40%, var(--surface)); }
    .proy.baja { border-style: dashed; }
    .top { display: flex; align-items: baseline; gap: 8px; }
    .proy h2 { margin: 0; flex: 1; font-size: 17px; line-height: 1.3; }
    /* Toda la tarjeta abre el detalle; los enlaces internos quedan por encima. */
    .abre { all: unset; cursor: pointer; }
    .abre::after { content: ''; position: absolute; inset: 0; border-radius: inherit; }
    .abre:focus-visible::after { outline: 2px solid var(--accent); outline-offset: 2px; }
    .act { font-size: 12px; color: var(--muted); font-variant-numeric: tabular-nums; white-space: nowrap; }
    .chips { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; }
    .nw { white-space: nowrap; font-variant-numeric: tabular-nums; }
    .proy a, .mas { position: relative; z-index: 1; }
    .mas { align-self: flex-start; }
    .aviso { display: flex; align-items: center; gap: 6px; font-size: 13px; color: var(--mod); }
    .vig { font-size: 13px; color: var(--muted); }
    .vig a { color: var(--accent); }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; }
    li a { display: flex; align-items: center; gap: 8px; padding: 6px 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); color: var(--ink); text-decoration: none; font-size: 14px; }
    li a:hover { border-color: var(--accent); }
    .cod { font-weight: 600; }
    .nom { flex: 1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .guia { background: var(--surface); border: 1px dashed var(--line); border-radius: 10px; padding: 20px 24px; }
    .guia ol { margin: 8px 0 0; padding-left: 20px; display: flex; flex-direction: column; gap: 6px; }
    .filtros { display: flex; gap: 8px; flex-wrap: wrap; margin-bottom: 12px; }
    .filtros input[type=search] { flex: 1; min-width: 200px; }
    .filtros input[type=search], .filtros select { font-size: 15px; padding: 7px 9px; min-height: 38px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); }
    .nuevo { border: 1px dashed var(--line); border-radius: 10px; background: transparent; color: var(--muted); font-size: 16px; font-weight: 600; min-height: 140px; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; cursor: pointer; }
    .nuevo:hover, .nuevo:focus-visible { border-color: var(--accent); color: var(--accent); }
    .nuevo span { font-size: 32px; line-height: 1; font-weight: 400; }
    .filtros label { display: flex; align-items: center; gap: 6px; font-size: 14px; }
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
      @if (lista.length) {
        <div class="filtros">
          <input type="search" placeholder="Buscar proyecto…" aria-label="Buscar proyecto" [value]="texto()" (input)="texto.set(valor($event))" />
          <select aria-label="Ordenar proyectos" (change)="orden.set(valor($event) === 'nombre' ? 'nombre' : 'actualizado')">
            <option value="actualizado">Actualizados recientemente</option>
            <option value="nombre">Nombre (A–Z)</option>
          </select>
          @if (gobernar()) { <label><input type="checkbox" [checked]="verBajas()" (change)="verBajas.set(!verBajas()); cargar()" /> Mostrar dados de baja</label> }
        </div>
      }
      <div class="lista">
        @if (editor()) {
          <button class="nuevo" type="button" (click)="dialogo.set('proyecto')"><span aria-hidden="true">+</span>Nuevo proyecto</button>
        }
        @for (p of visibles(); track p.id) {
          <article class="proy" [class.baja]="p.baja" [class.sel]="p.id === seleccion()" (dblclick)="entrarReciente(p)">
            <div class="top">
              <h2><button class="abre" type="button" [attr.aria-expanded]="p.id === seleccion()" aria-controls="detalle-proyecto" (click)="elegir(p.id)">{{ p.nombre }}</button></h2>
              <span class="act" title="Última actividad">{{ fecha(p.actualizadoEn) }}</span>
            </div>
            <div class="chips">
              <span class="chip">{{ p.origen === 'AsIs' ? 'As-is' : 'Sistema nuevo' }}</span>
              @if (p.baja) { <span class="chip baja">Dado de baja</span> } @else if (p.obsolescenciaEl) { <span class="chip retiro">Baja proyectada · {{ dia(p.obsolescenciaEl) }}</span> }
            </div>
            <div class="vig">
              @if (p.vigente; as v) {
                Vigente: <a [routerLink]="['/disenos', v.id]">{{ v.codigo ?? 'sin código' }}</a> · <span class="nw">{{ fecha(v.desplegadoEn) }}</span>
              } @else { Sin nada desplegado todavía }
            </div>
            @if (p.abiertos.length) {
              <ul aria-label="Diseños en curso">
                @for (d of p.abiertos; track d.id; let i = $index) {
                  @if (i < 3) {
                    <li><a [routerLink]="['/disenos', d.id]">
                      <span class="cod mono">{{ d.codigo ?? 'Sin código' }}</span><span class="nom">{{ d.nombre }}</span>
                      <span class="chip" [class]="d.estado">{{ estado(d.estado) }}</span>
                    </a></li>
                  }
                }
              </ul>
              @if (p.abiertos.length > 3) {
                <button class="link mas" type="button" (click)="verDisenos.set(p)">+{{ p.abiertos.length - 3 }} más en curso</button>
              }
            } @else { <p class="note">Sin diseños en curso.</p> }
            @if (p.dependencias.length) {
              <div class="aviso">
                <svg width="14" height="14" viewBox="0 0 16 16" aria-hidden="true"><path d="M8 1.8l6.6 11.7H1.4z" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" /><path d="M8 6.2v3.4M8 11.6v.1" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" /></svg>
                {{ p.dependencias.length === 1 ? 'Depende de un sistema en retiro' : 'Depende de ' + p.dependencias.length + ' sistemas en retiro' }}
              </div>
            }
          </article>
        } @empty { @if (lista.length) { <p class="empty">Ningún proyecto coincide con «{{ texto() }}».</p> } }
      </div>
      @if (elegido(); as p) {
        <app-proyecto-panel id="detalle-proyecto" animate.enter="entra" animate.leave="sale" [proyecto]="p" [editor]="editor()" [gobernar]="gobernar()" [admin]="admin()"
          (cerrar)="cerrarPanel()" (cambiado)="cargar()" (verDisenos)="verDisenos.set(p)"
          (nuevoDiseno)="paraDiseno.set(p); dialogo.set('diseno')" />
      }
    } @else if (!error()) { <p class="empty">Cargando…</p> }

    @if (verDisenos(); as p) { <app-disenos [proyecto]="p" (cerrar)="verDisenos.set(null)" /> }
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
  readonly gobernar = computed(() => puedeGobernar(this.sesion.usuario()?.rol));
  readonly admin = computed(() => esAdmin(this.sesion.usuario()?.rol));
  readonly verBajas = signal(false);
  readonly seleccion = signal<string | null>(null);
  /// Se busca por id para que el panel refleje la lista recién cargada (y se cierre si el proyecto ya no está).
  readonly elegido = computed(() => this.proyectos()?.find(p => p.id === this.seleccion()) ?? null);
  readonly verDisenos = signal<ProyectoResumen | null>(null);
  readonly texto = signal('');
  readonly orden = signal<'actualizado' | 'nombre'>('actualizado');
  readonly visibles = computed(() => {
    const t = this.texto().trim().toLocaleLowerCase('es');
    const l = (this.proyectos() ?? []).filter(p => p.nombre.toLocaleLowerCase('es').includes(t));
    return this.orden() === 'nombre'
      ? l.sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'))
      : l.sort((a, b) => Date.parse(b.actualizadoEn) - Date.parse(a.actualizadoEn));
  });
  readonly estado = etiquetaEstado;
  readonly fecha = fechaCorta;
  readonly dia = diaCorto;

  constructor() {
    inject(MigasService).migas.set([]);
    void this.cargar();
  }

  async cargar() {
    try { this.proyectos.set(await this.api.invoke(apiProyectosGet, { bajas: this.verBajas() })); this.error.set(''); }
    catch (e) { this.error.set(mensajeError(e)); }
  }

  proyectoCreado(disenoId: string, asis: boolean) {
    void this.router.navigate(['/disenos', disenoId], { state: { asis } });
  }

  elegir(id: string) { this.seleccion.set(this.seleccion() === id ? null : id); }

  /// Al cerrar, el foco vuelve a la tarjeta que abrió el panel.
  cerrarPanel() {
    const id = this.seleccion();
    this.seleccion.set(null);
    if (id) document.querySelector<HTMLElement>(`[aria-controls="detalle-proyecto"][aria-expanded="true"]`)?.focus();
  }

  /// Clic fuera del panel lo cierra. Las tarjetas (cambian de proyecto) y los diálogos abiertos desde el panel no cuentan como fuera.
  clicFuera(e: MouseEvent) {
    if (this.seleccion() && !(e.target as Element).closest('app-proyecto-panel, .proy, .ov')) this.seleccion.set(null);
  }

  valor(e: Event) { return (e.target as HTMLInputElement).value; }

  /// Doble clic en la tarjeta: al diseño más reciente (el último en curso, que se listan por creación) o, si no hay, al vigente.
  entrarReciente(p: ProyectoResumen) {
    const id = p.abiertos.at(-1)?.id ?? p.vigente?.id;
    if (id) this.abrir(id);
  }

  abrir(disenoId: string) { void this.router.navigate(['/disenos', disenoId]); }
}
