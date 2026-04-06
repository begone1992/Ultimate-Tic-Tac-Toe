import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

import { GameStateService } from '../../core/services/game-state.service';
import { BoardComponent, MoveSelectedEvent } from './components/board/board.component';
import { CountdownComponent } from './components/countdown/countdown.component';
import { LobbyComponent } from './components/lobby/lobby.component';
import { ScoreboardComponent } from './components/scoreboard/scoreboard.component';

@Component({
  selector: 'app-game',
  standalone: true,
  imports: [BoardComponent, LobbyComponent, CountdownComponent, ScoreboardComponent, TranslatePipe],
  templateUrl: './game.component.html',
  styleUrl: './game.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GameComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  readonly gs            = inject(GameStateService);

  async ngOnInit(): Promise<void> {
    const roomId = this.route.snapshot.paramMap.get('roomId') ?? '';
    await this.gs.enterRoom(roomId);
  }

  ngOnDestroy(): void {
    this.gs.cleanup();
  }

  onMoveSelected(event: MoveSelectedEvent): void {
    this.gs.makeMove(event.boardIndex, event.cellIndex);
  }

  onNameEntered(name: string): void {
    this.gs.setPlayerName(name);
  }

  onRematch(): void {
    this.gs.requestRematch();
  }

  copyRoomId(): void {
    const id = this.gs.roomId();
    if (id) navigator.clipboard?.writeText(id).catch(() => {});
  }
}
