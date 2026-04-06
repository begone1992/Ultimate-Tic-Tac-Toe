namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// Identifies a connected player in the lobby / room layer.
/// Kept as an immutable record so <c>with</c> expressions can update
/// <see cref="ConnectionId"/> on reconnect without mutating the original.
/// </summary>
public sealed record Player
{
    public string ConnectionId { get; init; } = default!;
    public string Name         { get; init; } = default!;

    /// <summary>
    /// "X" or "O" — the seat assigned when the player joined the room.
    /// Distinct from <see cref="PlayerSymbol"/> which is the enum used by game logic.
    /// </summary>
    public string Symbol { get; init; } = default!;

    /// <summary>
    /// Opaque token issued on join. The client stores this and presents it on
    /// reconnect so the server can re-bind the new connection to the original seat.
    /// </summary>
    public string Token { get; init; } = Guid.NewGuid().ToString("N");
}
