import { computed, inject, Injectable, OnDestroy, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { firstValueFrom, race, Subscription } from 'rxjs';
import { map, take } from 'rxjs/operators';

import { GamePhase, GameSnapshot, PlayerSymbol } from '../models/game.models';
import { HubConnectionState, SignalRService } from './signalr.service';

const TOKEN_KEY = (roomId: string) => `utm-token-${roomId}`;

@Injectable({ providedIn: 'root' })
export class GameStateService implements OnDestroy {

  private readonly signalR = inject(SignalRService);

  // ── Connection ────────────────────────────────────────────────────────────

  readonly connectionState = toSignal(this.signalR.connectionState$, {
    initialValue: HubConnectionState.Disconnected,
  });
  readonly isConnected = computed(
    () => this.connectionState() === HubConnectionState.Connected
  );

  // ── Writable state ────────────────────────────────────────────────────────

  private readonly _roomId        = signal<string>('');
  private readonly _mySymbol      = signal<PlayerSymbol | null>(null);
  private readonly _snapshot      = signal<GameSnapshot | null>(null);
  private readonly _opponentLeft  = signal<boolean>(false);
  private readonly _error         = signal<string | null>(null);
  private readonly _countdown     = signal<number>(0);
  private readonly _nameSubmitted = signal<boolean>(false);

  // ── Public readonly ───────────────────────────────────────────────────────

  readonly roomId        = this._roomId.asReadonly();
  readonly mySymbol      = this._mySymbol.asReadonly();
  readonly snapshot      = this._snapshot.asReadonly();
  readonly opponentLeft  = this._opponentLeft.asReadonly();
  readonly error         = this._error.asReadonly();
  readonly countdown     = this._countdown.asReadonly();
  readonly nameSubmitted = this._nameSubmitted.asReadonly();

  // ── Computed ──────────────────────────────────────────────────────────────

  readonly phase = computed<GamePhase>(
    () => this._snapshot()?.phase ?? 'WaitingForPlayers'
  );

  readonly isMyTurn = computed(() => {
    const snap = this._snapshot();
    return snap?.phase === 'InProgress'
        && !snap.isFinished
        && snap.currentPlayer === this._mySymbol();
  });

  readonly myName = computed<string | null>(() => {
    const snap = this._snapshot();
    const sym  = this._mySymbol();
    if (!snap || !sym) return null;
    return sym === 'X' ? snap.playerXName : snap.playerOName;
  });

  readonly opponentName = computed<string | null>(() => {
    const snap = this._snapshot();
    const sym  = this._mySymbol();
    if (!snap || !sym) return null;
    return sym === 'X' ? snap.playerOName : snap.playerXName;
  });

  readonly myScore = computed<number>(() => {
    const snap = this._snapshot();
    const sym  = this._mySymbol();
    if (!snap || !sym) return 0;
    return sym === 'X' ? snap.xScore : snap.oScore;
  });

  readonly opponentScore = computed<number>(() => {
    const snap = this._snapshot();
    const sym  = this._mySymbol();
    if (!snap || !sym) return 0;
    return sym === 'X' ? snap.oScore : snap.xScore;
  });

  readonly iHaveVotedRematch = computed<boolean>(() => {
    const snap = this._snapshot();
    const sym  = this._mySymbol();
    if (!snap || !sym) return false;
    return sym === 'X' ? snap.rematchVotedX : snap.rematchVotedO;
  });

  readonly opponentVotedRematch = computed<boolean>(() => {
    const snap = this._snapshot();
    const sym  = this._mySymbol();
    if (!snap || !sym) return false;
    return sym === 'X' ? snap.rematchVotedO : snap.rematchVotedX;
  });

  /** i18n key for the status line in the game header. */
  readonly statusMessage = computed<string>(() => {
    const snap = this._snapshot();
    const ph   = snap?.phase ?? 'WaitingForPlayers';
    const my   = this._mySymbol();

    switch (ph) {
      case 'WaitingForPlayers': return 'game.waiting_opponent';
      case 'WaitingForNames': {
        const myName = my === 'X' ? snap?.playerXName : snap?.playerOName;
        return myName ? 'game.waiting_opponent_name' : 'game.enter_name';
      }
      case 'CountingDown': return 'game.game_starting';
      case 'InProgress':
        if (!snap) return 'game.waiting_opponent';
        if (this._opponentLeft()) return 'game.opponent_reconnecting';
        return snap.currentPlayer === my ? 'game.your_turn' : 'game.opponent_turn';
      case 'Finished':
        if (!snap) return 'game.waiting_opponent';
        if (snap.winner === 'Draw') return 'game.draw';
        return snap.winner === my ? 'game.you_win' : 'game.you_lose';
      default: return 'game.waiting_opponent';
    }
  });

  // ── Internal ──────────────────────────────────────────────────────────────

  private readonly subs       = new Subscription();
  private errorTimer: ReturnType<typeof setTimeout> | null = null;

  // ── Constructor ───────────────────────────────────────────────────────────

  constructor() {
    const { signalR } = this;

    this.subs.add(signalR.roomCreated$.subscribe(({ roomId, token }) => {
      this.persistToken(roomId, token);
      this._roomId.set(roomId);
      this._mySymbol.set('X');
    }));

    this.subs.add(signalR.joinedRoom$.subscribe(({ roomId, token }) => {
      this.persistToken(roomId, token);
      this._roomId.set(roomId);
      this._mySymbol.set('O');
    }));

    this.subs.add(signalR.reconnected$.subscribe(({ roomId, symbol, snapshot }) => {
      this._roomId.set(roomId);
      if (symbol) this._mySymbol.set(symbol);
      if (snapshot) {
        this._snapshot.set(snapshot);
        // Restore nameSubmitted flag if we already had a name
        const myName = symbol === 'X' ? snapshot.playerXName : snapshot.playerOName;
        if (myName) this._nameSubmitted.set(true);
      }
    }));

    this.subs.add(signalR.gameUpdated$.subscribe(snapshot => {
      this._snapshot.set(snapshot);
      this._opponentLeft.set(false);
      this.clearError();
      // Reset countdown display when transitioning away from CountingDown
      if (snapshot.phase !== 'CountingDown') this._countdown.set(0);
    }));

    this.subs.add(signalR.gameStarting$.subscribe(count => {
      this._countdown.set(count);
    }));

    this.subs.add(signalR.playerLeft$.subscribe(({ snapshot }) => {
      this._opponentLeft.set(true);
      if (snapshot) this._snapshot.set(snapshot);
    }));

    this.subs.add(signalR.error$.subscribe(msg => this.setError(msg)));
  }

  ngOnDestroy(): void {
    this.subs.unsubscribe();
    if (this.errorTimer !== null) clearTimeout(this.errorTimer);
  }

  // ── Public API ────────────────────────────────────────────────────────────

  async createRoom(): Promise<string> {
    await this.signalR.startConnection();

    const result$ = race(
      this.signalR.roomCreated$.pipe(take(1), map(p => ({ ok: true  as const, roomId: p.roomId }))),
      this.signalR.error$.pipe(     take(1), map(e => ({ ok: false as const, message: e      })))
    );
    const promise = firstValueFrom(result$);
    await this.signalR.createRoom();
    const result = await promise;
    if (!result.ok) throw new Error(result.message);
    return result.roomId;
  }

  async joinRoom(roomId: string): Promise<string> {
    await this.signalR.startConnection();

    const result$ = race(
      this.signalR.joinedRoom$.pipe(take(1), map(p => ({ ok: true  as const, roomId: p.roomId }))),
      this.signalR.error$.pipe(    take(1), map(e => ({ ok: false as const, message: e      })))
    );
    const promise = firstValueFrom(result$);
    await this.signalR.joinRoom(roomId);
    const result = await promise;
    if (!result.ok) throw new Error(result.message);
    return result.roomId;
  }

  async enterRoom(roomId: string): Promise<void> {
    if (this._roomId() === roomId && this._mySymbol() !== null) return;

    this._roomId.set(roomId);
    await this.signalR.startConnection();

    const token = this.loadToken(roomId);
    if (token) {
      await this.signalR.reconnect(roomId, token);
    } else {
      await this.signalR.joinRoom(roomId);
    }
  }

  /** Submits the player's display name. */
  setPlayerName(name: string): void {
    this._nameSubmitted.set(true);
    this.signalR.setPlayerName(this._roomId(), name);
  }

  /** Sends a move for the current room. Fire-and-forget; errors arrive via error$(). */
  makeMove(boardIndex: number, cellIndex: number): void {
    this.signalR.makeMove(this._roomId(), boardIndex, cellIndex);
  }

  /** Votes for a rematch. Fire-and-forget. */
  requestRematch(): void {
    this.signalR.requestRematch(this._roomId());
  }

  cleanup(): void {
    this._roomId.set('');
    this._mySymbol.set(null);
    this._snapshot.set(null);
    this._opponentLeft.set(false);
    this._countdown.set(0);
    this._nameSubmitted.set(false);
    this.clearError();
    this.signalR.stopConnection();
  }

  // ── Token persistence ─────────────────────────────────────────────────────

  private persistToken(roomId: string, token: string): void {
    try { sessionStorage.setItem(TOKEN_KEY(roomId), token); } catch { /* private mode */ }
  }

  private loadToken(roomId: string): string | null {
    try { return sessionStorage.getItem(TOKEN_KEY(roomId)); } catch { return null; }
  }

  // ── Error helpers ─────────────────────────────────────────────────────────

  private setError(message: string): void {
    if (this.errorTimer !== null) clearTimeout(this.errorTimer);
    this._error.set(message);
    this.errorTimer = setTimeout(() => this._error.set(null), 4000);
  }

  private clearError(): void {
    if (this.errorTimer !== null) { clearTimeout(this.errorTimer); this.errorTimer = null; }
    this._error.set(null);
  }
}
