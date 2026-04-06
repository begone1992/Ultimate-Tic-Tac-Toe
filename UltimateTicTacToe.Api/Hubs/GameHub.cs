using Microsoft.AspNetCore.SignalR;
using UltimateTicTacToe.Api.Infrastructure;
using UltimateTicTacToe.Api.Models;
using UltimateTicTacToe.Api.Services;

namespace UltimateTicTacToe.Api.Hubs;

/// <summary>
/// Real-time game hub.
///
/// Client → Server  : CreateRoom | JoinRoom | SetPlayerName | MakeMove | RequestRematch | Reconnect
/// Server → Client  : RoomCreated | JoinedRoom | Reconnected | GameUpdated | GameStarting | PlayerLeft | Error
///
/// Phase flow
/// ──────────
/// WaitingForPlayers → (P2 joins) → WaitingForNames → (both names set) → CountingDown
///   → (countdown) → InProgress → (game over) → Finished → (both rematch) → CountingDown → …
///
/// Thread-safety model
/// ───────────────────
/// GameRoom mutations  : per-room object lock inside GameRoomService.
/// GameState mutations : per-room SemaphoreSlim (one slot) in InMemoryGameStore.
/// Countdown tasks     : one CancellationTokenSource per room; cancelled on disconnect/rematch.
/// MakeMove            : two-phase check — fast pre-check, authoritative re-check under semaphore.
/// </summary>
public sealed class GameHub : Hub
{
    private static readonly TimeSpan SemaphoreTimeout = TimeSpan.FromSeconds(10);

    private readonly IHubContext<GameHub> _ctx; // used by background countdown tasks
    private readonly IGameRoomService     _roomService;
    private readonly IGameService         _gameService;
    private readonly InMemoryGameStore    _store;

    public GameHub(
        IHubContext<GameHub> ctx,
        IGameRoomService     roomService,
        IGameService         gameService,
        InMemoryGameStore    store)
    {
        _ctx         = ctx;
        _roomService = roomService;
        _gameService = gameService;
        _store       = store;
    }

    // =========================================================================
    // Client → Server
    // =========================================================================

    /// <summary>
    /// Creates a new room, joins it as Player X, and sends an initial snapshot
    /// (Phase = WaitingForPlayers) to the caller.
    /// </summary>
    public async Task CreateRoom()
    {
        var room   = _roomService.CreateRoom();
        var joined = _roomService.JoinRoom(room.Id, Context.ConnectionId, Context.ConnectionId);
        if (joined is null) { await Clients.Caller.SendAsync("Error", "Failed to create room."); return; }

        // Initialise game state immediately so the snapshot always exists.
        var state = _gameService.CreateGame(room.Id);
        _store.SetGameState(room.Id, state);

        await Groups.AddToGroupAsync(Context.ConnectionId, room.Id);
        await Clients.Caller.SendAsync("RoomCreated", new
        {
            roomId = room.Id,
            token  = joined.PlayerX?.Token,
        });
    }

    /// <summary>
    /// Joins an existing room as Player O.
    /// Transitions phase to WaitingForNames and broadcasts an updated snapshot to both players.
    /// </summary>
    public async Task JoinRoom(string roomId)
    {
        var room = _roomService.JoinRoom(roomId, Context.ConnectionId, Context.ConnectionId);
        if (room is null)
        {
            await Clients.Caller.SendAsync("Error", "Room not found or is already full.");
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, roomId);
        await Clients.Caller.SendAsync("JoinedRoom", new
        {
            roomId,
            token = room.PlayerO?.Token,
        });

        if (room.Status == GameStatus.WaitingForNames)
        {
            var state    = _store.GetGameState(roomId) ?? _gameService.CreateGame(roomId);
            var updated  = state with { Phase = GamePhase.WaitingForNames };
            _store.SetGameState(roomId, updated);
            await Clients.Group(roomId).SendAsync("GameUpdated", BuildSnapshot(room, updated));
        }
    }

    /// <summary>
    /// Records the display name for the calling player.
    /// When both players have submitted names the countdown is triggered automatically.
    /// </summary>
    public async Task SetPlayerName(string roomId, string name)
    {
        // Sanitise
        name = name.Trim();
        if (name.Length > 24) name = name[..24];

        var semaphore = _store.GetOrAddRoomSemaphore(roomId);
        if (!await semaphore.WaitAsync(SemaphoreTimeout))
        {
            await Clients.Caller.SendAsync("Error", "Server busy — please retry.");
            return;
        }

        try
        {
            var room = _roomService.GetRoom(roomId);
            if (room is null) { await Clients.Caller.SendAsync("Error", "Room not found."); return; }

            var symbol = ResolveSymbol(room, Context.ConnectionId);
            if (symbol is null) { await Clients.Caller.SendAsync("Error", "You are not in this room."); return; }

            var state = _store.GetGameState(roomId);
            if (state is null) { await Clients.Caller.SendAsync("Error", "Game state missing."); return; }

            // Only allow setting names during the lobby phase
            if (state.Phase != GamePhase.WaitingForNames && state.Phase != GamePhase.WaitingForPlayers)
            {
                await Clients.Caller.SendAsync("Error", "Names can only be set before the game starts.");
                return;
            }

            // Default name if blank
            if (string.IsNullOrEmpty(name))
                name = symbol == PlayerSymbol.X ? "Player X" : "Player O";

            var updated = symbol == PlayerSymbol.X
                ? state with { PlayerXName = name }
                : state with { PlayerOName = name };

            _store.SetGameState(roomId, updated);
            await Clients.Group(roomId).SendAsync("GameUpdated", BuildSnapshot(room, updated));

            // Both names ready → transition to countdown
            if (updated.PlayerXName is not null && updated.PlayerOName is not null)
            {
                room.Status = GameStatus.CountingDown;
                var counting = updated with { Phase = GamePhase.CountingDown };
                _store.SetGameState(roomId, counting);
                await Clients.Group(roomId).SendAsync("GameUpdated", BuildSnapshot(room, counting));

                var ct = _store.StartNewCountdown(roomId);
                _ = RunCountdownAsync(roomId, ct);
            }
        }
        finally { semaphore.Release(); }
    }

    /// <summary>
    /// Attempts to place the caller's symbol on the board.
    /// Two-phase: fast pre-check, then authoritative check under semaphore.
    /// </summary>
    public async Task MakeMove(string roomId, int boardIndex, int cellIndex)
    {
        // ── Phase 1: pre-check ─────────────────────────────────────────────
        var preRoom = _roomService.GetRoom(roomId);
        if (preRoom is null) { await Clients.Caller.SendAsync("Error", "Room not found."); return; }
        if (ResolveSymbol(preRoom, Context.ConnectionId) is null)
        {
            await Clients.Caller.SendAsync("Error", "You are not a player in this room.");
            return;
        }

        // ── Phase 2: authoritative ─────────────────────────────────────────
        var semaphore = _store.GetOrAddRoomSemaphore(roomId);
        var acquired  = await semaphore.WaitAsync(SemaphoreTimeout);
        if (!acquired) { await Clients.Caller.SendAsync("Error", "Server busy — please retry."); return; }

        try
        {
            var room = _roomService.GetRoom(roomId);
            if (room is null) { await Clients.Caller.SendAsync("Error", "Room no longer exists."); return; }

            var symbol = ResolveSymbol(room, Context.ConnectionId);
            if (symbol is null) { await Clients.Caller.SendAsync("Error", "You are not a player in this room."); return; }

            var state = _store.GetGameState(roomId);
            if (state is null) { await Clients.Caller.SendAsync("Error", "Game has not started yet."); return; }

            if (state.Phase != GamePhase.InProgress)
            {
                await Clients.Caller.SendAsync("Error", "Game is not in progress.");
                return;
            }

            var result = _gameService.MakeMove(state, boardIndex, cellIndex, symbol.Value);

            switch (result)
            {
                case MoveResult.Success success:
                {
                    var newState = success.State;

                    // Update scores and phase on game-end
                    if (newState.IsFinished)
                    {
                        newState = newState with
                        {
                            Phase  = GamePhase.Finished,
                            XScore = newState.Winner == BoardOutcome.X ? newState.XScore + 1 : newState.XScore,
                            OScore = newState.Winner == BoardOutcome.O ? newState.OScore + 1 : newState.OScore,
                        };
                        _roomService.MarkGameFinished(roomId);
                    }

                    _store.SetGameState(roomId, newState);
                    await Clients.Group(roomId).SendAsync("GameUpdated", BuildSnapshot(room, newState));
                    break;
                }

                case MoveResult.Failure failure:
                    await Clients.Caller.SendAsync("Error", failure.Error.ToString());
                    break;
            }
        }
        finally { semaphore.Release(); }
    }

    /// <summary>
    /// Records the calling player's vote for a rematch.
    /// When both players have voted the board is reset and a new countdown begins.
    /// Names and scores are preserved across rematches.
    /// </summary>
    public async Task RequestRematch(string roomId)
    {
        var semaphore = _store.GetOrAddRoomSemaphore(roomId);
        if (!await semaphore.WaitAsync(SemaphoreTimeout))
        {
            await Clients.Caller.SendAsync("Error", "Server busy — please retry.");
            return;
        }

        try
        {
            var room = _roomService.GetRoom(roomId);
            if (room is null) { await Clients.Caller.SendAsync("Error", "Room not found."); return; }

            var symbol = ResolveSymbol(room, Context.ConnectionId);
            if (symbol is null) { await Clients.Caller.SendAsync("Error", "You are not in this room."); return; }

            var state = _store.GetGameState(roomId);
            if (state is null || state.Phase != GamePhase.Finished)
            {
                await Clients.Caller.SendAsync("Error", "Game is not finished.");
                return;
            }

            // Prevent double-voting
            if ((symbol == PlayerSymbol.X && state.RematchVotedX) ||
                (symbol == PlayerSymbol.O && state.RematchVotedO)) return;

            var voted = symbol == PlayerSymbol.X
                ? state with { RematchVotedX = true }
                : state with { RematchVotedO = true };

            _store.SetGameState(roomId, voted);
            await Clients.Group(roomId).SendAsync("GameUpdated", BuildSnapshot(room, voted));

            // Both players voted — reset for rematch
            if (voted.RematchVotedX && voted.RematchVotedO)
            {
                var fresh = _gameService.ResetForRematch(voted);
                room.Status = GameStatus.CountingDown;
                _store.SetGameState(roomId, fresh);
                await Clients.Group(roomId).SendAsync("GameUpdated", BuildSnapshot(room, fresh));

                var ct = _store.StartNewCountdown(roomId);
                _ = RunCountdownAsync(roomId, ct);
            }
        }
        finally { semaphore.Release(); }
    }

    /// <summary>
    /// Re-binds a previously connected player to their original seat using the
    /// token issued when they first joined.
    /// </summary>
    public async Task Reconnect(string roomId, string token)
    {
        var room = _roomService.Reconnect(roomId, token, Context.ConnectionId);
        if (room is null)
        {
            await Clients.Caller.SendAsync("Error", "Reconnect failed: invalid room or token.");
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, roomId);

        var gameState = _store.GetGameState(roomId);
        await Clients.Caller.SendAsync("Reconnected", new
        {
            roomId,
            symbol   = ResolveSymbol(room, Context.ConnectionId)?.ToString(),
            hasGame  = gameState is not null,
            snapshot = gameState is null ? null : BuildSnapshot(room, gameState),
        });

        // Notify the other player that their opponent is back
        if (room.IsFull && gameState is not null &&
            room.Status is GameStatus.InProgress or GameStatus.CountingDown or GameStatus.WaitingForNames)
        {
            await Clients.OthersInGroup(roomId).SendAsync(
                "GameUpdated", BuildSnapshot(room, gameState));
        }
    }

    // =========================================================================
    // Connection lifecycle
    // =========================================================================

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var roomId = _store.GetRoomIdForConnection(Context.ConnectionId);

        if (roomId is not null)
        {
            var semaphore = _store.GetOrAddRoomSemaphore(roomId);
            var acquired  = await semaphore.WaitAsync(SemaphoreTimeout);

            try
            {
                // Abort countdown if the room loses a player mid-count
                _store.CancelCountdown(roomId);

                var room = _roomService.LeaveRoom(Context.ConnectionId);
                if (room is not null)
                {
                    await Groups.RemoveFromGroupAsync(Context.ConnectionId, room.Id);

                    if (room.IsEmpty)
                    {
                        _store.RemoveGameState(room.Id);
                        _store.RemoveRoomSemaphore(room.Id);
                        _store.RemoveCountdown(room.Id);
                    }
                    else
                    {
                        var snapshot = _store.GetGameState(room.Id) is { } gs
                            ? BuildSnapshot(room, gs)
                            : null;

                        await Clients.Group(room.Id).SendAsync("PlayerLeft", new
                        {
                            roomId   = room.Id,
                            snapshot,
                        });
                    }
                }
            }
            finally
            {
                if (acquired) semaphore.Release();
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    // =========================================================================
    // Private — countdown
    // =========================================================================

    /// <summary>
    /// Fires GameStarting(3), GameStarting(2), GameStarting(1) at one-second intervals
    /// then transitions the room to InProgress and broadcasts GameUpdated.
    /// Uses a CancellationToken so the task aborts cleanly on disconnect / rematch reset.
    /// Uses IHubContext so messages can be sent after the originating hub invocation ends.
    /// </summary>
    private async Task RunCountdownAsync(string roomId, CancellationToken ct)
    {
        try
        {
            for (int count = 3; count >= 1; count--)
            {
                await _ctx.Clients.Group(roomId).SendAsync("GameStarting", count, cancellationToken: ct);
                await Task.Delay(1000, ct);
            }

            // Transition to InProgress under the room semaphore
            var semaphore = _store.GetOrAddRoomSemaphore(roomId);
            if (!await semaphore.WaitAsync(SemaphoreTimeout, ct)) return;
            try
            {
                var room  = _roomService.GetRoom(roomId);
                var state = _store.GetGameState(roomId);
                if (room is null || state is null || ct.IsCancellationRequested) return;

                // Reset the board but keep names/scores; they were already preserved in state.
                // Only the phase changes here — the board itself was reset by ResetForRematch
                // (for rematch) or is already fresh (for initial game).
                room.Status = GameStatus.InProgress;
                var started = state with { Phase = GamePhase.InProgress };
                _store.SetGameState(roomId, started);
                await _ctx.Clients.Group(roomId).SendAsync(
                    "GameUpdated", BuildSnapshot(room, started), cancellationToken: ct);
            }
            finally { semaphore.Release(); }
        }
        catch (OperationCanceledException) { /* normal abort path */ }
    }

    // =========================================================================
    // Private helpers
    // =========================================================================

    private static PlayerSymbol? ResolveSymbol(GameRoom room, string connectionId)
    {
        if (room.PlayerX?.ConnectionId == connectionId) return PlayerSymbol.X;
        if (room.PlayerO?.ConnectionId == connectionId) return PlayerSymbol.O;
        return null;
    }

    internal static object BuildSnapshot(GameRoom room, GameState state) => new
    {
        roomId        = state.RoomId,
        phase         = state.Phase.ToString(),
        playerX       = room.PlayerX?.ConnectionId,
        playerO       = room.PlayerO?.ConnectionId,
        playerXName   = state.PlayerXName,
        playerOName   = state.PlayerOName,
        xScore        = state.XScore,
        oScore        = state.OScore,
        rematchVotedX = state.RematchVotedX,
        rematchVotedO = state.RematchVotedO,
        currentPlayer  = state.CurrentPlayer.ToString(),
        nextBoardIndex = state.NextBoardIndex,
        winner         = state.Winner?.ToString(),
        isFinished     = state.IsFinished,
        bigBoard       = state.BigBoard.Select(o => o?.ToString()).ToArray(),
        boards         = state.Boards.Select(b => new
        {
            winner     = b.Winner?.ToString(),
            isFinished = b.IsFinished,
            cells      = b.Cells.Select(c => c?.ToString()).ToArray(),
        }).ToArray(),
    };
}
