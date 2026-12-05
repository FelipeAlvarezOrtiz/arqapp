import { Component, ElementRef, OnInit, afterNextRender, computed, input, output, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Catalogo } from '../core/catalogo.service';

export interface NuevoElemento { tipo: string; nombre: string; props: Record<string, string> }

/// "Nuevo · <tipo>": solo lo mínimo (nombre y campo clave), como openCreate del prototipo.
/// Sin `tipo` es el alta rápida de Ctrl+K: se escribe "api pagos-api".
@Component({
  selector: 'app-crear',
  imports: [FormsModule],
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  template: `
    <div class="ov" (click)="$event.target === $event.currentTarget && cerrar.emit()">
      <form class="modal sm" (submit)="$event.preventDefault()" (keydown.enter)="alEnter($event)" role="dialog" aria-modal="true" aria-labelledby="cr-t">
        @if (tipo(); as t) {
          <div class="mh"><h2 id="cr-t">Nuevo · {{ catalogo().tipos[t].etiqueta }}</h2><p>Solo lo mínimo. El resto lo completas en el panel.</p></div>
          <div class="mb">
            <label>{{ t === 'endpoint' ? 'Ruta' : 'Nombre' }}<input #primero class="mono" name="nombre" [(ngModel)]="nombre" required [placeholder]="t === 'endpoint' ? '/cobros' : t === 'tabla' ? 'POLIZA' : 'ej: pagos-api'" /></label>
            @if (campoClave(); as f) {
              <label>{{ f.etiqueta }}
                @if (f.opciones.length) {
                  <select name="clave" [(ngModel)]="clave">@for (o of f.opciones; track o) { <option>{{ o }}</option> }</select>
                } @else { <input name="clave" [(ngModel)]="clave" /> }
              </label>
            }
          </div>
        } @else {
          <div class="mh"><h2 id="cr-t">Agregar rápido</h2><p>Escribe el tipo y el nombre, por ejemplo «{{ ejemplo() }}».</p></div>
          <div class="mb">
            <label>Tipo y nombre<input #primero class="mono" name="rapido" [(ngModel)]="rapido" required /></label>
            <p class="note">Tipos aquí: {{ permitidos().join(', ') }}</p>
            @if (errorRapido) { <p class="error" role="alert">{{ errorRapido }}</p> }
          </div>
        }
        <div class="mf">
          <button type="button" class="btn" (click)="cerrar.emit()">Cancelar</button>
          <button class="btn pri" type="button" (click)="crear()">Crear</button>
        </div>
      </form>
    </div>
  `,
})
export class CrearDialog implements OnInit {
  readonly catalogo = input.required<Catalogo>();
  readonly tipo = input<string | null>(null);
  /// Tipos que se pueden crear en el nivel visto (para el alta rápida).
  readonly permitidos = input<string[]>([]);
  readonly cerrar = output<void>();
  readonly crearElemento = output<NuevoElemento>();
  private readonly primero = viewChild<ElementRef<HTMLInputElement>>('primero');

  nombre = '';
  clave = '';
  rapido = '';
  errorRapido = '';

  readonly campoClave = computed(() => {
    const t = this.tipo(), tc = t ? this.catalogo().tipos[t] : undefined;
    if (!t || !tc) return null;
    return t === 'endpoint' ? tc.campos.find(f => f.clave === 'method') ?? null : tc.campoClave ? tc.campos.find(f => f.clave === tc.campoClave) ?? null : null;
  });
  readonly ejemplo = computed(() => (this.permitidos().includes('api') ? 'api pagos-api' : `${this.permitidos()[0] ?? 'tabla'} NOMBRE`));

  constructor() { afterNextRender(() => this.primero()?.nativeElement.focus()); }

  ngOnInit() { this.clave = this.campoClave()?.opciones[0] ?? ''; }

  alEnter(e: Event) { if ((e.target as HTMLElement).tagName === 'INPUT') { e.preventDefault(); this.crear(); } }

  crear() {
    const t = this.tipo();
    if (t) {
      if (!this.nombre.trim()) return;
      const f = this.campoClave();
      this.crearElemento.emit({ tipo: t, nombre: this.nombre.trim(), props: f && this.clave ? { [f.clave]: this.clave } : {} });
      return;
    }
    // Alta rápida: primera palabra = tipo (clave o etiqueta), el resto = nombre. "endpoint POST /cobros" fija el método.
    const [primera, ...resto] = this.rapido.trim().split(/\s+/);
    const buscado = (primera ?? '').toLowerCase();
    const tipo = this.permitidos().find(k => k === buscado || this.catalogo().tipos[k]?.etiqueta.toLowerCase() === buscado);
    if (!tipo || !resto.length) { this.errorRapido = `Escribe un tipo de esta lista y un nombre: ${this.permitidos().join(', ')}.`; return; }
    const props: Record<string, string> = {};
    if (tipo === 'endpoint' && /^(GET|POST|PUT|PATCH|DELETE)$/i.test(resto[0]) && resto.length > 1) props['method'] = resto.shift()!.toUpperCase();
    else if (tipo === 'endpoint') props['method'] = 'GET';
    this.crearElemento.emit({ tipo, nombre: resto.join(' '), props });
  }
}
