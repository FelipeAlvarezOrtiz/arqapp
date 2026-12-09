import { Component, DestroyRef, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { ComponenteDto } from '../api/models';
import { ListaDiagnosticos } from '../plsql/lista-diagnosticos.component';
import { Diagnostico, TablaPlsql, cargarValidador, contar, marcar as marcarEn } from '../plsql/validador';
import { DisenoStore } from './diseno.store';

const esquemaDe = (c: ComponenteDto | undefined) => String((c?.props as Record<string, unknown> | undefined)?.['esquema'] ?? '').trim() || null;
const igual = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'accent' }) === 0;

/// Un `CREATE TABLE` pegado → nombre y columnas de una tabla (ADR 0017, ampliación 2026-12-08). Solo web y de a una:
/// cualquier error (sintaxis o importación) bloquea; las advertencias no. No crea nada: emite `importar`.
@Component({
  selector: 'app-importar-plsql',
  imports: [ListaDiagnosticos],
  styles: `
    :host { display: flex; flex-direction: column; gap: 8px; font-size: 13px; }
    p { margin: 0; }
    textarea { box-sizing: border-box; width: 100%; min-height: 140px; resize: vertical; padding: 8px; border: 1px solid var(--line); border-radius: 6px;
      background: var(--surface); color: var(--ink); font-family: 'Geist Mono', ui-monospace, monospace; font-size: 12px; line-height: 1.5; }
    .caja { border: 1px solid var(--line); border-radius: 6px; padding: 8px; display: flex; flex-direction: column; gap: 6px; }
    .errores { border-color: var(--del); }
    .errores h3 { color: var(--del); }
    h3 { margin: 0; font-size: 13px; font-weight: 600; }
    h4 { margin: 0; font-size: 12px; font-weight: 600; color: var(--muted); }
    ul { margin: 0; padding-left: 18px; }
    .aviso { background: var(--modbg); border-radius: 6px; padding: 8px; display: flex; flex-direction: column; gap: 6px; }
    .aviso label { display: flex; flex-direction: row; align-items: center; gap: 6px; font-weight: 500; }
    .aviso input { width: auto; min-height: 0; }
    pre { margin: 0; font-family: 'Geist Mono', ui-monospace, monospace; font-size: 12px; white-space: pre-wrap; }
  `,
  template: `
    <p>BD de destino: <b class="mono">{{ nombreBd() }}</b> · {{ esquemaBd() ? 'esquema ' + esquemaBd() : 'sin esquema definido' }}</p>
    <label>Un CREATE TABLE
      <textarea #area spellcheck="false" autocomplete="off" placeholder="CREATE TABLE POLIZA (ID NUMBER(10) NOT NULL, …);" (input)="escribir($any($event.target).value)"></textarea>
    </label>
    <p role="status">{{ estado() }}</p>
    @if (cuentaErrores() + advertencias().length) {
      <section class="caja" [class.errores]="cuentaErrores()" aria-label="Errores">
        <h3>Errores · {{ resumen() }}</h3>
        @if (diagnosticos().length) {
          <h4>Sintaxis</h4>
          <app-lista-diagnosticos [diagnosticos]="diagnosticos()" (elegir)="marcar($event)" />
        }
        @if (erroresImportacion().length) {
          <h4>Importación</h4>
          <ul>@for (e of erroresImportacion(); track e) { <li>Error: {{ e }}</li> }</ul>
        }
      </section>
    }
    @if (otroEsquema(); as e) {
      <div class="aviso" role="status">
        <p>Se detectó que la tabla no corresponde al esquema seleccionado: es de <b class="mono">{{ e }}</b> y esta BD es <b class="mono">{{ esquemaBd() }}</b>.</p>
        <label><input type="checkbox" [checked]="forzar()" (change)="forzar.set($any($event.target).checked)" /> Importar aquí de todos modos</label>
        @if (bdDelEsquema(); as b) {
          <button class="btn" type="button" (click)="irA.emit(b.id)">Ir a la BD {{ b.nombre }}</button>
        } @else {
          <p>No hay una BD <span class="mono">{{ e }}</span> en este diseño: créala en el diagrama de componentes.</p>
        }
      </div>
    } @else if (tabla() && !tabla()!.esquema && esquemaBd()) {
      <p class="note">Sin esquema en el script: queda en <span class="mono">{{ esquemaBd() }}</span>.</p>
    }
    @if (tabla(); as t) {
      @if (t.columnas) {
        <div class="caja">
          <h3>Vista previa · <span class="mono">{{ t.nombre }}</span></h3>
          <pre>{{ t.columnas }}</pre>
        </div>
      }
    }
    <button class="btn pri" type="button" [disabled]="!puede()" (click)="usar()">{{ destino() ? 'Reemplazar columnas' : 'Usar este PL/SQL' }}</button>
  `,
})
export class ImportarPlsqlComponent {
  private readonly store = inject(DisenoStore);
  private readonly area = viewChild.required<ElementRef<HTMLTextAreaElement>>('area');
  /// La BD donde queda la tabla.
  readonly bdId = input.required<string>();
  /// La tabla a la que se le reemplazan las columnas (panel), o null al crear.
  readonly destino = input<ComponenteDto | null>(null, { alias: 'tabla' });
  readonly importar = output<{ nombre: string; columnas: string }>();
  readonly irA = output<string>();

  private readonly texto = signal('');
  private readonly listo = signal<'cargando' | 'listo' | 'error'>('cargando');
  readonly diagnosticos = signal<Diagnostico[]>([]);
  private readonly tablas = signal<TablaPlsql[]>([]);
  readonly forzar = signal(false);
  private validador?: Awaited<ReturnType<typeof cargarValidador>>;
  private espera?: ReturnType<typeof setTimeout>;

  private readonly bd = computed(() => this.store.por().get(this.bdId()));
  readonly nombreBd = computed(() => this.bd()?.nombre ?? '?');
  readonly esquemaBd = computed(() => esquemaDe(this.bd()));
  readonly tabla = computed(() => (this.tablas().length === 1 ? this.tablas()[0] : null));
  readonly advertencias = computed(() => this.diagnosticos().filter(d => d.severity === 'warning'));

  readonly erroresImportacion = computed(() => {
    if (!this.texto().trim()) return [];
    const ts = this.tablas(), t = this.tabla();
    if (!ts.length) return ['No se encontró un CREATE TABLE.'];
    if (!t) return [`El script trae ${ts.length} CREATE TABLE: importa una tabla a la vez.`];
    const es: string[] = [];
    if (!t.columnas) es.push('CREATE TABLE … AS SELECT no trae columnas.');
    const destino = this.destino();
    if (destino && !igual(destino.nombre, t.nombre)) es.push(`El script crea la tabla ${t.nombre} y esta tabla es ${destino.nombre}.`);
    if (!destino && this.store.diseno()?.componentes.some(c => c.parentId === this.bdId() && c.tipo === 'tabla' && igual(c.nombre, t.nombre)))
      es.push(`La tabla ${t.nombre} ya está en esta BD.`);
    return es;
  });
  readonly cuentaErrores = computed(() => this.diagnosticos().length - this.advertencias().length + this.erroresImportacion().length);
  readonly resumen = computed(() => contar(this.cuentaErrores(), this.advertencias().length));

  /// Esquema del script cuando no coincide con el de la BD (si los dos lo traen).
  readonly otroEsquema = computed(() => {
    const e = this.tabla()?.esquema, bd = this.esquemaBd();
    return e && bd && !igual(e, bd) ? e : null;
  });
  readonly bdDelEsquema = computed(() => {
    const e = this.otroEsquema();
    return e ? this.store.diseno()?.componentes.find(c => c.tipo === 'db' && c.id !== this.bdId() && igual(esquemaDe(c) ?? '', e)) ?? null : null;
  });
  readonly puede = computed(() => !!this.tabla() && this.cuentaErrores() === 0 && (!this.otroEsquema() || this.forzar()));

  readonly estado = computed(() => {
    if (this.listo() === 'cargando') return 'Cargando el validador…';
    if (this.listo() === 'error') return 'No se pudo cargar el validador.';
    if (!this.texto().trim()) return 'Pega el CREATE TABLE de una tabla.';
    return this.cuentaErrores() ? 'Corrige los errores para importar.' : 'Listo para importar.';
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.espera));
    cargarValidador().then(
      v => { this.validador = v; this.listo.set('listo'); this.correr(); },
      e => { console.error('No se pudo cargar el validador PL/SQL', e); this.listo.set('error'); });
  }

  escribir(valor: string) {
    this.texto.set(valor);
    clearTimeout(this.espera);
    this.espera = setTimeout(() => this.correr(), 300);
  }

  marcar(d: Diagnostico) { marcarEn(this.area().nativeElement, d); }

  usar() {
    const t = this.tabla();
    if (t && this.puede()) this.importar.emit({ nombre: t.nombre, columnas: t.columnas });
  }

  private correr() {
    const v = this.validador, texto = this.texto();
    if (!v) return;
    this.diagnosticos.set(texto.trim() ? v.validar(texto) : []);
    this.tablas.set(texto.trim() ? v.tablas(texto) : []);
    this.forzar.set(false);
  }
}
