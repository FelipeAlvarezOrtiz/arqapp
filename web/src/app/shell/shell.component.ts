import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { esAdmin } from '../core/permisos';
import { ConfirmarDialog } from '../editor/confirmar.dialog';
import { MigasService } from '../core/migas.service';
import { SesionService } from '../core/sesion.service';
import { TEMAS, TemaService } from '../core/tema.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, FormsModule, ConfirmarDialog],
  styles: `
    :host { display: flex; flex-direction: column; height: 100vh; }
    header { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 10px 16px; background: var(--barra) top / 100% 3px no-repeat, var(--surface); border-bottom: 1px solid var(--line); }
    .marca { font-weight: 700; color: var(--ink); text-decoration: none; }
    .migas { display: flex; gap: 6px; font-size: 14px; color: var(--muted); }
    .sp { flex: 1; }
    header a:not(.marca) { color: var(--accent); text-decoration: none; font-size: 14px; }
    .tema { min-height: 40px; padding: 0 8px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: var(--ink); font-size: 14px; }
    main { flex: 1; min-height: 0; overflow: auto; }
  `,
  template: `
    <header>
      <a class="marca" routerLink="/">ArqApp</a>
      <nav class="migas" aria-label="Ruta">
        @for (m of migas.migas(); track $index) { <span>/ {{ m }}</span> }
      </nav>
      <span class="sp"></span>
      <select class="tema" aria-label="Tema" [ngModel]="tema.tema()" (ngModelChange)="tema.tema.set($event)">
        @for (t of temas; track t[0]) { <option [value]="t[0]">{{ t[1] }}</option> }
      </select>
      <a routerLink="/catalogo">Catálogo</a>
      @if (sesion.usuario(); as u) {
        <a routerLink="/perfil">Perfil</a>
        @if (admin()) { <a routerLink="/admin">Administración</a> }
        <span class="chip">{{ u.nombre }} · {{ u.rol }}</span>
        <button class="btn" type="button" (click)="confirmarSalida.set(true)">Cerrar sesión</button>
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
  readonly admin = computed(() => esAdmin(this.sesion.usuario()?.rol));
  private readonly router = inject(Router);
  readonly confirmarSalida = signal(false);

  async salir() {
    this.confirmarSalida.set(false);
    await this.sesion.salir();
    await this.router.navigate(['/login']);
  }
}
