import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { MenuGroup, MenuGroupRequest } from './menu-group.model';

@Injectable({ providedIn: 'root' })
export class MenuGroupService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/menuGroups`;

  getAll(): Observable<MenuGroup[]> {
    return this.http.get<MenuGroup[]>(this.baseUrl);
  }

  getById(pkid: number): Observable<MenuGroup> {
    return this.http.get<MenuGroup>(`${this.baseUrl}/${pkid}`);
  }

  create(request: MenuGroupRequest): Observable<MenuGroup> {
    return this.http.post<MenuGroup>(this.baseUrl, request);
  }

  update(request: MenuGroupRequest): Observable<MenuGroup> {
    return this.http.put<MenuGroup>(this.baseUrl, request);
  }

  delete(pkid: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${pkid}`);
  }
}
