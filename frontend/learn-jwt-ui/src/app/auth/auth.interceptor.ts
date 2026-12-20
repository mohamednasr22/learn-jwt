import { HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

const withToken = (req: HttpRequest<unknown>, token: string | null) =>
  token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

/**
 * Attaches the bearer token and transparently refreshes it once on 401:
 *   request -> 401 -> POST /api/auth/refresh-token -> retry the request with the new token.
 * If the refresh fails too, the session is over: log out.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  // login / register / refresh-token / logout are anonymous and must never trigger a refresh.
  const isAuthEndpoint = req.url.includes('/api/auth/');

  return next(isAuthEndpoint ? req : withToken(req, auth.accessToken)).pipe(
    catchError((err: unknown) => {
      const status = (err as { status?: number } | null)?.status;
      if (status !== 401 || isAuthEndpoint || !auth.session()?.refreshToken) {
        return throwError(() => err);
      }
      return auth.refresh().pipe(
        switchMap(s => next(withToken(req, s.accessToken))),
        catchError(refreshErr => {
          auth.logout();
          return throwError(() => refreshErr);
        }),
      );
    }),
  );
};
