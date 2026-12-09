import { claveValida, revisarClave } from './reglas-clave';

describe('reglas de la contraseña', () => {
  it('marca cada regla por separado', () => {
    expect(revisarClave('abc').map(r => r.ok)).toEqual([false, false, true, false, false]);
    expect(revisarClave('ABC1!').map(r => r.ok)).toEqual([false, true, false, true, true]);
  });

  it('acepta solo cuando se cumplen todas', () => {
    expect(claveValida('Clave-Segura1')).toBe(true);
    expect(claveValida('Clave-Segura')).toBe(false); // sin número
    expect(claveValida('Corta-1A')).toBe(false); // largo
    expect(claveValida('ClaveSegura12')).toBe(false); // sin símbolo
  });
});
