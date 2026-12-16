import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ADMIN_ROLE } from './auth.model';
import { AuthService } from './auth.service';

/**
 * Lets the route through only when the signed-in user's token has the Admin role; otherwise shows
 * 權限不足 and goes to the home page. This only keeps the UI tidy: the API itself answers 403 to non-Admins.
 * Use together with authGuard (which handles signed-out users first).
 */
export const adminGuard: CanActivateFn = () => {
  if (inject(AuthService).hasRole(ADMIN_ROLE)) {
    return true;
  }

  inject(MessageService, { optional: true })?.add({
    severity: 'warn',
    summary: '權限不足',
    detail: '此功能僅限系統管理員使用',
  });
  return inject(Router).createUrlTree(['/']);
};
