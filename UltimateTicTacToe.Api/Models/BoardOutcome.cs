namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// The resolved result of a board (small or big).
/// A <c>null</c> value means the board is still in play.
/// </summary>
public enum BoardOutcome
{
    X,
    O,
    Draw
}
