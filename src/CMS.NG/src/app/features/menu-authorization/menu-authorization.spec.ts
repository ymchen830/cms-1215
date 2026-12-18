import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, NgZone } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';
import { environment } from '@env/environment';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { adminGuard } from '../../core/auth/admin.guard';
import { storeTestProfile } from '../../core/auth/auth.testing';
import { MenuGroup } from '../../core/menu/menu-group.model';
import { MenuItem } from '../../core/menu/menu-item.model';
import { auditBadgeTarget } from '../../core/row-audit/row-audit.testing';
import { MenuAuthorizationPage } from './menu-authorization';
import { MenuAuthorization } from './menu-authorization.model';

const API = environment.apiUrl;

@Component({ template: '' })
class PageStub {}

describe('MenuAuthorizationPage', () => {
  const group = (pkid: number, labelZh: string, labelEn: string, isActive = true): MenuGroup => ({
    pkid, labelZh, labelEn, icon: 'pi pi-book', sortOrder: pkid, isActive, itemCount: 2, isProtected: false,
  });
  const item = (pkid: number, menuGroupPkid: number, labelZh: string, labelEn: string, route: string): MenuItem => ({
    pkid, menuGroupPkid, labelZh, labelEn, route,
    icon: 'pi pi-file', sortOrder: pkid, isActive: true, authorizedRoleCount: 1, isProtected: false,
  });
  const GROUPS = [group(1, '課程管理', 'Course'), group(2, '系統管理', 'Admin'), group(3, '封存', 'Archive', false), group(4, '空的', 'Empty')];
  const ITEMS = [
    item(10, 1, '課程', 'Course', '/courses'),
    item(11, 1, '合作廠商', 'Partner', '/partners'),
    item(20, 2, '角色', 'AppRole', '/app-roles'),
    { ...item(21, 2, '講座', 'Seminar', '/seminars'), isActive: false, authorizedRoleCount: 0 },
    item(30, 3, '舊課程', 'Old', '/old'),
  ];
  const USER: MenuAuthorization = { pkid: 2, roleId: 'User', seesAllItems: false, menuItemPkids: [10, 30] };
  const EDITOR: MenuAuthorization = { pkid: 3, roleId: 'R&D/編輯', seesAllItems: false, menuItemPkids: [11] };
  const ADMIN: MenuAuthorization = { pkid: 1, roleId: 'Admin', seesAllItems: true, menuItemPkids: [] };

  let fixture: ComponentFixture<MenuAuthorizationPage>;
  let http: HttpTestingController;
  let messages: jasmine.SpyObj<MessageService>;

  const el = () => fixture.nativeElement as HTMLElement;
  const text = (e: Element | null | undefined) => e?.textContent?.trim().replace(/\s+/g, ' ') ?? '';
  const refresh = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  /** Every checkbox as "[x] label", "[ ] label" or "[-] label" (some items of the group), in page order. */
  const tree = () =>
    Array.from(el().querySelectorAll('.tree label')).map((label) => {
      const box = el().querySelector<HTMLElement>(`.tree p-checkbox:has([id="${label.getAttribute('for')}"])`)!;
      const input = box.querySelector('input')!;
      const mark = box.querySelector('[data-p-icon="minus"]') ? '-' : input.checked ? 'x' : ' ';
      return `[${mark}] ${text(label)}`;
    });
  const row = (label: string) =>
    Array.from(el().querySelectorAll<HTMLElement>('.tree .row')).find((r) => text(r.querySelector('label')) === label)!;
  const input = (label: string) => row(label).querySelector('input')!;
  const notes = (label: string) => Array.from(row(label).querySelectorAll('p-tag, .admin-only')).map(text);
  const toggle = async (label: string) => {
    input(label).click();
    await refresh();
  };

  /** Picks a role in the dropdown, as a user does. */
  const pick = async (label: string) => {
    el().querySelector<HTMLElement>('p-select.role-select')!.click();
    await refresh();
    const option = Array.from(document.body.querySelectorAll<HTMLElement>('.p-select-option')).find((o) => text(o) === label);
    expect(option).withContext(`option ${label}`).toBeDefined();
    option!.click();
    await refresh();
  };
  const shownRole = () => text(el().querySelector('.role-select .p-select-label'));
  const authorizationRequest = (roleId: string): TestRequest =>
    http.expectOne({ method: 'GET', url: `${API}/menuAuthorizations/${encodeURIComponent(roleId)}` });
  const answer = async (request: TestRequest, body: object) => {
    request.flush(body);
    await refresh();
  };
  const fail = async (request: TestRequest, status: number) => {
    request.flush({}, { status, statusText: 'x' });
    await refresh();
  };

  const open = async (items = ITEMS) => {
    fixture = TestBed.createComponent(MenuAuthorizationPage);
    fixture.detectChanges();
    http.expectOne(`${API}/lookups/appRoles`).flush([
      { roleId: 'Admin', roleName: 'Administrator' },
      { roleId: 'R&D/編輯', roleName: 'Editor' },
      { roleId: 'User', roleName: 'User' },
    ]);
    http.expectOne(`${API}/menuGroups`).flush(GROUPS);
    http.expectOne(`${API}/menuItems`).flush(items);
    await refresh();
  };
  const openUser = async () => {
    await open();
    await pick('User (User)');
    await answer(authorizationRequest('User'), USER);
  };

  beforeEach(() => {
    sessionStorage.clear();
    storeTestProfile(['Admin']);
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
    TestBed.configureTestingModule({
      imports: [MenuAuthorizationPage],
      providers: [
        provideRouter([
          { path: 'courses', component: PageStub },
          { path: 'partners', component: PageStub },
          { path: 'app-roles', canActivate: [adminGuard], component: PageStub },
        ]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: messages },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    fixture.destroy();
    document.body.querySelectorAll('.p-select-overlay, .p-dialog-mask').forEach((overlay) => overlay.remove());
    sessionStorage.clear();
  });

  // ---------- Choosing a role ----------

  it('asks for a role first', async () => {
    await open();

    expect(text(el())).toContain('請先選擇角色');
    expect(el().querySelector('.tree')).toBeNull();
    expect(el().querySelector('.save-btn')).toBeNull();
    expect(auditBadgeTarget(fixture)).toBeNull();
  });

  it("shows the role's items in a tree; a group shows whether all, some or none are checked", async () => {
    await openUser();

    expect(tree()).toEqual([
      '[-] 課程管理 Course',
      '[x] 課程 Course',
      '[ ] 合作廠商 Partner',
      '[ ] 系統管理 Admin',
      '[ ] 角色 AppRole',
      '[ ] 講座 Seminar',
      '[x] 封存 Archive',
      '[x] 舊課程 Old',
    ]);
  });

  it('links to the history of the role', async () => {
    await openUser();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppRole', pkid: 2 });
  });

  it('marks inactive groups and items, items no role has, and Admin-only pages; the first two stay selectable', async () => {
    await openUser();

    expect(notes('封存 Archive')).toEqual(['已停用']);
    expect(notes('講座 Seminar')).toEqual(['已停用', '尚未授權']);
    expect(notes('角色 AppRole')).toEqual(['此頁僅限 Admin 使用，不可授權']);
    expect(notes('課程 Course')).toEqual([]);

    for (const label of ['封存 Archive', '講座 Seminar']) {
      const before = input(label).checked;
      await toggle(label);
      expect(input(label).checked).withContext(label).toBe(!before);
    }
  });

  it('cannot grant an Admin-only page to another role', async () => {
    await openUser();

    expect(input('角色 AppRole').disabled).toBeTrue();
    input('角色 AppRole').click();
    await refresh();
    expect(input('角色 AppRole').checked).toBeFalse();
    expect(saveButton().disabled).toBeTrue();
  });

  it('a group leaves out its Admin-only pages', async () => {
    await openUser();

    await toggle('系統管理 Admin');
    expect(tree().slice(3, 6)).toEqual(['[x] 系統管理 Admin', '[ ] 角色 AppRole', '[x] 講座 Seminar']);

    await toggle('系統管理 Admin');
    expect(tree().slice(3, 6)).toEqual(['[ ] 系統管理 Admin', '[ ] 角色 AppRole', '[ ] 講座 Seminar']);
  });

  it('disables a group that has only Admin-only pages', async () => {
    // 講座 links to an Admin-only page too, so 系統管理 has nothing to grant.
    await open(ITEMS.map((i) => (i.pkid === 21 ? { ...i, route: '/app-roles' } : i)));
    await pick('Editor (R&D/編輯)');
    await answer(authorizationRequest('R&D/編輯'), EDITOR);

    expect(input('系統管理 Admin').disabled).toBeTrue();
  });

  it('an Admin-only page granted before can still be cleared, but not checked again', async () => {
    await open();
    await pick('User (User)');
    await answer(authorizationRequest('User'), { ...USER, menuItemPkids: [10, 20, 30] });

    expect(input('角色 AppRole').checked).toBeTrue();
    expect(input('角色 AppRole').disabled).toBeFalse();

    await toggle('角色 AppRole');
    expect(input('角色 AppRole').checked).toBeFalse();
    expect(input('角色 AppRole').disabled).toBeTrue();

    const request = await save();
    expect([...request.request.body.menuItemPkids].sort()).toEqual([10, 30]);
  });

  it('shows everything checked and read-only for Admin', async () => {
    await open();
    await pick('Administrator (Admin)');
    await answer(authorizationRequest('Admin'), ADMIN);

    expect(text(el())).toContain('系統管理員可看到所有啟用的選單');
    expect(tree().length).toBe(8);
    expect(tree().every((line) => line.startsWith('[x]'))).toBeTrue();
    expect(Array.from(el().querySelectorAll<HTMLInputElement>('.tree input')).every((i) => i.disabled)).toBeTrue();
    expect(notes('角色 AppRole')).toEqual([]);
    expect(el().querySelector('.save-btn')).toBeNull();
    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppRole', pkid: 1 });
  });

  it('says so when the page cannot be loaded', async () => {
    fixture = TestBed.createComponent(MenuAuthorizationPage);
    fixture.detectChanges();
    await fail(http.expectOne(`${API}/menuItems`), 500);
    expect(text(el().querySelector('.load-error'))).toBe('無法載入資料');
  });

  it('says so when the role cannot be loaded', async () => {
    await open();
    await pick('User (User)');
    await fail(authorizationRequest('User'), 404);
    expect(text(el().querySelector('.load-error'))).toBe('找不到此角色');
    expect(el().querySelector('.tree')).toBeNull();
  });

  // ---------- Checking ----------

  it('a group checks or clears all its items', async () => {
    await openUser();

    await toggle('課程管理 Course'); // partly checked: check the rest
    expect(tree().slice(0, 3)).toEqual(['[x] 課程管理 Course', '[x] 課程 Course', '[x] 合作廠商 Partner']);

    await toggle('課程管理 Course');
    expect(tree().slice(0, 3)).toEqual(['[ ] 課程管理 Course', '[ ] 課程 Course', '[ ] 合作廠商 Partner']);

    await toggle('合作廠商 Partner');
    expect(tree().slice(0, 3)).toEqual(['[-] 課程管理 Course', '[ ] 課程 Course', '[x] 合作廠商 Partner']);
  });

  // ---------- Saving ----------

  const saveButton = () => el().querySelector<HTMLButtonElement>('.save-btn button')!;
  const save = async (): Promise<TestRequest> => {
    saveButton().click();
    await refresh();
    return http.expectOne({ method: 'PUT', url: `${API}/menuAuthorizations` });
  };

  it('can only be saved when something changed', async () => {
    await openUser();
    expect(saveButton().disabled).toBeTrue();

    await toggle('合作廠商 Partner');
    expect(saveButton().disabled).toBeFalse();

    await toggle('合作廠商 Partner'); // back to what is saved
    expect(saveButton().disabled).toBeTrue();
  });

  it('sends all checked items at once, and no groups', async () => {
    await openUser();
    await toggle('系統管理 Admin');
    await toggle('課程 Course');

    const request = await save();

    expect(request.request.body.roleId).toBe('User');
    expect([...request.request.body.menuItemPkids].sort()).toEqual([21, 30]); // 20 is Admin-only
  });

  it('after saving: refreshes the sidebar, the history and the 尚未授權 marks', async () => {
    await openUser();
    await toggle('講座 Seminar');
    const request = await save();
    http.match(() => true); // only look at what is requested after the answer

    await answer(request, { ...USER, menuItemPkids: [10, 21, 30] });

    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    http.expectOne(`${API}/menus/mine`);
    http.expectOne(`${API}/rowaudit?tableName=AppRole&pkid=2`);
    await answer(
      http.expectOne(`${API}/menuItems`),
      ITEMS.map((i) => ({ ...i, authorizedRoleCount: 1 })),
    );
    expect(notes('講座 Seminar')).toEqual(['已停用']);
    expect(input('講座 Seminar').checked).toBeTrue();
    expect(saveButton().disabled).toBeTrue();
  });

  it('refreshes the sidebar when the user has left the page before the save is answered', async () => {
    await openUser();
    await toggle('講座 Seminar');
    const request = await save();
    http.match(() => true);

    fixture.destroy();
    TestBed.inject(NgZone).run(() => request.flush({ ...USER, menuItemPkids: [10, 21, 30] }));

    http.expectOne(`${API}/menus/mine`);
  });

  it('cannot be edited while saving', async () => {
    await openUser();
    await toggle('合作廠商 Partner');
    const request = await save();

    expect(input('課程 Course').disabled).toBeTrue();
    expect(el().querySelector('p-select.role-select')!.classList).toContain('p-disabled');

    await answer(request, { ...USER, menuItemPkids: [10, 11, 30] });
    expect(input('課程 Course').disabled).toBeFalse();
  });

  for (const [status, detail] of [
    [400, '部分選單項目已不存在，請重新整理頁面'],
    [404, '找不到此角色'],
    [409, '系統管理員可看到所有啟用的選單'],
    [0, '無法儲存選單授權'],
  ] as const) {
    it(`keeps the changes when saving fails with ${status}`, async () => {
      await openUser();
      await toggle('合作廠商 Partner');
      const request = await save();
      http.match(() => true);

      if (status) {
        await fail(request, status);
      } else {
        request.error(new ProgressEvent('error'));
        await refresh();
      }

      expect(messages.add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ severity: 'error', detail }));
      expect(input('合作廠商 Partner').checked).toBeTrue();
      expect(saveButton().disabled).toBeFalse();
      http.expectNone(`${API}/menus/mine`);
    });
  }

  // ---------- Switching roles ----------

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  it('switches at once when nothing changed', async () => {
    await openUser();
    const confirm = spyConfirm();

    await pick('Editor (R&D/編輯)');
    await answer(authorizationRequest('R&D/編輯'), EDITOR);

    expect(confirm).not.toHaveBeenCalled();
    expect(tree().slice(0, 3)).toEqual(['[-] 課程管理 Course', '[ ] 課程 Course', '[x] 合作廠商 Partner']);
    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppRole', pkid: 3 });
  });

  it('asks before switching with unsaved changes; cancelling keeps the role and the changes', async () => {
    await openUser();
    await toggle('合作廠商 Partner');
    const confirm = spyConfirm();

    await pick('Editor (R&D/編輯)');

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe('尚未儲存的變更將會遺失，確定要切換角色？');
    http.expectNone(`${API}/menuAuthorizations/${encodeURIComponent('R&D/編輯')}`);

    options.reject!();
    await refresh();

    expect(shownRole()).toBe('User (User)');
    expect(input('合作廠商 Partner').checked).toBeTrue();
    expect((await save()).request.body).toEqual({ roleId: 'User', menuItemPkids: jasmine.arrayWithExactContents([10, 11, 30]) });
  });

  it('drops the changes and switches when confirmed', async () => {
    await openUser();
    await toggle('合作廠商 Partner');
    const confirm = spyConfirm();
    await pick('Editor (R&D/編輯)');

    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();
    await refresh();
    await answer(authorizationRequest('R&D/編輯'), EDITOR);

    expect(shownRole()).toBe('Editor (R&D/編輯)');
    expect(tree().slice(0, 3)).toEqual(['[-] 課程管理 Course', '[ ] 課程 Course', '[x] 合作廠商 Partner']);
    expect(saveButton().disabled).toBeTrue();
  });

  it('ignores a slow answer for a role chosen earlier', async () => {
    await open();
    await pick('User (User)');
    const slow = authorizationRequest('User');
    await pick('Editor (R&D/編輯)');
    await answer(authorizationRequest('R&D/編輯'), EDITOR);

    if (!slow.cancelled) {
      await answer(slow, USER);
    }

    expect(shownRole()).toBe('Editor (R&D/編輯)');
    expect(tree().slice(0, 3)).toEqual(['[-] 課程管理 Course', '[ ] 課程 Course', '[x] 合作廠商 Partner']);
    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppRole', pkid: 3 });
  });
});
