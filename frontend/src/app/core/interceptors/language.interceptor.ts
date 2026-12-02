import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { I18nService } from '../services/i18n.service';

export const languageInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/')) {
    return next(req);
  }

  const lang = inject(I18nService).lang();
  const localizedReq = req.clone({
    setHeaders: {
      'Accept-Language': lang
    }
  });
  return next(localizedReq);
};
