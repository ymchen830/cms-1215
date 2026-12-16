import { HttpErrorResponse } from '@angular/common/http';

/**
 * True for a 5xx. The auth interceptor already shows the 系統錯誤 toast for these, so pages skip their own.
 * Status 0 (the API cannot be reached) is not a 5xx: there the page's own toast is the only one.
 */
export function isServerError(error: HttpErrorResponse): boolean {
  return error.status >= 500;
}
