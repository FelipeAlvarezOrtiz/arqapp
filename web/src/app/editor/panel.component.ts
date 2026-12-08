import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { Api } from '../api/api';
import { apiPiezasPiezaIdDependientesGet } from '../api/fn/api/api-piezas-pieza-id-dependientes-get';
import { ComponenteDto, EstadoCambio, JsonObject, RelacionDto } from '../api/models';
import { Campo, camposDe, esContenedor } from '../core/catalogo.service';
import { DisenoStore } from './diseno.store';
import { ImpactoComponent } from './impacto.component';
import { ImportarPlsqlComponent } from './importar-plsql.component';
import { ListaDiagnosticos } from '../plsql/lista-diagnosticos.component';
import { Diagnostico, Validador, cargarValidador, marcar as marcarEn } from '../plsql/validador';
import { DBO, KINDS, nombreVisible, relLabel, rutaDe, textoDisputa } from './traductor';

const OPS = ['SELECT', 'INSERT', 'UPDATE', 'DELETE', 'EXEC', 'MERGE'];
const UML = ['usa', 'recibe', 'devuelve', 'hereda', 'implementa', 'compone', 'enruta'];
const HEREDADO: EstadoCambio[] = ['Existente', 'Modificado', 'Baja'];
const MONO = /host|sid|servidor|esquema|basedatos|url|repo|ruta|publica/;
type Props = Record<string, unknown>;

/// Propiedades de lo seleccionado. Guarda al perder el foco (evento change) con PATCH y la versión que se tiene.
@Component({
  selector: 'app-panel',
  imports: [ImpactoComponent, ImportarPlsqlComponent, ListaDiagnosticos],
  host: { '(focusin)': 'alEntrar($event)', '(focusout)': 'alSalir($event)', '(input)': 'esperar()' },
  styles: `
    :host { flex: 0 0 330px; padding: 16px; background: var(--surface); border-left: 1px solid var(--line); display: flex; flex-direction: column; gap: 12px; overflow: auto; }
    h2 { margin: 0 0 4px; font-size: 13px; font-weight: 600; color: var(--muted); }
    label { display: flex; flex-direction: column; gap: 4px; font-size: 13px; font-weight: 500; }
    input, select, textarea { font-size: 15px; padding: 7px 9px; min-height: 38px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); width: 100%; }
    textarea { min-height: 72px; resize: vertical; }
    .aviso { background: var(--modbg); border-radius: 6px; padding: 8px 10px; font-size: 13px; }
    .steps, .rl { display: flex; flex-direction: column; gap: 8px; }
    .step { border: 1px solid var(--line); border-radius: 6px; padding: 8px; display: grid; grid-template-columns: 28px minmax(0, 1fr) minmax(0, 1fr); gap: 6px; align-items: center; font-size: 13px; }
    .step .n { font-weight: 600; text-align: center; }
    .step .full { grid-column: 2 / -1; }
    .step select, .step input { min-height: 34px; font-size: 13px; padding: 4px 6px; }
    .rl div { border: 1px solid var(--line); border-radius: 6px; padding: 8px; font-size: 13px; display: flex; flex-direction: column; gap: 2px; }
  `,
  template: `
    @let ro = !store.editable() || !!tomada();
    @if (nodo(); as c) {
      <h2>{{ etiqueta(c.tipo) }}</h2>
      @if (tomada(); as t) {
        <div class="aviso" role="status" [style.outline]="'2px solid var(--presencia-' + t.color + ')'">{{ t.nombre }} está editando esta caja: se ve en solo lectura hasta que termine.</div>
      }
      @for (t of disputasDe(c); track t) { <div class="aviso" style="outline:2px solid var(--color-disputa)">{{ t }}. No bloquea: coordina con esa persona para que los cambios sean compatibles.</div> }
      @if (ajeno(); as a) {
        <div class="aviso">Esta pieza es de {{ a }}{{ sistemas() !== null ? ' y la usan ' + sistemas() + (sistemas() === 1 ? ' sistema' : ' sistemas') : '' }}: los cambios deben ser compatibles (campos nuevos opcionales y nullables).</div>
      }
      <label><span class="req">{{ c.tipo === 'endpoint' ? 'Ruta' : 'Nombre' }}</span>
        <input class="mono" [value]="c.nombre" [disabled]="ro" (change)="editar(c, { nombre: valor($event) })" /></label>
      <label>Descripción
        <textarea [value]="c.descripcion ?? ''" placeholder="¿Qué hace y quién lo usa?" [disabled]="ro" (change)="editar(c, { descripcion: valor($event) })"></textarea></label>
      <label>Estado en este diseño
        @if (c.baseId) {
          <select [disabled]="ro" (change)="cambiarEstado(c, valor($event))">
            @for (e of heredado; track e) { <option [value]="e" [selected]="e === c.estadoCambio">{{ e }}</option> }
          </select>
        } @else { <select disabled><option>{{ c.estadoCambio }}</option></select> }
      </label>
      @for (f of campos(); track f.clave) {
        <label><span [class.req]="f.obligatorio">{{ f.etiqueta }}</span>
          @switch (f.control) {
            @case ('opcion') {
              <select [disabled]="ro" (change)="editarProp(c, f.clave, valor($event))">
                <option value="">Elegir…</option>
                @for (o of f.opciones; track o) { <option [value]="o" [selected]="o === prop(c, f.clave)">{{ o }}</option> }
              </select>
            }
            @case ('area') {
              <textarea #area class="mono" [value]="prop(c, f.clave)" [disabled]="ro" (change)="editarProp(c, f.clave, valor($event)); borrador.set(null)"
                (input)="f.clave === 'columnas' && borrador.set(valor($event))"></textarea>
              @if (f.clave === 'columnas' && erroresColumnas().length) {
                <p class="note" role="status">Revisa la sintaxis: se guarda igual.</p>
                <app-lista-diagnosticos [diagnosticos]="erroresColumnas()" (elegir)="marcar(area, $event)" />
              }
            }
            @default { <input [class.mono]="mono(f)" [value]="prop(c, f.clave)" [disabled]="ro" (change)="editarProp(c, f.clave, valor($event))" /> }
          }
        </label>
      }
      @if (c.tipo === 'tabla' && c.parentId && !ro) {
        <details>
          <summary>Importar desde PL/SQL</summary>
          <app-importar-plsql [bdId]="c.parentId" [tabla]="c" (importar)="importarColumnas(c, $event.columnas)" (irA)="store.entrar($event)" />
        </details>
      }
      <label>Asignado a
        <select [disabled]="ro" (change)="asignar(c, valor($event))">
          <option value="">Sin asignar</option>
          @for (p of store.personas(); track p.id) { <option [value]="p.id" [selected]="p.id === c.asignadoA">{{ p.nombre }}</option> }
          @if (c.asignadoA && !conocido(c.asignadoA)) { <option [value]="c.asignadoA" selected>Otra persona</option> }
        </select>
      </label>
      @if (c.tipo === 'endpoint') {
        <h2>Pasos del endpoint</h2>
        <p class="note">Cada paso es una operación de datos o una llamada. Las flechas de los niveles superiores se calculan desde aquí.</p>
        <div class="steps">
          @for (r of pasos(); track r.id; let i = $index) {
            <div class="step">
              <input type="number" min="1" aria-label="Orden" [value]="r.orden ?? i + 1" [disabled]="ro" (change)="store.editarRelacion(r, { orden: +valor($event) })" />
              <span class="full mono">{{ destino(r) }}</span>
              @if (r.tipo === 'datos') {
                <span></span>
                <select aria-label="Operación" [disabled]="ro" (change)="editarRelProp(r, 'op', valor($event))">
                  @for (o of ops; track o) { <option [selected]="o === rprop(r, 'op')">{{ o }}</option> }
                </select>
                <select aria-label="Acceso" [disabled]="ro" (change)="editarRelProp(r, 'acc', valor($event))">
                  @for (o of acceso(); track o) { <option [selected]="o === rprop(r, 'acc')">{{ o }}</option> }
                </select>
              } @else { <span></span><span class="note full">{{ kinds[r.tipo] ?? r.tipo }}</span> }
              @if (!ro) { <span></span><span class="note">{{ r.estadoCambio }}</span><button class="link" style="color:var(--del);text-align:right" type="button" (click)="store.borrarRelacion(r.id)">Quitar</button> }
            </div>
          } @empty { <p class="empty">Sin pasos todavía.</p> }
        </div>
        @if (!ro) {
          <label>Agregar paso
            <select (change)="agregarPaso(c, $event)">
              <option value="">Elegir destino…</option>
              @for (t of destinos(); track t.id) { <option [value]="t.id">{{ t.l }}</option> }
            </select>
          </label>
        }
      }
      <app-impacto [c]="c" />
      @if (contenedor(c)) { <button class="btn pri" type="button" (click)="store.entrar(c.id)">Entrar a {{ nombre(c) }}</button> }
      @if (!ro) { <button class="btn danger" type="button" (click)="store.pedirBorrar(c.id)">Eliminar {{ etiqueta(c.tipo).toLowerCase() }}</button> }
    } @else if (flecha(); as f) {
      @if (f.directa; as r) {
        <h2>Relación</h2>
        <div><b>{{ nombreDe(r.origenId) }}</b> → <b>{{ nombreDe(r.destinoId) }}</b></div>
        <label>Tipo<select disabled><option>{{ kinds[r.tipo] ?? r.tipo }}</option></select></label>
        <label>Orden<input type="number" min="1" [value]="r.orden ?? ''" [disabled]="ro" (change)="store.editarRelacion(r, { orden: +valor($event) })" /></label>
        @if (r.tipo === 'datos') {
          <label>Operación<select [disabled]="ro" (change)="editarRelProp(r, 'op', valor($event))">@for (o of ops; track o) { <option [selected]="o === rprop(r, 'op')">{{ o }}</option> }</select></label>
          <label>Acceso<select [disabled]="ro" (change)="editarRelProp(r, 'acc', valor($event))">@for (o of acceso(); track o) { <option [selected]="o === rprop(r, 'acc')">{{ o }}</option> }</select></label>
        }
        @if (r.tipo === 'usa') {
          <label>Relación UML<select [disabled]="ro" (change)="editarRelProp(r, 'uml', valor($event))">@for (o of uml; track o) { <option [selected]="o === (rprop(r, 'uml') || 'usa')">{{ o }}</option> }</select></label>
        }
        @if (r.tipo === 'fk') {
          <label>Columnas<input class="mono" [value]="rprop(r, 'col')" [disabled]="ro" (change)="editarRelProp(r, 'col', valor($event))" /></label>
        }
        <label>Estado en este diseño
          @if (r.estadoCambio !== 'Nuevo') {
            <select [disabled]="ro" (change)="store.editarRelacion(r, { estadoCambio: $any(valor($event)) })">
              @for (e of heredado; track e) { <option [value]="e" [selected]="e === r.estadoCambio">{{ e }}</option> }
            </select>
          } @else { <select disabled><option>{{ r.estadoCambio }}</option></select> }
        </label>
        @if (!ro) { <button class="btn danger" type="button" (click)="store.borrarRelacion(r.id)">Eliminar relación</button> }
      } @else {
        <h2>Conexión agregada</h2>
        <div><b>{{ nombreDe(f.origen) }}</b> → <b>{{ nombreDe(f.destino) }}</b></div>
        <p class="empty">Esta flecha resume {{ f.rels.length }} {{ f.rels.length === 1 ? 'relación definida' : 'relaciones definidas' }} en niveles interiores. Se editan donde nacen.</p>
        <div class="rl">
          @for (r of f.rels; track r.id) {
            <div>
              <span class="mono">{{ rutaOrigen(r) }}</span>
              <span>{{ etiquetaRel(r) }}</span>
              <button class="link" style="text-align:left" type="button" (click)="store.ir(r.origenId)">Ir al origen</button>
            </div>
          }
        </div>
      }
    } @else {
      <h2>Propiedades</h2>
      <p class="empty">
        @if (store.ruta().at(-1); as n) { Estás dentro de <b>{{ nombre(n) }}</b>. Lo que agregues aquí vive en su propio lienzo y no ensucia la arquitectura general. }
        @else { Este es el nivel de arquitectura: solo componentes. Haz doble clic en una caja para editar su interior. }
      </p>
      @if (!ro) { <p class="empty">Para conectar, arrastra desde el círculo del borde derecho hasta otra caja (o desde el círculo de un endpoint).</p> }
    }
  `,
})
export class PanelComponent {
  readonly store = inject(DisenoStore);
  private readonly api = inject(Api);
  readonly ops = OPS;
  /// Opciones de acceso a datos: las del campo `acceso` de la API en el catálogo (fuente única).
  readonly acceso = computed(() => this.store.catalogo()?.tipos['api']?.campos.find(f => f.clave === 'acceso')?.opciones ?? []);
  readonly uml = UML;
  readonly heredado = HEREDADO;
  readonly kinds = KINDS;
  readonly nombre = nombreVisible;

  readonly nodo = computed(() => { const s = this.store.seleccion(); return s?.tipo === 'nodo' ? this.store.por().get(s.id) ?? null : null; });
  /// Otra persona edita esta caja: el panel queda en solo lectura (solo aviso; la API no lo exige, la versión protege los datos).
  readonly tomada = computed(() => this.store.presencia.tomadaPor(this.nodoId()));
  /// Solo el id: `nodo()` es un objeto nuevo en cada recarga y soltaría la caja al guardar.
  private readonly nodoId = computed(() => this.nodo()?.id);

  // ---------- caja tomada al editar: al entrar a un campo; se suelta al salir del panel, al cambiar de caja o tras 30 s sin escribir ----------
  private soltarT?: ReturnType<typeof setTimeout>;

  alEntrar(e: FocusEvent) {
    const c = this.nodo();
    if (!c || !this.store.editable() || this.tomada() || !(e.target as Element).matches('input, select, textarea')) return;
    this.store.presencia.editando(c.id);
    this.esperar();
  }

  alSalir(e: FocusEvent) {
    if (!(e.currentTarget as Element).contains(e.relatedTarget as Node | null)) this.soltar();
  }

  esperar() {
    clearTimeout(this.soltarT);
    this.soltarT = setTimeout(() => this.soltar(), 30_000);
  }

  private soltar() {
    clearTimeout(this.soltarT);
    this.store.presencia.editando(null);
  }
  readonly flecha = computed(() => {
    const s = this.store.seleccion(), d = this.store.diseno();
    if (s?.tipo !== 'flecha' || !d) return null;
    const f = this.store.vista().flechas.find(x => x.id === s.id);
    if (!f) return null;
    const rels = d.relaciones.filter(r => f.relaciones.includes(r.id)).sort((a, b) => Number(a.orden ?? 0) - Number(b.orden ?? 0));
    const directa = rels.length === 1 && rels[0].origenId === f.origen && rels[0].destinoId === f.destino ? rels[0] : null;
    return { origen: f.origen, destino: f.destino, rels, directa };
  });
  /// Columnas de una tabla según el lexer, mientras se escriben. Solo avisa: el campo se guarda igual.
  readonly borrador = signal<string | null>(null);
  private readonly validador = signal<Validador | null>(null);
  readonly erroresColumnas = computed((): Diagnostico[] => {
    const c = this.nodo(), v = this.validador();
    if (c?.tipo !== 'tabla' || !v) return [];
    // shortcut: valida las líneas tal cual (sin envolverlas en un CREATE TABLE), así línea y columna coinciden; una columna llamada CASE o LOOP daría un B falso.
    return v.validar(this.borrador() ?? this.prop(c, 'columnas'));
  });
  readonly campos = computed(() => { const c = this.nodo(), cat = this.store.catalogo(); return c && cat ? camposDe(cat, c.tipo, c.props as Props) : []; });
  readonly ajeno = computed(() => { const c = this.nodo(), d = this.store.diseno(); return c && d && c.proyectoDueno.id !== d.deploy.proyectoId ? c.proyectoDueno.nombre : null; });
  readonly sistemas = signal<number | null>(null);
  readonly pasos = computed(() => {
    const c = this.nodo(), d = this.store.diseno();
    if (!c || !d) return [];
    return d.relaciones.filter(r => r.origenId === c.id && r.tipo !== 'usa').sort((a, b) => Number(a.orden ?? 0) - Number(b.orden ?? 0));
  });
  /// Destinos posibles de un paso (prototipo: targets()): objetos de BD, endpoints de otra API, colas, exchanges y plantillas.
  readonly destinos = computed(() => {
    const c = this.nodo(), d = this.store.diseno(), por = this.store.por();
    if (!c || !d) return [];
    const raiz = (id: string) => { let x = por.get(id); while (x?.parentId) x = por.get(x.parentId); return x?.id; };
    const mia = raiz(c.id);
    return d.componentes
      .filter(n => n.id !== c.id && n.estadoCambio !== 'Baja' && ((DBO.has(n.tipo) && n.tipo !== 'package') || (n.tipo === 'endpoint' && raiz(n.id) !== mia) || ['cola', 'exchange', 'plantilla'].includes(n.tipo)))
      .map(n => ({ id: n.id, l: rutaDe(n.id, por).join(' › ') }))
      .sort((a, b) => a.l.localeCompare(b.l));
  });

  constructor() {
    // Cambiar de caja (o cerrar el editor) suelta la que se tenía tomada.
    effect(() => { this.nodoId(); untracked(() => { this.soltar(); this.borrador.set(null); }); });
    effect(() => { if (this.nodo()?.tipo === 'tabla' && !untracked(this.validador)) cargarValidador().then(v => this.validador.set(v), () => undefined); });
    inject(DestroyRef).onDestroy(() => this.soltar());
    // Cuántos sistemas usan una pieza ajena (aviso del spec §5.3).
    effect(() => {
      const c = this.nodo(), a = this.ajeno();
      this.sistemas.set(null);
      if (!c || !a) return;
      const piezaId = c.piezaId;
      this.api.invoke(apiPiezasPiezaIdDependientesGet, { piezaId })
        .then(ds => { if (this.nodo()?.piezaId === piezaId) this.sistemas.set(new Set([a, ...ds.map(x => x.proyecto)]).size); })
        .catch(() => undefined);
    });
  }

  disputasDe(c: ComponenteDto) { return this.store.disputas().filter(d => d.componenteId === c.id).map(textoDisputa); }
  etiqueta(tipo: string) { return this.store.catalogo()?.tipos[tipo]?.etiqueta ?? tipo; }
  contenedor(c: ComponenteDto) { const cat = this.store.catalogo(); return !!cat && esContenedor(cat, c.tipo); }
  prop(c: ComponenteDto, k: string) { return String((c.props as Props)[k] ?? ''); }
  rprop(r: RelacionDto, k: string) { return String((r.props as Props)[k] ?? ''); }
  mono(f: Campo) { return MONO.test(f.clave); }
  valor(e: Event) { return (e.target as HTMLInputElement).value; }
  conocido(id: string) { return this.store.personas().some(p => p.id === id); }
  nombreDe(id: string) { const c = this.store.por().get(id); return c ? nombreVisible(c) : '?'; }
  destino(r: RelacionDto) { return rutaDe(r.destinoId, this.store.por()).join(' › ') || 'sin destino'; }
  rutaOrigen(r: RelacionDto) { const ruta = rutaDe(r.origenId, this.store.por()); return (ruta.length > 1 ? ruta.slice(1) : ruta).join(' › '); }
  etiquetaRel(r: RelacionDto) { return relLabel(r, this.store.por()); }

  editar(c: ComponenteDto, cambios: { nombre?: string; descripcion?: string }) {
    if (cambios.nombre !== undefined && cambios.nombre.trim() === c.nombre) return;
    if (cambios.descripcion !== undefined && cambios.descripcion === (c.descripcion ?? '')) return;
    void this.store.editar(c, cambios);
  }

  editarProp(c: ComponenteDto, k: string, v: string) {
    const props = { ...(c.props as Props) };
    if (String(props[k] ?? '') === v) return;
    if (v) props[k] = v; else delete props[k];
    void this.store.editar(c, { props: props as JsonObject });
  }

  /// Reemplaza las columnas con las de un CREATE TABLE (el nombre ya coincide: lo revisa la importación).
  importarColumnas(c: ComponenteDto, columnas: string) {
    void this.store.editar(c, { props: { ...(c.props as Props), columnas } as JsonObject });
  }

  marcar(el: HTMLTextAreaElement, d: Diagnostico) { marcarEn(el, d); }

  editarRelProp(r: RelacionDto, k: string, v: string) {
    void this.store.editarRelacion(r, { props: { ...(r.props as Props), [k]: v } as JsonObject });
  }

  async cambiarEstado(c: ComponenteDto, v: string) {
    const estabaDeBaja = c.estadoCambio === 'Baja';
    await this.store.editar(c, { estadoCambio: v as EstadoCambio });
    if (estabaDeBaja && v !== 'Baja') this.store.avisar('Se restauró el componente. Sus relaciones siguen dadas de baja: restáuralas una a una o usa Deshacer.');
  }

  asignar(c: ComponenteDto, v: string) {
    void this.store.editar(c, v ? { asignadoA: v } : { quitarAsignado: true });
  }

  agregarPaso(c: ComponenteDto, e: Event) {
    const sel = e.target as HTMLSelectElement, destinoId = sel.value;
    sel.value = '';
    if (!destinoId) return;
    const orden = Math.max(0, ...this.pasos().map(r => Number(r.orden ?? 0))) + 1;
    void this.store.conectar(c.id, destinoId, orden);
  }
}
