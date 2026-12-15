import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { PublishStatus } from '../publish-status.model';
import { PublishStatusService } from '../publish-status.service';
import { FILTERS_KEY, PAGE_KEY, PublishStatusList, SORT_KEY } from './publish-status-list';

describe('PublishStatusList', () => {
  const statuses: PublishStatus[] = [
    { pkid: 1, description: '草稿', isDraft: true, isPublished: false, isDiscontinued: false, courseCount: 2, promotion2Count: 0 },
    { pkid: 2, description: '已發布', isDraft: false, isPublished: true, isDiscontinued: false, courseCount: 5, promotion2Count: 3 },
  ];
  const empty = { keyword: null, isDraft: null, isPublished: null, isDiscontinued: null };

  let service: jasmine.SpyObj<PublishStatusService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<PublishStatusList>;
  let component: PublishStatusList;
  let router: Router;

  const create = () => {
    fixture = TestBed.createComponent(PublishStatusList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const el = () => fixture.nativeElement as HTMLElement;

  const rowTexts = () =>
    Array.from(el().querySelectorAll('tr.status-row')).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map((td) => td.textContent?.trim()),
    );

  /** Captures the confirm() call made on the component-level ConfirmationService. */
  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<PublishStatusService>('PublishStatusService', ['query', 'delete']);
    service.query.and.returnValue(of(statuses));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [PublishStatusList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: PublishStatusService, useValue: service },
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('loads statuses on init with empty filters and renders one row per status', () => {
    create();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(rowTexts()).toEqual([
      ['1', '草稿', '', '', '', '2', '0', ''],
      ['2', '已發布', '', '', '', '5', '3', ''],
    ]);
  });

  it('renders the bool flags as check / dash icons', () => {
    create();
    const first = el().querySelector('tr.status-row')!;

    expect(first.querySelector('[data-flag="isDraft"] i')?.classList).toContain('pi-check');
    expect(first.querySelector('[data-flag="isPublished"] i')?.classList).toContain('pi-minus');
    expect(first.querySelector('[data-flag="isDiscontinued"] i')?.classList).toContain('pi-minus');
  });

  it('shows the empty message when nothing matches', () => {
    service.query.and.returnValue(of([]));
    create();

    expect(rowTexts()).toEqual([]);
    expect(el().querySelector('td.empty')?.textContent).toContain('查無資料');
  });

  it('reports an error when loading fails', () => {
    service.query.and.returnValue(throwError(() => new Error('boom')));
    create();

    expect(component.statuses()).toEqual([]);
    expect(component.loading()).toBeFalse();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
  });

  it('applies drawer filters (false is a real filter): queries, stores them and resets the page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    service.query.calls.reset();

    component.openFilters();
    expect(component.filterVisible).toBeTrue();
    component.draftFilters = { keyword: '  草  ', isDraft: true, isPublished: false, isDiscontinued: null };
    component.applyFilters();

    const expected = { keyword: '草', isDraft: true, isPublished: false, isDiscontinued: null };
    expect(service.query).toHaveBeenCalledOnceWith(expected);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(expected);
    expect(component.first).toBe(0);
    expect(component.filterVisible).toBeFalse();
    expect(component.activeFilterCount).toBe(3);
  });

  it('clears filters and reloads', () => {
    create();
    component.draftFilters = { keyword: '草', isPublished: true };
    component.applyFilters();
    service.query.calls.reset();

    component.clearFilters();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(empty);
    expect(component.activeFilterCount).toBe(0);
  });

  it('restores filters, sort and page from session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ isPublished: true }));
    sessionStorage.setItem(SORT_KEY, JSON.stringify({ field: 'courseCount', order: -1 }));
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 0, rows: 50 }));

    create();

    expect(service.query).toHaveBeenCalledOnceWith({ ...empty, isPublished: true });
    expect(component.sortField).toBe('courseCount');
    expect(component.sortOrder).toBe(-1);
    expect(component.rows).toBe(50);
    expect(rowTexts().map((cells) => cells[0])).toEqual(['2', '1']);
  });

  it('ignores corrupt session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, '{not json');
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: -5, rows: 7 }));

    create();

    expect(component.first).toBe(0);
    expect(component.rows).toBe(20);
    expect(rowTexts().length).toBe(2);
  });

  it('stores sort changes and goes back to the first page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });

    component.onSort({ field: 'description', order: -1 });

    expect(JSON.parse(sessionStorage.getItem(SORT_KEY)!)).toEqual({ field: 'description', order: -1 });
    expect(component.first).toBe(0);
  });

  it('stores page changes', () => {
    create();

    component.onPage({ first: 50, rows: 50 });

    expect(JSON.parse(sessionStorage.getItem(PAGE_KEY)!)).toEqual({ first: 50, rows: 50 });
  });

  it('navigates to add, view and edit pages', () => {
    create();

    (el().querySelector('.add-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', 'new']);

    (el().querySelector('tr.status-row .view-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', 1]);

    (el().querySelector('tr.status-row .edit-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', 1, 'edit']);
  });

  it('asks for confirmation with the pkid and description before deleting', () => {
    create();
    const confirm = spyConfirm();

    (el().querySelector('tr.status-row .delete-btn button') as HTMLButtonElement).click();

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe('確定要刪除主代碼 <b>1</b>「草稿」？');
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('escapes HTML in the description shown in the confirmation', () => {
    create();
    const confirm = spyConfirm();

    component.confirmDelete({ ...statuses[0], description: '<img src=x>' });

    expect((confirm.calls.mostRecent().args[0] as Confirmation).message).toContain('&lt;img src=x&gt;');
  });

  it('deletes on accept, reports success and reloads', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(of(undefined));
    service.query.calls.reset();

    component.confirmDelete(statuses[0]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(service.delete).toHaveBeenCalledOnceWith(1);
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    expect(service.query).toHaveBeenCalledTimes(1);
  });

  it('explains a 409 when the status is still in use', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(throwError(() => ({ status: 409 })));

    component.confirmDelete(statuses[1]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({ severity: 'error', detail: '此狀態仍被課程或促銷活動使用，無法刪除' }),
    );
  });
});
