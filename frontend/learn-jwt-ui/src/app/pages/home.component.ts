import { JsonPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { decodeJwtPayload } from '../auth/session.storage';
import { API_BASE_URL, errorMessage } from '../core/api';

interface CallResult {
  label: string;
  ok: boolean;
  status: number;
  body: unknown;
  /** True when the interceptor had to refresh the token during this call. */
  refreshed: boolean;
}

/** Shows the current token and lets you call the API with it. */
@Component({
  selector: 'app-home',
  standalone: true,
  imports: [JsonPipe],
  template: `
    <div class="grid">
      <section class="card">
        <h2>Signed in as</h2>
        <p class="big">{{ auth.user()?.fullName }}</p>
        <p class="muted">{{ auth.user()?.email }}</p>
        <p class="muted">Tenant: <b>{{ auth.tenantName() }}</b></p>
        <p>
          @for (role of auth.roles(); track role) { <span class="badge">{{ role }}</span> }
        </p>
      </section>

      <section class="card">
        <h2>Access token</h2>
        @if (secondsLeft() > 0) {
          <p class="big">expires in {{ format(secondsLeft()) }}</p>
        } @else {
          <p class="big warn">expired</p>
          <p class="muted">The next API call gets a 401; the interceptor refreshes and retries it.</p>
        }
        <p class="muted">…{{ tokenTail() }} · silent refreshes: {{ auth.refreshCount() }}</p>
        <p>
          <span class="badge" [class.dpop]="isDPoP()">{{ auth.session()?.tokenType ?? 'Bearer' }}</span>
          @if (isDPoP()) {
            <span class="muted">Token is bound to this tab's key pair (DPoP / RFC 9449)</span>
          }
        </p>
      </section>
    </div>

    <section class="card">
      <h2>Call the API with this token</h2>
      <div class="row">
        <button class="btn" [disabled]="busy()" (click)="call('GET /api/demo/protected', '/api/demo/protected')">Protected</button>
        <button class="btn" [disabled]="busy()" (click)="call('GET /api/users/me', '/api/users/me')">Who am I</button>
        <button class="btn" [disabled]="busy()" (click)="call('GET /api/demo/admin', '/api/demo/admin')">Admin only</button>
        <button class="btn primary" [disabled]="busy()" (click)="refreshNow()">Refresh token now</button>
      </div>

      @if (result(); as r) {
        <div class="result" [class.error]="!r.ok">
          <div class="row between">
            <b>{{ r.label }}</b>
            <span class="badge" [class.danger]="!r.ok">{{ r.status }}</span>
          </div>
          @if (r.refreshed) {
            <p class="note">The access token had expired: the interceptor got a 401, refreshed the token and retried the call.</p>
          }
          <pre>{{ r.body | json }}</pre>
        </div>
      }
    </section>

    <section class="card">
      <h2>Decoded payload</h2>
      <p class="muted">Anyone can read a JWT; only the API can check its signature. Never put secrets in it.</p>
      <pre>{{ payload() | json }}</pre>
    </section>
  `,
})
export class HomeComponent {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);
  readonly auth = inject(AuthService);

  private readonly now = signal(Date.now());
  readonly payload = computed(() => {
    const token = this.auth.session()?.accessToken;
    return token ? decodeJwtPayload(token) : null;
  });
  readonly secondsLeft = computed(() => {
    const exp = this.payload()?.['exp'];
    return typeof exp === 'number' ? Math.max(0, Math.ceil(exp - this.now() / 1000)) : 0;
  });
  readonly tokenTail = computed(() => this.auth.session()?.accessToken.slice(-16) ?? '');

  readonly isDPoP = computed(() => this.auth.session()?.tokenType === 'DPoP');
  readonly busy = signal(false);
  readonly result = signal<CallResult | null>(null);

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  format(seconds: number): string {
    const m = Math.floor(seconds / 60);
    const s = seconds % 60;
    return `${m}:${s.toString().padStart(2, '0')}`;
  }

  call(label: string, path: string) {
    const refreshesBefore = this.auth.refreshCount();
    const refreshed = () => this.auth.refreshCount() > refreshesBefore;
    this.busy.set(true);
    this.http.get(`${this.base}${path}`).subscribe({
      next: body => this.show({ label, ok: true, status: 200, body, refreshed: refreshed() }),
      error: (err: HttpErrorResponse) =>
        this.show({ label, ok: false, status: err.status, body: errorMessage(err), refreshed: refreshed() }),
    });
  }

  refreshNow() {
    this.busy.set(true);
    this.auth.refresh().subscribe({
      next: () =>
        this.show({
          label: 'POST /api/auth/refresh-token',
          ok: true,
          status: 200,
          body: 'New access token and refresh token received. The previous refresh token is now revoked.',
          refreshed: false,
        }),
      error: (err: HttpErrorResponse) =>
        this.show({ label: 'POST /api/auth/refresh-token', ok: false, status: err.status, body: errorMessage(err), refreshed: false }),
    });
  }

  private show(result: CallResult) {
    this.result.set(result);
    this.busy.set(false);
  }
}
