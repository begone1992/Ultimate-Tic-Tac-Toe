namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// The complete, self-contained state of one Ultimate Tic-Tac-Toe game.
/// Immutable — game logic produces new instances via <c>with</c> expressions.
/// </summary>
public sealed record GameState
{
    // ── Identity ──────────────────────────────────────────────────────────────

    /// <summary>ID of the <see cref="GameRoom"/> this state belongs to.</summary>
    public string RoomId { get; init; } = default!;

    /// <summary>Current lifecycle phase — drives which UI screen is shown.</summary>
    public GamePhase Phase { get; init; } = GamePhase.WaitingForPlayers;

    // ── Player metadata ───────────────────────────────────────────────────────

    public string? PlayerXName { get; init; }
    public string? PlayerOName { get; init; }

    // ── Scoreboard (persisted across rematches) ───────────────────────────────

    public int XScore { get; init; }
    public int OScore { get; init; }

    // ── Rematch voting ────────────────────────────────────────────────────────

    public bool RematchVotedX { get; init; }
    public bool RematchVotedO { get; init; }

    // ── Board state ───────────────────────────────────────────────────────────

    /// <summary>
    /// The nine small boards, indexed 0–8 in row-major order.
    /// Board index matches the cell index on the big board.
    /// </summary>
    public IReadOnlyList<SmallBoard> Boards { get; init; } =
        Array.AsReadOnly(Enumerable.Range(0, 9).Select(_ => SmallBoard.Empty()).ToArray());

    /// <summary>
    /// The result of each small board on the outer 3×3 grid.
    /// <c>null</c> at a given index means that small board is still in play.
    /// </summary>
    public IReadOnlyList<BoardOutcome?> BigBoard { get; init; } =
        Array.AsReadOnly(new BoardOutcome?[9]);

    /// <summary>The player whose turn it is.</summary>
    public PlayerSymbol CurrentPlayer { get; init; } = PlayerSymbol.X;

    /// <summary>
    /// The index (0–8) of the small board the current player must play in.
    /// <c>null</c> means the player may choose any unfinished board (free move).
    /// </summary>
    public int? NextBoardIndex { get; init; }

    /// <summary><c>null</c> while the game is still in progress.</summary>
    public BoardOutcome? Winner { get; init; }

    public bool IsFinished => Winner is not null;

    // ── Factory ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a fresh game state for the given room, with only room identity set.
    /// Callers use <c>with</c> to layer in phase, names, scores as appropriate.
    /// </summary>
    public static GameState NewGame(string roomId) => new() { RoomId = roomId };
}
