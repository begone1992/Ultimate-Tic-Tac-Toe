import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { GameSnapshot, PlayerSymbol } from '../../../../core/models/game.models';
import { SmallBoardComponent } from '../small-board/small-board.component';

export interface MoveSelectedEvent {
  boardIndex: number;
  cellIndex: number;
}

@Component({
  selector: 'app-board',
  standalone: true,
  imports: [SmallBoardComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './board.component.html',
  styleUrl: './board.component.scss',
})
export class BoardComponent {
  snapshot = input.required<GameSnapshot>();
  mySymbol = input<PlayerSymbol | null>(null);

  moveSelected = output<MoveSelectedEvent>();

  /**
   * A board is playable when ALL of the following are true:
   *  1. The overall game is not finished.
   *  2. It is the local player's turn.
   *  3. The board itself is not finished.
   *  4. Either no required board is set (free move) or this is the required board.
   */
  isBoardPlayable(boardIndex: number): boolean {
    const snap = this.snapshot();
    if (snap.isFinished) return false;
    if (snap.currentPlayer !== this.mySymbol()) return false;
    if (snap.boards[boardIndex].isFinished) return false;
    return snap.nextBoardIndex === null || snap.nextBoardIndex === boardIndex;
  }

  onCellSelected(boardIndex: number, cellIndex: number): void {
    this.moveSelected.emit({ boardIndex, cellIndex });
  }
}
