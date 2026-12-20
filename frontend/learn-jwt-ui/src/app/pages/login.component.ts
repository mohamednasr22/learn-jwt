import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { errorMessage } from '../core/api';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="auth-page">
      <div class="card auth-card">
        <h1>Sign in</h1>
        <p class="muted">The API answers with an access token (short-lived) and a refresh token.</p>

        @if (error()) { <div class="alert danger">{{ error() }}</div> }

        <form class="stack" [formGroup]="form" (ngSubmit)="submit()">
          <div class="field">
            <label for="email">Email</label>
            <input id="email" class="input" type="email" formControlName="email" autocomplete="username" />
          </div>
          <div class="field">
            <label for="password">Password</label>
            <input id="password" class="input" type="password" formControlName="password" autocomplete="current-password" />
          </div>
          <button class="btn primary block" type="submit" [disabled]="form.invalid || busy()">
            {{ busy() ? 'Signing in…' : 'Sign in' }}
          </button>
        </form>

        <div class="demo">
          <span class="muted">Demo accounts:</span>
          <button class="btn small" type="button" (click)="fill('user@learnjwt.local', 'User@12345')">Acme User</button>
          <button class="btn small" type="button" (click)="fill('admin@learnjwt.local', 'Admin@12345')">Acme Admin</button>
          <button class="btn small" type="button" (click)="fill('admin@globex.local', 'Admin@12345')">Globex Admin</button>
        </div>

        <p class="muted center">No account? <a routerLink="/register">Create one</a></p>
      </div>
    </div>
  `,
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  fill(email: string, password: string) {
    this.form.setValue({ email, password });
  }

  submit() {
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: () => {
        const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') || '/';
        console.log(`Login successful, redirecting to ${returnUrl}`);
        void this.router.navigateByUrl(returnUrl);
      },
      error: err => {
        this.error.set(errorMessage(err));
        this.busy.set(false);
      },
    });
  }
}
