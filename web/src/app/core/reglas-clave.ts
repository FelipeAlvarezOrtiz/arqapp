import { Component, computed, input } from '@angular/core';

/// Las mismas reglas que exige Identity en la API (Program.cs: largo 12 y los requisitos por defecto).
const REGLAS = [
  { texto: 'Al menos 12 caracteres', cumple: (c: string) => c.length >= 12 },
  { texto: 'Una mayúscula (A-Z)', cumple: (c: string) => /[A-Z]/.test(c) },
  { texto: 'Una minúscula (a-z)', cumple: (c: string) => /[a-z]/.test(c) },
  { texto: 'Un número (0-9)', cumple: (c: string) => /\d/.test(c) },
  { texto: 'Un símbolo (no letra ni número)', cumple: (c: string) => /[^a-zA-Z0-9]/.test(c) },
] as const;

export const revisarClave = (clave: string) => REGLAS.map(r => ({ texto: r.texto, ok: r.cumple(clave) }));
export const claveValida = (clave: string) => REGLAS.every(r => r.cumple(clave));

/// Lista de requisitos de la contraseña: cada uno pasa a verde con ✓ cuando se cumple.
/// Se le pone un id al elemento para enlazarla desde el input con aria-describedby.
@Component({
  selector: 'app-reglas-clave',
  styles: `
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 2px; font-size: 12px; color: var(--muted); }
    li::before { content: '•'; display: inline-block; width: 1.2em; }
    li.ok { color: var(--new); }
    li.ok::before { content: '✓'; font-weight: 700; }
    .oculto { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
  `,
  template: `
    <ul>
      @for (r of reglas(); track r.texto) {
        <li [class.ok]="r.ok">{{ r.texto }}<span class="oculto">{{ r.ok ? ' (cumple)' : ' (falta)' }}</span></li>
      }
    </ul>
  `,
})
export class ReglasClaveComponent {
  readonly clave = input.required<string>();
  protected readonly reglas = computed(() => revisarClave(this.clave()));
}
