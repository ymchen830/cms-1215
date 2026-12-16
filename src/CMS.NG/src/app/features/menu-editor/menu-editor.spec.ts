import { HttpTestingController } from '@angular/common/http/testing';
import { Component, NgZone } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { MessageService } from 'primeng/api';
import { adminGuard } from '../../core/auth/admin.guard';
import { MenuEditor } from './menu-editor';
import {
  GROUPS_URL,
  ITEMS_URL,
  SIDEBAR_URL,
  answerMenu,
  setUpMenuEditor,
  testGroup as group,
  testItem as item,
} from './menu-editor.testing';

@Component({ template: '' })
class PageStub {}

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
    answerMenu(http, groups, items);
    fixture.detectChanges();
  };
  const start = () => {
    fixture = TestBed.createComponent(MenuEditor);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
    http = await setUpMenuEditor(messages, [
      { path: 'courses', component: PageStub },
      { path: 'partners', component: PageStub },
      { path: 'menu-editor', component: PageStub },
      // Not in the menu yet:
      { path: 'reports', component: PageStub },
      { path: 'app-users', canActivate: [adminGuard], component: PageStub },
    ]);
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
  const dialog = () => document.body.querySelector('.p-dialog:not(.p-confirmdialog)');
  /** Lets a dialog or dropdown finish opening or closing. PrimeNG logs an error when a dialog does both in one tick. */
  const settle = async () => {
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
  };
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
  /**
   * Call before opening a dropdown. Opening focuses the field, which scrolls a dialog that is higher than the window,
   * and PrimeNG closes the dropdown on that scroll event. So scroll there first, and let the event pass.
   */
  const scrollTo = async (label: string) => {
    field(label).focus();
    field(label).scrollIntoView({ block: 'nearest' });
    await new Promise((resolve) => requestAnimationFrame(resolve));
  };
  const openIcons = async () => {
    await scrollTo('圖示');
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

  const confirmBox = () => document.body.querySelector('.p-confirmdialog');
  const answerConfirm = (button: 'accept' | 'reject') => {
    (confirmBox()!.querySelector(`.p-confirmdialog-${button}-button`) as HTMLButtonElement).click();
    fixture.detectChanges();
  };

  it('asks before deleting, and does nothing when cancelled', async () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');
    await settle();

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

  it('deletes after confirming, then reloads the tree and the sidebar', async () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');
    await settle();
    answerConfirm('accept');
    http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/4` }).flush(null, { status: 204, statusText: 'No Content' });

    expectReloaded();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
  });

  it('takes a deleted group off the screen at once, also when the reload fails', async () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');
    await settle();
    answerConfirm('accept');
    http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/4` }).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(tree().at(-1)).toBe('- 選單編輯 Menu Editor /menu-editor [尚未授權]');

    http.expectOne({ method: 'GET', url: GROUPS_URL }).error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(tree().at(-1)).toBe('- 選單編輯 Menu Editor /menu-editor [尚未授權]');
  });

  it('leaves a deleted group out of the orders saved after it, before the reload is done', async () => {
    const orderRequest = () => http.expectOne({ method: 'PUT', url: `${GROUPS_URL}/order` });
    const press = (label: string, direction: string) => {
      (row(label).querySelector(`button[aria-label^="${direction}"]`) as HTMLButtonElement).click();
      fixture.detectChanges();
    };
    startLoaded();
    press('課程管理 Course', '下移');
    press('課程管理 Course', '下移'); // waits for the first one
    const first = orderRequest();
    expect(first.request.body).toEqual({ pkids: [2, 3, 4] });

    click(row('封存 Archive'), '.delete-btn');
    await settle();
    answerConfirm('accept');
    http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/4` }).flush(null, { status: 204, statusText: 'No Content' });
    first.flush(null, { status: 204, statusText: 'No Content' });
    const waiting = orderRequest();
    expect(waiting.request.body).toEqual({ pkids: [2, 3] });
    waiting.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    press('課程管理 Course', '上移');
    expect(orderRequest().request.body).toEqual({ pkids: [3, 2] });
  });

  it('reloads the sidebar when the user has left the page before the delete is answered', async () => {
    startLoaded();
    click(row('封存 Archive'), '.delete-btn');
    await settle();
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
    it(`explains a ${status} on delete and fetches the tree again`, async () => {
      startLoaded();
      click(row('課程管理 Course'), '.delete-btn');
      await settle();
      answerConfirm('accept');
      http.expectOne({ method: 'DELETE', url: `${GROUPS_URL}/3` }).flush({}, { status, statusText: 'x' });
      fixture.detectChanges();

      expect(messages.add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ severity: 'error', detail }));
      http.expectNone(SIDEBAR_URL);
      answerTree();
    });
  }

  // ---------- Item dialog ----------

  const PROTECTED = '「選單編輯」是管理選單的唯一入口，不能停用或刪除';

  const addItem = async (groupLabel: string) => {
    click(row(groupLabel), '.add-item-btn');
    await settle();
  };
  const editItem = async (label: string) => {
    click(row(label), '.edit-btn');
    await settle();
    http.match((r) => r.url.endsWith('/rowaudit')).forEach((r) => r.flush([]));
    fixture.detectChanges();
  };
  /** Opens or closes a dropdown of the dialog. */
  const toggle = async (label: string) => {
    await scrollTo(label);
    field(label).click();
    fixture.detectChanges();
    await fixture.whenStable();
    await settle();
  };
  const optionsOf = async (label: string) => {
    await toggle(label);
    return Array.from(document.body.querySelectorAll<HTMLElement>('.p-select-option'));
  };
  const pick = async (label: string, option: string) => {
    (await optionsOf(label)).find((o) => text(o) === option)!.click();
    fixture.detectChanges();
    await settle();
  };
  const alertText = () => text(dialog()!.querySelector('[role="alert"]'));
  const errors = () => Array.from(dialog()!.querySelectorAll('.error')).map(text);

  it('adds an item to the group it was started from, and shows it there at once, last', async () => {
    startLoaded();
    await addItem('課程管理 Course');
    expect(text(dialog()!.querySelector('.p-dialog-title'))).toBe('新增項目');
    expect(dialog()!.querySelector('app-row-audit-badge')).toBeNull();
    expect(Array.from(dialog()!.querySelectorAll('label')).map((l) => text(l).replace(' *', ''))).toEqual([
      '所屬群組',
      '中文標籤',
      '英文標籤',
      '頁面路由',
      '圖示',
      '啟用',
    ]);
    expect(text(field('所屬群組'))).toBe('課程管理 Course');

    type('中文標籤', ' 報表 ');
    type('英文標籤', ' Report ');
    await pick('頁面路由', '/reports');
    await pickIcon('chart-bar');
    await settle();
    submit();

    const request = http.expectOne({ method: 'POST', url: ITEMS_URL });
    expect(request.request.body).toEqual({
      pkid: 0,
      menuGroupPkid: 3,
      labelZh: '報表',
      labelEn: 'Report',
      route: '/reports',
      icon: 'pi pi-chart-bar',
      isActive: true,
    });
    expect(dialog()).withContext('open until the API answers').not.toBeNull();

    request.flush(item(10, 3, '報表', 'Report', '/reports', { authorizedRoleCount: 0 }));
    fixture.detectChanges();
    expect(dialog()).toBeNull();
    expect(tree().slice(3, 5)).toEqual([
      '- 講座 Seminar /seminars [已停用] [尚未授權] [頁面不存在]',
      '- 報表 Report /reports [尚未授權]',
    ]);
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    expectReloaded();
  });

  it('offers only pages that no item uses yet, and marks the ones for Admin', async () => {
    startLoaded();
    await addItem('封存 Archive');

    expect((await optionsOf('頁面路由')).map(text)).toEqual(['/reports', '/app-users 此頁僅限 Admin 使用']);
  });

  it('does not offer a page that is used in another case, as the API would refuse it', async () => {
    start();
    answerTree(GROUPS, [...ITEMS, item(11, 3, '報表', 'Report', '/Reports')]);
    await addItem('封存 Archive');

    expect((await optionsOf('頁面路由')).map(text)).toEqual(['/app-users 此頁僅限 Admin 使用']);
  });

  it('edits an item, starting from its current values', async () => {
    startLoaded();
    await editItem('合作廠商 Partner');
    expect(text(dialog()!.querySelector('.p-dialog-title'))).toBe('編輯項目');
    expect(field('中文標籤').value).toBe('合作廠商');
    expect(field('英文標籤').value).toBe('Partner');
    expect(text(field('頁面路由'))).toBe('/partners');
    expect(text(field('圖示'))).toBe('star');
    expect(field('啟用').checked).toBeFalse();

    type('中文標籤', '廠商');
    field('啟用').click();
    submit();

    const request = http.expectOne({ method: 'PUT', url: ITEMS_URL });
    expect(request.request.body).toEqual({
      pkid: 5,
      menuGroupPkid: 3,
      labelZh: '廠商',
      labelEn: 'Partner',
      route: '/partners',
      icon: 'pi pi-star',
      isActive: true,
    });
    request.flush(item(5, 3, '廠商', 'Partner', '/partners'));
    fixture.detectChanges();
    expect(tree()[2]).withContext('same place').toBe('- 廠商 Partner /partners');
    expectReloaded();
  });

  it('keeps showing a route whose page no longer exists, marked 頁面不存在', async () => {
    startLoaded();
    await editItem('講座 Seminar');
    expect(text(field('頁面路由'))).toBe('/seminars 頁面不存在');

    expect((await optionsOf('頁面路由')).map(text)).toEqual([
      '/seminars 頁面不存在',
      '/reports',
      '/app-users 此頁僅限 Admin 使用',
    ]);
    await toggle('頁面路由');
    submit();

    expect(http.expectOne({ method: 'PUT', url: ITEMS_URL }).request.body.route).toBe('/seminars');
  });

  it('moves an item to another group, last, before the reload is done', async () => {
    startLoaded();
    await editItem('課程 Course');
    await pick('所屬群組', '系統管理 Admin');
    submit();

    const request = http.expectOne({ method: 'PUT', url: ITEMS_URL });
    expect(request.request.body.menuGroupPkid).toBe(2);
    request.flush(item(7, 2, '課程', 'Course', '/courses', { sortOrder: 10 }));
    fixture.detectChanges();

    expect(tree()).toEqual([
      '課程管理 Course',
      '- 合作廠商 Partner /partners [已停用]',
      '- 講座 Seminar /seminars [已停用] [尚未授權] [頁面不存在]',
      '系統管理 Admin',
      '- 選單編輯 Menu Editor /menu-editor [尚未授權]',
      '- 課程 Course /courses',
      '封存 Archive [已停用]',
    ]);
  });

  it('offers every group to an ordinary item, and says which are inactive', async () => {
    startLoaded();
    await editItem('課程 Course');

    const options = await optionsOf('所屬群組');
    expect(options.map(text)).toEqual(['課程管理 Course', '系統管理 Admin', '封存 Archive（已停用）']);
    expect(options.some((o) => o.classList.contains('p-disabled'))).toBeFalse();
  });

  it('names the missing item fields and sends nothing', async () => {
    startLoaded();
    await addItem('課程管理 Course');
    type('中文標籤', '   ');
    submit();

    expect(errors()).toEqual(['中文標籤為必填', '英文標籤為必填', '頁面路由為必填', '圖示為必填']);
    http.expectNone({ method: 'POST', url: ITEMS_URL });
  });

  it('explains a route that was taken meanwhile, and no longer offers it', async () => {
    startLoaded();
    await editItem('合作廠商 Partner');
    await pick('頁面路由', '/reports');
    submit();
    http
      .expectOne({ method: 'PUT', url: ITEMS_URL })
      .flush({ message: '此頁面已在選單中' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    answerTree(GROUPS, [...ITEMS, item(11, 3, '報表', 'Report', '/reports')]);
    await settle();

    expect(alertText()).toBe('此頁面已在選單中');
    expect(text(field('頁面路由'))).not.toContain('/reports');
    submit();
    expect(errors()).toEqual(['頁面路由為必填']);
    http.expectNone({ method: 'PUT', url: ITEMS_URL });
    http.expectNone(SIDEBAR_URL);
    expect((await optionsOf('頁面路由')).map(text)).toEqual(['/partners', '/app-users 此頁僅限 Admin 使用']);
  });

  it('asks for another group when the chosen one was deleted meanwhile', async () => {
    startLoaded();
    await editItem('課程 Course');
    await pick('所屬群組', '封存 Archive（已停用）');
    submit();
    http.expectOne({ method: 'PUT', url: ITEMS_URL }).flush({}, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    answerTree(GROUPS.slice(0, 2));
    await settle();

    expect(alertText()).toBe('輸入資料有誤');
    submit();
    expect(errors()).toEqual(['所屬群組為必填']);
  });

  for (const [status, body, message] of [
    [400, {}, '輸入資料有誤'],
    [404, {}, '找不到此項目，可能已被刪除'],
    [409, { message: PROTECTED }, PROTECTED],
  ] as const) {
    it(`explains a ${status} in the item dialog and fetches the tree again`, async () => {
      startLoaded();
      await editItem('課程 Course');
      type('中文標籤', '改了');
      submit();
      http.expectOne({ method: 'PUT', url: ITEMS_URL }).flush(body, { status, statusText: 'x' });
      fixture.detectChanges();

      expect(alertText()).toBe(message);
      answerTree();
      expect(field('中文標籤').value).toBe('改了');
    });
  }

  it('can try again when saving an item fails', async () => {
    startLoaded();
    await editItem('課程 Course');
    submit();
    http.expectOne({ method: 'PUT', url: ITEMS_URL }).error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(alertText()).toBe('無法儲存項目資料');

    submit();
    http.expectOne({ method: 'PUT', url: ITEMS_URL }).flush(ITEMS[0]);
    expectReloaded();
  });

  it('cancels the item dialog without saving', async () => {
    startLoaded();
    await editItem('課程 Course');
    type('中文標籤', '改了');
    click(dialog(), '.cancel-btn');

    expect(dialog()).toBeNull();
    http.expectNone({ method: 'PUT', url: ITEMS_URL });
  });

  it('reloads the sidebar when the user has left the page before the item is saved', async () => {
    startLoaded();
    await editItem('課程 Course');
    submit();
    const request = http.expectOne({ method: 'PUT', url: ITEMS_URL });

    fixture.destroy();
    TestBed.inject(NgZone).run(() => request.flush(ITEMS[0]));

    http.expectOne(SIDEBAR_URL);
  });

  it('locks what would make the Menu Editor unreachable, says why, and still saves the rest', async () => {
    startLoaded();
    await editItem('選單編輯 Menu Editor');

    expect(field('啟用').disabled).toBeTrue();
    expect(field('頁面路由').getAttribute('aria-disabled')).toBe('true');
    expect(text(dialog())).toContain(PROTECTED);
    const options = await optionsOf('所屬群組');
    expect(options.map((o) => [text(o), o.classList.contains('p-disabled')])).toEqual([
      ['課程管理 Course', false],
      ['系統管理 Admin', false],
      ['封存 Archive（已停用）', true],
    ]);
    options[0].click();
    await settle();

    type('英文標籤', 'Menus');
    submit();
    expect(http.expectOne({ method: 'PUT', url: ITEMS_URL }).request.body).toEqual({
      pkid: 9,
      menuGroupPkid: 3,
      labelZh: '選單編輯',
      labelEn: 'Menus',
      route: '/menu-editor',
      icon: 'pi pi-star',
      isActive: true,
    });
  });

  it('leaves everything free for other items', async () => {
    startLoaded();
    await editItem('課程 Course');

    expect(field('啟用').disabled).toBeFalse();
    expect(field('頁面路由').getAttribute('aria-disabled')).not.toBe('true');
    expect(text(dialog())).not.toContain('唯一入口');
  });

  it('shows the change history of an item when editing', async () => {
    startLoaded();
    click(row('課程 Course'), '.edit-btn');
    await settle();

    const request = http.expectOne((r) => r.url === `${environment.apiUrl}/rowaudit`);
    expect(request.request.params.get('tableName')).toBe('MenuItem');
    expect(request.request.params.get('pkid')).toBe('7');
  });

  // ---------- Delete an item ----------

  /** Asks to delete, and answers once the question is fully open. */
  const deleteItem = async (label: string, button: 'accept' | 'reject') => {
    click(row(label), '.delete-btn');
    await settle();
    const box = document.body.querySelector('.p-confirmdialog')!;
    const question = text(box);
    (box.querySelector(`.p-confirmdialog-${button}-button`) as HTMLButtonElement).click();
    await settle();
    return question;
  };

  it('warns that the authorizations go too before deleting an item, and does nothing when cancelled', async () => {
    startLoaded();

    expect(await deleteItem('課程 Course', 'reject')).toContain('確定要刪除項目「課程 Course」？相關的角色授權會一併刪除。');

    http.expectNone({ method: 'DELETE', url: `${ITEMS_URL}/7` });
  });

  it('deletes an item after confirming, at once on screen, then reloads the tree and the sidebar', async () => {
    startLoaded();
    await deleteItem('課程 Course', 'accept');
    http.expectOne({ method: 'DELETE', url: `${ITEMS_URL}/7` }).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    expect(tree().slice(0, 2)).toEqual(['課程管理 Course', '- 合作廠商 Partner /partners [已停用]']);
    expectReloaded();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
  });

  for (const [status, body, detail] of [
    [409, { message: PROTECTED }, PROTECTED],
    [404, {}, '找不到此項目，可能已被刪除'],
  ] as const) {
    it(`explains a ${status} on deleting an item and fetches the tree again`, async () => {
      startLoaded();
      await deleteItem('課程 Course', 'accept');
      http.expectOne({ method: 'DELETE', url: `${ITEMS_URL}/7` }).flush(body, { status, statusText: 'x' });
      fixture.detectChanges();

      expect(messages.add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ severity: 'error', detail }));
      http.expectNone(SIDEBAR_URL);
      answerTree();
    });
  }

  it('does not let the Menu Editor be deleted, and says why', () => {
    startLoaded();
    const button = row('選單編輯 Menu Editor').querySelector('.delete-btn')!;

    expect(button.querySelector('button')!.disabled).toBeTrue();
    expect(button.getAttribute('title')).toBe(PROTECTED);
    expect(row('課程 Course').querySelector<HTMLButtonElement>('.delete-btn button')!.disabled).toBeFalse();
  });

  // ---------- Item changes while orders are being saved ----------

  describe('while one order of a group is being saved and the next one waits', () => {
    const orderRequest = () => http.expectOne({ method: 'PUT', url: `${ITEMS_URL}/order` });
    const labels = () => tree().map((line) => line.split(' ').slice(0, line.startsWith('-') ? 2 : 1).join(' '));
    let first: ReturnType<typeof orderRequest>;

    beforeEach(() => {
      startLoaded();
      for (let press = 0; press < 2; press++) {
        (row('課程 Course').querySelector('button[aria-label^="下移"]') as HTMLButtonElement).click();
        fixture.detectChanges();
      }
      first = orderRequest();
      expect(first.request.body.pkids).toEqual([5, 7, 8]);
      expect(labels().slice(0, 4)).toEqual(['課程管理', '- 合作廠商', '- 講座', '- 課程']);
    });

    const finishFirst = () => {
      first.flush(null, { status: 204, statusText: 'No Content' });
      fixture.detectChanges();
    };

    it('leaves a deleted item out of the next order', async () => {
      await deleteItem('合作廠商 Partner', 'accept');
      http.expectOne({ method: 'DELETE', url: `${ITEMS_URL}/5` }).flush(null, { status: 204, statusText: 'No Content' });
      finishFirst();

      expect(orderRequest().request.body).toEqual({ menuGroupPkid: 3, pkids: [8, 7] });
      expect(labels().slice(0, 4)).toEqual(['課程管理', '- 講座', '- 課程', '系統管理']);
    });

    it('puts a new item last in the next order', async () => {
      await addItem('課程管理 Course');
      type('中文標籤', '報表');
      type('英文標籤', 'Report');
      await pick('頁面路由', '/reports');
      await pickIcon('chart-bar');
      await settle();
      submit();
      http.expectOne({ method: 'POST', url: ITEMS_URL }).flush(item(10, 3, '報表', 'Report', '/reports'));
      finishFirst();

      expect(orderRequest().request.body).toEqual({ menuGroupPkid: 3, pkids: [5, 8, 7, 10] });
      expect(labels().slice(0, 5)).toEqual(['課程管理', '- 合作廠商', '- 講座', '- 課程', '- 報表']);
    });

    it('leaves a moved item out of the next order, and last in its new group', async () => {
      await editItem('課程 Course');
      await pick('所屬群組', '系統管理 Admin');
      submit();
      http.expectOne({ method: 'PUT', url: ITEMS_URL }).flush(item(7, 2, '課程', 'Course', '/courses'));
      fixture.detectChanges();
      const moved = ['課程管理', '- 合作廠商', '- 講座', '系統管理', '- 選單編輯', '- 課程', '封存'];
      expect(labels()).toEqual(moved);
      finishFirst();

      const next = orderRequest();
      expect(next.request.body).toEqual({ menuGroupPkid: 3, pkids: [5, 8] });
      next.flush(null, { status: 204, statusText: 'No Content' });
      fixture.detectChanges();
      expect(labels()).toEqual(moved);
    });
  });
});
