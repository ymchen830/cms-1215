import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { AgentTokenSummary, AgentTokenSummaryQuery } from './agent-token-dashboard.model';

/** Read-only Token dashboard data (Admin only). */
@Injectable({ providedIn: 'root' })
export class AgentTokenDashboardService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/agent-token-daily`;

  summary(query: AgentTokenSummaryQuery): Observable<AgentTokenSummary> {
    return this.http.post<AgentTokenSummary>(`${this.baseUrl}/summary`, query);
  }
}
