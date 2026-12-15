import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { CourseGroup } from '../course-group.model';
import { CourseGroupService } from '../course-group.service';
import { CourseGroupList, FILTERS_KEY, PAGE_KEY, SORT_KEY } from './course-group-list';

describe('CourseGroupList', () => {
  // Returned by the API already ordered by pkid.
  const groups: CourseGroup[] = [
    { pkid: 1, description: 'Programming', courseCount: 5, partnerCourseGroupCount: 1 },
    { pkid: 2, description: 'Cloud 雲端', courseCount: 0, partnerCourseGroupCount: 0 },
  ];
  const empty = { keyword: null };

  let service: jasmine.SpyObj<CourseGroupService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<CourseGroupList>;
  let component: CourseGroupList;
  let router: Router;

  const create = () => {
    fixture = TestBed.createComponent(CourseGroupList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const el = () => fixture.nativeElement as HTMLElement;

  const rowTexts = () =>
    Array.from(el().querySelectorAll('tr.course-group-row')).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map((td) => td.textContent?.trim()),
    );

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<CourseGroupService>('CourseGroupService', ['query', 'delete']);
    service.query.and.returnValue(of(groups));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [CourseGroupList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: CourseGroupService, useValue: service },
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('loads course groups on init sorted by pkid and renders one row each', () => {
    create();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(component.sortField).toBe('pkid');
    expect(rowTexts()).toEqual([
      ['1', 'Programming', '5', '1', ''],
      ['2', 'Cloud 雲端', '0', '0', ''],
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

    expect(component.courseGroups()).toEqual([]);
    expect(component.loading()).toBeFalse();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
  });

  it('applies the keyword filter: trims, queries, stores it and resets the page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    service.query.calls.reset();

    component.openFilters();
    expect(component.filterVisible).toBeTrue();
    component.draftFilters = { keyword: '  cloud  ' };
    component.applyFilters();

    expect(service.query).toHaveBeenCalledOnceWith({ keyword: 'cloud' });
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual({ keyword: 'cloud' });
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
    component.draftFilters = { keyword: 'cloud' };
    component.applyFilters();
    service.query.calls.reset();

    component.clearFilters();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(empty);
  });

  it('uses the course-group session storage keys', () => {
    expect(FILTERS_KEY).toBe('course-group-list-filters');
    expect(SORT_KEY).toBe('course-group-list-sort');
    expect(PAGE_KEY).toBe('course-group-list-page');
  });

  it('restores filters, sort and page from session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ keyword: 'pro' }));
    sessionStorage.setItem(SORT_KEY, JSON.stringify({ field: 'courseCount', order: -1 }));
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 0, rows: 50 }));

    create();

    expect(service.query).toHaveBeenCalledOnceWith({ keyword: 'pro' });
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
    component.onSort({ field: 'description', order: -1 });

    expect(JSON.parse(sessionStorage.getItem(SORT_KEY)!)).toEqual({ field: 'description', order: -1 });
    expect(component.first).toBe(0);

    component.onPage({ first: 50, rows: 50 });
    expect(JSON.parse(sessionStorage.getItem(PAGE_KEY)!)).toEqual({ first: 50, rows: 50 });
  });

  it('navigates to add, view and edit pages', () => {
    create();

    (el().querySelector('.add-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/course-groups', 'new']);

    (el().querySelector('tr.course-group-row .view-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/course-groups', 1]);

    (el().querySelector('tr.course-group-row .edit-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/course-groups', 1, 'edit']);
  });

  it('asks for confirmation with the pkid and description before deleting', () => {
    create();
    const confirm = spyConfirm();

    (el().querySelector('tr.course-group-row .delete-btn button') as HTMLButtonElement).click();

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe('確定要刪除主代碼 <b>1</b>「Programming」？');
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('escapes HTML in the description shown in the confirmation', () => {
    create();
    const confirm = spyConfirm();

    component.confirmDelete({ ...groups[0], description: '<img src=x>' });

    expect((confirm.calls.mostRecent().args[0] as Confirmation).message).toContain('&lt;img src=x&gt;');
  });

  it('deletes on accept, reports success and reloads', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(of(undefined));
    service.query.calls.reset();

    component.confirmDelete(groups[1]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(service.delete).toHaveBeenCalledOnceWith(2);
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    expect(service.query).toHaveBeenCalledTimes(1);
  });

  it('explains a 409 when the course group is still referenced', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(throwError(() => ({ status: 409 })));

    component.confirmDelete(groups[0]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({ severity: 'error', detail: '此課程群組仍被課程或廠商課程群組使用，無法刪除' }),
    );
  });
});
