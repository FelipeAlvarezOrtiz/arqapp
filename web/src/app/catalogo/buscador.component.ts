import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Api } from '../api/api';
import { apiCatalogoPiezasGet } from '../api/fn/api/api-catalogo-piezas-get';
import { PiezaCatalogo } from '../api/models';
import { CatalogoService } from '../core/catalogo.service';
import { avisoProyecto } from '../core/estados';
import { mensajeError } from '../core/sesion.service';
import { DependientesComponent } from './dependientes.component';

export const ESPERA_BUSQUEDA_MS = 300;

/// Búsqueda del catálogo global por texto y tipo (con espera de 300 ms al escribir). Con `accion`, cada resultado ofrece ese botón.
@Component({
  selector: 'app-buscador',
  imports: [DependientesComponent],
  styles: `
    :host { display: flex; flex-direction: column; gap: 12px; }
    .filtros { display: flex; gap: 8px; flex-wrap: wrap; }
    .filtros input { flex: 1; min-width: 200px; }
    input, select { font-size: 15px; padding: 7px 9px; min-height: 38px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 8px; }
    li { border: 1px solid var(--line); border-radius: 8px; padding: 10px 12px; display: flex; flex-direction: column; gap: 4px; font-size: 14px; background: var(--surface); }
    .ruta { font-size: 12px; color: var(--muted); }
    .fila { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
    .dep { border-top: 1px dashed var(--line); padding-top: 8px; margin-top: 4px; }
  `,
  template: `
    <div class="filtros">
      <input type="search" placeholder="Buscar por nombre o descripción…" aria-label="Buscar en el catálogo" [value]="texto()" (input)="escribir($event)" />
      <select aria-label="Tipo" (change)="tipo.set(valor($event))">
        <option value="">Todos los tipos</option>
        @for (t of tipos(); track t[0]) { <option [value]="t[0]" [selected]="t[0] === tipo()">{{ t[1] }}</option> }
      </select>
    </div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    <ul aria-live="polite">
      @for (p of resultados(); track p.piezaId) {
        <li>
          <div class="fila"><b class="mono">{{ p.nombre }}</b><span class="chip">{{ etiqueta(p.tipo) }}</span></div>
          <span class="ruta mono">{{ p.ruta.join(' › ') }}</span>
          <span class="note">De {{ p.proyectoDueno.nombre }} · {{ p.origen }}{{ p.deploy?.codigo ? ' · en ' + p.deploy!.codigo : '' }}</span>
          @if (aviso(p.proyectoDueno); as a) { <span class="note" role="note">⚠ {{ a }}</span> }
          @if (p.descripcion) { <span>{{ p.descripcion }}</span> }
          <div class="fila">
            <button class="link" type="button" [attr.aria-expanded]="abierta() === p.piezaId" (click)="abierta.set(abierta() === p.piezaId ? null : p.piezaId)">Quién la usa</button>
            @if (accion(); as a) { <button class="btn pri" type="button" (click)="elegir.emit(p.piezaId)">{{ a }}</button> }
          </div>
          @if (abierta() === p.piezaId) { <div class="dep"><app-dependientes [piezaId]="p.piezaId" /></div> }
        </li>
      } @empty { @if (!cargando()) { <li class="empty">No hay piezas que coincidan.</li> } }
    </ul>
  `,
})
export class BuscadorComponent {
  readonly accion = input<string | null>(null);
  readonly elegir = output<string>();
  private readonly api = inject(Api);
  private readonly cat = inject(CatalogoService);
  readonly texto = signal('');
  /// Texto ya esperado: lo que realmente se consulta.
  readonly consulta = signal('');
  readonly tipo = signal('');
  readonly resultados = signal<PiezaCatalogo[]>([]);
  readonly cargando = signal(false);
  readonly error = signal('');
  readonly abierta = signal<string | null>(null);
  readonly aviso = avisoProyecto;
  readonly tipos = computed(() => Object.entries(this.cat.catalogo()?.tipos ?? {}).map(([k, t]) => [k, t.etiqueta] as const).sort((a, b) => a[1].localeCompare(b[1])));
  private espera?: ReturnType<typeof setTimeout>;
  private n = 0;

  constructor() {
    void this.cat.cargar();
    effect(() => {
      const texto = this.consulta(), tipo = this.tipo();
      untracked(() => void this.buscar(texto, tipo));
    });
  }

  escribir(e: Event) {
    const v = (e.target as HTMLInputElement).value;
    this.texto.set(v);
    clearTimeout(this.espera);
    this.espera = setTimeout(() => this.consulta.set(v), ESPERA_BUSQUEDA_MS);
  }

  private async buscar(texto: string, tipo: string) {
    const mio = ++this.n;
    this.cargando.set(true); this.error.set('');
    try {
      const r = await this.api.invoke(apiCatalogoPiezasGet, { texto: texto || undefined, tipo: tipo || undefined });
      if (mio === this.n) this.resultados.set(r);
    } catch (e) { if (mio === this.n) this.error.set(mensajeError(e)); }
    if (mio === this.n) this.cargando.set(false);
  }

  valor(e: Event) { return (e.target as HTMLSelectElement).value; }
  etiqueta(t: string) { return this.cat.catalogo()?.tipos[t]?.etiqueta ?? t; }
}
