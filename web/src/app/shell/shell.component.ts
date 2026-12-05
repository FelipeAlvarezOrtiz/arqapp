import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { esAdmin } from '../core/permisos';
import { MigasService } from '../core/migas.service';
import { SesionService } from '../core/sesion.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink],
  styles: `
    :host { display: flex; flex-direction: column; height: 100vh; }
    header { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 10px 16px; background: var(--surface); border-bottom: 1px solid var(--line); }
    .marca { font-weight: 700; color: var(--ink); text-decoration: none; }
    .migas { display: flex; gap: 6px; font-size: 14px; color: var(--muted); }
    .sp { flex: 1; }
    header a:not(.marca) { color: var(--accent); text-decoration: none; font-size: 14px; }
    main { flex: 1; min-height: 0; overflow: auto; }
  `,
  template: `
    <header>
      <a class="marca" routerLink="/">ArqApp</a>
      <nav class="migas" aria-label="Ruta">
        @for (m of migas.migas(); track $index) { <span>/ {{ m }}</span> }
      </nav>
      <span class="sp"></span>
      <a routerLink="/catalogo">Catálogo</a>
      @if (sesion.usuario(); as u) {
        <a routerLink="/perfil">Perfil</a>
        @if (admin()) { <a routerLink="/admin">Administración</a> }
        <span class="chip">{{ u.nombre }} · {{ u.rol }}</span>
        <button class="btn" type="button" (click)="salir()">Cerrar sesión</button>
      }
    </header>
    <main><router-outlet /></main>
  `,
})
export class ShellComponent {
  readonly sesion = inject(SesionService);
  readonly migas = inject(MigasService);
  readonly admin = computed(() => esAdmin(this.sesion.usuario()?.rol));
  private readonly router = inject(Router);

  async salir() {
    await this.sesion.salir();
    await this.router.navigate(['/login']);
  }
}
