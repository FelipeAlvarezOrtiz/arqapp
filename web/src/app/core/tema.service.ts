import { Injectable, effect, signal } from '@angular/core';

export const TEMAS = { sistema: 'Sistema', light: 'Claro', dark: 'Oscuro', andina: 'Andina' } as const;
export type Tema = keyof typeof TEMAS;

function guardado(): Tema {
  const t = localStorage.getItem('tema');
  return t !== null && t in TEMAS ? t as Tema : 'sistema';
}

/// Tema visual: va en <html data-theme> (tokens.css) y se recuerda en este navegador. Es preferencia de pantalla, no dato.
@Injectable({ providedIn: 'root' })
export class TemaService {
  readonly tema = signal<Tema>(guardado());

  constructor() {
    effect(() => {
      const t = this.tema();
      if (t === 'sistema') { delete document.documentElement.dataset['theme']; localStorage.removeItem('tema'); }
      else { document.documentElement.dataset['theme'] = t; localStorage.setItem('tema', t); }
    });
  }
}
