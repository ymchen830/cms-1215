import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { RowAuditEntry } from './row-audit.model';

@Injectable({ providedIn: 'root' })
export class RowAuditService {
  private readonly http = inject(HttpClient);

  /** Change history of one record, newest first. */
  getHistory(tableName: string, pkid: number): Observable<RowAuditEntry[]> {
    return this.http.get<RowAuditEntry[]>(`${environment.apiUrl}/rowaudit`, { params: { tableName, pkid } });
  }
}
