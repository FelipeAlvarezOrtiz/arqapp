import { Component, DestroyRef, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { MigasService } from '../core/migas.service';
import { Diagnostico, aFin, aOffset, cargarValidador } from './validador';

/// Valida PL/SQL en el navegador (WASM del crate plsql/), mientras se escribe y sin ir al servidor.
@Component({
  selector: 'app-plsql',
  styles: `
    :host { display: flex; flex-direction: column; gap: 12px; max-width: 1100px; margin: 0 auto; padding: 24px 16px 48px; }
    h1 { font-size: 20px; margin: 0; }
    .aviso { background: var(--modbg); color: var(--mod); border-radius: 6px; padding: 8px 10px; font-size: 13px; margin: 0; }
    .cuerpo { display: grid; grid-template-columns: minmax(0, 1fr) 320px; gap: 16px; align-items: start; }
    @media (width < 860px) { .cuerpo { grid-template-columns: 1fr; } }
    label { display: block; font-size: 13px; font-weight: 500; margin-bottom: 6px; }
    textarea { box-sizing: border-box; width: 100%; min-height: 420px; resize: vertical; padding: 10px; border: 1px solid var(--line); border-radius: 8px;
      background: var(--surface); color: var(--ink); font-family: 'Geist Mono', ui-monospace, monospace; font-size: 13px; line-height: 1.5; tab-size: 4; }
    aside { background: var(--surface); border: 1px solid var(--line); border-radius: 8px; padding: 12px; }
    .resumen { font-size: 14px; font-weight: 500; margin: 0 0 8px; }
    ol { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; max-height: 60vh; overflow: auto; }
    ol button { display: grid; grid-template-columns: auto 1fr; gap: 2px 8px; width: 100%; text-align: left; padding: 6px 8px; border: 1px solid transparent; border-radius: 6px;
      background: none; color: var(--ink); font-size: 13px; cursor: pointer; }
    ol button:hover, ol button:focus-visible { background: var(--soft); border-color: var(--line); }
    .cod { font-family: 'Geist Mono', ui-monospace, monospace; font-weight: 500; }
    .error .cod { color: var(--del); }
    .warning .cod { color: var(--mod); }
    .pos { color: var(--muted); font-size: 12px; }
    .msg { grid-column: 1 / -1; }
  `,
  template: `
    <h1>Validar PL/SQL</h1>
    <p class="aviso">Revisa solo la sintaxis básica: comillas, comentarios, números y que cada bloque y paréntesis cierre. No reemplaza al compilador de Oracle.</p>
    <div class="cuerpo">
      <div>
        <label for="plsql-texto">PL/SQL</label>
        <textarea #area id="plsql-texto" spellcheck="false" autocomplete="off" [value]="texto()" (input)="escribir($any($event.target).value)"></textarea>
      </div>
      <aside aria-labelledby="plsql-resumen">
        <p id="plsql-resumen" class="resumen" role="status">{{ resumen() }}</p>
        @if (diagnosticos().length) {
          <ol>
            @for (d of diagnosticos(); track $index) {
              <li><button type="button" [class]="d.severity" (click)="marcar(d)">
                <span class="cod">{{ d.code }}</span><span class="pos">línea {{ d.line }}, columna {{ d.col }}</span>
                <span class="msg">{{ d.message }}</span>
              </button></li>
            }
          </ol>
        }
      </aside>
    </div>
  `,
})
export class PlsqlComponent {
  private readonly area = viewChild.required<ElementRef<HTMLTextAreaElement>>('area');
  readonly texto = signal('');
  readonly diagnosticos = signal<Diagnostico[]>([]);
  readonly estado = signal<'cargando' | 'listo' | 'error'>('cargando');
  private validar?: (texto: string) => Diagnostico[];
  private espera?: ReturnType<typeof setTimeout>;

  readonly resumen = computed(() => {
    if (this.estado() === 'cargando') return 'Cargando el validador…';
    if (this.estado() === 'error') return 'No se pudo cargar el validador.';
    if (!this.texto().trim()) return 'Pega PL/SQL para validarlo.';
    const ds = this.diagnosticos();
    const errores = ds.filter(d => d.severity === 'error').length;
    if (!ds.length) return 'Sin errores.';
    const n = (k: number, uno: string, varios: string) => `${k} ${k === 1 ? uno : varios}`;
    return `${n(errores, 'error', 'errores')} · ${n(ds.length - errores, 'advertencia', 'advertencias')}`;
  });

  constructor() {
    inject(MigasService).migas.set(['Validar PL/SQL']);
    inject(DestroyRef).onDestroy(() => clearTimeout(this.espera));
    cargarValidador().then(
      v => { this.validar = v; this.estado.set('listo'); this.correr(); },
      e => { console.error('No se pudo cargar el validador PL/SQL', e); this.estado.set('error'); });
  }

  escribir(valor: string) {
    this.texto.set(valor);
    clearTimeout(this.espera);
    this.espera = setTimeout(() => this.correr(), 300);
  }

  /// Selecciona en el texto el tramo del diagnóstico.
  marcar(d: Diagnostico) {
    const el = this.area().nativeElement;
    const inicio = aOffset(el.value, d.line, d.col);
    el.focus();
    el.setSelectionRange(inicio, aFin(el.value, inicio, Math.max(d.len, 1)));
  }

  private correr() {
    if (this.validar) this.diagnosticos.set(this.texto().trim() ? this.validar(this.texto()) : []);
  }
}
