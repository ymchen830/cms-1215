import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AppUser } from '../app-user.model';
import { AppUserService } from '../app-user.service';
import { AppUserDetail } from './app-user-detail';

describe('AppUserDetail', () => {
  const alice: AppUser = {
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
  };

  let service: jasmine.SpyObj<AppUserService>;
  let fixture: ComponentFixture<AppUserDetail>;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const field = (name: string) => el().querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(AppUserDetail);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<AppUserService>('AppUserService', ['getById']);
    service.getById.and.returnValue(of(alice));

    await TestBed.configureTestingModule({
      imports: [AppUserDetail],
      providers: [
        provideRouter([]),
        { provide: AppUserService, useValue: service },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'alice@example.com' }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  it('loads the user named in the route and shows every field', () => {
    create();

    expect(service.getById).toHaveBeenCalledOnceWith('alice@example.com');
    expect(field('pkid')).toBe('1');
    expect(field('userId')).toBe('alice@example.com');
    expect(field('userName')).toBe('Alice Chen');
    expect(field('isActive')).toBe('啟用');
    expect(field('passwordUpdatedTime')).toBe('2026-01-02 03:04');
  });

  it('lists the assigned roles as links to the role detail page', () => {
    create();

    const links = Array.from(el().querySelectorAll<HTMLAnchorElement>('a.role-link'));
    expect(links.map((a) => a.textContent?.trim())).toEqual(['Administrator (Admin)', 'User (User)']);
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/app-roles/Admin', '/app-roles/User']);
  });

  it('handles an inactive user with no roles and no password timestamp', () => {
    service.getById.and.returnValue(
      of({ ...alice, isActive: false, passwordUpdatedTime: null, roles: [], roleCount: 0 }),
    );
    create();

    expect(field('isActive')).toBe('停用');
    expect(field('passwordUpdatedTime')).toBe('—');
    expect(field('roles')).toBe('尚未指派角色');
  });

  it('shows a not-found message and no edit button when the user is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    expect(el().querySelector('.not-found')?.textContent).toContain('找不到此使用者');
    expect(el().querySelector('.edit-btn')).toBeNull();
  });

  it('navigates to the edit page', () => {
    create();

    (el().querySelector('.edit-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'alice@example.com', 'edit']);
  });

  it('navigates back to the list', () => {
    create();

    (el().querySelector('.back-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/app-users']);
  });
});
