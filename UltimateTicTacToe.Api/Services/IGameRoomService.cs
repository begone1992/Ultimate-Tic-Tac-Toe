using UltimateTicTacToe.Api.Models;

namespace UltimateTicTacToe.Api.Services;

public interface IGameRoomService
{
    GameRoom CreateRoom();
    GameRoom? GetRoom(string roomId);
    IEnumerable<GameRoom> GetAvailableRooms();

    /// <summary>
    /// Adds a player to the given room. Returns the updated room, or null if the room
    /// is full or does not exist. Thread-safe — concurrent joins for the same room are serialized.
    /// </summary>
    GameRoom? JoinRoom(string roomId, string connectionId, string playerName);

    /// <summary>
    /// Removes the player with the given connectionId from whichever room they are in.
    /// Returns the affected room (post-removal state), or null if the connection was not tracked.
    /// Thread-safe — concurrent leave/join for the same room are serialized.
    /// </summary>
    GameRoom? LeaveRoom(string connectionId);

    /// <summary>
    /// Re-binds an existing player seat to a new connection ID using the opaque token
    /// issued when the player originally joined. Returns the updated room, or null if
    /// the room or token cannot be matched.
    /// Thread-safe — serialized with join/leave for the same room.
    /// </summary>
    GameRoom? Reconnect(string roomId, string token, string newConnectionId);

    /// <summary>
    /// Transitions the room status to <see cref="GameStatus.Finished"/>.
    /// No-op if the room does not exist.
    /// </summary>
    void MarkGameFinished(string roomId);
}
