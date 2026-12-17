import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { catchError, throwError } from 'rxjs';
import { environment } from '@env/environment';
import { isServerError } from '../http/server-error';
import { AuthService, CHANGE_DEFAULT_PASSWORD_URL, LOGIN_URL } from './auth.service';

/** Anonymous calls: no token is sent, and their 401 means wrong credentials, left to the Login page. */
const ANONYMOUS_URLS = [LOGIN_URL, CHANGE_DEFAULT_PASSWORD_URL];

/** Shown when a 5xx has no `message` in its body, e.g. an error page from a proxy. */
export const DEFAULT_SERVER_ERROR = '系統發生未預期的錯誤，請稍後再試。';

/**
 * Adds `Authorization: Bearer <token>` to every request for our API, and on a 401 from the API
 * (expired / invalid token) clears sessionStorage and returns to the Login page.
 * A 401 from the anonymous login / change-default-password calls just means wrong credentials, so it is
 * left to the Login page.
 * A 403 (signed in, but without the required role, e.g. Admin) keeps the session and shows 權限不足.
 * A 5xx keeps the session and shows 系統錯誤 with the API's safe `message`.
 * Every error is still rethrown, so pages and forms handle 400 / 404 / 409 themselves.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);
  const messages = inject(MessageService, { optional: true });
  const isAnonymous = ANONYMOUS_URLS.includes(req.url);

  const token = isAnonymous ? null : auth.getToken();
  const request = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(request).pipe(
    catchError((error: unknown) => {
      if (!isAnonymous && error instanceof HttpErrorResponse && error.status === 401) {
        auth.clearSession();
        const returnUrl = router.url;
        void router.navigate(['/login'], {
          queryParams: returnUrl && !returnUrl.startsWith('/login') ? { returnUrl } : undefined,
        });
      }
      if (error instanceof HttpErrorResponse && error.status === 403) {
        messages?.add({ severity: 'warn', summary: '權限不足', detail: '您沒有使用此功能的權限' });
      }
      if (error instanceof HttpErrorResponse && isServerError(error)) {
        messages?.add({ severity: 'error', summary: '系統錯誤', detail: serverErrorMessage(error) });
      }
      return throwError(() => error);
    }),
  );
};

/** Only `message` is shown; any other body (ProblemDetails, HTML, plain text) may hold technical details. */
function serverErrorMessage(error: HttpErrorResponse): string {
  const message: unknown = error.error?.message;
  return typeof message === 'string' && message.trim() ? message : DEFAULT_SERVER_ERROR;
}
