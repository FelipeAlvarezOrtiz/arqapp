import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { apiDeploysIdActualizacionGet } from '../api/fn/api/api-deploys-id-actualizacion-get';
import { apiDeploysIdActualizarPost } from '../api/fn/api/api-deploys-id-actualizar-post';
import { apiDeploysIdEstadoPost } from '../api/fn/api/api-deploys-id-estado-post';
import { apiDeploysIdGet } from '../api/fn/api/api-deploys-id-get';
import { DeployDto, FotoPieza, PlanActualizacion } from '../api/models';
import { MigasService } from '../core/migas.service';
import { mensajeError } from '../core/sesion.service';

type Props = Record<string, unknown>;
const valor = (v: unknown) => (typeof v === 'string' ? v : JSON.stringify(v));

/// Claves de props que difieren entre la foto mía y la desplegada (una ausente cuenta como distinta).
export function clavesDiferentes(mia: FotoPieza, desplegada: FotoPieza | null): Set<string> {
  const a = (mia.props ?? {}) as Props, b = (desplegada?.props ?? {}) as Props;
  return new Set([...Object.keys(a), ...Object.keys(b)].filter(k => JSON.stringify(a[k]) !== JSON.stringify(b[k])));
}

/// Cuerpo de POST /actualizar: pieza → "mia" | "desplegada".
export const resolucionesDe = (elegidas: Record<string, 'mia' | 'desplegada'>) => ({ ...elegidas });

/// Trae a este diseño lo que otros desplegaron. Los conflictos se resuelven pieza por pieza, lado a lado.
@Component({
  selector: 'app-actualizar',
  imports: [RouterLink],
  styles: `
    :host { display: block; max-width: 1100px; margin: 0 auto; padding: 24px 16px 48px; }
    h1 { margin: 0 0 4px; font-size: 22px; }
    .resumen { display: flex; gap: 10px; flex-wrap: wrap; margin: 16px 0; }
    .cf { border: 1px solid var(--line); border-radius: 10px; background: var(--surface); margin-bottom: 16px; }
    .cf > h2 { margin: 0; padding: 12px 16px; font-size: 15px; border-bottom: 1px solid var(--line); display: flex; gap: 8px; align-items: center; }
    .lados { display: grid; grid-template-columns: 1fr 1fr; gap: 0; }
    @media (max-width: 800px) { .lados { grid-template-columns: 1fr; } }
    .lado { padding: 12px 16px; display: flex; flex-direction: column; gap: 6px; font-size: 14px; }
    .lado + .lado { border-left: 1px solid var(--line); }
    @media (max-width: 800px) { .lado + .lado { border-left: 0; border-top: 1px solid var(--line); } }
    .lado h3 { margin: 0; font-size: 13px; color: var(--muted); }
    .lado.elegido { background: var(--accentbg); }
    dl { margin: 0; display: grid; grid-template-columns: auto 1fr; gap: 2px 10px; }
    dt { color: var(--muted); }
    dd { margin: 0; }
    .dif { background: var(--modbg); border-radius: 4px; padding: 0 4px; }
    ul.rels { margin: 0; padding-left: 18px; }
    .acc { padding: 10px 16px; border-top: 1px solid var(--line); display: flex; gap: 16px; flex-wrap: wrap; }
    .acc label { display: flex; gap: 6px; align-items: center; font-size: 14px; }
    .pie { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
  `,
  template: `
    @if (cargando()) { <p class="empty">Cargando…</p> }
    @else if (plan(); as p) {
      <a class="link" [routerLink]="['/disenos', id()]">← Volver al diseño</a>
      <h1>Actualizar {{ deploy()?.codigo ?? deploy()?.nombre }}</h1>
      <p class="empty">Otro diseño llegó a producción. Trae esos cambios a este diseño antes de desplegar.</p>
      <div class="resumen">
        <span class="chip">{{ p.automaticos }} {{ p.automaticos === 1 ? 'cambio automático' : 'cambios automáticos' }}</span>
        <span class="chip">{{ p.nuevas }} {{ p.nuevas === 1 ? 'pieza nueva' : 'piezas nuevas' }}</span>
        <span class="chip" [class.EnRevision]="p.conflictos.length">{{ p.conflictos.length }} {{ p.conflictos.length === 1 ? 'conflicto' : 'conflictos' }}</span>
      </div>
      @for (c of p.conflictos; track c.piezaId) {
        <section class="cf" [attr.aria-label]="'Conflicto en ' + c.nombre">
          <h2><span class="mono">{{ c.nombre }}</span><span class="note">{{ c.tipo }}</span></h2>
          <div class="lados">
            @for (lado of lados; track lado.clave) {
              @let f = lado.clave === 'mia' ? c.mia : c.desplegada;
              <div class="lado" [class.elegido]="elegidas()[c.piezaId] === lado.clave">
                <h3>{{ lado.titulo }}</h3>
                @if (f) {
                  <dl>
                    <dt>Nombre</dt><dd [class.dif]="f.nombre !== otro(c, lado.clave)?.nombre">{{ f.nombre }}</dd>
                    <dt>Descripción</dt><dd [class.dif]="(f.descripcion ?? '') !== (otro(c, lado.clave)?.descripcion ?? '')">{{ f.descripcion || '—' }}</dd>
                    <dt>Estado</dt><dd>{{ f.estado }}</dd>
                    @for (k of claves(f, otro(c, lado.clave)); track k) {
                      <dt class="mono">{{ k }}</dt><dd class="mono" [class.dif]="diferentes(c, k)">{{ prop(f, k) }}</dd>
                    }
                  </dl>
                  <div><span class="note">Relaciones salientes</span>
                    <ul class="rels">
                      @for (r of f.relaciones; track $index) { <li><span class="mono">{{ r.destinoPieza }}</span> · {{ r.tipo }} · {{ r.estado }}</li> } @empty { <li class="note">Ninguna</li> }
                    </ul>
                  </div>
                } @else { <p class="empty">Esta pieza ya no existe en lo desplegado.</p> }
              </div>
            }
          </div>
          <div class="acc" role="radiogroup" [attr.aria-label]="'Resolución de ' + c.nombre">
            <label><input type="radio" [name]="'r-' + c.piezaId" [checked]="elegidas()[c.piezaId] === 'mia'" (change)="elegir(c.piezaId, 'mia')" /> Quedarme con la mía</label>
            <label><input type="radio" [name]="'r-' + c.piezaId" [checked]="elegidas()[c.piezaId] === 'desplegada'" (change)="elegir(c.piezaId, 'desplegada')" /> Tomar la desplegada</label>
          </div>
        </section>
      }
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      <div class="pie">
        <button type="button" class="btn pri" [disabled]="!resuelto() || aplicando()" (click)="aplicar()">Aplicar</button>
        @if (!resuelto()) { <span class="note">Resuelve los {{ p.conflictos.length }} conflictos para aplicar.</span> }
        @if (cerrado() && p.conflictos.length) {
          <button type="button" class="btn" (click)="reabrir()">Reabrir como borrador</button>
          <span class="note">Un diseño aprobado o en implementación solo se actualiza sin conflictos.</span>
        }
      </div>
    } @else { <p class="error" role="alert">{{ error() }} <a [routerLink]="['/disenos', id()]">Volver al diseño</a></p> }
  `,
})
export class ActualizarComponent {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  readonly lados = [{ clave: 'mia' as const, titulo: 'Mía' }, { clave: 'desplegada' as const, titulo: 'Desplegada' }];
  readonly plan = signal<PlanActualizacion | null>(null);
  readonly deploy = signal<DeployDto | null>(null);
  readonly cargando = signal(true);
  readonly error = signal('');
  readonly aplicando = signal(false);
  readonly elegidas = signal<Record<string, 'mia' | 'desplegada'>>({});
  readonly resuelto = computed(() => { const p = this.plan(); return !!p && p.conflictos.every(c => this.elegidas()[c.piezaId]); });
  readonly cerrado = computed(() => this.deploy()?.estado === 'Aprobado' || this.deploy()?.estado === 'EnImplementacion');

  constructor() {
    inject(MigasService).migas.set(['Actualizar']);
    effect(() => void this.cargar(this.id()));
  }

  private async cargar(id: string) {
    this.cargando.set(true); this.error.set(''); this.elegidas.set({});
    try {
      const [plan, d] = await Promise.all([this.api.invoke(apiDeploysIdActualizacionGet, { id }), this.api.invoke(apiDeploysIdGet, { id })]);
      this.plan.set(plan); this.deploy.set(d.deploy);
    } catch (e) { this.plan.set(null); this.error.set(mensajeError(e)); }
    this.cargando.set(false);
  }

  otro(c: { mia: FotoPieza; desplegada: FotoPieza | null }, lado: 'mia' | 'desplegada') { return lado === 'mia' ? c.desplegada : c.mia; }
  claves(f: FotoPieza, otra: FotoPieza | null) { return [...new Set([...Object.keys((f.props ?? {}) as Props), ...Object.keys(((otra?.props ?? {}) as Props))])].sort(); }
  prop(f: FotoPieza, k: string) { const v = (f.props as Props)[k]; return v === undefined ? '—' : valor(v); }
  diferentes(c: { mia: FotoPieza; desplegada: FotoPieza | null }, k: string) { return clavesDiferentes(c.mia, c.desplegada).has(k); }
  elegir(piezaId: string, v: 'mia' | 'desplegada') { this.elegidas.update(e => ({ ...e, [piezaId]: v })); }

  async aplicar() {
    this.aplicando.set(true); this.error.set('');
    try {
      await this.api.invoke(apiDeploysIdActualizarPost, { id: this.id(), body: { resoluciones: resolucionesDe(this.elegidas()) } });
      await this.router.navigate(['/disenos', this.id()]);
    } catch (e) { this.error.set(mensajeError(e)); }
    this.aplicando.set(false);
  }

  async reabrir() {
    this.error.set('');
    try { await this.api.invoke(apiDeploysIdEstadoPost, { id: this.id(), body: { estado: 'Borrador' } }); await this.cargar(this.id()); }
    catch (e) { this.error.set(mensajeError(e)); }
  }
}
