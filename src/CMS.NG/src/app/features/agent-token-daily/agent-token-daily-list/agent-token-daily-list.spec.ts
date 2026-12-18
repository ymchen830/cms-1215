import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { MessageService } from 'primeng/api';
import { environment } from '@env/environment';
import { AgentTokenDaily } from '../agent-token-daily.model';
import { AgentTokenDailyList } from './agent-token-daily-list';

describe('AgentTokenDailyList', () => {
  const row = (cost: number | null, model = 'claude-opus-5-5', costPartlyUnknown = false): AgentTokenDaily => ({
    userId: 'alice@example.com',
    userName: 'Alice Chen',
    usageDate: '2026-12-01',
    project: 'cms-1215',
    model,
    tokensIn: 1000,
    tokensOut: 200,
    cacheWriteTokens: 0,
    cacheReadTokens: 0,
    cost,
    costPartlyUnknown,
  });

  let fixture: ComponentFixture<AgentTokenDailyList>;
  let http: HttpTestingController;

  /** Creates the page and answers its two requests: the user lookup and the usage query. */
  const create = (rows: AgentTokenDaily[]) => {
    fixture = TestBed.createComponent(AgentTokenDailyList);
    fixture.detectChanges();
    http.expectOne(`${environment.apiUrl}/lookups/appUsers`).flush([{ userId: 'alice@example.com', userName: 'Alice Chen' }]);
    http.expectOne(`${environment.apiUrl}/agent-token-daily/query`).flush(rows);
    fixture.detectChanges();
  };

  const totalCostCell = () =>
    (fixture.nativeElement as HTMLElement).querySelector('tr.totals-row td:last-child') as HTMLElement;

  beforeEach(async () => {
    sessionStorage.clear();
    await TestBed.configureTestingModule({
      imports: [AgentTokenDailyList],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideNoopAnimations(),
        { provide: MessageService, useValue: jasmine.createSpyObj<MessageService>('MessageService', ['add']) },
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('fills the user filter from the slim /lookups/appUsers list', () => {
    create([]);

    http.expectNone(`${environment.apiUrl}/appUsers`);
    expect(fixture.componentInstance.userOptions).toEqual([{ pkid: 'alice@example.com', label: 'Alice Chen (alice@example.com)' }]);
  });

  it('shows the total cost as 未知 when no row has a known cost', () => {
    create([row(null), row(null, 'claude-sonnet-5-5')]);

    expect(totalCostCell().textContent?.trim()).toBe('未知');
    expect(totalCostCell().querySelector('.partly-unknown')).toBeNull();
  });

  it('marks the total cost 部分未知 when only some rows have a known cost', () => {
    create([row(0.5), row(null, 'claude-sonnet-5-5')]);

    expect(totalCostCell().textContent).toContain('0.50');
    expect(totalCostCell().textContent).toContain('部分未知');
  });

  it('shows the plain total cost when every row has a known cost', () => {
    create([row(0.5), row(0.25, 'claude-sonnet-5-5')]);

    expect(totalCostCell().textContent?.trim()).toBe('0.75');
  });

  it('marks a row and the total 部分未知 when a row mixes priced and unpriced sessions', () => {
    create([row(0.5, 'claude-opus-5-5', true), row(0.25, 'claude-sonnet-5-5')]);

    const firstCostCell = (fixture.nativeElement as HTMLElement).querySelector('tr.usage-row td:last-child') as HTMLElement;
    expect(firstCostCell.textContent).toContain('0.50');
    expect(firstCostCell.querySelector('.partly-unknown')).not.toBeNull();
    expect(totalCostCell().textContent).toContain('0.75');
    expect(totalCostCell().querySelector('.partly-unknown')).not.toBeNull();
  });
});
