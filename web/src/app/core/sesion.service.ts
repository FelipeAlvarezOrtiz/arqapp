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

type Problema<D = unknown> = { detail?: string; title?: string; errors?: Record<string, string[]>; detalle?: D };

/// ProblemDetails de un error de la API. Los endpoints sin cuerpo se piden con responseType 'text': ahí llega como string.
export function problema<D = unknown>(e: unknown): Problema<D> | undefined {
  const err = (e as { error?: Problema<D> | string })?.error;
  if (typeof err !== 'string') return err;
  try { return JSON.parse(err) as Problema<D>; } catch { return undefined; }
}

/// Texto en español de un error de la API (ProblemDetails.detail), o el genérico.
export function mensajeError(e: unknown): string {
  const err = problema(e);
  const validacion = err?.errors ? Object.values(err.errors).flat().join(' ') : '';
  return err?.detail ?? (validacion || err?.title) ?? 'No se pudo completar la acción.';
}
