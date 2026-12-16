import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { AppRoleService } from '../../app-roles/app-role.service';
import { AppUser } from '../app-user.model';
import { AppUserService } from '../app-user.service';
import { AppUserForm } from './app-user-form';

describe('AppUserForm', () => {
  const alice: AppUser = {
    pkid: 1,
    userId: 'alice@example.com',
    userName: 'Alice Chen',
    isActive: false,
    passwordUpdatedTime: '2026-01-02T03:04:05',
    roleCount: 1,
    roles: [{ roleId: 'Admin', roleName: 'Administrator' }],
  };

  let service: jasmine.SpyObj<AppUserService>;
  let roleService: jasmine.SpyObj<AppRoleService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<AppUserForm>;
  let component: AppUserForm;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const errors = () => Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());

  /** Builds the component for the add page (no id) or the edit page (id). */
  const create = async (id?: string) => {
    await TestBed.configureTestingModule({
      imports: [AppUserForm],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        provideNoopAnimations(),
        { provide: AppUserService, useValue: service },
        { provide: AppRoleService, useValue: roleService },
        { provide: MessageService, useValue: messages },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id === undefined ? {} : { id }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(AppUserForm);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<AppUserService>('AppUserService', ['getById', 'create', 'update']);
    service.getById.and.returnValue(of(alice));
    roleService = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['getLookup']);
    roleService.getLookup.and.returnValue(
      of([
        { roleId: 'Admin', roleName: 'Administrator' },
        { roleId: 'User', roleName: 'User' },
      ]),
    );
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('add', () => {
    beforeEach(async () => create());

    it('starts with an empty, active user and loads the role options', () => {
      expect(component.isEdit).toBeFalse();
      expect(service.getById).not.toHaveBeenCalled();
      expect(el().querySelector('h1')?.textContent).toContain('新增使用者');
      expect(component.form.getRawValue()).toEqual({
        userId: '',
        userName: '',
        isActive: true,
        roleIds: [],
      });
      expect(component.form.controls.userId.enabled).toBeTrue();
      expect(component.roleOptions).toEqual([
        { pkid: 'Admin', label: 'Administrator (Admin)' },
        { pkid: 'User', label: 'User (User)' },
      ]);
    });

    it('does not submit an empty form and shows required errors', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['使用者帳號為必填', '使用者名稱為必填']);
    });

    it('has no password field and says the default password will be used', () => {
      expect(el().querySelector('input[type="password"]')).toBeNull();
      expect(Object.keys(component.form.controls)).toEqual(['userId', 'userName', 'isActive', 'roleIds']);
      expect(el().querySelector('.default-password-hint')?.textContent).toContain('新使用者將使用系統預設密碼');
    });

    it('creates the user with trimmed names and the chosen roles, sending no password', () => {
      service.create.and.returnValue(of({ ...alice, userId: 'dave@example.com' }));
      component.form.setValue({
        userId: ' dave@example.com ',
        userName: ' Dave Wu ',
        isActive: true,
        roleIds: ['Admin', 'User'],
      });

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        userId: 'dave@example.com',
        userName: 'Dave Wu',
        isActive: true,
        roleIds: ['Admin', 'User'],
      });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'dave@example.com']);
    });

    it('flags a duplicate user id when the API answers 409', () => {
      service.create.and.returnValue(throwError(() => ({ status: 409 })));
      component.form.patchValue({ userId: 'alice@example.com', userName: 'Again' });

      submit();

      expect(component.form.controls.userId.hasError('duplicate')).toBeTrue();
      expect(errors()).toEqual(['使用者帳號已存在']);
      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', detail: '使用者帳號已存在' }),
      );
      expect(router.navigate).not.toHaveBeenCalled();
      expect(component.saving()).toBeFalse();
    });

    it('cancel returns to the list', () => {
      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/app-users']);
    });
  });

  describe('edit', () => {
    it('loads the user, locks the user id and shows no password field or hint', async () => {
      await create('alice@example.com');

      expect(component.isEdit).toBeTrue();
      expect(service.getById).toHaveBeenCalledOnceWith('alice@example.com');
      expect(el().querySelector('h1')?.textContent).toContain('編輯使用者');
      expect(component.form.getRawValue()).toEqual({
        userId: 'alice@example.com',
        userName: 'Alice Chen',
        isActive: false,
        roleIds: ['Admin'],
      });
      expect((el().querySelector('#userId') as HTMLInputElement).disabled).toBeTrue();
      expect(el().querySelector('input[type="password"]')).toBeNull();
      expect(el().querySelector('.default-password-hint')).toBeNull();
    });

    it('saves without any password field and replaces the roles', async () => {
      await create('alice@example.com');
      service.update.and.returnValue(of(alice));
      component.form.patchValue({ userName: 'Alice C.', isActive: true, roleIds: ['User'] });

      submit();

      expect(service.update).toHaveBeenCalledOnceWith({
        userId: 'alice@example.com',
        userName: 'Alice C.',
        isActive: true,
        roleIds: ['User'],
      });
      expect(service.create).not.toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'alice@example.com']);
    });

    it('reports a failed update and stays on the page', async () => {
      await create('alice@example.com');
      service.update.and.returnValue(throwError(() => ({ status: 500 })));

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
      expect(router.navigate).not.toHaveBeenCalled();
    });

    it('shows not-found and hides save when the user does not exist', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await create('nobody');

      expect(el().querySelector('.load-error')?.textContent).toContain('找不到此使用者');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('refuses to save when the role lookup could not be loaded', async () => {
      roleService.getLookup.and.returnValue(throwError(() => ({ status: 500 })));
      await create('alice@example.com');

      expect(el().querySelector('.load-error')?.textContent).toContain('無法載入資料');
      component.save();
      expect(service.update).not.toHaveBeenCalled();
    });

    it('cancel returns to the detail page', async () => {
      await create('alice@example.com');

      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/app-users', 'alice@example.com']);
    });
  });

  it('shows the change history badge when editing', async () => {
    await create('alice@example.com');

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppUser', pkid: 1 });
  });

  it('shows no change history badge when adding', async () => {
    await create();

    expect(auditBadgeTarget(fixture)).toBeNull();
  });
});
