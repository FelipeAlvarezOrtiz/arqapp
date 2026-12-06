import { Component, DestroyRef, OnInit, computed, inject, input, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { LinkService, MarkdownEditorService, QuickToolbarService, RichTextEditorModule, TableService, ToolbarService } from '@syncfusion/ej2-angular-richtexteditor';
import { Api } from '../api/api';
import { apiWikiSlugGet } from '../api/fn/api/api-wiki-slug-get';
import { apiWikiSlugPut } from '../api/fn/api/api-wiki-slug-put';
import { apiWikiSlugVersionesGet } from '../api/fn/api/api-wiki-slug-versiones-get';
import { VersionWiki } from '../api/models';
import { fechaCorta } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { mensajeError } from '../core/sesion.service';
import { TemaService } from '../core/tema.service';
import { ConfirmarDialog } from '../editor/confirmar.dialog';
import { aHtml, errorDe, navegarEnlace } from './ayuda.component';

/// Mismo límite que la API (GuardarPagina.MaxBytes).
const MAX_BYTES = 256 * 1024;
const oscuroSistema = matchMedia('(prefers-color-scheme: dark)');

/// Tema del editor (bundle "rte" de angular.json, sin inyectar): se agrega una vez, al abrir el editor por primera vez.
function cargarTemaEditor() {
  if (document.getElementById('tema-rte')) return;
  const l = Object.assign(document.createElement('link'), { id: 'tema-rte', rel: 'stylesheet', href: 'rte.css' });
  document.head.append(l);
}

/// Editor de una página de la wiki (Administrador y Arquitecto): Markdown con barra de formato, vista previa, subir .md y versiones.
@Component({
  selector: 'app-editar-ayuda',
  imports: [RichTextEditorModule, RouterLink, ConfirmarDialog],
  providers: [ToolbarService, LinkService, TableService, MarkdownEditorService, QuickToolbarService],
  styles: `
    :host { display: flex; flex-direction: column; gap: 12px; max-width: 1400px; margin: 0 auto; padding: 20px 16px 48px; }
    .barra { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
    .barra h1 { margin: 0; font-size: 20px; }
    .sp { flex: 1; }
    .lados { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 12px; }
    @media (width < 900px) { .lados { grid-template-columns: 1fr; } }
    .previa { background: var(--surface); border: 1px solid var(--line); border-radius: 8px; padding: 4px 20px 16px; max-height: 70vh; overflow: auto; }
    table.versiones { width: 100%; border-collapse: collapse; font-size: 14px; background: var(--surface); border: 1px solid var(--line); }
    table.versiones th, table.versiones td { text-align: left; padding: 6px 12px; border-bottom: 1px solid var(--line); }
    .ok { color: var(--new); font-size: 13px; }
    input[type=file] { display: none; }
  `,
  template: `
    <div class="barra">
      <h1>{{ nueva() ? 'Nueva página' : 'Editar' }} · <span class="mono">{{ slug() }}</span></h1>
      <span class="note">{{ nueva() ? 'Se crea al guardar.' : 'Editando sobre la versión ' + base() }}</span>
      <span class="sp"></span>
      <a class="link" [routerLink]="nueva() ? ['/ayuda'] : ['/ayuda', slug()]">Volver a la ayuda</a>
      <label class="btn" style="display:inline-flex;align-items:center">Subir .md<input type="file" accept=".md,text/markdown" (change)="subir($event)" /></label>
      <button class="btn pri" type="button" [disabled]="ocupado() || !texto().trim()" (click)="guardar()">Guardar</button>
    </div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (aviso()) { <p class="ok" role="status">{{ aviso() }}</p> }
    @if (cargada()) {
      <div class="lados">
        <div [class.e-dark-mode]="oscuro()">
          <ejs-richtexteditor editorMode="Markdown" height="70vh" [value]="inicial()" [saveInterval]="200" [toolbarSettings]="barra"
            (valueChange)="texto.set($event ?? '')" [attr.aria-label]="'Markdown de ' + slug()" />
        </div>
        <div class="previa md" aria-label="Vista previa" [innerHTML]="html.value() ?? ''" (click)="navegar($event)"></div>
      </div>
    }
    @if (!nueva()) {
      <h2 style="font-size:16px;margin:12px 0 0">Versiones</h2>
      <table class="versiones">
        <thead><tr><th>Versión</th><th>Autor</th><th>Fecha</th><th></th></tr></thead>
        <tbody>
          @for (v of versiones.value(); track v.numero) {
            <tr>
              <td>{{ v.numero }}{{ +v.numero === base() ? ' (vigente)' : '' }}</td><td>{{ v.autor ?? 'carga inicial' }}</td><td>{{ fecha(v.fecha) }}</td>
              <td>
                <a class="link" [routerLink]="['/ayuda', slug()]" [queryParams]="{ version: v.numero }">Ver</a>
                @if (+v.numero !== base()) { · <button class="link" type="button" (click)="porRestaurar.set(v)">Restaurar</button> }
              </td>
            </tr>
          }
        </tbody>
      </table>
    }
    @if (porRestaurar(); as v) {
      <app-confirmar titulo="Restaurar la versión {{ v.numero }}" boton="Restaurar"
        texto="Se guarda una versión nueva con el contenido de la {{ v.numero }}. No se borra nada; lo que no hayas guardado en el editor se pierde."
        (aceptar)="restaurar(v)" (cerrar)="porRestaurar.set(null)" />
    }
  `,
})
export class EditarAyudaComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly tema = inject(TemaService);
  readonly slug = input.required<string>();
  readonly fecha = fechaCorta;
  readonly barra = {
    items: ['Bold', 'Italic', 'StrikeThrough', 'InlineCode', '|', 'Formats', 'Blockquote', 'OrderedList', 'UnorderedList', '|', 'CreateLink', 'CreateTable', '|', 'Undo', 'Redo'],
  };

  /// Lo que se le pasa al editor (al cargar, subir o restaurar) y lo que el editor devuelve mientras se escribe.
  readonly inicial = signal('');
  readonly texto = signal('');
  /// Versión sobre la que se edita; null = página nueva. La API responde 409 si alguien guardó otra encima.
  readonly base = signal<number | null>(null);
  readonly nueva = computed(() => this.base() === null);
  readonly cargada = signal(false);
  readonly ocupado = signal(false);
  readonly error = signal('');
  readonly aviso = signal('');
  readonly porRestaurar = signal<VersionWiki | null>(null);
  private readonly sistemaOscuro = signal(oscuroSistema.matches);
  readonly oscuro = computed(() => this.tema.tema() === 'dark' || (this.tema.tema() === 'sistema' && this.sistemaOscuro()));

  readonly versiones = resource({
    params: () => (this.base() === null ? undefined : { slug: this.slug(), n: this.base() }),
    loader: ({ params }) => this.api.invoke(apiWikiSlugVersionesGet, { slug: params.slug }),
  });
  readonly html = resource({ params: () => this.texto(), loader: ({ params }) => aHtml(params) });

  constructor() {
    const cambio = (e: MediaQueryListEvent) => this.sistemaOscuro.set(e.matches);
    oscuroSistema.addEventListener('change', cambio);
    inject(DestroyRef).onDestroy(() => oscuroSistema.removeEventListener('change', cambio));
    inject(MigasService).migas.set(['Ayuda', 'Editar']);
    cargarTemaEditor();
  }

  ngOnInit() { void this.cargar(); }

  private poner(md: string) { this.inicial.set(md); this.texto.set(md); }

  async cargar() {
    try {
      const p = await this.api.invoke(apiWikiSlugGet, { slug: this.slug() });
      this.base.set(Number(p.vigente));
      this.poner(p.contenido);
    } catch (e) {
      if ((e as { status?: number }).status !== 404) { this.error.set(errorDe(e)); return; }
      this.base.set(null);
      this.poner(`# ${this.slug()}\n\n`);
    }
    this.cargada.set(true);
  }

  async guardar(contenido = this.texto()) {
    this.ocupado.set(true); this.error.set(''); this.aviso.set('');
    try {
      const r = await this.api.invoke(apiWikiSlugPut, { slug: this.slug(), body: { contenido, versionBase: this.base() } });
      this.base.set(Number(r.version));
      this.aviso.set(`Guardada como versión ${r.version}.`);
    } catch (e) { this.error.set(mensajeError(e)); }
    this.ocupado.set(false);
  }

  async restaurar(v: VersionWiki) {
    this.porRestaurar.set(null);
    try {
      const p = await this.api.invoke(apiWikiSlugGet, { slug: this.slug(), version: Number(v.numero) });
      this.poner(p.contenido);
      await this.guardar(p.contenido);
    } catch (e) { this.error.set(mensajeError(e)); }
  }

  /// Un .md entra al editor; queda como versión nueva al guardar.
  async subir(ev: Event) {
    const input = ev.target as HTMLInputElement;
    const f = input.files?.[0];
    input.value = '';
    this.error.set(''); this.aviso.set('');
    if (!f) return;
    if (!f.name.toLowerCase().endsWith('.md')) { this.error.set('Solo se aceptan archivos .md.'); return; }
    if (f.size > MAX_BYTES) { this.error.set(`El archivo supera el máximo de ${MAX_BYTES / 1024} KB.`); return; }
    try {
      const md = new TextDecoder('utf-8', { fatal: true }).decode(await f.arrayBuffer());
      this.poner(md);
      this.aviso.set(`Se cargó ${f.name}. Revísalo y guarda para crear la versión nueva.`);
    } catch { this.error.set('El archivo no está en UTF-8.'); }
  }

  navegar(e: MouseEvent) { navegarEnlace(e, this.router); }
}
