import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { AppRoleService } from '../../app-roles/app-role.service';
import { AppUser } from '../app-user.model';
import { AppUserService } from '../app-user.service';
import { AppUserList, FILTERS_KEY, PAGE_KEY, SORT_KEY } from './app-user-list';

describe('AppUserList', () => {
  const users: AppUser[] = [
    {
      pkid: 1,
      userId: 'alice@example.com',
      userName: 'Alice Chen',
      isActive: true,
      passwordUpdatedTime: '2026-01-02T03:04:05',
      roleCount: 2,
      roles: [
        { roleId: 'Admin', roleName: 'Administrator' },
        { roleId: 'User', roleName: 'User' },
      ],
    },
    {
      pkid: 2,
      userId: 'bob@example.com',
      userName: 'Bob Lin',
      isActive: false,
      passwordUpdatedTime: null,
      roleCount: 0,
      roles: [],
    },
  ];
  const emptyFilter = { keyword: null, isActive: null, roleId: null };

  let service: jasmine.SpyObj<AppUserService>;
  let roleService: jasmine.SpyObj<AppRoleService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<AppUserList>;
  let component: AppUserList;
  let router: Router;

  const create = () => {
    fixture = TestBed.createComponent(AppUserList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const rowTexts = () =>
    Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('tr.user-row')).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map((td) => td.textContent?.trim()),
    );

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<AppUserService>('AppUserService', ['query', 'delete']);
    service.query.and.returnValue(of(users));
    roleService = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['getLookup']);
    roleService.getLookup.and.returnValue(
      of([
        { roleId: 'Admin', roleName: 'Administrator' },
        { roleId: 'User', roleName: 'User' },
      ]),
    );
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [AppUserList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: AppUserService, useValue: service },
        { provide: AppRoleService, useValue: roleService },
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('loads users on init with empty filters and renders one row per user', () => {
    create();

    expect(service.query).toHaveBeenCalledOnceWith(emptyFilter);
    expect(rowTexts()).toEqual([
      ['1', 'alice@example.com', 'Alice Chen', '啟用', 'Administrator、User', '2026-01-02 03:04', ''],
      ['2', 'bob@example.com', 'Bob Lin', '停用', '', '尚未變更過密碼', ''],
    ]);
  });

  it('maps the role lookup to { pkid, label } options for the filter dropdown', () => {
    create();

    expect(roleService.getLookup).toHaveBeenCalledTimes(1);
    expect(component.roleOptions).toEqual([
      { pkid: 'Admin', label: 'Administrator (Admin)' },
      { pkid: 'User', label: 'User (User)' },
    ]);
  });

  it('still lists users when the role lookup fails', () => {
    roleService.getLookup.and.returnValue(throwError(() => new Error('boom')));
    create();

    expect(component.roleOptions).toEqual([]);
    expect(rowTexts().length).toBe(2);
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

    expect(component.users()).toEqual([]);
    expect(component.loading()).toBeFalse();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
  });

  it('applies drawer filters: queries the API, stores them and resets the page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    service.query.calls.reset();

    component.openFilters();
    expect(component.filterVisible).toBeTrue();
    component.draftFilters = { keyword: '  ali  ', isActive: false, roleId: 'Admin' };
    component.applyFilters();

    const expected = { keyword: 'ali', isActive: false, roleId: 'Admin' };
    expect(service.query).toHaveBeenCalledOnceWith(expected);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(expected);
    expect(component.first).toBe(0);
    expect(component.filterVisible).toBeFalse();
    // isActive=false is an active filter, not "no filter"
    expect(component.activeFilterCount).toBe(3);
  });

  it('clears filters and reloads', () => {
    create();
    component.draftFilters = { keyword: 'ali' };
    component.applyFilters();
    service.query.calls.reset();

    component.clearFilters();

    expect(service.query).toHaveBeenCalledOnceWith(emptyFilter);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(emptyFilter);
    expect(component.activeFilterCount).toBe(0);
  });

  it('restores filters, sort and page from session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ isActive: true }));
    sessionStorage.setItem(SORT_KEY, JSON.stringify({ field: 'userName', order: -1 }));
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 0, rows: 50 }));

    create();

    expect(service.query).toHaveBeenCalledOnceWith({ keyword: null, isActive: true, roleId: null });
    expect(component.sortField).toBe('userName');
    expect(component.sortOrder).toBe(-1);
    expect(component.rows).toBe(50);
    expect(rowTexts().map((cells) => cells[2])).toEqual(['Bob Lin', 'Alice Chen']);
  });

  it('ignores corrupt session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, '{not json');
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: -5, rows: 7 }));

    create();

    expect(service.query).toHaveBeenCalledOnceWith(emptyFilter);
    expect(component.first).toBe(0);
    expect(component.rows).toBe(20);
  });

  it('stores sort changes and goes back to the first page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });

    component.onSort({ field: 'userName', order: -1 });

    expect(JSON.parse(sessionStorage.getItem(SORT_KEY)!)).toEqual({ field: 'userName', order: -1 });
    expect(component.first).toBe(0);
  });

  it('sorts rows when a column header is clicked', () => {
    create();
    const header = (fixture.nativeElement as HTMLElement).querySelector(
      'th[psortablecolumn="userName"]',
    ) as HTMLElement;

    header.click();
    fixture.detectChanges();
    header.click();
    fixture.detectChanges();

    expect(component.sortField).toBe('userName');
    expect(component.sortOrder).toBe(-1);
    expect(rowTexts().map((cells) => cells[1])).toEqual(['bob@example.com', 'alice@example.com']);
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
    expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'new']);

    (el.querySelector('tr.user-row .view-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'alice@example.com']);

    (el.querySelector('tr.user-row .edit-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'alice@example.com', 'edit']);
  });

  it('asks for confirmation with the user id and name before deleting', () => {
    create();
    const confirm = spyConfirm();

    ((fixture.nativeElement as HTMLElement).querySelector('tr.user-row .delete-btn button') as HTMLButtonElement).click();

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe('確定要刪除使用者 <b>alice@example.com</b>「Alice Chen」？');
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('escapes HTML in the confirmation message', () => {
    create();
    const confirm = spyConfirm();

    component.confirmDelete({ ...users[0], userName: '<img src=x>' });

    expect((confirm.calls.mostRecent().args[0] as Confirmation).message).toContain('&lt;img src=x&gt;');
  });

  it('deletes on accept, reports success and reloads', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(of(undefined));
    service.query.calls.reset();

    component.confirmDelete(users[0]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(service.delete).toHaveBeenCalledOnceWith('alice@example.com');
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    expect(service.query).toHaveBeenCalledTimes(1);
  });

  it('shows why the API refused a delete (409) and keeps the list', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(throwError(() => ({ status: 409, error: { message: '此使用者已有 Agent Token 用量等記錄，無法刪除；請改為停用帳號。' } })));
    service.query.calls.reset();

    component.confirmDelete(users[0]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({ severity: 'error', detail: '此使用者已有 Agent Token 用量等記錄，無法刪除；請改為停用帳號。' }),
    );
    expect(service.query).not.toHaveBeenCalled();
  });

  it('reports a failed delete', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(throwError(() => ({ status: 0 })));

    component.confirmDelete(users[1]);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({ severity: 'error', detail: '無法刪除使用者' }),
    );
  });
});
