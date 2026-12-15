import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { Partner, PartnerLookup, PartnerQuery, PartnerRequest } from './partner.model';

@Injectable({ providedIn: 'root' })
export class PartnerService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/partners`;

  getAll(): Observable<Partner[]> {
    return this.http.get<Partner[]>(this.baseUrl);
  }

  query(query: PartnerQuery): Observable<Partner[]> {
    return this.http.post<Partner[]>(`${this.baseUrl}/query`, query);
  }

  getById(pkid: number | string): Observable<Partner> {
    return this.http.get<Partner>(`${this.baseUrl}/${encodeURIComponent(pkid)}`);
  }

  /** Slim list for dropdowns. */
  getLookup(): Observable<PartnerLookup[]> {
    return this.http.get<PartnerLookup[]>(`${environment.apiUrl}/lookups/partners`);
  }

  create(request: PartnerRequest): Observable<Partner> {
    return this.http.post<Partner>(this.baseUrl, request);
  }

  update(request: PartnerRequest): Observable<Partner> {
    return this.http.put<Partner>(this.baseUrl, request);
  }

  delete(pkid: number | string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(pkid)}`);
  }
}
