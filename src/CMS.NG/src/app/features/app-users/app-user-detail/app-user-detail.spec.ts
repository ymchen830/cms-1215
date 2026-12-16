import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { RowAuditService } from '../../../core/row-audit/row-audit.service';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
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
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<AppUserDetail>;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const field = (name: string) => el().querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(AppUserDetail);
    fixture.detectChanges();
  };

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<AppUserService>('AppUserService', ['getById', 'resetPassword']);
    service.getById.and.returnValue(of(alice));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [AppUserDetail],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        provideNoopAnimations(),
        { provide: AppUserService, useValue: service },
        { provide: MessageService, useValue: messages },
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
    expect(field('passwordUpdatedTime')).toBe('尚未變更過密碼');
    expect(field('roles')).toBe('尚未指派角色');
  });

  it('shows a not-found message and no edit button when the user is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    expect(el().querySelector('.not-found')?.textContent).toContain('找不到此使用者');
    expect(el().querySelector('.edit-btn')).toBeNull();
    expect(el().querySelector('.reset-password-btn')).toBeNull();
  });

  it('asks for confirmation before resetting the password', () => {
    create();
    const confirm = spyConfirm();

    (el().querySelector('.reset-password-btn button') as HTMLButtonElement).click();

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe(
      '確定要將使用者 <b>alice@example.com</b>「Alice Chen」的密碼重設為系統預設密碼？',
    );
    expect(service.resetPassword).not.toHaveBeenCalled();
  });

  it('resets to the default password on accept and shows the new timestamp', () => {
    create();
    const confirm = spyConfirm();
    const getHistory = spyOn(TestBed.inject(RowAuditService), 'getHistory').and.callThrough();
    service.resetPassword.and.returnValue(of({ ...alice, passwordUpdatedTime: '2026-12-15T09:30:00' }));

    fixture.componentInstance.confirmResetPassword();
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();
    fixture.detectChanges();

    expect(service.resetPassword).toHaveBeenCalledOnceWith('alice@example.com');
    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({ severity: 'success', detail: '已重設為預設密碼' }),
    );
    expect(field('passwordUpdatedTime')).toBe('2026-12-15 09:30');
    expect(getHistory).toHaveBeenCalledOnceWith('AppUser', 1); // the badge shows the reset
    expect(fixture.componentInstance.resetting()).toBeFalse();
  });

  it('reports a failed password reset', () => {
    create();
    const confirm = spyConfirm();
    service.resetPassword.and.returnValue(throwError(() => ({ status: 500 })));

    fixture.componentInstance.confirmResetPassword();
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', detail: '無法重設密碼' }));
    expect(field('passwordUpdatedTime')).toBe('2026-01-02 03:04');
    expect(fixture.componentInstance.resetting()).toBeFalse();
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

  it('shows the change history badge of this record in the toolbar', () => {
    create();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppUser', pkid: 1 });
  });
});
