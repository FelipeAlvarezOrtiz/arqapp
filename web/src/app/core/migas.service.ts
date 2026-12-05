import { Injectable, signal } from '@angular/core';

/// Las pantallas publican aquí su ruta de migas y el shell la muestra.
@Injectable({ providedIn: 'root' })
export class MigasService {
  readonly migas = signal<string[]>([]);
}
