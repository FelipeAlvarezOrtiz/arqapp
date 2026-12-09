import { Component, DestroyRef, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { MigasService } from '../core/migas.service';
import { ListaDiagnosticos } from './lista-diagnosticos.component';
import { Diagnostico, cargarValidador, contar, marcar as marcarEn } from './validador';

/// Valida PL/SQL en el navegador (WASM del crate plsql/), mientras se escribe y sin ir al servidor.
@Component({
  selector: 'app-plsql',
  imports: [ListaDiagnosticos],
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
          <app-lista-diagnosticos [diagnosticos]="diagnosticos()" (elegir)="marcar($event)" />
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
    return contar(errores, ds.length - errores);
  });

  constructor() {
    inject(MigasService).migas.set(['Validar PL/SQL']);
    inject(DestroyRef).onDestroy(() => clearTimeout(this.espera));
    cargarValidador().then(
      v => { this.validar = v.validar; this.estado.set('listo'); this.correr(); },
      e => { console.error('No se pudo cargar el validador PL/SQL', e); this.estado.set('error'); });
  }

  escribir(valor: string) {
    this.texto.set(valor);
    clearTimeout(this.espera);
    this.espera = setTimeout(() => this.correr(), 300);
  }

  marcar(d: Diagnostico) { marcarEn(this.area().nativeElement, d); }

  private correr() {
    if (this.validar) this.diagnosticos.set(this.texto().trim() ? this.validar(this.texto()) : []);
  }
}
