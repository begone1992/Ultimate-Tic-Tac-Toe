namespace UltimateTicTacToe.Api.Services;

public enum MoveError
{
    GameAlreadyFinished,
    NotYourTurn,
    BoardIndexOutOfRange,
    CellIndexOutOfRange,
    MustPlayInRequiredBoard,
    BoardAlreadyFinished,
    CellAlreadyOccupied,
}
