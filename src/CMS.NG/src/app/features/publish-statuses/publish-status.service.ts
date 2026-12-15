import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { PublishStatus, PublishStatusLookup, PublishStatusQuery, PublishStatusRequest } from './publish-status.model';

@Injectable({ providedIn: 'root' })
export class PublishStatusService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/publishStatuses`;

  getAll(): Observable<PublishStatus[]> {
    return this.http.get<PublishStatus[]>(this.baseUrl);
  }

  query(query: PublishStatusQuery): Observable<PublishStatus[]> {
    return this.http.post<PublishStatus[]>(`${this.baseUrl}/query`, query);
  }

  getById(pkid: number | string): Observable<PublishStatus> {
    return this.http.get<PublishStatus>(`${this.baseUrl}/${encodeURIComponent(pkid)}`);
  }

  /** Slim list for dropdowns. */
  getLookup(): Observable<PublishStatusLookup[]> {
    return this.http.get<PublishStatusLookup[]>(`${environment.apiUrl}/lookups/publishStatuses`);
  }

  create(request: PublishStatusRequest): Observable<PublishStatus> {
    return this.http.post<PublishStatus>(this.baseUrl, request);
  }

  update(request: PublishStatusRequest): Observable<PublishStatus> {
    return this.http.put<PublishStatus>(this.baseUrl, request);
  }

  delete(pkid: number | string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(pkid)}`);
  }
}
