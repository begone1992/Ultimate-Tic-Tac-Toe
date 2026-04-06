// ---------------------------------------------------------------------------
// Mirrors the backend models exactly. Keep in sync with the C# model layer.
// ---------------------------------------------------------------------------

export type PlayerSymbol = 'X' | 'O';
export type BoardOutcome = 'X' | 'O' | 'Draw';
export type GamePhase =
  | 'WaitingForPlayers'
  | 'WaitingForNames'
  | 'CountingDown'
  | 'InProgress'
  | 'Finished';

export interface SmallBoardSnapshot {
  cells: (PlayerSymbol | null)[];  // length 9, row-major
  winner: BoardOutcome | null;
  isFinished: boolean;
}

/** Full game state snapshot — payload shape of the "GameUpdated" SignalR event. */
export interface GameSnapshot {
  roomId: string;
  phase: GamePhase;

  // Connection IDs
  playerX: string | null;
  playerO: string | null;

  // Display names
  playerXName: string | null;
  playerOName: string | null;

  // Scores (persist across rematches)
  xScore: number;
  oScore: number;

  // Rematch voting
  rematchVotedX: boolean;
  rematchVotedO: boolean;

  // Board state
  currentPlayer: PlayerSymbol;
  nextBoardIndex: number | null;
  winner: BoardOutcome | null;
  isFinished: boolean;
  bigBoard: (BoardOutcome | null)[];
  boards: SmallBoardSnapshot[];
}

// ---------------------------------------------------------------------------
// SignalR event payloads
// ---------------------------------------------------------------------------

export interface RoomCreatedPayload {
  roomId: string;
  token: string;
}

export interface JoinedRoomPayload {
  roomId: string;
  token: string;
}

export interface ReconnectedPayload {
  roomId: string;
  symbol: PlayerSymbol | null;
  hasGame: boolean;
  snapshot: GameSnapshot | null;
}

export interface PlayerLeftPayload {
  roomId: string;
  snapshot: GameSnapshot | null;
}
