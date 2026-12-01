import '@angular/compiler';
import { HttpErrorResponse, HttpRequest } from '@angular/common/http';
import { Injector, runInInjectionContext } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom, of, throwError } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  it('attaches withCredentials on /api/ requests and leaves non-API requests untouched', async () => {
    const navigate = vi.fn();
    const injector = Injector.create({
      providers: [{ provide: Router, useValue: { url: '/', navigate } }]
    });

    const seenApi: HttpRequest<unknown>[] = [];
    const seenOther: HttpRequest<unknown>[] = [];

    await firstValueFrom(
      runInInjectionContext(injector, () =>
        authInterceptor(new HttpRequest('GET', '/api/v1/plants'), (req) => {
          seenApi.push(req);
          return of({} as never);
        })
      )
    );

    await firstValueFrom(
      runInInjectionContext(injector, () =>
        authInterceptor(new HttpRequest('GET', '/assets/icon.svg'), (req) => {
          seenOther.push(req);
          return of({} as never);
        })
      )
    );

    expect(seenApi[0].withCredentials).toBe(true);
    expect(seenOther[0].withCredentials).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('navigates to /login on 401 for protected endpoints including change-password, but skips anonymous auth endpoints', async () => {
    const navigate = vi.fn();
    const injector = Injector.create({
      providers: [{ provide: Router, useValue: { url: '/backups', navigate } }]
    });

    const err401 = new HttpErrorResponse({ status: 401, statusText: 'Unauthorized' });

    await expect(
      firstValueFrom(
        runInInjectionContext(injector, () =>
          authInterceptor(new HttpRequest('GET', '/api/v1/plants'), () => throwError(() => err401))
        )
      )
    ).rejects.toBe(err401);
    expect(navigate).toHaveBeenCalledWith(['/login']);

    navigate.mockClear();
    await expect(
      firstValueFrom(
        runInInjectionContext(injector, () =>
          authInterceptor(new HttpRequest('POST', '/api/v1/auth/change-password', {}), () => throwError(() => err401))
        )
      )
    ).rejects.toBe(err401);
    expect(navigate).toHaveBeenCalledWith(['/login']);

    navigate.mockClear();
    await expect(
      firstValueFrom(
        runInInjectionContext(injector, () =>
          authInterceptor(new HttpRequest('POST', '/api/v1/auth/login', {}), () => throwError(() => err401))
        )
      )
    ).rejects.toBe(err401);
    expect(navigate).not.toHaveBeenCalled();
  });
});
