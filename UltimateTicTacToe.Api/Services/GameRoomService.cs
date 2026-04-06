using System.Collections.Concurrent;
using UltimateTicTacToe.Api.Infrastructure;
using UltimateTicTacToe.Api.Models;

namespace UltimateTicTacToe.Api.Services;

public sealed class GameRoomService : IGameRoomService
{
    private readonly InMemoryGameStore _store;

    // One lock object per room — serializes join / leave / reconnect / finish
    // operations that read then mutate a GameRoom's mutable properties.
    // ConcurrentDictionary only makes the dictionary itself thread-safe; the stored
    // GameRoom objects are ordinary classes and need their own guard.
    private readonly ConcurrentDictionary<string, object> _roomLocks = new();

    public GameRoomService(InMemoryGameStore store)
    {
        _store = store;
    }

    // -------------------------------------------------------------------------
    // Queries — no mutation, no lock required
    // -------------------------------------------------------------------------

    public GameRoom CreateRoom()
    {
        var room = new GameRoom { Id = Guid.NewGuid().ToString("N")[..8] };
        _roomLocks.TryAdd(room.Id, new object()); // pre-create lock before anyone can see the room
        return _store.AddRoom(room);
    }

    public GameRoom? GetRoom(string roomId) => _store.GetRoom(roomId);

    public IEnumerable<GameRoom> GetAvailableRooms() =>
        _store.Rooms.Values.Where(r => r.Status == GameStatus.WaitingForPlayers && !r.IsFull);

    // -------------------------------------------------------------------------
    // Mutations — all serialized per room via _roomLocks
    // -------------------------------------------------------------------------

    public GameRoom? JoinRoom(string roomId, string connectionId, string playerName)
    {
        lock (GetRoomLock(roomId))
        {
            var room = _store.GetRoom(roomId);
            if (room is null || room.IsFull) return null;

            var symbol = room.PlayerX is null ? "X" : "O";
            var player = new Player
            {
                ConnectionId = connectionId,
                Name         = playerName,
                Symbol       = symbol,
            };

            if (symbol == "X")
                room.PlayerX = player;
            else
                room.PlayerO = player;

            _store.TrackConnection(connectionId, roomId);

            if (room.IsFull)
                room.Status = GameStatus.WaitingForNames;

            return room;
        }
    }

    public GameRoom? LeaveRoom(string connectionId)
    {
        var roomId = _store.GetRoomIdForConnection(connectionId);
        if (roomId is null) return null;

        lock (GetRoomLock(roomId))
        {
            _store.UntrackConnection(connectionId);

            var room = _store.GetRoom(roomId);
            if (room is null) return null;

            if (room.PlayerX?.ConnectionId == connectionId)
                room.PlayerX = null;
            else if (room.PlayerO?.ConnectionId == connectionId)
                room.PlayerO = null;

            if (room.IsEmpty)
            {
                _store.TryRemoveRoom(roomId, out _);
                _roomLocks.TryRemove(roomId, out _);
            }
            else
            {
                room.Status = GameStatus.WaitingForPlayers;
            }

            return room;
        }
    }

    public GameRoom? Reconnect(string roomId, string token, string newConnectionId)
    {
        lock (GetRoomLock(roomId))
        {
            var room = _store.GetRoom(roomId);
            if (room is null) return null;

            // Find the seat matching the token — only disconnected seats can be reclaimed.
            Player? existing = null;
            bool isX = false;

            if (room.PlayerX?.Token == token)
            {
                existing = room.PlayerX;
                isX = true;
            }
            else if (room.PlayerO?.Token == token)
            {
                existing = room.PlayerO;
            }

            if (existing is null) return null;

            // Swap connection tracking
            _store.UntrackConnection(existing.ConnectionId);
            var updated = existing with { ConnectionId = newConnectionId };

            if (isX) room.PlayerX = updated;
            else     room.PlayerO = updated;

            _store.TrackConnection(newConnectionId, roomId);

            // If both seats are now filled after a reconnect, at minimum names are needed
            if (room.IsFull && room.Status == GameStatus.WaitingForPlayers)
                room.Status = GameStatus.WaitingForNames;

            return room;
        }
    }

    public void MarkGameFinished(string roomId)
    {
        lock (GetRoomLock(roomId))
        {
            var room = _store.GetRoom(roomId);
            if (room is not null)
                room.Status = GameStatus.Finished;
        }
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private object GetRoomLock(string roomId) =>
        _roomLocks.GetOrAdd(roomId, _ => new object());
}
