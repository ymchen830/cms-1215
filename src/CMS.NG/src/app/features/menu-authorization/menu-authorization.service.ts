import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { MenuAuthorization, MenuAuthorizationRequest } from './menu-authorization.model';

@Injectable({ providedIn: 'root' })
export class MenuAuthorizationService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/menuAuthorizations`;

  getByRoleId(roleId: string): Observable<MenuAuthorization> {
    return this.http.get<MenuAuthorization>(`${this.baseUrl}/${encodeURIComponent(roleId)}`);
  }

  update(request: MenuAuthorizationRequest): Observable<MenuAuthorization> {
    return this.http.put<MenuAuthorization>(this.baseUrl, request);
  }
}
