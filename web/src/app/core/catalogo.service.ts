import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/// Forma de catalog/tipos.json, servido tal cual por GET /api/catalogo (el OpenAPI no lo tipa).
export interface Campo { clave: string; etiqueta: string; control: 'opcion' | 'texto' | 'area'; opciones: string[]; obligatorio: boolean }
export interface TipoCatalogo { etiqueta: string; plural: string; color: string; campoClave: string | null; forma: 'tbl' | 'uml' | 'ep' | null; campos: Campo[]; hijos: string[] }
export interface Catalogo { raiz: string[]; tipos: Record<string, TipoCatalogo>; camposPorMotor: Record<string, Campo[]> }

/// Campos de un componente: los del tipo y, en una BD, los del motor elegido (como `fieldsOf` del prototipo).
export function camposDe(cat: Catalogo, tipo: string, props: Record<string, unknown>): Campo[] {
  const base = cat.tipos[tipo]?.campos ?? [];
  return tipo === 'db' ? [...base, ...(cat.camposPorMotor[String(props['motor'] ?? '')] ?? [])] : base;
}

export const esContenedor = (cat: Catalogo, tipo: string) => (cat.tipos[tipo]?.hijos.length ?? 0) > 0;

@Injectable({ providedIn: 'root' })
export class CatalogoService {
  private readonly http = inject(HttpClient);
  readonly catalogo = signal<Catalogo | null>(null);

  async cargar(): Promise<Catalogo> {
    const c = this.catalogo() ?? await firstValueFrom(this.http.get<Catalogo>('/api/catalogo'));
    this.catalogo.set(c);
    return c;
  }
}
