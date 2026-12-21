import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, shareReplay, tap, throwError } from 'rxjs';
import { API_BASE_URL } from '../core/api';
import { LoginResponse, RegisterRequest, UserRole } from './auth.models';
import { SESSION_STORAGE_KEY, readSession, writeSession } from './session.storage';

/** Session state for the whole app, kept in signals and mirrored to localStorage. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly base = inject(API_BASE_URL);

  // Drop sessions from before multi-tenancy (no tenant) or before DPoP (no tokenType).
  private readonly _session = signal<LoginResponse | null>(
    readSession()?.user.tenantId && readSession()?.tokenType ? readSession() : null,
  );
  private refresh$: Observable<LoginResponse> | null = null;

  readonly session = this._session.asReadonly();
  readonly user = computed(() => this._session()?.user ?? null);
  readonly roles = computed(() => this._session()?.user.roles ?? []);
  readonly isAuthenticated = computed(() => this._session() !== null);
  readonly isAdmin = computed(() => this.roles().includes('Admin'));
  readonly tenantName = computed(() => this._session()?.user.tenantName ?? null);

  /** How many silent refreshes happened in this tab (shown on the home page). */
  readonly refreshCount = signal(0);

  constructor() {
    // Keep tabs in sync: logging in/out or refreshing in one tab updates the others.
    window.addEventListener('storage', e => {
      if (e.key !== SESSION_STORAGE_KEY) return;
      const next = readSession();
      const wasSignedIn = this._session() !== null;
      this._session.set(next);
      if (wasSignedIn && !next) void this.router.navigate(['/login']);
    });
  }

  get accessToken(): string | null {
    return this._session()?.accessToken ?? null;
  }

  hasAnyRole(...roles: (UserRole | string)[]): boolean {
    if (!roles.length) return true;
    const mine = this.roles();
    return roles.some(r => mine.includes(r));
  }

  login(email: string, password: string): Observable<LoginResponse> {
    return this.http
      .post<LoginResponse>(`${this.base}/api/auth/login`, { email, password })
      .pipe(tap(s => this.setSession(s)));
  }

  register(request: RegisterRequest): Observable<LoginResponse> {
    return this.http
      .post<LoginResponse>(`${this.base}/api/auth/register`, request)
      .pipe(tap(s => this.setSession(s)));
  }

  /**
   * Exchanges the refresh token for a new pair. Concurrent callers share one in-flight
   * request: five requests failing with 401 at once cause one refresh, not five (which
   * would also fail, because each refresh token works only once).
   */
  refresh(): Observable<LoginResponse> {
    const token = this._session()?.refreshToken;
    if (!token) return throwError(() => new Error('No refresh token'));
    this.refresh$ ??= this.http
      .post<LoginResponse>(`${this.base}/api/auth/refresh-token`, { token })
      .pipe(
        tap(s => {
          this.setSession(s);
          this.refreshCount.update(n => n + 1);
        }),
        finalize(() => (this.refresh$ = null)),
        shareReplay(1),
      );
    return this.refresh$;
  }

  /** Revokes the refresh token on the server (best effort) and clears the local session. */
  logout(redirect = true): void {
    const token = this._session()?.refreshToken;
    this.setSession(null);
    if (token) this.http.post(`${this.base}/api/auth/logout`, { token }).subscribe({ error: () => {} });
    if (redirect) void this.router.navigate(['/login']);
  }

  private setSession(session: LoginResponse | null): void {
    writeSession(session);
    this._session.set(session);
  }
}
