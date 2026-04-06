import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

import { GameStateService } from '../../core/services/game-state.service';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [FormsModule, TranslatePipe],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomeComponent {
  private readonly gameState = inject(GameStateService);
  private readonly router    = inject(Router);

  readonly joinRoomId   = signal('');
  readonly isCreating   = signal(false);
  readonly isJoining    = signal(false);
  readonly errorMessage = signal<string | null>(null);

  async onCreate(): Promise<void> {
    this.isCreating.set(true);
    this.errorMessage.set(null);
    try {
      const roomId = await this.gameState.createRoom();
      await this.router.navigate(['/game', roomId]);
    } catch (err) {
      this.errorMessage.set(err instanceof Error ? err.message : 'home.error_create');
    } finally {
      this.isCreating.set(false);
    }
  }

  async onJoin(): Promise<void> {
    const id = this.joinRoomId().trim();
    if (!id) return;

    this.isJoining.set(true);
    this.errorMessage.set(null);
    try {
      const roomId = await this.gameState.joinRoom(id);
      await this.router.navigate(['/game', roomId]);
    } catch (err) {
      this.errorMessage.set(err instanceof Error ? err.message : 'home.error_join');
    } finally {
      this.isJoining.set(false);
    }
  }
}
