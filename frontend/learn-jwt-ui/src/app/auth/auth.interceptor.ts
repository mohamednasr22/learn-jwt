import { HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';
import { DPopService } from './dpop.service';

/**
 * Attaches DPoP proof + authorization and transparently refreshes on 401.
 *
 * Token endpoints (login/register/refresh/logout): DPoP proof header only (no auth header).
 * Resource endpoints: "Authorization: DPoP <token>" + "DPoP: <proof>" (with ath claim).
 *
 * On a 401 the interceptor refreshes the token (which also gets a new DPoP proof) and
 * retries the original request with the new token and a fresh proof.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const dpop = inject(DPopService);
  const isAuthEndpoint = req.url.includes('/api/auth/');

  if (isAuthEndpoint) {
    return from(dpop.createProof(req.method, req.url)).pipe(
      switchMap(proof => next(req.clone({ setHeaders: { DPoP: proof } }))),
    );
  }

  const token = auth.accessToken;
  if (!token) return next(req);

  return from(dpop.createProof(req.method, req.url, token)).pipe(
    switchMap(proof => sendWithDPoP(req, next, token, proof)),
    catchError((err: unknown) => {
      const status = (err as { status?: number } | null)?.status;
      if (status !== 401 || !auth.session()?.refreshToken) {
        return throwError(() => err);
      }
      return auth.refresh().pipe(
        switchMap(s =>
          from(dpop.createProof(req.method, req.url, s.accessToken)).pipe(
            switchMap(proof => sendWithDPoP(req, next, s.accessToken, proof)),
          ),
        ),
        catchError(refreshErr => {
          auth.logout();
          return throwError(() => refreshErr);
        }),
      );
    }),
  );
};

function sendWithDPoP(
  req: HttpRequest<unknown>,
  next: Parameters<HttpInterceptorFn>[1],
  token: string,
  proof: string,
) {
  return next(
    req.clone({ setHeaders: { Authorization: `DPoP ${token}`, DPoP: proof } }),
  );
}
