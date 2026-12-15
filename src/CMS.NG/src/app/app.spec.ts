import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideNoopAnimations(), MessageService],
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
