import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { AppRole } from '../app-role.model';
import { AppRoleService } from '../app-role.service';
import { AppRoleList, FILTERS_KEY, PAGE_KEY, SORT_KEY } from './app-role-list';

describe('AppRoleList', () => {
  const roles: AppRole[] = [
    { pkid: 1, roleId: 'Admin', roleName: 'Administrator', permissionLevel: 1, description: '系統管理員', userCount: 3 },
    { pkid: 2, roleId: 'User', roleName: 'User', permissionLevel: 100, description: '一般使用者', userCount: 9 },
  ];

  let service: jasmine.SpyObj<AppRoleService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<AppRoleList>;
  let component: AppRoleList;
  let router: Router;

  const create = () => {
    fixture = TestBed.createComponent(AppRoleList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const rowTexts = () =>
    Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('tr.role-row')).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map((td) => td.textContent?.trim()),
    );

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['query']);
    service.query.and.returnValue(of(roles));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [AppRoleList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: AppRoleService, useValue: service },
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('loads roles on init with empty filters and renders one row per role', () => {
    create();

    expect(service.query).toHaveBeenCalledOnceWith({
      keyword: null,
      permissionLevelMin: null,
      permissionLevelMax: null,
    });
    expect(rowTexts()).toEqual([
      ['1', 'Admin', 'Administrator', '1', '系統管理員', '3', ''],
      ['2', 'User', 'User', '100', '一般使用者', '9', ''],
    ]);
  });

  it('shows the empty message when nothing matches', () => {
    service.query.and.returnValue(of([]));
    create();

    expect(rowTexts()).toEqual([]);
    expect((fixture.nativeElement as HTMLElement).querySelector('td.empty')?.textContent).toContain('查無資料');
  });

  it('reports an error when loading fails', () => {
    service.query.and.returnValue(throwError(() => new Error('boom')));
    create();

    expect(component.roles()).toEqual([]);
    expect(component.loading()).toBeFalse();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
  });

  it('applies drawer filters: queries the API, stores them and resets the page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    service.query.calls.reset();

    component.openFilters();
    expect(component.filterVisible).toBeTrue();
    component.draftFilters = { keyword: '  adm  ', permissionLevelMin: 1, permissionLevelMax: 50 };
    component.applyFilters();

    const expected = { keyword: 'adm', permissionLevelMin: 1, permissionLevelMax: 50 };
    expect(service.query).toHaveBeenCalledOnceWith(expected);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(expected);
    expect(component.first).toBe(0);
    expect(component.filterVisible).toBeFalse();
    expect(component.activeFilterCount).toBe(3);
  });

  it('clears filters and reloads', () => {
    create();
    component.draftFilters = { keyword: 'adm' };
    component.applyFilters();
    service.query.calls.reset();

    component.clearFilters();

    const empty = { keyword: null, permissionLevelMin: null, permissionLevelMax: null };
    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(empty);
    expect(component.activeFilterCount).toBe(0);
  });

  it('restores filters, sort and page from session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ keyword: 'user' }));
    sessionStorage.setItem(SORT_KEY, JSON.stringify({ field: 'permissionLevel', order: -1 }));
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 0, rows: 50 }));

    create();

    expect(service.query).toHaveBeenCalledOnceWith({
      keyword: 'user',
      permissionLevelMin: null,
      permissionLevelMax: null,
    });
    expect(component.sortField).toBe('permissionLevel');
    expect(component.sortOrder).toBe(-1);
    expect(component.rows).toBe(50);
    // sorted by permissionLevel descending
    expect(rowTexts().map((cells) => cells[1])).toEqual(['User', 'Admin']);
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

    component.onSort({ field: 'roleName', order: -1 });

    expect(JSON.parse(sessionStorage.getItem(SORT_KEY)!)).toEqual({ field: 'roleName', order: -1 });
    expect(component.first).toBe(0);
  });

  it('sorts rows when a column header is clicked', () => {
    create();
    const header = (fixture.nativeElement as HTMLElement).querySelector(
      'th[psortablecolumn="permissionLevel"]',
    ) as HTMLElement;

    header.click();
    fixture.detectChanges();
    header.click();
    fixture.detectChanges();

    expect(component.sortField).toBe('permissionLevel');
    expect(component.sortOrder).toBe(-1);
    expect(rowTexts().map((cells) => cells[1])).toEqual(['User', 'Admin']);
  });

  it('stores page changes', () => {
    create();

    component.onPage({ first: 50, rows: 50 });

    expect(JSON.parse(sessionStorage.getItem(PAGE_KEY)!)).toEqual({ first: 50, rows: 50 });
  });

  it('navigates to add, view and edit pages', () => {
    create();
    const el = fixture.nativeElement as HTMLElement;

    (el.querySelector('.add-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'new']);

    (el.querySelector('tr.role-row .view-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'Admin']);

    (el.querySelector('tr.role-row .edit-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'Admin', 'edit']);
  });
});
