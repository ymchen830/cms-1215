import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { RowAuditEntry } from './row-audit.model';
import { RowAuditService } from './row-audit.service';

describe('RowAuditService', () => {
  it('getHistory() GETs /rowaudit with the table name and pkid', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const rows: RowAuditEntry[] = [
      { dateTime: '2026-06-04T14:30:00', userName: 'alice', actionType: 'Update', actionDesc: 'Title' },
    ];
    let result: RowAuditEntry[] | undefined;

    TestBed.inject(RowAuditService).getHistory('Course', 123).subscribe((r) => (result = r));

    const req = http.expectOne(`${environment.apiUrl}/rowaudit?tableName=Course&pkid=123`);
    expect(req.request.method).toBe('GET');
    req.flush(rows);
    expect(result).toEqual(rows);
    http.verify();
  });
});
