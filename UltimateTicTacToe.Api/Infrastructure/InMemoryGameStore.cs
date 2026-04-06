using System.Collections.Concurrent;
using UltimateTicTacToe.Api.Models;

namespace UltimateTicTacToe.Api.Infrastructure;

/// <summary>
/// Thread-safe in-memory store for active game rooms, game states, and connection tracking.
/// </summary>
public sealed class InMemoryGameStore
{
    private readonly ConcurrentDictionary<string, GameRoom>   _rooms       = new();
    private readonly ConcurrentDictionary<string, GameState>  _gameStates  = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _semaphores = new();
    private readonly ConcurrentDictionary<string, string>     _connectionRoomMap = new();

    // One CancellationTokenSource per room so the countdown background task can
    // be aborted when a player disconnects or a rematch is triggered.
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _countdownCts = new();

    public IReadOnlyDictionary<string, GameRoom> Rooms => _rooms;

    // ── Room storage ──────────────────────────────────────────────────────────

    public GameRoom AddRoom(GameRoom room)        { _rooms[room.Id] = room; return room; }
    public GameRoom? GetRoom(string roomId)       => _rooms.TryGetValue(roomId, out var r) ? r : null;
    public bool TryRemoveRoom(string roomId, out GameRoom? room)
        => _rooms.TryRemove(roomId, out room);

    // ── Game state storage ────────────────────────────────────────────────────

    public void      SetGameState(string roomId, GameState state) => _gameStates[roomId] = state;
    public GameState? GetGameState(string roomId)
        => _gameStates.TryGetValue(roomId, out var s) ? s : null;
    public void      RemoveGameState(string roomId) => _gameStates.TryRemove(roomId, out _);

    // ── Per-room semaphore — ensures MakeMove is atomic per room ──────────────

    public SemaphoreSlim GetOrAddRoomSemaphore(string roomId) =>
        _semaphores.GetOrAdd(roomId, _ => new SemaphoreSlim(1, 1));

    public void RemoveRoomSemaphore(string roomId) =>
        _semaphores.TryRemove(roomId, out _);

    // ── Countdown CTS management ──────────────────────────────────────────────

    /// <summary>
    /// Cancels any running countdown for the room, creates a fresh CTS and
    /// returns its token.  Call this immediately before firing a countdown task.
    /// </summary>
    public CancellationToken StartNewCountdown(string roomId)
    {
        // Cancel + dispose the previous CTS if one exists
        if (_countdownCts.TryRemove(roomId, out var old))
        {
            old.Cancel();
            old.Dispose();
        }

        var cts = new CancellationTokenSource();
        _countdownCts[roomId] = cts;
        return cts.Token;
    }

    /// <summary>Aborts the countdown for the room (e.g. when a player disconnects).</summary>
    public void CancelCountdown(string roomId)
    {
        if (_countdownCts.TryRemove(roomId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    public void RemoveCountdown(string roomId)
    {
        if (_countdownCts.TryRemove(roomId, out var cts))
            cts.Dispose();
    }

    // ── Connection tracking ───────────────────────────────────────────────────

    public void    TrackConnection(string connectionId, string roomId)
        => _connectionRoomMap[connectionId] = roomId;
    public void    UntrackConnection(string connectionId)
        => _connectionRoomMap.TryRemove(connectionId, out _);
    public string? GetRoomIdForConnection(string connectionId)
        => _connectionRoomMap.TryGetValue(connectionId, out var rid) ? rid : null;
}
