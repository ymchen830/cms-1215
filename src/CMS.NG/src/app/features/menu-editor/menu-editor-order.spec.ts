import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { NgZone } from '@angular/core';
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

const group = (pkid: number, labelZh: string, overrides: Partial<MenuGroup> = {}): MenuGroup => ({
  pkid,
  labelZh,
  labelEn: `G${pkid}`,
  icon: 'pi pi-book',
  sortOrder: 1,
  isActive: true,
  itemCount: 0,
  isProtected: false,
  ...overrides,
});
const item = (pkid: number, menuGroupPkid: number, labelZh: string, overrides: Partial<MenuItem> = {}): MenuItem => ({
  pkid,
  menuGroupPkid,
  labelZh,
  labelEn: `I${pkid}`,
  route: `/page-${pkid}`,
  icon: 'pi pi-star',
  sortOrder: 1,
  isActive: true,
  authorizedRoleCount: 1,
  isProtected: false,
  ...overrides,
});

// As the API returns them, in display order. The middle group holds the Menu Editor; the last one is inactive.
const GROUPS = [group(3, '課程'), group(2, '系統', { isProtected: true }), group(4, '封存', { isActive: false })];
const ITEMS = [
  item(7, 3, '課程清單'),
  item(9, 2, '選單編輯', { isProtected: true }),
  item(5, 3, '廠商'),
  item(8, 3, '講座', { isActive: false }),
  item(1, 2, '角色'),
];
const START = ['課程', '- 課程清單', '- 廠商', '- 講座', '系統', '- 選單編輯', '- 角色', '封存'];

describe('MenuEditor order', () => {
  let fixture: ComponentFixture<MenuEditor>;
  let http: HttpTestingController;
  let messages: jasmine.SpyObj<MessageService>;

  const el = () => fixture.nativeElement as HTMLElement;
  const tree = () =>
    Array.from(el().querySelectorAll('.menu-row')).map((row) => {
      const zh = row.querySelector('.menu-label')!.textContent!.trim().split(' ')[0];
      return row.classList.contains('item-row') ? `- ${zh}` : zh;
    });
  const button = (name: string) => {
    const found = el().querySelector<HTMLButtonElement>(`button[aria-label="${name}"]`);
    expect(found).withContext(name).not.toBeNull();
    return found!;
  };
  const press = (name: string) => {
    button(name).focus(); // as the keyboard and the mouse do
    button(name).click();
    fixture.detectChanges();
  };
  const orderRequest = (url: string): TestRequest => http.expectOne({ method: 'PUT', url: `${url}/order` });
  const succeed = (request: TestRequest) => {
    request.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
  };
  const fail = (request: TestRequest, status: number) => {
    if (status === 0) {
      request.error(new ProgressEvent('error'));
    } else {
      request.flush({}, { status, statusText: 'x' });
    }
    fixture.detectChanges();
  };
  const answerTree = (groups = GROUPS, items = ITEMS) => {
    http.expectOne({ method: 'GET', url: GROUPS_URL }).flush(groups);
    http.expectOne({ method: 'GET', url: ITEMS_URL }).flush(items);
    fixture.detectChanges();
  };
  const expectNoReload = () => {
    http.expectNone({ method: 'GET', url: GROUPS_URL });
    http.expectNone({ method: 'GET', url: ITEMS_URL });
  };

  beforeEach(async () => {
    sessionStorage.clear();
    storeTestProfile(['Admin']);
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
    await TestBed.configureTestingModule({
      imports: [MenuEditor],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MenuEditor);
    fixture.autoDetectChanges(); // renders as in the app, right after each event: the focus depends on it
    answerTree();
    http.expectOne(SIDEBAR_URL).flush([]);
  });

  afterEach(() => {
    fixture.destroy();
    sessionStorage.clear();
  });

  it('moves a group with its items and saves at once, then reloads the sidebar', () => {
    press('下移群組 課程 G3');

    expect(tree()).toEqual(['系統', '- 選單編輯', '- 角色', '課程', '- 課程清單', '- 廠商', '- 講座', '封存']);
    http.expectNone(SIDEBAR_URL);
    const request = orderRequest(GROUPS_URL);
    expect(request.request.body).toEqual({ pkids: [2, 3, 4] });

    succeed(request);
    http.expectOne(SIDEBAR_URL);
    expect(tree()[0]).toBe('系統');
    expectNoReload();
  });

  it('moves an item within its group and saves that group only', () => {
    press('上移項目 講座 I8');

    expect(tree()).toEqual(['課程', '- 課程清單', '- 講座', '- 廠商', '系統', '- 選單編輯', '- 角色', '封存']);
    const request = orderRequest(ITEMS_URL);
    expect(request.request.body).toEqual({ menuGroupPkid: 3, pkids: [7, 8, 5] });

    succeed(request);
    http.expectOne(SIDEBAR_URL);
    expect(tree().slice(0, 4)).toEqual(['課程', '- 課程清單', '- 講座', '- 廠商']);
  });

  it('moves the Menu Editor and its group like any other', () => {
    press('下移項目 選單編輯 I9');
    succeed(orderRequest(ITEMS_URL));
    press('上移群組 系統 G2');
    succeed(orderRequest(GROUPS_URL));

    expect(tree().slice(0, 3)).toEqual(['系統', '- 角色', '- 選單編輯']);
  });

  it('cannot move the first row up or the last one down', () => {
    const stuck = Array.from(el().querySelectorAll('button[aria-disabled="true"]')).map((b) => b.getAttribute('aria-label'));
    expect(stuck).toEqual([
      '上移群組 課程 G3',
      '上移項目 課程清單 I7',
      '下移項目 講座 I8',
      '上移項目 選單編輯 I9',
      '下移項目 角色 I1',
      '下移群組 封存 G4',
    ]);

    stuck.forEach((name) => press(name!));

    expect(tree()).toEqual(START);
    http.expectNone((r) => r.method === 'PUT');
  });

  it('keeps the focus on the pressed button, also when the row reaches the end', () => {
    press('上移項目 廠商 I5');
    expect(document.activeElement).toBe(button('上移項目 廠商 I5'));
    expect(button('上移項目 廠商 I5').getAttribute('aria-disabled')).toBe('true');

    press('下移群組 課程 G3');
    expect(document.activeElement).toBe(button('下移群組 課程 G3'));
    press('下移群組 課程 G3');
    expect(document.activeElement).toBe(button('下移群組 課程 G3'));
  });

  // ---------- Quick presses ----------

  it('saves quick presses one after the other, skipping the orders in between', () => {
    press('下移項目 課程清單 I7');
    press('下移項目 課程清單 I7');
    press('上移項目 講座 I8');
    expect(tree().slice(0, 4)).toEqual(['課程', '- 講座', '- 廠商', '- 課程清單']);

    const first = orderRequest(ITEMS_URL);
    expect(first.request.body.pkids).toEqual([5, 7, 8]);
    succeed(first);
    expect(tree().slice(0, 4)).withContext('not back to the first press').toEqual(['課程', '- 講座', '- 廠商', '- 課程清單']);

    const last = orderRequest(ITEMS_URL);
    expect(last.request.body.pkids).toEqual([8, 5, 7]);
    succeed(last);
    http.expectNone({ method: 'PUT', url: `${ITEMS_URL}/order` });
    expect(tree().slice(0, 4)).toEqual(['課程', '- 講座', '- 廠商', '- 課程清單']);
  });

  it('saves every order when different groups are changed quickly', () => {
    press('上移項目 廠商 I5');
    press('上移項目 角色 I1');
    press('上移群組 系統 G2');

    succeed(orderRequest(ITEMS_URL));
    const second = orderRequest(ITEMS_URL);
    expect(second.request.body).toEqual({ menuGroupPkid: 2, pkids: [1, 9] });
    succeed(second);
    const third = orderRequest(GROUPS_URL);
    expect(third.request.body).toEqual({ pkids: [2, 3, 4] });
    succeed(third);

    expect(tree()).toEqual(['系統', '- 角色', '- 選單編輯', '課程', '- 廠商', '- 課程清單', '- 講座', '封存']);
  });

  it('still saves the last press and reloads the sidebar when the user has left the page', () => {
    press('下移項目 課程清單 I7');
    press('下移項目 課程清單 I7');
    const first = orderRequest(ITEMS_URL);

    fixture.destroy();
    const answer = (request: TestRequest) =>
      TestBed.inject(NgZone).run(() => request.flush(null, { status: 204, statusText: 'No Content' }));
    answer(first);
    answer(orderRequest(ITEMS_URL));

    expect(http.match(SIDEBAR_URL).filter((r) => !r.cancelled).length).toBe(1);
  });

  // ---------- Not saved ----------

  it('goes back to the saved order when saving fails, dropping the presses after it', () => {
    press('下移項目 課程清單 I7');
    succeed(orderRequest(ITEMS_URL));
    http.expectOne(SIDEBAR_URL).flush([]);
    press('下移項目 課程清單 I7');
    press('上移項目 講座 I8');

    fail(orderRequest(ITEMS_URL), 403);

    expect(tree().slice(0, 4)).toEqual(['課程', '- 廠商', '- 課程清單', '- 講座']);
    expect(document.activeElement).toBe(button('上移項目 講座 I8'));
    expect(messages.add).toHaveBeenCalledOnceWith(
      jasmine.objectContaining({ severity: 'error', detail: '無法儲存新的順序' }),
    );
    http.expectNone({ method: 'PUT', url: `${ITEMS_URL}/order` });
    http.expectNone(SIDEBAR_URL);

    press('上移項目 講座 I8');
    expect(orderRequest(ITEMS_URL).request.body.pkids).toEqual([5, 8, 7]);
  });

  it('fetches the tree when it is not known whether the order was saved', () => {
    press('下移群組 課程 G3');
    fail(orderRequest(GROUPS_URL), 0);

    expect(tree()).toEqual(START);
    answerTree([GROUPS[1], GROUPS[0], GROUPS[2]]); // it was
    expect(tree()[0]).toBe('系統');
  });

  it('leaves the message to the interceptor on a 5xx', () => {
    press('下移群組 課程 G3');
    fail(orderRequest(GROUPS_URL), 500);

    expect(tree()).toEqual(START);
    expect(messages.add).not.toHaveBeenCalled();
    answerTree();
  });

  it('asks to 重新整理 when the menu has changed meanwhile, and then shows the current one', () => {
    press('下移群組 課程 G3');
    fail(orderRequest(GROUPS_URL), 400);

    expect(tree()).toEqual(START);
    const alert = el().querySelector('[role="alert"]')!;
    expect(alert.textContent).toContain('選單已有變動，順序沒有儲存。請重新整理後再調整');
    expect(messages.add) // the alert is at the top of the page, which may be out of sight
      .toHaveBeenCalledOnceWith(jasmine.objectContaining({ severity: 'warn', detail: '選單已有變動，請重新整理' }));
    expectNoReload();

    const refresh = alert.querySelector('button')!;
    expect(refresh.textContent).toContain('重新整理');
    refresh.click();
    answerTree([group(6, '報表'), ...GROUPS]);

    expect(el().querySelector('[role="alert"]')).toBeNull();
    expect(tree()).toEqual(['報表', ...START]);
    press('上移群組 課程 G3');
    expect(orderRequest(GROUPS_URL).request.body).toEqual({ pkids: [3, 6, 2, 4] });
  });

  // ---------- Together with loading the tree ----------

  it('does not let a tree fetched before the save bring back the old order', () => {
    press('下移群組 課程 G3');
    fail(orderRequest(GROUPS_URL), 0); // starts fetching the tree
    press('下移群組 課程 G3');
    const [oldGroups] = http.match({ method: 'GET', url: GROUPS_URL });
    const [oldItems] = http.match({ method: 'GET', url: ITEMS_URL });

    succeed(orderRequest(GROUPS_URL));

    expect(oldGroups.cancelled && oldItems.cancelled).toBeTrue();
    expect(tree()[0]).toBe('系統');
    answerTree([GROUPS[1], GROUPS[0], GROUPS[2]]);
    expect(tree()[0]).toBe('系統');
  });

  it('keeps showing an order that is being saved when the tree arrives', () => {
    press('下移群組 課程 G3');
    fail(orderRequest(GROUPS_URL), 0);
    press('下移項目 課程清單 I7');

    answerTree();

    expect(tree().slice(0, 3)).toEqual(['課程', '- 廠商', '- 課程清單']);
    expect(document.activeElement).toBe(button('下移項目 課程清單 I7'));
  });
});
