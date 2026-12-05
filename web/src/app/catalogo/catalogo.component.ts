import { Component, inject } from '@angular/core';
import { MigasService } from '../core/migas.service';
import { BuscadorComponent } from './buscador.component';

/// Catálogo global entre sistemas: qué piezas existen, de quién son y quién las usa.
@Component({
  selector: 'app-catalogo',
  imports: [BuscadorComponent],
  styles: `:host { display: block; max-width: 900px; margin: 0 auto; padding: 24px 16px 48px; } h1 { margin: 0 0 4px; font-size: 22px; }`,
  template: `
    <h1>Catálogo</h1>
    <p class="empty" style="margin-bottom:16px">Las piezas compartidas entre sistemas. Para agregar una a un diseño, usa «Agregar del catálogo» dentro del editor.</p>
    <app-buscador />
  `,
})
export class CatalogoComponent {
  constructor() { inject(MigasService).migas.set(['Catálogo']); }
}
