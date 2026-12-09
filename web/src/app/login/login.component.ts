import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { SesionService, mensajeError } from '../core/sesion.service';
import { ReglasClaveComponent } from '../core/reglas-clave';

@Component({
  selector: 'app-login',
  imports: [FormsModule, ReglasClaveComponent],
  styles: `
    :host { display: grid; place-items: center; min-height: 100vh; padding: 16px; }
    form { width: min(380px, 100%); display: flex; flex-direction: column; gap: 14px; padding: 24px; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; }
    h1 { margin: 0; font-size: 18px; }
    .clave { position: relative; display: flex; }
    .clave input { flex: 1; min-width: 0; padding-right: 44px; }
    .clave input::-ms-reveal { display: none; } /* Edge pone su propio ojo: quedarían dos */
    /* Ojo dentro del input: 40×40 para el dedo, y el input deja espacio a la derecha para que el texto no quede debajo. */
    .ojo { position: absolute; inset-block: 0; right: 0; width: 40px; display: grid; place-items: center; border: 0; border-radius: 0 6px 6px 0; background: none; color: var(--muted); }
    .ojo:hover { color: var(--accent); }
    .ojo svg { width: 18px; height: 18px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
  `,
  template: `
    <form (ngSubmit)="enviar()">
      <h1>{{ primera() ? 'Crear la primera cuenta' : 'Iniciar sesión' }}</h1>
      @if (primera()) {
        <label class="campo">Nombre<input name="nombre" [(ngModel)]="nombre" required autocomplete="name" /></label>
      }
      <label class="campo">Correo<input name="email" type="email" [(ngModel)]="email" required autocomplete="username" /></label>
      <div class="campo"><label for="password">Contraseña</label>
        @if (primera()) { <app-reglas-clave id="reglas-clave" [clave]="password" /> }
        <span class="clave">
          <input id="password" name="password" [type]="verClave() ? 'text' : 'password'" [(ngModel)]="password" required
            [attr.autocomplete]="primera() ? 'new-password' : 'current-password'" [attr.aria-describedby]="primera() ? 'reglas-clave' : null" />
          <button class="ojo" type="button" [attr.aria-label]="verClave() ? 'Ocultar contraseña' : 'Mostrar contraseña'" [attr.aria-pressed]="verClave()"
            [title]="verClave() ? 'Ocultar contraseña' : 'Mostrar contraseña'" (click)="verClave.set(!verClave())">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="verClave() ? ojoTachado : ojo" /></svg>
          </button>
        </span>
      </div>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      <button class="btn pri" type="submit" [disabled]="ocupado()">{{ primera() ? 'Crear cuenta' : 'Entrar' }}</button>
      @if (puedeCrear()) {
        <button class="link" type="button" (click)="primera.set(!primera())">{{ primera() ? 'Ya tengo cuenta' : 'Crear la primera cuenta' }}</button>
      }
    </form>
  `,
})
export class LoginComponent {
  private readonly sesion = inject(SesionService);
  private readonly router = inject(Router);
  private readonly ruta = inject(ActivatedRoute);

  email = '';
  nombre = '';
  password = '';
  readonly error = signal('');
  readonly ocupado = signal(false);
  readonly primera = signal(false);
  readonly verClave = signal(false);
  /// Íconos Lucide eye / eye-off, como los del shell.
  readonly ojo = 'M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0';
  readonly ojoTachado = 'M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49M14.084 14.158a3 3 0 0 1-4.242-4.242M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143M2 2l20 20';
  /// Se oculta cuando la API responde 409 (ya existe una cuenta).
  readonly puedeCrear = signal(true);

  async enviar() {
    this.error.set('');
    this.ocupado.set(true);
    try {
      if (this.primera()) await this.sesion.crearPrimeraCuenta(this.email, this.nombre, this.password);
      else await this.sesion.entrar(this.email, this.password);
      await this.router.navigateByUrl(this.ruta.snapshot.queryParamMap.get('volver') ?? '/');
    } catch (e) {
      if (this.primera() && (e as { status?: number }).status === 409) { this.puedeCrear.set(false); this.primera.set(false); }
      this.error.set(mensajeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
