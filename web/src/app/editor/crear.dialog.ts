import { Component, OnInit, computed, input, output } from '@angular/core';
import { ModalDirective } from '../core/modal.directive';
import { FormsModule } from '@angular/forms';
import { Catalogo } from '../core/catalogo.service';
import { ImportarPlsqlComponent } from './importar-plsql.component';

export interface NuevoElemento { tipo: string; nombre: string; props: Record<string, string> }

/// "Nuevo · <tipo>": solo lo mínimo (nombre y campo clave), como openCreate del prototipo.
/// Sin `tipo` es el alta rápida de Ctrl+K: se escribe "api pagos-api".
@Component({
  selector: 'app-crear',
  imports: [FormsModule, ModalDirective, ImportarPlsqlComponent],
  template: `
    <dialog appModal #dlg class="modal" [class.sm]="tipo() !== 'tabla' || !bdId()" closedby="closerequest" aria-labelledby="cr-t" (close)="cerrar.emit()">
      <form (submit)="$event.preventDefault()" (keydown.enter)="alEnter($event)">
        @if (tipo(); as t) {
          <div class="mh"><h1 id="cr-t">Nuevo · {{ catalogo().tipos[t].etiqueta }}</h1><p>Solo lo mínimo. El resto lo completas en el panel.</p></div>
          <div class="mb">
            <label>{{ t === 'endpoint' ? 'Ruta' : 'Nombre' }}<input autofocus class="mono" name="nombre" [(ngModel)]="nombre" required [placeholder]="t === 'endpoint' ? '/cobros' : t === 'tabla' ? 'POLIZA' : 'ej: pagos-api'" /></label>
            @if (campoClave(); as f) {
              <label>{{ f.etiqueta }}
                @if (f.opciones.length) {
                  <select name="clave" [(ngModel)]="clave">@for (o of f.opciones; track o) { <option>{{ o }}</option> }</select>
                } @else { <input name="clave" [(ngModel)]="clave" /> }
              </label>
            }
            @if (t === 'tabla' && bdId(); as bd) {
              <details>
                <summary>Importar desde PL/SQL</summary>
                <app-importar-plsql [bdId]="bd" (importar)="crearElemento.emit({ tipo: 'tabla', nombre: $event.nombre, props: { columnas: $event.columnas } })" (irA)="irA.emit($event)" />
              </details>
            }
          </div>
        } @else {
          <div class="mh"><h1 id="cr-t">Agregar rápido</h1><p>Escribe el tipo y el nombre, por ejemplo «{{ ejemplo() }}».</p></div>
          <div class="mb">
            <label>Tipo y nombre<input autofocus class="mono" name="rapido" [(ngModel)]="rapido" required /></label>
            <p class="note">Tipos aquí: {{ permitidos().join(', ') }}</p>
            @if (errorRapido) { <p class="error" role="alert">{{ errorRapido }}</p> }
          </div>
        }
        <div class="mf">
          <button type="button" class="btn" (click)="dlg.close()">Cancelar</button>
          <button class="btn pri" type="button" (click)="crear()">Crear</button>
        </div>
      </form>
    </dialog>
  `,
})
export class CrearDialog implements OnInit {
  readonly catalogo = input.required<Catalogo>();
  readonly tipo = input<string | null>(null);
  /// Tipos que se pueden crear en el nivel visto (para el alta rápida).
  readonly permitidos = input<string[]>([]);
  /// Contenedor donde se crea (la BD, para una tabla): habilita "Importar desde PL/SQL".
  readonly bdId = input<string | null>(null);
  readonly irA = output<string>();
  readonly cerrar = output<void>();
  readonly crearElemento = output<NuevoElemento>();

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

  ngOnInit() { this.clave = this.campoClave()?.opciones[0] ?? ''; }

  alEnter(e: Event) { const el = e.target as HTMLInputElement; if (el.tagName === 'INPUT' && el.type !== 'checkbox') { e.preventDefault(); this.crear(); } }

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
