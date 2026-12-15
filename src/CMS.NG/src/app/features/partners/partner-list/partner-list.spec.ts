import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { Partner } from '../partner.model';
import { PartnerService } from '../partner.service';
import { FILTERS_KEY, PAGE_KEY, PartnerList, SORT_KEY } from './partner-list';

describe('PartnerList', () => {
  // Returned by the API already ordered by DisplayOrder.
  const partners: Partner[] = [
    { pkid: 2, name: 'Cisco', appKey: 'CISCO', nameOnPartnerMenu: '思科 Cisco', nameOnCourseDetailPage: '思科', displayOrder: 1, imageFilename: null, courseCount: 0, certificationCount: 0, partnerCourseGroupCount: 0 },
    { pkid: 1, name: 'Microsoft', appKey: 'MS', nameOnPartnerMenu: '微軟 Microsoft', nameOnCourseDetailPage: '微軟', displayOrder: 2, imageFilename: 'ms.png', courseCount: 4, certificationCount: 2, partnerCourseGroupCount: 1 },
  ];
  const empty = { keyword: null };

  let service: jasmine.SpyObj<PartnerService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<PartnerList>;
  let component: PartnerList;
  let router: Router;

  const create = () => {
    fixture = TestBed.createComponent(PartnerList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const el = () => fixture.nativeElement as HTMLElement;

  const rowTexts = () =>
    Array.from(el().querySelectorAll('tr.partner-row')).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map((td) => td.textContent?.trim()),
    );

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<PartnerService>('PartnerService', ['query', 'delete']);
    service.query.and.returnValue(of(partners));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [PartnerList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: PartnerService, useValue: service },
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('loads partners on init sorted by display order and renders one row each', () => {
    create();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(component.sortField).toBe('displayOrder');
    expect(rowTexts()).toEqual([
      ['2', 'Cisco', 'CISCO', '思科 Cisco', '思科', '1', '0', '0', '0', ''],
      ['1', 'Microsoft', 'MS', '微軟 Microsoft', '微軟', '2', '4', '2', '1', ''],
    ]);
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

    expect(component.partners()).toEqual([]);
    expect(component.loading()).toBeFalse();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
  });

  it('applies the keyword filter: trims, queries, stores it and resets the page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    service.query.calls.reset();

    component.openFilters();
    expect(component.filterVisible).toBeTrue();
    component.draftFilters = { keyword: '  micro  ' };
    component.applyFilters();

    expect(service.query).toHaveBeenCalledOnceWith({ keyword: 'micro' });
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual({ keyword: 'micro' });
    expect(component.first).toBe(0);
    expect(component.filterVisible).toBeFalse();
    expect(component.activeFilterCount).toBe(1);
  });

  it('treats a whitespace-only keyword as no filter', () => {
    create();
    component.draftFilters = { keyword: '   ' };
    component.applyFilters();

    expect(component.filters).toEqual(empty);
    expect(component.activeFilterCount).toBe(0);
  });

  it('clears filters and reloads', () => {
    create();
    component.draftFilters = { keyword: 'cisco' };
    component.applyFilters();
    service.query.calls.reset();

    component.clearFilters();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(empty);
  });

  it('restores filters, sort and page from session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ keyword: 'ms' }));
    sessionStorage.setItem(SORT_KEY, JSON.stringify({ field: 'courseCount', order: -1 }));
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 0, rows: 50 }));

    create();

    expect(service.query).toHaveBeenCalledOnceWith({ keyword: 'ms' });
    expect(component.sortField).toBe('courseCount');
    expect(component.sortOrder).toBe(-1);
    expect(component.rows).toBe(50);
    expect(rowTexts().map((cells) => cells[0])).toEqual(['1', '2']);
  });

  it('ignores corrupt session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, '{not json');
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: -5, rows: 7 }));

    create();

    expect(component.first).toBe(0);
    expect(component.rows).toBe(20);
    expect(rowTexts().length).toBe(2);
  });

  it('stores sort and page changes', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    component.onSort({ field: 'name', order: -1 });

    expect(JSON.parse(sessionStorage.getItem(SORT_KEY)!)).toEqual({ field: 'name', order: -1 });
    expect(component.first).toBe(0);

    component.onPage({ first: 50, rows: 50 });
    expect(JSON.parse(sessionStorage.getItem(PAGE_KEY)!)).toEqual({ first: 50, rows: 50 });
  });

  it('navigates to add, view and edit pages', () => {
    create();

    (el().querySelector('.add-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/partners', 'new']);

    (el().querySelector('tr.partner-row .view-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/partners', 2]);

    (el().querySelector('tr.partner-row .edit-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/partners', 2, 'edit']);
  });

  it('asks for confirmation with the pkid and name before deleting', () => {
    create();
    const confirm = spyConfirm();

    (el().querySelector('tr.partner-row .delete-btn button') as HTMLButtonElement).click();

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe('確定要刪除主代碼 <b>2</b>「Cisco」？');
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('escapes HTML in the name shown in the confirmation', () => {
    create();
    const confirm = spyConfirm();

    component.confirmDelete({ ...partners[0], name: '<img src=x>' });

    expect((confirm.calls.mostRecent().args[0] as Confirmation).message).toContain('&lt;img src=x&gt;');
  });

  it('deletes on accept, reports success and reloads', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(of(undefined));
    service.query.calls.reset();

    component.confirmDelete(partners[0]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(service.delete).toHaveBeenCalledOnceWith(2);
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    expect(service.query).toHaveBeenCalledTimes(1);
  });

  it('explains a 409 when the partner is still referenced', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(throwError(() => ({ status: 409 })));

    component.confirmDelete(partners[1]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({ severity: 'error', detail: '此廠商仍被課程、認證或課程群組使用，無法刪除' }),
    );
  });
});
