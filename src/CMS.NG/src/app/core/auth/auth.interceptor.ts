import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { catchError, throwError } from 'rxjs';
import { environment } from '@env/environment';
import { AuthService, LOGIN_URL } from './auth.service';

/**
 * Adds `Authorization: Bearer <token>` to every request for our API, and on a 401 from the API
 * (expired / invalid token) clears sessionStorage and returns to the Login page.
 * A 401 from the login call itself just means a wrong password, so it is left to the Login page.
 * A 403 (signed in, but without the required role, e.g. Admin) keeps the session and shows 權限不足.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);
  const messages = inject(MessageService, { optional: true });
  const isLogin = req.url === LOGIN_URL;

  const token = isLogin ? null : auth.getToken();
  const request = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(request).pipe(
    catchError((error: unknown) => {
      if (!isLogin && error instanceof HttpErrorResponse && error.status === 401) {
        auth.clearSession();
        const returnUrl = router.url;
        router.navigate(['/login'], {
          queryParams: returnUrl && !returnUrl.startsWith('/login') ? { returnUrl } : undefined,
        });
      }
      if (error instanceof HttpErrorResponse && error.status === 403) {
        messages?.add({ severity: 'warn', summary: '權限不足', detail: '您沒有使用此功能的權限' });
      }
      return throwError(() => error);
    }),
  );
};
