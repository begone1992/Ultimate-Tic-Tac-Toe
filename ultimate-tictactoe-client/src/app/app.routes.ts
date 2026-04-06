import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./features/home/home.component').then(m => m.HomeComponent),
    title: 'Ultimate Tic-Tac-Toe',
  },
  {
    path: 'game/:roomId',
    loadComponent: () =>
      import('./features/game/game.component').then(m => m.GameComponent),
    title: 'Game — Ultimate Tic-Tac-Toe',
  },
  {
    path: '**',
    redirectTo: '',
  },
];
