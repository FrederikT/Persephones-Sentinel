import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

const ANONYMOUS_AUTH_PREFIXES = [
  '/api/v1/auth/status',
  '/api/v1/auth/login',
  '/api/v1/auth/setup',
  '/api/v1/auth/logout'
];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const apiReq = req.url.startsWith('/api/') ? req.clone({ withCredentials: true }) : req;

  return next(apiReq).pipe(
    catchError((err: unknown) => {
      const isAnonymousAuthCall = ANONYMOUS_AUTH_PREFIXES.some((prefix) => req.url.startsWith(prefix));
      if (
        err instanceof HttpErrorResponse &&
        err.status === 401 &&
        !isAnonymousAuthCall &&
        router.url !== '/login'
      ) {
        void router.navigate(['/login']);
      }
      return throwError(() => err);
    })
  );
};
