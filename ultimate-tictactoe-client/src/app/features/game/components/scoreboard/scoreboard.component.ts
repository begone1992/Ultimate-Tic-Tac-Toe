import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { PlayerSymbol } from '../../../../core/models/game.models';

@Component({
  selector: 'app-scoreboard',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './scoreboard.component.html',
  styleUrl: './scoreboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScoreboardComponent {
  mySymbol      = input.required<PlayerSymbol | null>();
  myName        = input.required<string | null>();
  opponentName  = input.required<string | null>();
  myScore       = input.required<number>();
  opponentScore = input.required<number>();
  isMyTurn      = input<boolean>(false);
}
