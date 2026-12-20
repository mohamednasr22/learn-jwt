import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './auth/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <header class="topbar">
      <a class="brand" routerLink="/">Learn JWT</a>
      <nav>
        @if (auth.isAuthenticated()) {
          <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Home</a>
          <a routerLink="/notes" routerLinkActive="active">Notes</a>
          @if (auth.isAdmin()) { <a routerLink="/team" routerLinkActive="active">Team</a> }
          <a routerLink="/admin" routerLinkActive="active">Admin</a>
          <span class="tenant">{{ auth.tenantName() }}</span>
          <span class="muted">{{ auth.user()?.fullName }}</span>
          <button class="btn small" type="button" (click)="auth.logout()">Log out</button>
        } @else {
          <a routerLink="/login" routerLinkActive="active">Sign in</a>
          <a routerLink="/register" routerLinkActive="active">Register</a>
        }
      </nav>
    </header>
    <main class="container">
      <router-outlet />
    </main>
  `,
})
export class AppComponent {
  readonly auth = inject(AuthService);
}
