using UltimateTicTacToe.Api.Models;

namespace UltimateTicTacToe.Api.Services;

/// <summary>
/// Discriminated union returned by <see cref="IGameService.MakeMove"/>.
/// Pattern-match on <see cref="Success"/> or <see cref="Failure"/>.
/// </summary>
public abstract record MoveResult
{
    private MoveResult() { }

    public sealed record Success(GameState State) : MoveResult;
    public sealed record Failure(MoveError Error) : MoveResult;
}
