using UltimateTicTacToe.Api.Models;

namespace UltimateTicTacToe.Api.Services;

/// <summary>
/// Pure, stateless service. Every method either returns a new <see cref="GameState"/>
/// or a typed rejection — no side effects, no shared mutable state.
/// </summary>
public sealed class GameService : IGameService
{
    // All eight lines that can win a 3×3 board (rows, columns, diagonals).
    // Shared by both small-board and big-board evaluation.
    //
    //  0 | 1 | 2
    //  ---------
    //  3 | 4 | 5
    //  ---------
    //  6 | 7 | 8
    private static readonly int[][] WinLines =
    [
        [0, 1, 2], [3, 4, 5], [6, 7, 8], // rows
        [0, 3, 6], [1, 4, 7], [2, 5, 8], // columns
        [0, 4, 8], [2, 4, 6],             // diagonals
    ];

    // -------------------------------------------------------------------------
    // Public API
    // -------------------------------------------------------------------------

    public GameState CreateGame(string roomId) => GameState.NewGame(roomId);

    public GameState ResetForRematch(GameState previous) =>
        GameState.NewGame(previous.RoomId) with
        {
            Phase        = GamePhase.CountingDown, // hub starts countdown immediately after reset
            PlayerXName  = previous.PlayerXName,
            PlayerOName  = previous.PlayerOName,
            XScore       = previous.XScore,
            OScore       = previous.OScore,
        };

    public MoveResult MakeMove(GameState state, int boardIndex, int cellIndex, PlayerSymbol player)
    {
        var error = Validate(state, boardIndex, cellIndex, player);
        if (error is not null)
            return new MoveResult.Failure(error.Value);

        return new MoveResult.Success(ApplyMove(state, boardIndex, cellIndex, player));
    }

    // -------------------------------------------------------------------------
    // Validation — returns the first error found, or null if the move is legal
    // -------------------------------------------------------------------------

    private static MoveError? Validate(
        GameState state, int boardIndex, int cellIndex, PlayerSymbol player)
    {
        if (state.IsFinished)
            return MoveError.GameAlreadyFinished;

        if (state.CurrentPlayer != player)
            return MoveError.NotYourTurn;

        if (boardIndex is < 0 or > 8)
            return MoveError.BoardIndexOutOfRange;

        if (cellIndex is < 0 or > 8)
            return MoveError.CellIndexOutOfRange;

        // The required board constraint: if NextBoardIndex points to an unfinished board,
        // the player MUST play there. If that board is already finished, it's a free move.
        if (state.NextBoardIndex is { } required && !state.Boards[required].IsFinished)
        {
            if (boardIndex != required)
                return MoveError.MustPlayInRequiredBoard;
        }

        if (state.Boards[boardIndex].IsFinished)
            return MoveError.BoardAlreadyFinished;

        if (state.Boards[boardIndex].Cells[cellIndex] is not null)
            return MoveError.CellAlreadyOccupied;

        return null;
    }

    // -------------------------------------------------------------------------
    // State transition — produces a new GameState, never mutates the old one
    // -------------------------------------------------------------------------

    private static GameState ApplyMove(
        GameState state, int boardIndex, int cellIndex, PlayerSymbol player)
    {
        // 1. Place the symbol in the target cell.
        var updatedCells = state.Boards[boardIndex].Cells.ToArray();
        updatedCells[cellIndex] = player;

        // 2. Evaluate the small board with the new cell in place.
        var smallOutcome = EvaluateSmallBoard(updatedCells);
        var updatedSmallBoard = state.Boards[boardIndex] with
        {
            Cells  = Array.AsReadOnly(updatedCells),
            Winner = smallOutcome,
        };

        // 3. Rebuild the boards array.
        var updatedBoards = state.Boards.ToArray();
        updatedBoards[boardIndex] = updatedSmallBoard;

        // 4. Rebuild the big board (mirrors each small board's Winner).
        var updatedBigBoard = state.BigBoard.ToArray();
        updatedBigBoard[boardIndex] = smallOutcome;

        // 5. Evaluate the big board for an overall winner or draw.
        var gameOutcome = EvaluateBigBoard(updatedBigBoard);

        // 6. Determine the next required board.
        //    The cell index the player just chose sends their opponent to the
        //    small board at that same index. If that board is already finished,
        //    the opponent gets a free move (NextBoardIndex = null).
        int? nextBoardIndex = null;
        if (gameOutcome is null)
        {
            nextBoardIndex = updatedBoards[cellIndex].IsFinished ? null : cellIndex;
        }

        return state with
        {
            Boards        = Array.AsReadOnly(updatedBoards),
            BigBoard      = Array.AsReadOnly(updatedBigBoard),
            CurrentPlayer = Opponent(player),
            NextBoardIndex = nextBoardIndex,
            Winner        = gameOutcome,
        };
    }

    // -------------------------------------------------------------------------
    // Win / draw detection
    // -------------------------------------------------------------------------

    /// <summary>
    /// Evaluates a small board's cells (<see cref="PlayerSymbol?"/>[9]).
    /// Returns X/O if a player has won, Draw if the board is full, null otherwise.
    /// </summary>
    internal static BoardOutcome? EvaluateSmallBoard(PlayerSymbol?[] cells)
    {
        foreach (var line in WinLines)
        {
            var a = cells[line[0]];
            if (a is not null && a == cells[line[1]] && a == cells[line[2]])
                return ToOutcome(a.Value);
        }

        return cells.All(c => c is not null) ? BoardOutcome.Draw : null;
    }

    /// <summary>
    /// Evaluates the big board's outcomes (<see cref="BoardOutcome?"/>[9]).
    /// A Draw cell does NOT count toward any player's line.
    /// Returns X/O if a player controls three aligned small boards, Draw if all nine
    /// small boards are finished with no winner, null if the game is still in progress.
    /// </summary>
    internal static BoardOutcome? EvaluateBigBoard(BoardOutcome?[] cells)
    {
        foreach (var line in WinLines)
        {
            var a = cells[line[0]];
            // A Draw outcome in a cell cannot extend any winning line.
            if (a is not null && a != BoardOutcome.Draw
                && a == cells[line[1]] && a == cells[line[2]])
            {
                return a;
            }
        }

        return cells.All(c => c is not null) ? BoardOutcome.Draw : null;
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static BoardOutcome ToOutcome(PlayerSymbol symbol) =>
        symbol == PlayerSymbol.X ? BoardOutcome.X : BoardOutcome.O;

    private static PlayerSymbol Opponent(PlayerSymbol player) =>
        player == PlayerSymbol.X ? PlayerSymbol.O : PlayerSymbol.X;
}
