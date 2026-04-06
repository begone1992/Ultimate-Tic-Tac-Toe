import { Injectable, OnDestroy } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { BehaviorSubject, Subject } from 'rxjs';

import { environment } from '../../../environments/environment';
import {
  GameSnapshot,
  JoinedRoomPayload,
  PlayerLeftPayload,
  ReconnectedPayload,
  RoomCreatedPayload,
} from '../models/game.models';

export { HubConnectionState } from '@microsoft/signalr';

@Injectable({ providedIn: 'root' })
export class SignalRService implements OnDestroy {

  // ── Connection state ──────────────────────────────────────────────────────

  readonly connectionState$ = new BehaviorSubject<signalR.HubConnectionState>(
    signalR.HubConnectionState.Disconnected
  );

  // ── Server → Client events ────────────────────────────────────────────────

  readonly roomCreated$    = new Subject<RoomCreatedPayload>();
  readonly joinedRoom$     = new Subject<JoinedRoomPayload>();
  readonly reconnected$    = new Subject<ReconnectedPayload>();
  readonly gameUpdated$    = new Subject<GameSnapshot>();
  readonly gameStarting$   = new Subject<number>();   // countdown tick (3, 2, 1)
  readonly playerLeft$     = new Subject<PlayerLeftPayload>();
  readonly error$          = new Subject<string>();

  // ── Private ───────────────────────────────────────────────────────────────

  private connection: signalR.HubConnection;

  constructor() {
    this.connection = this.buildConnection();
    this.registerHandlers();
  }

  // ── Accessors ─────────────────────────────────────────────────────────────

  get connectionId(): string | null {
    return this.connection.connectionId;
  }

  // ── Lifecycle ─────────────────────────────────────────────────────────────

  async startConnection(): Promise<void> {
    if (this.connection.state !== signalR.HubConnectionState.Disconnected) return;

    this.connectionState$.next(signalR.HubConnectionState.Connecting);
    try {
      await this.connection.start();
      this.connectionState$.next(signalR.HubConnectionState.Connected);
    } catch (err) {
      this.connectionState$.next(signalR.HubConnectionState.Disconnected);
      throw err;
    }
  }

  async stopConnection(): Promise<void> {
    await this.connection.stop();
  }

  ngOnDestroy(): void {
    this.connection.stop();
  }

  // ── Client → Server methods ───────────────────────────────────────────────

  createRoom(): Promise<void>                                   { return this.connection.invoke('CreateRoom'); }
  joinRoom(roomId: string): Promise<void>                       { return this.connection.invoke('JoinRoom', roomId); }
  setPlayerName(roomId: string, name: string): Promise<void>   { return this.connection.invoke('SetPlayerName', roomId, name); }
  makeMove(roomId: string, bi: number, ci: number): Promise<void> { return this.connection.invoke('MakeMove', roomId, bi, ci); }
  requestRematch(roomId: string): Promise<void>                 { return this.connection.invoke('RequestRematch', roomId); }
  reconnect(roomId: string, token: string): Promise<void>       { return this.connection.invoke('Reconnect', roomId, token); }

  // ── Private helpers ───────────────────────────────────────────────────────

  private buildConnection(): signalR.HubConnection {
    return new signalR.HubConnectionBuilder()
      .withUrl(environment.hubUrl)
      .withAutomaticReconnect()
      .configureLogging(
        environment.production ? signalR.LogLevel.Warning : signalR.LogLevel.Information
      )
      .build();
  }

  private registerHandlers(): void {
    this.connection.on('RoomCreated',  (p: RoomCreatedPayload)  => this.roomCreated$.next(p));
    this.connection.on('JoinedRoom',   (p: JoinedRoomPayload)   => this.joinedRoom$.next(p));
    this.connection.on('Reconnected',  (p: ReconnectedPayload)  => this.reconnected$.next(p));
    this.connection.on('GameUpdated',  (p: GameSnapshot)        => this.gameUpdated$.next(p));
    this.connection.on('GameStarting', (count: number)          => this.gameStarting$.next(count));
    this.connection.on('PlayerLeft',   (p: PlayerLeftPayload)   => this.playerLeft$.next(p));
    this.connection.on('Error',        (msg: string)            => this.error$.next(msg));

    this.connection.onreconnecting(() => this.connectionState$.next(signalR.HubConnectionState.Reconnecting));
    this.connection.onreconnected (() => this.connectionState$.next(signalR.HubConnectionState.Connected));
    this.connection.onclose       (() => this.connectionState$.next(signalR.HubConnectionState.Disconnected));
  }
}
