import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PlayerSymbol } from '../../../../core/models/game.models';

@Component({
  selector: 'app-cell',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './cell.component.html',
  styleUrl: './cell.component.scss',
})
export class CellComponent {
  value    = input<PlayerSymbol | null>(null);
  disabled = input<boolean>(false);

  cellClicked = output<void>();

  onClick(): void {
    this.cellClicked.emit();
  }
}
