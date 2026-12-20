import { HttpErrorResponse } from '@angular/common/http';
import { InjectionToken } from '@angular/core';

/** Root URL of LearnJwt.Api, provided in app.config.ts. */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL');

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

/** Turns an API error (ProblemDetails / ValidationProblemDetails) into one readable line. */
export function errorMessage(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) return 'Cannot reach the API. Is it running on http://localhost:5080?';
    if (err.status === 429) return 'Too many attempts. Wait a minute and try again.';
    const body = err.error as ProblemDetails | null;
    const firstValidationError = body?.errors ? Object.values(body.errors)[0]?.[0] : undefined;
    return firstValidationError ?? body?.detail ?? body?.title ?? `Request failed (${err.status}).`;
  }
  return err instanceof Error ? err.message : 'Unexpected error.';
}
