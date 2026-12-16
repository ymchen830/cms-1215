import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, NgZone } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';
import { environment } from '@env/environment';
import { MessageService } from 'primeng/api';
import { storeTestProfile } from '../../core/auth/auth.testing';
import { MenuGroup } from '../../core/menu/menu-group.model';
import { MenuItem } from '../../core/menu/menu-item.model';
import { MenuEditor } from './menu-editor';

const GROUPS_URL = `${environment.apiUrl}/menuGroups`;
const ITEMS_URL = `${environment.apiUrl}/menuItems`;
const SIDEBAR_URL = `${environment.apiUrl}/menus/mine`;

@Component({ template: '' })
class PageStub {}

const group = (pkid: number, labelZh: string, labelEn: string, overrides: Partial<MenuGroup> = {}): MenuGroup => ({
  pkid,
  labelZh,
  labelEn,
  icon: 'pi pi-book',
  sortOrder: pkid,
  isActive: true,
  itemCount: 0,
  isProtected: false,
  ...overrides,
});
const item = (pkid: number, menuGroupPkid: number, labelZh: string, labelEn: string, route: string, overrides: Partial<MenuItem> = {}): MenuItem => ({
  pkid,
  menuGroupPkid,
  labelZh,
  labelEn,
  route,
  icon: 'pi pi-star',
  sortOrder: pkid,
  isActive: true,
  authorizedRoleCount: 1,
  isProtected: false,
  ...overrides,
});

// Both lists as the API returns them: in display order, inactive rows included.
const GROUPS = [
  group(3, '課程管理', 'Course', { itemCount: 3 }),
  group(2, '系統管理', 'Admin', { icon: 'pi pi-shield', itemCount: 1, isProtected: true }),
  group(4, '封存', 'Archive', { isActive: false }),
];
const ITEMS = [
  item(7, 3, '課程', 'Course', '/courses', { icon: 'pi pi-graduation-cap' }),
  item(9, 2, '選單編輯', 'Menu Editor', '/menu-editor', { authorizedRoleCount: 0, isProtected: true }),
  item(5, 3, '合作廠商', 'Partner', '/partners', { isActive: false }),
  item(8, 3, '講座', 'Seminar', '/seminars', { isActive: false, authorizedRoleCount: 0 }),
];

describe('MenuEditor', () => {
  let fixture: ComponentFixture<MenuEditor>;
  let http: HttpTestingController;
  let messages: jasmine.SpyObj<MessageService>;

  const el = () => fixture.nativeElement as HTMLElement;
  const text = (e: Element | null | undefined) => e?.textContent?.trim().replace(/\s+/g, ' ') ?? '';
  const row = (label: string) =>
    Array.from(el().querySelectorAll('.menu-row')).find((r) => text(r.querySelector('.menu-label')) === label)!;
  /** The tree, one line per row: "課程管理 Course", "- 課程 Course /courses [已停用]". */
  const tree = () =>
    Array.from(el().querySelectorAll('.menu-row')).map((r) => {
      const tags = Array.from(r.querySelectorAll('p-tag')).map((tag) => ` [${text(tag)}]`);
      const route = r.querySelector('.menu-route');
      return `${route ? '- ' : ''}${text(r.querySelector('.menu-label'))}${route ? ' ' + text(route) : ''}${tags.join('')}`;
    });

  const answerTree = (groups = GROUPS, items = ITEMS) => {
    http.expectOne({ method: 'GET', url: GROUPS_URL }).flush(groups);
    // After a failed load the other request is left behind, cancelled.
    const itemRequests = http.match({ method: 'GET', url: ITEMS_URL }).filter((r) => !r.cancelled);
    expect(itemRequests.length).toBe(1);
    itemRequests[0].flush(items);
    fixture.detectChanges();
  };
  const start = () => {
    fixture = TestBed.createComponent(MenuEditor);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    sessionStorage.clear();
    storeTestProfile(['Admin']);
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
    await TestBed.configureTestingModule({
      imports: [MenuEditor],
      providers: [
        provideRouter([
          { path: 'courses', component: PageStub },
          { path: 'partners', component: PageStub },
          { path: 'menu-editor', component: PageStub },
        ]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(async () => {
    // An opened dialog moves to <body> in an animation callback; wait for it, or it stays there for the next specs.
    await new Promise((resolve) => setTimeout(resolve));
    fixture.destroy();
    document.body.querySelectorAll('.p-select-overlay, .p-dialog-mask').forEach((overlay) => overlay.remove());
    sessionStorage.clear();
  });

  // ---------- Tree ----------

  it('shows every group and item in order, with its route and what needs attention', () => {
    start();
    answerTree();

    expect(tree()).toEqual([
      '課程管理 Course',
      '- 課程 Course /courses',
      '- 合作廠商 Partner /partners [已停用]',
      '- 講座 Seminar /seminars [已停用] [尚未授權] [頁面不存在]',
      '系統管理 Admin',
      '- 選單編輯 Menu Editor /menu-editor [尚未授權]',
      '封存 Archive [已停用]',
    ]);
    expect(row('系統管理 Admin').querySelector('i.pi.pi-shield')).not.toBeNull();
    expect(row('課程 Course').querySelector('i.pi.pi-graduation-cap')).not.toBeNull();
  });

  it('shows the items read-only', () => {
    start();
    answerTree();

    expect(row('課程 Course').querySelector('button, a, input')).toBeNull();
  });

  it('says so when there are no groups yet', () => {
    start();
    answerTree([], []);

    expect(text(el())).toContain('尚無選單群組');
  });

  it('shows an error with 重試 when loading fails', () => {
    start();
    http.expectOne(GROUPS_URL).error(new ProgressEvent('error'));
    fixture.detectChanges();

    expect(text(el().querySelector('[role="alert"]'))).toContain('無法取得選單資料');
    expect(text(el())).not.toContain('尚無選單群組');

    (el().querySelector('.retry-btn button') as HTMLButtonElement).click();
    fixture.detectChanges();
    answerTree();

    expect(el().querySelector('[role="alert"]')).toBeNull();
    expect(tree().length).toBe(7);
  });

  // ---------- Group dialog ----------

  /** Starts with the tree loaded and the user's own sidebar answered, so a later sidebar request is a reload. */
  const startLoaded = () => {
    start();
    answerTree();
    http.expectOne(SIDEBAR_URL).flush([]);
  };
  const click = (container: Element | null | undefined, selector: string) => {
    (container!.querySelector(`${selector} button`) as HTMLButtonElement).click();
    fixture.detectChanges();
  };
  const dialog = () => el().querySelector('.p-dialog');
  const field = (label: string) => {
    const labels = Array.from(dialog()!.querySelectorAll('label'));
    const id = labels.find((l) => text(l).startsWith(label))!.htmlFor;
    return dialog()!.querySelector(`[id="${id}"]`) as HTMLInputElement;
  };
  const type = (label: string, value: string) => {
    field(label).value = value;
    field(label).dispatchEvent(new Event('input'));
  };
  const submit = () => click(dialog(), '.save-btn');
  const openIcons = async () => {
    field('圖示').click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const searchIcons = async (keyword: string) => {
    const search = document.body.querySelector('.p-select-filter') as HTMLInputElement;
    search.value = keyword;
    search.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return Array.from(document.body.querySelectorAll<HTMLElement>('.p-select-option'));
  };
  const pickIcon = async (keyword: string) => {
    await openIcons();
    (await searchIcons(keyword))[0].click();
    fixture.detectChanges();
  };
  const addGroup = () => click(el().querySelector('.page-header'), '.add-group-btn');
  const editGroup = (label: string) => {
    click(row(label), '.edit-btn');
    http.match((r) => r.url.endsWith('/rowaudit')).forEach((r) => r.flush([]));
    fixture.detectChanges();
  };
  /** After a successful change: the tree and the user's own sidebar are fetched again. */
  const expectReloaded = () => {
    fixture.detectChanges();
    http.expectOne(SIDEBAR_URL).flush([]);
    answerTree([GROUPS[0]], []);
    expect(tree()).toEqual(['課程管理 Course']);
  };

  it('adds a group, then closes the dialog and reloads the tree and the sidebar', async () => {
    startLoaded();
    addGroup();
    expect(text(dialog()!.querySelector('.p-dialog-title'))).toBe('新增群組');
    expect(dialog()!.querySelector('app-row-audit-badge')).toBeNull();

    type('中文標籤', ' 報表 ');
    type('英文標籤', ' Report ');
    await pickIcon('chart-bar');
    submit();

    const request = http.expectOne({ method: 'POST', url: GROUPS_URL });
    expect(request.request.body).toEqual({
      pkid: 0,
      labelZh: '報表',
      labelEn: 'Report',
      icon: 'pi pi-chart-bar',
      isActive: true,
    });
    expect(dialog()).withContext('open until the API answers').not.toBeNull();

    request.flush(group(10, '報表', 'Report'));
    expectReloaded();
    expect(dialog()).toBeNull();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
  });

  it('shows a new group at once, last, even when the reload fails', async () => {
    startLoaded();
    addGroup();
    type('中文標籤', '報表');
    type('英文標籤', 'Report');
    await pickIcon('chart-bar');
    submit();
    http.expectOne({ method: 'POST', url: GROUPS_URL }).flush(group(10, '報表', 'Report'));
    fixture.detectChanges();
    expect(tree().slice(-2)).toEqual(['封存 Archive [已停用]', '報表 Report']);

    http.expectOne({ method: 'GET', url: GROUPS_URL }).error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(tree().at(-1)).toBe('報表 Report');
  });

  it('edits a group again from the values just saved, before the reload is done', () => {
    startLoaded();
    editGroup('課程管理 Course');
    type('中文標籤', '課務');
    submit();
    http.expectOne({ method: 'PUT', url: GROUPS_URL }).flush(group(3, '課務', 'Course', { itemCount: 3 }));
    fixture.detectChanges();

    expect(tree().slice(0, 2)).toEqual(['課務 Course', '- 課程 Course /courses']);
    editGroup('課務 Course');
    expect(field('中文標籤').value).toBe('課務');
  });

  it('reloads the sidebar when the user has left the page before the save is answered', () => {
    startLoaded();
    editGroup('課程管理 Course');
    submit();
    const request = http.expectOne({ method: 'PUT', url: GROUPS_URL });

    fixture.destroy();
    TestBed.inject(NgZone).run(() => request.flush(GROUPS[0]));

    http.expectOne(SIDEBAR_URL);
  });

  it('searches the icons by name and previews each one', async () => {
    startLoaded();
    addGroup();
    await openIcons();

    const options = await searchIcons('calendar-');

    expect(options.map(text)).toEqual(['calendar-clock', 'calendar-minus', 'calendar-plus', 'calendar-times']);
    expect(options[2].querySelector('i.pi.pi-calendar-plus')).not.toBeNull();

    options[2].click();
    fixture.detectChanges();
    expect(text(field('圖示'))).toBe('calendar-plus');
    expect(field('圖示').querySelector('i.pi.pi-calendar-plus')).not.toBeNull();
  });

  it('edits a group, starting from its current values', () => {
    startLoaded();
    editGroup('封存 Archive');
    expect(text(dialog()!.querySelector('.p-dialog-title'))).toBe('編輯群組');
    expect(field('中文標籤').value).toBe('封存');
    expect(field('英文標籤').value).toBe('Archive');
    expect(text(field('圖示'))).toBe('book');
    expect(field('啟用').checked).toBeFalse();

    type('中文標籤', '典藏');
    field('啟用').click();
    submit();

    const request = http.expectOne({ method: 'PUT', url: GROUPS_URL });
    expect(request.request.body).toEqual({
      pkid: 4,
      labelZh: '典藏',
      labelEn: 'Archive',
      icon: 'pi pi-book',
      isActive: true,
    });
    request.flush(GROUPS[2]);
    expectReloaded();
    expect(dialog()).toBeNull();
  });

  it('keeps an icon that is not in the list', () => {
    start();
    answerTree([group(1, '首頁', 'Home', { icon: 'pi pi-grip' })], []);
    editGroup('首頁 Home');

    expect(text(field('圖示'))).toBe('grip');
    submit();

    expect(http.expectOne({ method: 'PUT', url: GROUPS_URL }).request.body.icon).toBe('pi pi-grip');
  });

  it('names the missing fields and sends nothing', () => {
    startLoaded();
    addGroup();
    type('中文標籤', '   ');
    submit();

    const errors = Array.from(dialog()!.querySelectorAll('.error')).map(text);
    expect(errors).toEqual(['中文標籤為必填', '英文標籤為必填', '圖示為必填']);
    http.expectNone({ method: 'POST', url: GROUPS_URL });
  });

  it('keeps the dialog and the input when saving fails, and can try again', () => {
    startLoaded();
    editGroup('封存 Archive');
    type('中文標籤', '典藏');
    submit();
    http.expectOne({ method: 'PUT', url: GROUPS_URL }).error(new ProgressEvent('error'));
    fixture.detectChanges();

    expect(text(dialog()!.querySelector('[role="alert"]'))).toBe('無法儲存群組資料');
    expect(field('中文標籤').value).toBe('典藏');
    http.expectNone(SIDEBAR_URL);

    submit();
    expect(dialog()!.querySelector('[role="alert"]')).toBeNull();
    http.expectOne({ method: 'PUT', url: GROUPS_URL }).flush(GROUPS[2]);
    expectReloaded();
  });

  for (const [status, message] of [
    [400, '輸入資料有誤'],
    [404, '找不到此群組，可能已被刪除'],
    [409, '「選單編輯」是管理選單的唯一入口，不能停用或刪除'],
  ] as const) {
    it(`explains a ${status} in the dialog`, () => {
      startLoaded();
      editGroup('課程管理 Course');
      submit();
      http.expectOne({ method: 'PUT', url: GROUPS_URL }).flush({}, { status, statusText: 'x' });
      fixture.detectChanges();

      expect(text(dialog()!.querySelector('[role="alert"]'))).toBe(message);
      if (status !== 400) {
        answerTree(); // the tree on screen was out of date
        expect(dialog()).not.toBeNull();
      }
    });
  }

  it('sends one request however often 儲存 is pressed', () => {
    startLoaded();
    editGroup('課程管理 Course');
    const form = dialog()!.querySelector('form')!;
    form.dispatchEvent(new Event('submit'));
    form.dispatchEvent(new Event('submit'));

    http.expectOne({ method: 'PUT', url: GROUPS_URL });
  });

  it('cancels without saving', () => {
    startLoaded();
    editGroup('課程管理 Course');
    type('中文標籤', '改了');
    click(dialog(), '.cancel-btn');

    expect(dialog()).toBeNull();
    http.expectNone({ method: 'PUT', url: GROUPS_URL });

    editGroup('課程管理 Course');
    expect(field('中文標籤').value).toBe('課程管理');
  });

  it('locks 啟用 for the group holding the Menu Editor, says why, and still saves the labels', () => {
    startLoaded();
    editGroup('系統管理 Admin');

    expect(field('啟用').disabled).toBeTrue();
    expect(text(dialog())).toContain('「選單編輯」是管理選單的唯一入口，不能停用或刪除');

    type('英文標籤', 'System');
    submit();
    expect(http.expectOne({ method: 'PUT', url: GROUPS_URL }).request.body).toEqual(
      jasmine.objectContaining({ pkid: 2, labelEn: 'System', isActive: true }),
    );
  });

  it('leaves 啟用 free for other groups', () => {
    startLoaded();
    editGroup('課程管理 Course');

    expect(field('啟用').disabled).toBeFalse();
    expect(text(dialog())).not.toContain('唯一入口');
  });

  it('shows the change history when editing', () => {
    startLoaded();
    click(row('課程管理 Course'), '.edit-btn');

    const request = http.expectOne((r) => r.url === `${environment.apiUrl}/rowaudit`);
    expect(request.request.params.get('tableName')).toBe('MenuGroup');
    expect(request.request.params.get('pkid')).toBe('3');
  });

  // ---------- Delete ----------

  const confirmBox = () => el().querySelector('.p-confirmdialog');
  const answerConfirm = (button: 'accept' | 'reject') => {
    (confirmBox()!.querySelector(`.p-confirmdialog-${button}-button`) as HTMLButtonElement).click();
    fixture.detectChanges();
  };

  it('asks before deleting, and does nothing when cancelled', () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');

    expect(text(confirmBox())).toContain('確定要刪除群組「封存 Archive」？');
    answerConfirm('reject');

    http.expectNone({ method: 'DELETE', url: `${GROUPS_URL}/4` });
  });

  it('shows a label with HTML in it as plain text when asking', () => {
    start();
    answerTree([group(1, '<b>粗</b>', '<img src=x>')], []);
    click(row('<b>粗</b> <img src=x>'), '.delete-btn');

    expect(text(confirmBox())).toContain('「<b>粗</b> <img src=x>」');
  });

  it('deletes after confirming, then reloads the tree and the sidebar', () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');
    answerConfirm('accept');
    http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/4` }).flush(null, { status: 204, statusText: 'No Content' });

    expectReloaded();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
  });

  it('reloads the sidebar when the user has left the page before the delete is answered', () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');
    answerConfirm('accept');
    const request = http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/4` });

    fixture.destroy();
    TestBed.inject(NgZone).run(() => request.flush(null, { status: 204, statusText: 'No Content' }));

    http.expectOne(SIDEBAR_URL);
  });

  for (const [status, detail] of [
    [409, '此群組底下還有項目，請先移走或刪除'],
    [404, '找不到此群組，可能已被刪除'],
  ] as const) {
    it(`explains a ${status} on delete and fetches the tree again`, () => {
      startLoaded();
      click(row('課程管理 Course'), '.delete-btn');
      answerConfirm('accept');
      http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/3` }).flush({}, { status, statusText: 'x' });
      fixture.detectChanges();

      expect(messages.add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ severity: 'error', detail }));
      http.expectNone(SIDEBAR_URL);
      answerTree();
    });
  }
});
