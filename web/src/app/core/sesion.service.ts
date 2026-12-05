import { Injectable, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { UsuarioActual } from '../api/models';
import { apiAuthLoginPost } from '../api/fn/api/api-auth-login-post';
import { apiAuthLogoutPost } from '../api/fn/api/api-auth-logout-post';
import { apiAuthPrimeraCuentaPost } from '../api/fn/api/api-auth-primera-cuenta-post';
import { apiAuthYoGet } from '../api/fn/api/api-auth-yo-get';

/// La sesión vive en la cookie HttpOnly del servidor: aquí solo se guarda quién es el usuario (nada en localStorage).
@Injectable({ providedIn: 'root' })
export class SesionService {
  private readonly api = inject(Api);
  readonly usuario = signal<UsuarioActual | null>(null);

  async cargar() {
    try { this.usuario.set(await this.api.invoke(apiAuthYoGet)); }
    catch { this.usuario.set(null); }
  }

  async entrar(email: string, password: string) {
    await this.api.invoke(apiAuthLoginPost, { body: { email, password } });
    await this.cargar();
  }

  async crearPrimeraCuenta(email: string, nombre: string, password: string) {
    await this.api.invoke(apiAuthPrimeraCuentaPost, { body: { email, nombre, password } });
    await this.entrar(email, password);
  }

  async salir() {
    try { await this.api.invoke(apiAuthLogoutPost); } finally { this.usuario.set(null); }
  }
}

/// Texto en español de un error de la API (ProblemDetails.detail), o el genérico.
export function mensajeError(e: unknown): string {
  type Problema = { detail?: string; title?: string; errors?: Record<string, string[]> };
  let err = (e as { error?: Problema | string })?.error;
  // Los endpoints sin cuerpo se piden con responseType 'text': el ProblemDetails llega como string.
  if (typeof err === 'string') { try { err = JSON.parse(err) as Problema; } catch { err = undefined; } }
  const validacion = err?.errors ? Object.values(err.errors).flat().join(' ') : '';
  return err?.detail ?? (validacion || err?.title) ?? 'No se pudo completar la acción.';
}
