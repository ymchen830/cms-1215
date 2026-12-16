import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { environment } from '@env/environment';
import { MessageService } from 'primeng/api';
import { App } from './app';
import { AuthService, LOGIN_URL } from './core/auth/auth.service';
import { makeTestToken, storeTestProfile } from './core/auth/auth.testing';
import { MyMenuGroup } from './core/menu/menu.model';
import { MenuService } from './core/menu/menu.service';

const MENU_URL = `${environment.apiUrl}/menus/mine`;

@Component({ template: '' })
class PageStub {}

/** The menu as GET /api/menus/mine returns it: already filtered by role and in display order. */
const MENU: MyMenuGroup[] = [
  {
    pkid: 3,
    labelEn: 'Course',
    labelZh: '課程管理',
    icon: 'pi pi-book',
    items: [
      { pkid: 7, labelEn: 'Course', labelZh: '課程', icon: 'pi pi-graduation-cap', route: '/courses' },
      { pkid: 5, labelEn: 'Partner', labelZh: '合作廠商', icon: 'pi pi-building', route: '/partners' },
    ],
  },
  {
    pkid: 2,
    labelEn: 'Admin',
    labelZh: '系統管理',
    icon: 'pi pi-shield',
    items: [{ pkid: 2, labelEn: 'AppRole', labelZh: '角色', icon: 'pi pi-id-card', route: '/app-roles' }],
  },
];

describe('App', () => {
  let fixture: ComponentFixture<App>;
  let http: HttpTestingController;

  const el = () => fixture.nativeElement as HTMLElement;
  const text = (e: Element) => e.textContent?.trim().replace(/\s+/g, ' ') ?? '';
  /** The sidebar, one line per group: "課程管理 Course: 課程 Course → /courses, ...". */
  const sidebar = () =>
    Array.from(el().querySelectorAll('.nav-group')).map((group) => {
      const items = Array.from(group.querySelectorAll('a.nav-item'));
      const links = items.map((a) => `${text(a)} → ${a.getAttribute('href')}`);
      return `${text(group.querySelector('.nav-group-header')!)}: ${links.join(', ')}`;
    });
  const groupHeader = (label: string) =>
    Array.from(el().querySelectorAll<HTMLButtonElement>('.nav-group-header')).find((h) => text(h) === label)!;

  /** Renders the app and returns its menu request, still unanswered. */
  const startApp = (): TestRequest => {
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    return http.expectOne(MENU_URL);
  };
  const answer = (request: TestRequest, menu: MyMenuGroup[]) => {
    request.flush(menu);
    fixture.detectChanges();
  };
  const fail = (request: TestRequest) => {
    request.flush({ message: 'x' }, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
  };

  afterEach(() => sessionStorage.clear());

  beforeEach(async () => {
    sessionStorage.clear();
    storeTestProfile(['User']);
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([
          { path: 'courses', component: PageStub },
          { path: 'partners', component: PageStub },
          { path: 'app-roles', component: PageStub },
        ]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  // ---------- Sidebar menu ----------

  it('shows the groups and items from the API, in its order, labelled 中文 English', () => {
    answer(startApp(), MENU);

    expect(sidebar()).toEqual([
      '課程管理 Course: 課程 Course → /courses, 合作廠商 Partner → /partners',
      '系統管理 Admin: 角色 AppRole → /app-roles',
    ]);
    expect(groupHeader('課程管理 Course').querySelector('i.pi.pi-book')).not.toBeNull();
    expect(el().querySelector('a[href="/courses"] i.pi.pi-graduation-cap')).not.toBeNull();
  });

  it('hides items whose page does not exist, and groups left without items', () => {
    const gone = { pkid: 9, labelEn: 'Gone', labelZh: '已移除', icon: 'pi pi-times', route: '/gone' };
    answer(startApp(), [
      { ...MENU[0], items: [gone, MENU[0].items[0]] },
      { ...MENU[1], items: [gone] },
    ]);

    expect(sidebar()).toEqual(['課程管理 Course: 課程 Course → /courses']);
  });

  it('shows 載入中 until the API answers, and an empty menu when the user may see nothing', () => {
    const request = startApp();
    expect(sidebar()).toEqual([]);
    expect(el().querySelector('.nav')?.textContent).toContain('載入中');

    answer(request, []);

    expect(sidebar()).toEqual([]);
    expect(el().querySelector('.nav')?.textContent).not.toContain('載入中');
    expect(el().querySelector('.nav-error')).toBeNull();
    expect(el().querySelector('.topbar .logout-btn')).not.toBeNull();
  });

  it('collapses and expands one menu group', () => {
    answer(startApp(), MENU);

    groupHeader('課程管理 Course').click();
    fixture.detectChanges();
    expect(sidebar()).toEqual(['課程管理 Course: ', '系統管理 Admin: 角色 AppRole → /app-roles']);
    expect(groupHeader('課程管理 Course').getAttribute('aria-expanded')).toBe('false');

    groupHeader('課程管理 Course').click();
    fixture.detectChanges();
    expect(sidebar()[0]).toContain('/courses');
  });

  it('collapses the whole sidebar to icons', () => {
    answer(startApp(), MENU);

    (el().querySelector('.collapse-btn') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(el().querySelector('.nav-label')).toBeNull();
    expect(el().querySelector('a[href="/courses"]')?.getAttribute('title')).toBe('課程 Course');
  });

  it('shows 選單載入失敗 with 重試 when loading fails, and keeps the rest of the page', () => {
    fail(startApp());

    expect(text(el().querySelector('.nav-error')!)).toContain('選單載入失敗');
    expect(sidebar()).toEqual([]);
    expect(el().querySelector('.topbar .user-name')?.textContent).toContain('Alice Chen');
    expect(el().querySelector('main router-outlet')).not.toBeNull();

    (el().querySelector('.nav-error button') as HTMLButtonElement).click();
    fixture.detectChanges();
    answer(http.expectOne(MENU_URL), MENU);

    expect(el().querySelector('.nav-error')).toBeNull();
    expect(sidebar().length).toBe(2);
  });

  it('keeps the menu and its collapsed groups while reloading', () => {
    answer(startApp(), MENU);
    groupHeader('課程管理 Course').click();

    TestBed.inject(MenuService).reload();
    fixture.detectChanges();
    expect(sidebar().length).toBe(2);

    answer(http.expectOne(MENU_URL), [{ ...MENU[0], labelZh: '課程中心' }, MENU[1]]);
    expect(sidebar()).toEqual(['課程中心 Course: ', '系統管理 Admin: 角色 AppRole → /app-roles']);
  });

  it('does not reload the menu when the user only changes their name', () => {
    answer(startApp(), MENU);

    TestBed.inject(AuthService).updateProfile({ userName: 'Alice Wang' }).subscribe();
    http.expectOne((r) => r.method === 'PUT').flush({ userId: 'alice@example.com', userName: 'Alice Wang', roleIds: [] });
    fixture.detectChanges();

    http.expectNone(MENU_URL);
    expect(sidebar().length).toBe(2);
  });

  // ---------- Signing in and out ----------

  it('logs out: clears sessionStorage and goes to the Login page', () => {
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    answer(startApp(), MENU);

    (el().querySelector('.logout-btn button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(sessionStorage.length).toBe(0);
    expect(navigate).toHaveBeenCalledWith(['/login']);
    expect(el().querySelector('.sidebar')).toBeNull();
  });

  it('cancels an unanswered menu request on logout', () => {
    spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    const request = startApp();

    (el().querySelector('.logout-btn button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(request.cancelled).toBeTrue();
  });

  it("never shows the previous user's menu to the next one", () => {
    spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    answer(startApp(), MENU);
    (el().querySelector('.logout-btn button') as HTMLButtonElement).click();
    fixture.detectChanges();

    TestBed.inject(AuthService).login({ userId: 'bob@example.com', password: 'x' }).subscribe();
    http.expectOne(LOGIN_URL).flush({
      userId: 'bob@example.com',
      userName: 'Bob Lin',
      accessToken: makeTestToken({ sub: 'bob@example.com', role: 'User' }),
    });
    fixture.detectChanges();
    expect(el().querySelector('.sidebar')).not.toBeNull();
    expect(sidebar()).toEqual([]);

    answer(http.expectOne(MENU_URL), [MENU[0]]);
    expect(sidebar().length).toBe(1);
  });

  it('does not ask for a menu when signed out', () => {
    sessionStorage.clear();
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    http.expectNone(MENU_URL);
  });

  // ---------- The rest of the shell ----------

  it('should create the app', () => {
    fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should render the brand title', () => {
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('.brand-name')?.textContent).toContain('CMS');
  });

  it('should show the signed-in UserName in the header', () => {
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar .user-name')?.textContent).toContain(
      'Alice Chen',
    );
  });

  it('should show a 我的資料 link to /profile in the header', () => {
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    const link = (fixture.nativeElement as HTMLElement).querySelector('.topbar a.profile-link') as HTMLAnchorElement;
    expect(link.textContent).toContain('我的資料');
    expect(link.getAttribute('href')).toBe('/profile');
  });

  it('should not render the sidebar or header when signed out', () => {
    sessionStorage.clear();
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('.sidebar')).toBeNull();
    expect(compiled.querySelector('.topbar')).toBeNull();
  });

  it('should show identical toasts only once while one is open', () => {
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const messages = TestBed.inject(MessageService);
    const toasts = () => (fixture.nativeElement as HTMLElement).querySelectorAll('p-toastitem').length;

    const failure = { severity: 'error', summary: '系統錯誤', detail: '請稍後再試' };
    messages.add({ ...failure });
    messages.add({ ...failure });
    fixture.detectChanges();
    expect(toasts()).toBe(1);

    messages.add({ ...failure, summary: '儲存失敗' });
    fixture.detectChanges();
    expect(toasts()).toBe(2);
  });
});
