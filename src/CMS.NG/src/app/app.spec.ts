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

    expect(compiled.querySelector('.nav-group-header')?.textContent).toContain('系統管理 Admin');
    const link = compiled.querySelector('a.nav-item') as HTMLAnchorElement;
    expect(link.textContent).toContain('角色 AppRole');
    expect(link.getAttribute('href')).toBe('/app-roles');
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

  it('should collapse and expand a menu group', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;

    (compiled.querySelector('.nav-group-header') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(compiled.querySelector('a.nav-item')).toBeNull();

    (compiled.querySelector('.nav-group-header') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(compiled.querySelector('a.nav-item')).not.toBeNull();
  });
});
