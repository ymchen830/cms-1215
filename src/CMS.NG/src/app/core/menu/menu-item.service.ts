import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { MenuItem, MenuItemRequest } from './menu-item.model';

@Injectable({ providedIn: 'root' })
export class MenuItemService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/menuItems`;

  getAll(): Observable<MenuItem[]> {
    return this.http.get<MenuItem[]>(this.baseUrl);
  }

  getById(pkid: number): Observable<MenuItem> {
    return this.http.get<MenuItem>(`${this.baseUrl}/${pkid}`);
  }

  create(request: MenuItemRequest): Observable<MenuItem> {
    return this.http.post<MenuItem>(this.baseUrl, request);
  }

  update(request: MenuItemRequest): Observable<MenuItem> {
    return this.http.put<MenuItem>(this.baseUrl, request);
  }

  delete(pkid: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${pkid}`);
  }

  /** pkids: every item of the group, in the new order. A 400 means the list no longer matches the group. */
  reorder(menuGroupPkid: number, pkids: number[]): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/order`, { menuGroupPkid, pkids });
  }
}
