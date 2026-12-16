import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Subject, of, throwError } from 'rxjs';
import { RowAuditBadgeComponent } from './row-audit-badge';
import { RowAuditEntry } from './row-audit.model';
import { RowAuditService } from './row-audit.service';

describe('RowAuditBadgeComponent', () => {
  const history: RowAuditEntry[] = [
    { dateTime: '2026-06-04T14:30:00', userName: 'alice', actionType: 'Update', actionDesc: 'Title,ListPrice' },
    { dateTime: '2026-06-01T09:00:05', userName: 'bob', actionType: 'Insert', actionDesc: 'Azure 入門' },
  ];

  let service: jasmine.SpyObj<RowAuditService>;
  let fixture: ComponentFixture<RowAuditBadgeComponent>;

  const text = (node: Element | null | undefined) => node?.textContent?.replace(/\s+/g, ' ').trim();
  const badge = () => (fixture.nativeElement as HTMLElement).querySelector('.row-audit-btn button') as HTMLButtonElement;
  const latest = () => text(badge().querySelector('.latest'));
  // The dialog is appended to <body>, outside the component.
  const dialog = () => document.body.querySelector('.p-dialog');
  const rows = () =>
    Array.from(dialog()?.querySelectorAll('.row-audit-row') ?? []).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map(text),
    );

  const create = (pkid = 123) => {
    fixture = TestBed.createComponent(RowAuditBadgeComponent);
    fixture.componentRef.setInput('tableName', 'Course');
    fixture.componentRef.setInput('pkid', pkid);
    fixture.detectChanges();
  };
  const click = () => {
    badge().click();
    fixture.detectChanges();
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<RowAuditService>('RowAuditService', ['getHistory']);
    service.getHistory.and.returnValue(of(history));
    TestBed.configureTestingModule({
      imports: [RowAuditBadgeComponent],
      providers: [provideNoopAnimations(), { provide: RowAuditService, useValue: service }],
    });
  });

  afterEach(async () => {
    // An opened dialog moves itself to <body> in an animation callback; wait for it, then clean up,
    // because the test renderer does not finish removing it before the next test starts.
    await new Promise((resolve) => setTimeout(resolve));
    fixture.destroy();
    document.body.querySelectorAll('.p-dialog-mask').forEach((mask) => mask.remove());
  });

  it('loads the history of its record and shows the latest change inline', () => {
    create();

    expect(service.getHistory).toHaveBeenCalledOnceWith('Course', 123);
    expect(text(badge())).toContain('異動紀錄 History');
    expect(latest()).toBe('Update by alice · 2026-06-04 14:30');
    expect(dialog()).toBeNull();
  });

  it('accepts pkid 0 (PublishStatus keys start at 0)', () => {
    create(0);

    expect(service.getHistory).toHaveBeenCalledOnceWith('Course', 0);
  });

  it('opens a dialog with the full history, newest first', () => {
    create();

    click();

    expect(text(dialog()?.querySelector('.p-dialog-title'))).toBe('異動紀錄 History');
    expect(rows()).toEqual([
      ['2026-06-04 14:30:00', 'alice', 'Update', 'Title,ListPrice'],
      ['2026-06-01 09:00:05', 'bob', 'Insert', 'Azure 入門'],
    ]);
  });

  it('shows the no-history state on the badge and in the dialog', () => {
    service.getHistory.and.returnValue(of([]));
    create();

    expect(latest()).toBe('尚無紀錄 No history');

    click();

    expect(text(dialog()?.querySelector('.no-history'))).toBe('尚無異動紀錄 No history yet');
    expect(rows()).toEqual([]);
  });

  it('refreshes when opened, so changes made meanwhile are listed', () => {
    create();
    const newer: RowAuditEntry = { dateTime: '2026-06-05T08:00:00', userName: 'carol', actionType: 'Update', actionDesc: 'Note' };
    service.getHistory.and.returnValue(of([newer, ...history]));

    click();

    expect(service.getHistory).toHaveBeenCalledTimes(2);
    expect(rows().length).toBe(3);
    expect(latest()).toBe('Update by carol · 2026-06-05 08:00');
  });

  it('loads again for another record and drops the previous one while loading', () => {
    create();
    const pending = new Subject<RowAuditEntry[]>();
    service.getHistory.and.returnValue(pending);

    fixture.componentRef.setInput('pkid', 456);
    fixture.detectChanges();

    expect(service.getHistory).toHaveBeenCalledWith('Course', 456);
    expect(latest()).toBe('載入中…');

    pending.next([history[1]]);
    fixture.detectChanges();
    expect(latest()).toBe('Insert by bob · 2026-06-01 09:00');
  });

  it('reports a failed load instead of claiming there is no history', () => {
    service.getHistory.and.returnValue(throwError(() => ({ status: 500 })));
    create();

    expect(latest()).toBe('無法載入');

    click();
    expect(text(dialog()?.querySelector('.load-failed'))).toBe('無法載入異動紀錄');
  });
});
