import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { App } from './app';
import { storeTestProfile } from './core/auth/auth.testing';

describe('App', () => {
  const groupLabels = (root: HTMLElement) =>
    Array.from(root.querySelectorAll('.nav-group-header')).map((h) => h.textContent?.trim() ?? '');

  afterEach(() => sessionStorage.clear());

  beforeEach(async () => {
    // Signed in as an Admin unless a test says otherwise.
    sessionStorage.clear();
    storeTestProfile(['Admin', 'User']);
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
      ],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should render the brand title', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('.brand-name')?.textContent).toContain('CMS');
  });

  it('should show the AppRole entry under the Admin menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    const groups = Array.from(compiled.querySelectorAll<HTMLElement>('.nav-group'));
    const admin = groups.find((g) => g.querySelector('.nav-group-header')?.textContent?.includes('系統管理 Admin'));
    const link = admin?.querySelector('a.nav-item') as HTMLAnchorElement;
    expect(link.textContent).toContain('角色 AppRole');
    expect(link.getAttribute('href')).toBe('/app-roles');
  });

  it('should show the FeaturedPromoItem entry under the Home menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const groups = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.nav-group'));

    const home = groups.find((g) => g.querySelector('.nav-group-header')?.textContent?.includes('首頁 Home'));
    const links = Array.from(home?.querySelectorAll<HTMLAnchorElement>('a.nav-item') ?? []);
    expect(links.length).toBe(1);
    expect(links[0].textContent).toContain('上稿作業 FeaturedPromoItem');
    expect(links[0].getAttribute('href')).toBe('/featured-promo-items');
  });

  it('should show the AppUser entry under the Admin menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const links = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('a.nav-item'),
    );

    const link = links.find((a) => a.textContent?.includes('使用者 AppUser'));
    expect(link?.getAttribute('href')).toBe('/app-users');
  });

  it('should show the PublishStatus entry under the Admin menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const links = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('a.nav-item'),
    );

    const link = links.find((a) => a.textContent?.includes('發布狀態 PublishStatus'));
    expect(link?.getAttribute('href')).toBe('/publish-statuses');
  });

  it('should show the Partner entry under the Course menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const groups = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.nav-group'));

    const course = groups.find((g) => g.querySelector('.nav-group-header')?.textContent?.includes('課程管理 Course'));
    const link = Array.from(course?.querySelectorAll<HTMLAnchorElement>('a.nav-item') ?? []).find((a) =>
      a.textContent?.includes('合作廠商 Partner'),
    );
    expect(link?.getAttribute('href')).toBe('/partners');
  });

  it('should show the signed-in UserName in the header', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar .user-name')?.textContent).toContain(
      'Alice Chen',
    );
  });

  it('should show the 系統管理 Admin menu when the roles include Admin', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    expect(groupLabels(fixture.nativeElement)).toContain('系統管理 Admin');
  });

  it('should show the Admin menu for a single Admin role claim', () => {
    storeTestProfile(['Admin']);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    expect(groupLabels(fixture.nativeElement)).toContain('系統管理 Admin');
  });

  it('should hide the 系統管理 Admin menu when the roles do not include Admin', () => {
    storeTestProfile(['User', 'Editor']);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    expect(groupLabels(compiled)).not.toContain('系統管理 Admin');
    expect(groupLabels(compiled)).toContain('首頁 Home');
    expect(groupLabels(compiled)).toContain('課程管理 Course');
    expect(compiled.querySelector('a[href="/app-roles"]')).toBeNull();
  });

  it('should hide the Admin menu for a user without roles, and match the role exactly', () => {
    storeTestProfile([]);
    let fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    expect(groupLabels(fixture.nativeElement)).not.toContain('系統管理 Admin');

    storeTestProfile(['admin', 'Administrators']);
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
      ],
    });
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    expect(groupLabels(fixture.nativeElement)).not.toContain('系統管理 Admin');
  });

  it('should show a 我的資料 link to /profile in the header', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    const link = (fixture.nativeElement as HTMLElement).querySelector('.topbar a.profile-link') as HTMLAnchorElement;
    expect(link.textContent).toContain('我的資料');
    expect(link.getAttribute('href')).toBe('/profile');
  });

  it('should log out: clear sessionStorage and go to the Login page', () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    (compiled.querySelector('.logout-btn button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(sessionStorage.length).toBe(0);
    expect(router.navigate).toHaveBeenCalledWith(['/login']);
    expect(compiled.querySelector('.sidebar')).toBeNull();
  });

  it('should not render the sidebar or header when signed out', () => {
    sessionStorage.clear();
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('.sidebar')).toBeNull();
    expect(compiled.querySelector('.topbar')).toBeNull();
  });

  it('should show identical toasts only once while one is open', () => {
    const fixture = TestBed.createComponent(App);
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

  it('should collapse and expand a menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    const group = compiled.querySelector('.nav-group') as HTMLElement;

    (group.querySelector('.nav-group-header') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(group.querySelector('a.nav-item')).toBeNull();

    (group.querySelector('.nav-group-header') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(group.querySelector('a.nav-item')).not.toBeNull();
  });
});
