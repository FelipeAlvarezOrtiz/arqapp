import { Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ProyectoResumen } from '../api/models';
import { diaCorto, etiquetaEstado, fechaCorta } from '../core/estados';

/// Todos los diseños de un proyecto: los que están en curso y la historia de lo desplegado.
@Component({
  selector: 'app-disenos',
  imports: [RouterLink],
  host: { '(document:keydown.escape)': 'cerrar.emit()' },
  styles: `
    h3 { margin: 0 0 6px; font-size: 13px; font-weight: 600; color: var(--muted); }
    ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; }
    a { display: grid; grid-template-columns: 110px minmax(0, 1fr) auto auto; align-items: center; gap: 10px; padding: 8px 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--soft); color: var(--ink); text-decoration: none; font-size: 14px; }
    a:hover { border-color: var(--accent); }
    .cod { font-weight: 600; font-size: 13px; }
    .nom { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .f { font-size: 12px; color: var(--muted); font-variant-numeric: tabular-nums; }
    @media (width < 560px) { a { grid-template-columns: minmax(0, 1fr) auto; } .f { display: none; } }
  `,
  template: `
    @let p = proyecto();
    <div class="ov" (click)="$event.target === $event.currentTarget && cerrar.emit()">
      <div class="modal" role="dialog" aria-modal="true" aria-labelledby="ds-t">
        <div class="mh">
          <h2 id="ds-t">Diseños de {{ p.nombre }}</h2>
          <p>{{ p.abiertos.length }} en curso · {{ p.desplegados.length }} {{ p.desplegados.length === 1 ? 'desplegado' : 'desplegados' }}</p>
        </div>
        <div class="mb">
          @if (p.abiertos.length) {
            <section>
              <h3>En curso</h3>
              <ul>
                @for (d of p.abiertos; track d.id) {
                  <li><a [routerLink]="['/disenos', d.id]">
                    <span class="cod mono">{{ d.codigo ?? 'Sin código' }}</span><span class="nom">{{ d.nombre }}</span>
                    <span class="chip" [class]="d.estado">{{ estado(d.estado) }}</span><span class="f">{{ dia(d.fecha) }}</span>
                  </a></li>
                }
              </ul>
            </section>
          }
          @if (p.desplegados.length) {
            <section>
              <h3>Desplegados</h3>
              <ul>
                @for (d of p.desplegados; track d.id) {
                  <li><a [routerLink]="['/disenos', d.id]">
                    <span class="cod mono">{{ d.codigo ?? 'Sin código' }}</span><span class="nom">{{ d.nombre }}</span>
                    @if (d.id === vigenteId()) { <span class="chip Aprobado">Vigente</span> } @else { <span class="chip Desplegado">Desplegado</span> }
                    <span class="f">{{ fecha(d.desplegadoEn) }}</span>
                  </a></li>
                }
              </ul>
            </section>
          }
          @if (!p.abiertos.length && !p.desplegados.length) { <p class="empty">Este proyecto aún no tiene diseños.</p> }
        </div>
        <div class="mf"><button type="button" class="btn" (click)="cerrar.emit()">Cerrar</button></div>
      </div>
    </div>
  `,
})
export class DisenosDialog {
  readonly proyecto = input.required<ProyectoResumen>();
  readonly cerrar = output<void>();
  readonly vigenteId = computed(() => this.proyecto().vigente?.id);
  readonly estado = etiquetaEstado;
  readonly fecha = fechaCorta;
  readonly dia = diaCorto;
}
