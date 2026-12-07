import { Injectable, computed, inject, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { SesionService } from '../core/sesion.service';

/// Una persona con el diseño abierto (DisenoHub.Presentes). `color`: 1..6, el token --presencia-N.
/// `editando`: la caja que tiene tomada porque la edita en el panel (solo aviso; la API no lo exige).
export interface Presente { usuarioId: string; nombre: string; color: number; nivel: string | null; edita: boolean; seleccion: string[]; editando: string | null }
interface Entrada { color: number; edita: boolean; sinCupo: boolean }
export interface Cursor { x: number; y: number; t: number }

/// Presencia en vivo (spec 2026-12-07): una conexión de SignalR al diseño abierto. La sesión va por la cookie del mismo origen.
/// Root y no del editor: el interceptor manda el id de conexión (X-Conexion) para que el aviso de un cambio no vuelva a esta pestaña.
@Injectable({ providedIn: 'root' })
export class PresenciaService {
  private readonly sesion = inject(SesionService);
  private hub?: HubConnection;
  private deployId: string | null = null;
  private parada?: Promise<void>;

  readonly conexionId = signal<string | null>(null);
  private readonly todos = signal<Presente[]>([]);
  /// Las demás personas (una por usuario, aunque tenga varias pestañas).
  readonly presentes = computed(() => this.todos().filter(p => p.usuarioId !== this.sesion.usuario()?.id));
  /// false si el hub dice que se mira (sin permiso o sin cupo). Sin conexión, manda el permiso de la API, como antes.
  readonly edita = signal(true);
  /// Entró en solo lectura porque ya hay 6 editando; `cupoLibre` cuando alguien se fue.
  readonly sinCupo = signal(false);
  readonly cupoLibre = signal(false);
  readonly cursores = signal<Record<string, Cursor>>({});

  /// Los registra el editor al abrirse.
  alCambio = (): void => undefined;
  alMovido = (_nivel: string | null, _cambios: Record<string, unknown>): void => undefined;
  alArrastre = (_usuarioId: string, _id: string, _x: number, _y: number): void => undefined;

  async entrar(deployId: string) {
    this.deployId = deployId;
    this.hub ??= this.crear();
    try {
      await this.parada; // salir() de un editor anterior: no se puede arrancar mientras se cierra
      if (this.hub.state === HubConnectionState.Disconnected) await this.hub.start();
      await this.unirse();
    } catch { /* sin presencia se edita igual: los permisos siguen en la API */ }
  }

  async salir() {
    this.deployId = null;
    this.limpiar();
    this.edita.set(true);
    this.parada = this.hub?.stop().catch(() => undefined);
    await this.parada;
  }

  nivel(id: string | null) { this.enviar('Nivel', id); }

  /// Quién tiene tomada esta caja (otra persona que la edita), o undefined.
  tomadaPor(id: string | null | undefined) { return id ? this.presentes().find(p => p.editando === id) : undefined; }

  /// Toma la caja que se edita en el panel, o la suelta con null. Sin conexión no hay a quién avisar: se edita igual.
  private tomada: string | null = null;
  editando(id: string | null) {
    if (id === this.tomada) return;
    this.tomada = id;
    if (this.hub?.state === HubConnectionState.Connected && this.deployId)
      this.hub.invoke<boolean>('Editando', id).then(ok => { if (!ok && this.tomada === id) this.tomada = null; }, () => undefined);
  }
  /// Cursor y arrastre: a lo más uno cada 50 ms (~20 por segundo); gana el último.
  cursor(x: number, y: number) { this.limitar('Cursor', [x, y]); }
  arrastre(id: string, x: number, y: number) { this.limitar('Arrastre', [id, x, y]); }
  seleccion(ids: string[]) { this.enviar('Seleccion', ids); }

  async pasarAEditar() {
    const ok = await this.hub?.invoke<boolean>('PasarAEditar').catch(() => false);
    if (ok) { this.edita.set(true); this.sinCupo.set(false); this.cupoLibre.set(false); }
    return !!ok;
  }

  private async unirse() {
    if (!this.hub || !this.deployId) return;
    const e = await this.hub.invoke<Entrada>('Entrar', this.deployId);
    this.conexionId.set(this.hub.connectionId);
    this.edita.set(e.edita);
    this.sinCupo.set(e.sinCupo);
    this.cupoLibre.set(false);
  }

  private limpiar() { this.tomada = null; this.todos.set([]); this.cursores.set({}); this.conexionId.set(null); this.sinCupo.set(false); this.cupoLibre.set(false); }

  private readonly porEnviar = new Map<string, unknown[]>();
  private limitarT?: ReturnType<typeof setTimeout>;
  private limitar(metodo: string, args: unknown[]) {
    this.porEnviar.set(metodo, args);
    this.limitarT ??= setTimeout(() => {
      this.limitarT = undefined;
      this.porEnviar.forEach((a, m) => this.enviar(m, ...a));
      this.porEnviar.clear();
    }, 50);
  }

  private enviar(metodo: string, ...args: unknown[]) {
    if (this.hub?.state === HubConnectionState.Connected && this.deployId) this.hub.send(metodo, ...args).catch(() => undefined);
  }

  private crear() {
    const h = new HubConnectionBuilder().withUrl('/hubs/diseno').withAutomaticReconnect().configureLogging(LogLevel.Warning).build();
    h.on('Presentes', (lista: Presente[]) => this.todos.set(lista));
    h.on('Cambio', () => this.alCambio());
    h.on('Movido', (nivel: string | null, cambios: Record<string, unknown>) => this.alMovido(nivel, cambios));
    h.on('CupoLibre', () => this.cupoLibre.set(true));
    // Le cambiaron el rol o la pertenencia al proyecto: pasa a mirar (o a editar) sin recargar.
    // Se recarga para que los permisos del diseño (y el motivo de solo lectura) queden al día.
    h.on('Permiso', (e: Entrada) => { this.edita.set(e.edita); this.sinCupo.set(e.sinCupo); if (e.edita) this.cupoLibre.set(false); this.alCambio(); });
    h.on('Cursor', (u: string, x: number, y: number) => this.cursores.update(c => ({ ...c, [u]: { x, y, t: Date.now() } })));
    h.on('Arrastre', (u: string, id: string, x: number, y: number) => this.alArrastre(u, id, x, y));
    // Al reconectar (corte de red, reinicio de la API) el servidor ya no recuerda nada: se vuelve a entrar y se recarga lo perdido.
    h.onreconnecting(() => this.limpiar());
    h.onreconnected(() => { void this.unirse().then(() => this.alCambio(), () => undefined); });
    return h;
  }
}
