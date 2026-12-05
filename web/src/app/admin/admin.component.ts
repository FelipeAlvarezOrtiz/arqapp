import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../api/api';
import { apiUsuariosGet } from '../api/fn/api/api-usuarios-get';
import { apiUsuariosIdPatch } from '../api/fn/api/api-usuarios-id-patch';
import { apiUsuariosPost } from '../api/fn/api/api-usuarios-post';
import { UsuarioResumen } from '../api/models';
import { MigasService } from '../core/migas.service';
import { mensajeError } from '../core/sesion.service';

export const ROLES = ['Administrador', 'Arquitecto', 'Editor', 'Revisor', 'Lector'];

/// Administración de cuentas (solo Administrador; la API lo hace cumplir y la ruta lleva un guard).
@Component({
  selector: 'app-admin',
  imports: [FormsModule],
  styles: `
    :host { display: block; max-width: 900px; margin: 0 auto; padding: 24px 16px 48px; }
    h1 { margin: 0 0 4px; font-size: 22px; } h2 { font-size: 16px; margin: 24px 0 8px; }
    table { width: 100%; border-collapse: collapse; font-size: 14px; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; }
    th, td { text-align: left; padding: 8px 12px; border-bottom: 1px solid var(--line); }
    th { color: var(--muted); font-weight: 500; font-size: 13px; }
    td select { font-size: 14px; padding: 4px 6px; min-height: 34px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); }
    form { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 8px; align-items: end; }
    .campo select { min-height: 40px; padding: 0 10px; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); font-size: 15px; }
    .bloq { color: var(--del); }
  `,
  template: `
    <h1>Administración</h1>
    <p class="empty">Cuentas de la herramienta. El rol decide quién edita (Administrador y Editor), quién solo revisa y quién administra.</p>
    @if (error()) { <p class="error" role="alert" style="margin-top:12px">{{ error() }}</p> }
    <h2>Usuarios</h2>
    <table>
      <thead><tr><th>Nombre</th><th>Correo</th><th>Rol</th><th>Estado</th><th></th></tr></thead>
      <tbody>
        @for (u of usuarios(); track u.id) {
          <tr>
            <td>{{ u.nombre }}</td><td class="mono">{{ u.email }}</td>
            <td><select [attr.aria-label]="'Rol de ' + u.nombre" (change)="cambiar(u, { rol: valor($event) })">
              @for (r of roles; track r) { <option [selected]="r === u.rol">{{ r }}</option> }
            </select></td>
            <td [class.bloq]="u.bloqueado">{{ u.bloqueado ? 'Bloqueado' : 'Activo' }}</td>
            <td><button class="link" type="button" (click)="cambiar(u, { bloqueado: !u.bloqueado })">{{ u.bloqueado ? 'Desbloquear' : 'Bloquear' }}</button></td>
          </tr>
        }
      </tbody>
    </table>
    <h2>Crear cuenta</h2>
    <form (ngSubmit)="crear()">
      <label class="campo">Nombre<input name="nombre" [(ngModel)]="nombre" required /></label>
      <label class="campo">Correo<input name="email" type="email" [(ngModel)]="email" required /></label>
      <label class="campo">Contraseña<input name="password" type="password" autocomplete="new-password" [(ngModel)]="password" required /></label>
      <label class="campo">Rol<select name="rol" [(ngModel)]="rol">@for (r of roles; track r) { <option [value]="r">{{ r }}</option> }</select></label>
      <button class="btn pri" [disabled]="ocupado() || !nombre.trim() || !email.trim() || !password">Crear cuenta</button>
    </form>
  `,
})
export class AdminComponent {
  private readonly api = inject(Api);
  readonly roles = ROLES;
  readonly usuarios = signal<UsuarioResumen[]>([]);
  readonly error = signal('');
  readonly ocupado = signal(false);
  nombre = ''; email = ''; password = ''; rol = 'Editor';

  constructor() { inject(MigasService).migas.set(['Administración']); void this.cargar(); }

  valor(e: Event) { return (e.target as HTMLSelectElement).value; }

  async cargar() {
    try { this.usuarios.set(await this.api.invoke(apiUsuariosGet)); } catch (e) { this.error.set(mensajeError(e)); }
  }

  async cambiar(u: UsuarioResumen, cambio: { rol?: string; bloqueado?: boolean }) {
    if (cambio.rol === u.rol) return;
    this.error.set('');
    try {
      await this.api.invoke(apiUsuariosIdPatch, { id: u.id, body: { rol: cambio.rol ?? null, bloqueado: cambio.bloqueado ?? null } });
    } catch (e) { this.error.set(mensajeError(e)); }
    await this.cargar(); // la API es la fuente: tras un rechazo (409) la lista vuelve a lo real
  }

  async crear() {
    this.ocupado.set(true); this.error.set('');
    try {
      await this.api.invoke(apiUsuariosPost, { body: { nombre: this.nombre.trim(), email: this.email.trim(), password: this.password, rol: this.rol } });
      this.nombre = this.email = this.password = '';
      await this.cargar();
    } catch (e) { this.error.set(mensajeError(e)); }
    this.ocupado.set(false);
  }
}
