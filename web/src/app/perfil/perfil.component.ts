import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../api/api';
import { apiTokensMcpGet } from '../api/fn/api/api-tokens-mcp-get';
import { apiTokensMcpIdDelete } from '../api/fn/api/api-tokens-mcp-id-delete';
import { apiTokensMcpPost } from '../api/fn/api/api-tokens-mcp-post';
import { TokenCreado, TokenResumen } from '../api/models';
import { fechaCorta } from '../core/estados';
import { MigasService } from '../core/migas.service';
import { SesionService, mensajeError } from '../core/sesion.service';
import { ConfirmarDialog } from '../editor/confirmar.dialog';
import { ModalDirective } from '../core/modal.directive';

/// Configuración lista para pegar en cada cliente MCP. El origen es el de esta página (la API sirve la SPA y el MCP en el mismo host).
export const clientesMcp = (origen: string, token: string) => {
  const srv = { type: 'http', url: `${origen}/mcp`, headers: { Authorization: `Bearer ${token}` } };
  return [
    { cliente: 'Claude Code', donde: 'ejecuta:', texto: `claude mcp add --transport http arqapp ${srv.url} --header "Authorization: Bearer ${token}"` },
    { cliente: 'GitHub Copilot CLI', donde: 'agrega a ~/.copilot/mcp-config.json:', texto: JSON.stringify({ mcpServers: { arqapp: { ...srv, tools: ['*'] } } }, null, 2) },
    { cliente: 'Copilot en VS Code', donde: 'agrega a .vscode/mcp.json:', texto: JSON.stringify({ servers: { arqapp: srv } }, null, 2) },
  ];
};

/// Perfil: tokens MCP de la persona. El valor del token se muestra una sola vez y no se guarda en ningún lado.
@Component({
  selector: 'app-perfil',
  imports: [FormsModule, ConfirmarDialog, ModalDirective],
  styles: `
    :host { display: block; max-width: 800px; margin: 0 auto; padding: 24px 16px 48px; }
    h1 { margin: 0 0 4px; font-size: 22px; } h2 { font-size: 16px; margin: 24px 0 8px; }
    table { width: 100%; border-collapse: collapse; font-size: 14px; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; }
    th, td { text-align: left; padding: 8px 12px; border-bottom: 1px solid var(--line); }
    th { color: var(--muted); font-weight: 500; font-size: 13px; }
    form { display: flex; gap: 8px; flex-wrap: wrap; align-items: flex-end; }
    pre { margin: 0; padding: 10px 12px; background: var(--soft); border: 1px solid var(--line); border-radius: 6px; white-space: pre-wrap; overflow-wrap: anywhere; font-size: 13px; }
    .modal { max-height: 90dvh; } .mb { overflow-y: auto; }
    .vigente { color: var(--new); } .inactivo { color: var(--muted); }
  `,
  template: `
    <h1>Perfil</h1>
    <p class="empty">{{ sesion.usuario()?.nombre }} · {{ sesion.usuario()?.rol }}</p>
    <h2>Tokens MCP</h2>
    <p class="empty" style="margin-bottom:12px">Un token deja que Claude Code o GitHub Copilot lean y cargue diseños en tu nombre. Las operaciones quedan firmadas con tu usuario y la vía MCP.</p>
    <form (ngSubmit)="crear()">
      <label class="campo">Nombre del token<input name="nombre" [(ngModel)]="nombre" placeholder="Mi notebook" required /></label>
      <label class="campo">Vigencia (días)<input name="dias" type="number" min="1" max="365" [(ngModel)]="dias" style="width:110px" /></label>
      <button class="btn pri" [disabled]="ocupado() || !nombre.trim()">Crear token</button>
    </form>
    @if (error()) { <p class="error" role="alert" style="margin-top:12px">{{ error() }}</p> }
    <table style="margin-top:16px">
      <thead><tr><th>Nombre</th><th>Creado</th><th>Vence</th><th>Estado</th><th></th></tr></thead>
      <tbody>
        @for (t of tokens(); track t.id) {
          <tr>
            <td>{{ t.nombre }}</td><td>{{ fecha(t.creadoEn) }}</td><td>{{ fecha(t.expiraEn) || 'Nunca' }}</td>
            <td [class]="estado(t) === 'Vigente' ? 'vigente' : 'inactivo'">{{ estado(t) }}</td>
            <td>@if (estado(t) === 'Vigente') { <button class="link" type="button" style="color:var(--del)" (click)="porRevocar.set(t)">Revocar</button> }</td>
          </tr>
        } @empty { <tr><td colspan="5" class="empty">Todavía no tienes tokens.</td></tr> }
      </tbody>
    </table>
    @if (creado(); as c) {
      <!-- Solo Esc o "Listo": el token se muestra una vez, y un clic fuera no debe perderlo. -->
      <dialog appModal #dlg class="modal" closedby="closerequest" aria-labelledby="tk-t" (close)="cerrarToken()">
          <div class="mh"><h1 id="tk-t">Token creado: {{ c.nombre }}</h1><p>Cópialo ahora: no se vuelve a mostrar.</p></div>
          <div class="mb">
            <pre class="mono">{{ c.token }}</pre>
            <div><button type="button" class="btn" (click)="copiar(c.token)">{{ copiado() === 'token' ? 'Copiado' : 'Copiar token' }}</button></div>
            @for (k of clientes(c.token); track k.cliente) {
              <p class="note">Para conectar {{ k.cliente }}, {{ k.donde }}</p>
              <pre class="mono">{{ k.texto }}</pre>
              <div><button type="button" class="btn" (click)="copiar(k.texto, k.cliente)">{{ copiado() === k.cliente ? 'Copiado' : 'Copiar' }}</button></div>
            }
          </div>
          <div class="mf"><button type="button" class="btn pri" (click)="dlg.close()">Listo</button></div>
      </dialog>
    }
    @if (porRevocar(); as t) {
      <app-confirmar titulo="Revocar {{ t.nombre }}" boton="Revocar" texto="Quien tenga este token deja de poder usarlo de inmediato. No se puede deshacer." (aceptar)="revocar(t)" (cerrar)="porRevocar.set(null)" />
    }
  `,
})
export class PerfilComponent {
  readonly sesion = inject(SesionService);
  private readonly api = inject(Api);
  readonly tokens = signal<TokenResumen[]>([]);
  /// Vive solo mientras el diálogo está abierto; al cerrarlo se descarta.
  readonly creado = signal<TokenCreado | null>(null);
  readonly porRevocar = signal<TokenResumen | null>(null);
  readonly copiado = signal('');
  readonly ocupado = signal(false);
  readonly error = signal('');
  readonly fecha = fechaCorta;
  nombre = '';
  dias: number | null = 90;

  constructor() { inject(MigasService).migas.set(['Perfil']); void this.cargar(); }

  clientes(token: string) { return clientesMcp(location.origin, token); }

  estado(t: TokenResumen) {
    if (t.revocadoEn) return 'Revocado';
    return t.expiraEn && new Date(t.expiraEn).getTime() < Date.now() ? 'Vencido' : 'Vigente';
  }

  async cargar() {
    try { this.tokens.set(await this.api.invoke(apiTokensMcpGet)); } catch (e) { this.error.set(mensajeError(e)); }
  }

  async crear() {
    this.ocupado.set(true); this.error.set('');
    try {
      this.creado.set(await this.api.invoke(apiTokensMcpPost, { body: { nombre: this.nombre.trim(), dias: this.dias || null } }));
      this.nombre = '';
      await this.cargar();
    } catch (e) { this.error.set(mensajeError(e)); }
    this.ocupado.set(false);
  }

  cerrarToken() { this.creado.set(null); this.copiado.set(''); }

  async copiar(texto: string, que = 'token') {
    try { await navigator.clipboard.writeText(texto); this.copiado.set(que); } catch { this.error.set('No se pudo copiar: selecciona el texto y cópialo a mano.'); }
  }

  async revocar(t: TokenResumen) {
    this.porRevocar.set(null);
    try { await this.api.invoke(apiTokensMcpIdDelete, { id: t.id }); } catch (e) { this.error.set(mensajeError(e)); }
    await this.cargar();
  }
}
