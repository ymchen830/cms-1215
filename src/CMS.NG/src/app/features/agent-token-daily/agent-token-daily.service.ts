import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { AgentTokenDaily, AgentTokenDailyQuery } from './agent-token-daily.model';

/** Read-only: the rows are reported by the Claude Code SessionEnd hook, not edited here. */
@Injectable({ providedIn: 'root' })
export class AgentTokenDailyService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/agent-token-daily`;

  query(query: AgentTokenDailyQuery): Observable<AgentTokenDaily[]> {
    return this.http.post<AgentTokenDaily[]>(`${this.baseUrl}/query`, query);
  }
}
