import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { SesionService, mensajeError } from '../core/sesion.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  styles: `
    :host { display: grid; place-items: center; min-height: 100vh; padding: 16px; }
    form { width: min(380px, 100%); display: flex; flex-direction: column; gap: 14px; padding: 24px; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; }
    h1 { margin: 0; font-size: 18px; }
    .clave { display: flex; gap: 8px; align-items: center; }
    .clave input { flex: 1; min-width: 0; }
  `,
  template: `
    <form (ngSubmit)="enviar()">
      <h1>{{ primera() ? 'Crear la primera cuenta' : 'Iniciar sesión' }}</h1>
      @if (primera()) {
        <label class="campo">Nombre<input name="nombre" [(ngModel)]="nombre" required autocomplete="name" /></label>
      }
      <label class="campo">Correo<input name="email" type="email" [(ngModel)]="email" required autocomplete="username" /></label>
      <div class="campo"><label for="password">Contraseña</label>
        <span class="clave">
          <input id="password" name="password" [type]="verClave() ? 'text' : 'password'" [(ngModel)]="password" required autocomplete="current-password" />
          <button class="link" type="button" (click)="verClave.set(!verClave())">{{ verClave() ? 'Ocultar' : 'Mostrar' }}</button>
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
