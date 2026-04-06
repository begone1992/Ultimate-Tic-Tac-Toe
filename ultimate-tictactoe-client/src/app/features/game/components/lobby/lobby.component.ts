import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';

import { GameSnapshot, PlayerSymbol } from '../../../../core/models/game.models';

@Component({
  selector: 'app-lobby',
  standalone: true,
  imports: [FormsModule, TranslatePipe],
  templateUrl: './lobby.component.html',
  styleUrl: './lobby.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LobbyComponent {
  snapshot     = input.required<GameSnapshot | null>();
  mySymbol     = input.required<PlayerSymbol | null>();
  nameSubmitted = input<boolean>(false);

  nameEntered = output<string>();

  readonly nameInput = signal('');

  get myName(): string | null {
    const snap = this.snapshot();
    const sym  = this.mySymbol();
    if (!snap || !sym) return null;
    return sym === 'X' ? snap.playerXName : snap.playerOName;
  }

  get opponentName(): string | null {
    const snap = this.snapshot();
    const sym  = this.mySymbol();
    if (!snap || !sym) return null;
    return sym === 'X' ? snap.playerOName : snap.playerXName;
  }

  get opponentSymbol(): PlayerSymbol | null {
    const sym = this.mySymbol();
    if (!sym) return null;
    return sym === 'X' ? 'O' : 'X';
  }

  get waitingForOpponent(): boolean {
    return this.snapshot() === null;
  }

  submitName(): void {
    const name = this.nameInput().trim();
    this.nameEntered.emit(name || (this.mySymbol() === 'X' ? 'Player X' : 'Player O'));
  }
}
