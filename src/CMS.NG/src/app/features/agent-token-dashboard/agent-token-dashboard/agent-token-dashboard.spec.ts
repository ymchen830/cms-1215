import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { environment } from '@env/environment';
import { FILTERS_KEY, PAGE_KEY } from '../../agent-token-daily/agent-token-daily-list/agent-token-daily-list';
import { AgentTokenSummary, AgentTokenSummaryDay } from '../agent-token-dashboard.model';
import { AgentTokenDashboard, DASHBOARD_STATE_KEY } from './agent-token-dashboard';

describe('AgentTokenDashboard', () => {
  const day = (usageDate: string, sessionCount: number, cost: number | null = sessionCount): AgentTokenSummaryDay => ({
    usageDate,
    tokensIn: sessionCount * 100,
    tokensOut: sessionCount * 10,
    cacheWriteTokens: 0,
    cacheReadTokens: sessionCount * 50,
    cost,
    costPartlyUnknown: false,
    sessionCount,
  });

  const totals = { tokensIn: 300, tokensOut: 30, cacheWriteTokens: 0, cacheReadTokens: 150, cost: 3, costPartlyUnknown: false, sessionCount: 3, activeDays: 2 };
  const summary = (days: AgentTokenSummaryDay[]): AgentTokenSummary => ({
    days,
    dayModels: [{ usageDate: days[0].usageDate, model: 'claude-opus-5-5', tokensIn: 100, tokensOut: 10, cost: 1, costPartlyUnknown: false }],
    byModel: [],
    byProject: [],
    byUser: [],
    totals,
    previousTotals: { ...totals, sessionCount: 0, cost: 0 },
  });

  let fixture: ComponentFixture<AgentTokenDashboard>;
  let http: HttpTestingController;
  const summaryUrl = `${environment.apiUrl}/agent-token-daily/summary`;

  const create = (result: AgentTokenSummary) => {
    fixture = TestBed.createComponent(AgentTokenDashboard);
    fixture.detectChanges();
    http.expectOne(`${environment.apiUrl}/lookups/appUsers`).flush([]);
    const req = http.expectOne(summaryUrl);
    req.flush(result);
    fixture.detectChanges();
    return req;
  };

  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    sessionStorage.clear();
    await TestBed.configureTestingModule({
      imports: [AgentTokenDashboard],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideNoopAnimations(),
        provideRouter([]),
        { provide: MessageService, useValue: jasmine.createSpyObj<MessageService>('MessageService', ['add']) },
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for the last 30 days by default', () => {
    const req = create(summary([day('2026-12-01', 2), day('2026-12-02', 0), day('2026-12-03', 1)]));

    const body = req.request.body as { usageDateFrom: string; usageDateTo: string };
    const span = (Date.parse(body.usageDateTo) - Date.parse(body.usageDateFrom)) / 86_400_000 + 1;
    expect(span).toBe(30);
  });

  it('lists one row per day, newest first, zero days faded', () => {
    create(summary([day('2026-12-01', 2), day('2026-12-02', 0), day('2026-12-03', 1)]));

    const rows = Array.from(el().querySelectorAll('tr.day-row'));
    expect(rows.length).toBe(3);
    expect(rows[0].textContent).toContain('2026-12-03');
    expect(rows[2].textContent).toContain('2026-12-01');
    expect(rows[1].classList).toContain('zero-day');
    expect(el().querySelector('.empty-state')).toBeNull();
  });

  it('shows the backfill hint when the range has no usage', () => {
    create({ ...summary([day('2026-12-01', 0)]), totals: { ...totals, sessionCount: 0, cost: 0, activeDays: 0 } });

    expect(el().querySelector('.empty-state')?.textContent).toContain('node tools/token-report/backfill.js');
  });

  it('opens the daily list on the clicked day, first page, keeping the page size', () => {
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 40, rows: 50 }));
    create(summary([day('2026-12-01', 2), day('2026-12-02', 1)]));
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    (el().querySelector('tr.day-row .link-button') as HTMLButtonElement).click();

    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(
      jasmine.objectContaining({ usageDateFrom: '2026-12-02', usageDateTo: '2026-12-02' }),
    );
    expect(JSON.parse(sessionStorage.getItem(PAGE_KEY)!)).toEqual({ first: 0, rows: 50 });
    expect(navigate).toHaveBeenCalledWith(['/agent-token-daily']);
  });

  it('remembers the chosen period', () => {
    create(summary([day('2026-12-01', 1)]));
    fixture.componentInstance.state.preset = '7d';
    fixture.componentInstance.search();
    http.expectOne(summaryUrl).flush(summary([day('2026-12-01', 1)]));

    expect(JSON.parse(sessionStorage.getItem(DASHBOARD_STATE_KEY)!).preset).toBe('7d');
  });

  it('does not call the API for an invalid custom range', () => {
    create(summary([day('2026-12-01', 1)]));
    const c = fixture.componentInstance;
    c.state.preset = 'custom';
    c.customFrom = new Date(2026, 11, 5);
    c.customTo = new Date(2026, 11, 1);

    c.search();

    http.expectNone(summaryUrl);
    expect(TestBed.inject(MessageService).add).toHaveBeenCalledWith(jasmine.objectContaining({ detail: '開始日期不可晚於結束日期' }));
  });
});
