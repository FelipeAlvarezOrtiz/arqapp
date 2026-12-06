import { Component, computed, inject, input, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MarkdownConverter } from '@syncfusion/ej2-markdown-converter';
import { Api } from '../api/api';
import { apiWikiGet } from '../api/fn/api/api-wiki-get';
import { apiWikiSlugGet } from '../api/fn/api/api-wiki-slug-get';
import { fechaCorta } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { puedeGobernar } from '../core/permisos';
import { SesionService, mensajeError } from '../core/sesion.service';

/// Markdown → HTML. El resultado va SIEMPRE por [innerHTML] (sanitizador de Angular), nunca por bypassSecurityTrustHtml.
export const aHtml = async (md: string) => await MarkdownConverter.toHtml(md, { gfm: true });

/// resource() envuelve lo que no es Error (como HttpErrorResponse) en un error con `cause`.
export const errorDe = (e: unknown) => mensajeError((e as { cause?: unknown } | undefined)?.cause ?? e);

/// Los enlaces internos del Markdown (/ayuda/…) navegan con el router en vez de recargar la app.
export function navegarEnlace(e: MouseEvent, router: Router) {
  const href = (e.target as Element).closest('a')?.getAttribute('href');
  if (href?.startsWith('/') && !href.startsWith('//') && !e.ctrlKey && !e.metaKey && !e.shiftKey) {
    e.preventDefault();
    void router.navigateByUrl(href);
  }
}

/// Wiki: lista de páginas y la página elegida (la vigente, o ?version=n).
@Component({
  selector: 'app-ayuda',
  imports: [RouterLink],
  styles: `
    :host { display: grid; grid-template-columns: 240px minmax(0, 1fr); gap: 24px; max-width: 1100px; margin: 0 auto; padding: 24px 16px 48px; }
    @media (width < 760px) { :host { grid-template-columns: 1fr; } }
    nav ol { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 2px; }
    nav a { display: block; padding: 8px 10px; border-radius: 6px; color: var(--ink); text-decoration: none; font-size: 14px; }
    nav a:hover { background: var(--soft); }
    nav a[aria-current] { background: var(--accentbg); color: var(--accent); font-weight: 500; }
    .acciones { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; margin-bottom: 12px; }
    .acciones .sp { flex: 1; }
    form { display: flex; gap: 6px; margin-top: 12px; flex-wrap: wrap; }
    form input { min-height: 36px; padding: 0 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); flex: 1; }
    article { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 8px 28px 24px; }
    .antigua { background: var(--modbg); color: var(--mod); border-radius: 6px; padding: 8px 10px; font-size: 13px; margin-bottom: 12px; }
  `,
  template: `
    <nav aria-label="Páginas de la wiki">
      <ol>
        @for (p of paginas.value(); track p.slug) {
          <li><a [routerLink]="['/ayuda', p.slug]" [attr.aria-current]="p.slug === actual() ? 'page' : null">{{ p.titulo }}</a></li>
        } @empty { @if (!paginas.isLoading()) { <li class="empty">Todavía no hay páginas.</li> } }
      </ol>
      @if (gobernar()) {
        <form (submit)="$event.preventDefault(); nueva()">
          <input aria-label="Slug de la página nueva" placeholder="slug-de-la-pagina" [value]="slugNuevo()" (input)="slugNuevo.set($any($event.target).value)" pattern="[a-z0-9-]+" />
          <button class="btn" [disabled]="!slugValido()">Nueva página</button>
        </form>
      }
    </nav>
    <section>
      @if (pagina.error() || paginas.error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (pagina.value(); as p) {
        @if (p.version !== p.vigente) {
          <p class="antigua">Estás viendo la versión {{ p.version }} (la vigente es la {{ p.vigente }}). <a [routerLink]="['/ayuda', p.slug]">Ver la vigente</a></p>
        }
        <div class="acciones">
          <span class="note">Versión {{ p.version }} · {{ p.autor ?? 'carga inicial' }} · {{ fecha(p.fecha) }}</span>
          <span class="sp"></span>
          @if (gobernar()) { <a class="btn" style="display:inline-flex;align-items:center;text-decoration:none" [routerLink]="['/ayuda', p.slug, 'editar']">Editar</a> }
        </div>
        <article class="md" [innerHTML]="html.value() ?? ''" (click)="navegar($event)"></article>
      }
    </section>
  `,
})
export class AyudaComponent {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly migas = inject(MigasService);
  readonly slug = input<string>();
  readonly version = input<string>();
  private readonly sesion = inject(SesionService);
  readonly gobernar = computed(() => puedeGobernar(this.sesion.usuario()?.rol));
  readonly fecha = fechaCorta;
  readonly slugNuevo = signal('');
  readonly slugValido = computed(() => /^[a-z0-9-]{1,80}$/.test(this.slugNuevo()));

  readonly paginas = resource({ loader: () => this.api.invoke(apiWikiGet) });
  /// Sin slug en la ruta, la primera página.
  readonly actual = computed(() => this.slug() ?? this.paginas.value()?.[0]?.slug);
  readonly pagina = resource({
    params: () => this.actual() ? { slug: this.actual()!, version: this.version() ? Number(this.version()) : undefined } : undefined,
    loader: async ({ params }) => {
      const p = await this.api.invoke(apiWikiSlugGet, params);
      this.migas.migas.set(['Ayuda', p.titulo]);
      return p;
    },
  });
  readonly html = resource({ params: () => this.pagina.value()?.contenido, loader: ({ params }) => aHtml(params) });
  readonly error = computed(() => errorDe(this.pagina.error() ?? this.paginas.error()));

  constructor() { this.migas.migas.set(['Ayuda']); }

  navegar(e: MouseEvent) { navegarEnlace(e, this.router); }

  nueva() { if (this.slugValido()) void this.router.navigate(['/ayuda', this.slugNuevo(), 'editar']); }
}
