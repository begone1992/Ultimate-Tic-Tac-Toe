namespace UltimateTicTacToe.Api.Models;

public sealed class GameRoom
{
    public string Id { get; init; } = default!;
    public Player? PlayerX { get; set; }
    public Player? PlayerO { get; set; }
    public GameStatus Status { get; set; } = GameStatus.WaitingForPlayers;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    public bool IsFull => PlayerX is not null && PlayerO is not null;
    public bool IsEmpty => PlayerX is null && PlayerO is null;
}
