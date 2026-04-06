import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { SmallBoardSnapshot } from '../../../../core/models/game.models';
import { CellComponent } from '../cell/cell.component';

@Component({
  selector: 'app-small-board',
  standalone: true,
  imports: [CellComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './small-board.component.html',
  styleUrl: './small-board.component.scss',
})
export class SmallBoardComponent {
  board          = input.required<SmallBoardSnapshot>();
  boardIndex     = input.required<number>();
  /** True when the current player is allowed to place a mark in this board. */
  isPlayable     = input<boolean>(false);
  isGameFinished = input<boolean>(false);

  cellSelected = output<number>();

  isCellDisabled(cellIndex: number): boolean {
    // Non-playable board → all cells locked
    if (!this.isPlayable()) return true;
    // Occupied cell → locked
    return this.board().cells[cellIndex] !== null;
  }

  onCellClicked(cellIndex: number): void {
    this.cellSelected.emit(cellIndex);
  }
}
