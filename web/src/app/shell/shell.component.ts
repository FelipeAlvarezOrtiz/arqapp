import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { esAdmin } from '../core/permisos';
import { ConfirmarDialog } from '../editor/confirmar.dialog';
import { MigasService } from '../core/migas.service';
import { SesionService } from '../core/sesion.service';
import { TEMAS, TemaService } from '../core/tema.service';

/// Íconos de trazo (24×24, estilo Lucide): pocos y en cada pantalla, por eso van en línea y sin librería.
const ICONOS = {
  marca: 'M5 3h4a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM7 11v4a2 2 0 0 0 2 2h4M15 13h4a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2z',
  catalogo: 'M12 7v14M3 18a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h5a4 4 0 0 1 4 4 4 4 0 0 1 4-4h5a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1h-6a3 3 0 0 0-3 3 3 3 0 0 0-3-3z',
  ayuda: 'M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20zM9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3M12 17h.01',
  plsql: 'M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6M9 15l2 2 4-4',
  perfil: 'M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2M16 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0',
  admin: 'M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z',
  salir: 'M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9',
};

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FormsModule, ConfirmarDialog],
  styles: `
    :host { display: flex; flex-direction: column; height: 100vh; }
    header { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 10px 16px; background: var(--barra) top / 100% 3px no-repeat, var(--surface); border-bottom: 1px solid var(--line); }
    .marca { display: inline-flex; align-items: center; gap: 8px; font-weight: 700; color: var(--ink); text-decoration: none; }
    .marca svg { width: 22px; height: 22px; color: var(--accent); }
    .migas { display: flex; gap: 6px; font-size: 14px; color: var(--muted); }
    .sp { flex: 1; }
    svg { width: 18px; height: 18px; flex: none; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
    .nav { display: inline-flex; align-items: center; gap: 6px; min-height: 40px; padding: 0 12px; border-radius: 6px; color: var(--muted); text-decoration: none; font-size: 14px; font-weight: 500;
      transition: background-color 150ms ease-out, color 150ms ease-out, scale 150ms ease-out; }
    .nav:hover { background: var(--accentbg); color: var(--accent); }
    .nav:active { scale: .97; }
    .nav.act { background: var(--accentbg); color: var(--accent); box-shadow: inset 0 -2px 0 var(--accent); }
    .salir { display: inline-flex; align-items: center; gap: 6px; }
    .salir:hover { color: var(--del); border-color: var(--del); }
    @media (prefers-reduced-motion: no-preference) {
      .nav svg, .salir svg { transition: translate 150ms ease-out; }
      .nav:hover svg { translate: 0 -1px; } .salir:hover svg { translate: 2px 0; }
    }
    .tema { min-height: 40px; padding: 0 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: var(--ink); font-size: 14px; }
    main { flex: 1; min-height: 0; overflow: auto; }
  `,
  template: `
    <header>
      <a class="marca" routerLink="/"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.marca" /></svg>ArqApp</a>
      <nav class="migas" aria-label="Ruta">
        @for (m of migas.migas(); track $index) { <span>/ {{ m }}</span> }
      </nav>
      <span class="sp"></span>
      <select class="tema" aria-label="Tema" [ngModel]="tema.tema()" (ngModelChange)="tema.tema.set($event)">
        @for (t of temas; track t[0]) { <option [value]="t[0]">{{ t[1] }}</option> }
      </select>
      <a class="nav" routerLink="/catalogo" routerLinkActive="act" ariaCurrentWhenActive="page"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.catalogo" /></svg>Catálogo</a>
      <a class="nav" routerLink="/plsql" routerLinkActive="act" ariaCurrentWhenActive="page"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.plsql" /></svg>Validar PL/SQL</a>
      <a class="nav" routerLink="/ayuda"routerLinkActive="act" ariaCurrentWhenActive="page"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.ayuda" /></svg>Ayuda</a>
      @if (sesion.usuario(); as u) {
        <a class="nav" routerLink="/perfil" routerLinkActive="act" ariaCurrentWhenActive="page"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.perfil" /></svg>Perfil</a>
        @if (admin()) { <a class="nav" routerLink="/admin" routerLinkActive="act" ariaCurrentWhenActive="page"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.admin" /></svg>Administración</a> }
        <span class="chip">{{ u.nombre }} · {{ u.rol }}</span>
        <button class="btn salir" type="button" (click)="confirmarSalida.set(true)"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="ic.salir" /></svg>Cerrar sesión</button>
      }
    </header>
    <main><router-outlet /></main>
    @if (confirmarSalida()) {
      <app-confirmar titulo="Cerrar sesión" texto="¿Seguro que quieres cerrar la sesión?" boton="Cerrar sesión" (aceptar)="salir()" (cerrar)="confirmarSalida.set(false)" />
    }
  `,
})
export class ShellComponent {
  readonly sesion = inject(SesionService);
  readonly migas = inject(MigasService);
  readonly tema = inject(TemaService);
  readonly temas = Object.entries(TEMAS);
  readonly ic = ICONOS;
  readonly admin = computed(() => esAdmin(this.sesion.usuario()?.rol));
  private readonly router = inject(Router);
  readonly confirmarSalida = signal(false);

  async salir() {
    this.confirmarSalida.set(false);
    await this.sesion.salir();
    await this.router.navigate(['/login']);
  }
}
