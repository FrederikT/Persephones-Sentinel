import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const apiReq = req.url.startsWith('/api/') ? req.clone({ withCredentials: true }) : req;

  return next(apiReq).pipe(
    catchError((err: unknown) => {
      if (
        err instanceof HttpErrorResponse &&
        err.status === 401 &&
        !req.url.startsWith('/api/v1/auth/') &&
        router.url !== '/login'
      ) {
        void router.navigate(['/login']);
      }
      return throwError(() => err);
    })
  );
};
