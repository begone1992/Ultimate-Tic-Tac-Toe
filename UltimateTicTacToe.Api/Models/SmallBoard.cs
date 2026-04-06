namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// One of the nine 3×3 boards in an Ultimate Tic-Tac-Toe game.
/// Immutable — game logic produces new instances via <c>with</c> expressions.
/// </summary>
public sealed record SmallBoard
{
    /// <summary>
    /// Nine cells, indexed 0–8 in row-major order (top-left → bottom-right).
    /// <c>null</c> means the cell is empty.
    /// </summary>
    public IReadOnlyList<PlayerSymbol?> Cells { get; init; } =
        Array.AsReadOnly(new PlayerSymbol?[9]);

    /// <summary>
    /// <c>null</c> while the board is still in play.
    /// </summary>
    public BoardOutcome? Winner { get; init; }

    public bool IsFinished => Winner is not null;

    /// <summary>Returns a blank board with all cells empty.</summary>
    public static SmallBoard Empty() => new();
}
