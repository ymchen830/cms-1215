import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { AppRole } from '../app-role.model';
import { AppRoleService } from '../app-role.service';
import { AppRoleForm } from './app-role-form';

describe('AppRoleForm', () => {
  const admin: AppRole = {
    pkid: 1,
    roleId: 'Admin',
    roleName: 'Administrator',
    permissionLevel: 1,
    description: '系統管理員',
    userCount: 3,
  };

  let service: jasmine.SpyObj<AppRoleService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<AppRoleForm>;
  let component: AppRoleForm;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;

  /** Builds the component for the add page (no id) or the edit page (id). */
  const create = async (id?: string) => {
    await TestBed.configureTestingModule({
      imports: [AppRoleForm],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: AppRoleService, useValue: service },
        { provide: MessageService, useValue: messages },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id === undefined ? {} : { id }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(AppRoleForm);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['getById', 'create', 'update']);
    service.getById.and.returnValue(of(admin));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('add', () => {
    beforeEach(async () => create());

    it('starts with an empty form and the default permission level', () => {
      expect(component.isEdit).toBeFalse();
      expect(service.getById).not.toHaveBeenCalled();
      expect(el().querySelector('h1')?.textContent).toContain('新增角色');
      expect(component.form.getRawValue()).toEqual({
        roleId: '',
        roleName: '',
        permissionLevel: 100,
        description: null,
      });
      expect(component.form.controls.roleId.enabled).toBeTrue();
    });

    it('does not submit an invalid form and shows required errors', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      const errors = Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());
      expect(errors).toEqual(['角色代碼為必填', '角色名稱為必填']);
    });

    it('requires a permission level', () => {
      component.form.patchValue({ roleId: 'Editor', roleName: 'Editor', permissionLevel: null });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(el().querySelector('small.error')?.textContent).toContain('權限等級為必填');
    });

    it('creates the role with trimmed values and opens its detail page', () => {
      service.create.and.callFake((request) => of({ ...request, pkid: 3, userCount: 0 }));
      component.form.setValue({
        roleId: ' Editor ',
        roleName: ' Content Editor ',
        permissionLevel: 50,
        description: '   ',
      });

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        roleId: 'Editor',
        roleName: 'Content Editor',
        permissionLevel: 50,
        description: null,
      });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'Editor']);
    });

    it('flags a duplicate role id when the API answers 409', () => {
      service.create.and.returnValue(throwError(() => ({ status: 409 })));
      component.form.patchValue({ roleId: 'Admin', roleName: 'Again' });

      submit();

      expect(component.form.controls.roleId.hasError('duplicate')).toBeTrue();
      expect(el().querySelector('small.error')?.textContent).toContain('角色代碼已存在');
      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', detail: '角色代碼已存在' }),
      );
      expect(router.navigate).not.toHaveBeenCalled();
      expect(component.saving()).toBeFalse();
    });

    it('cancel returns to the list', () => {
      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/app-roles']);
    });
  });

  describe('edit', () => {
    it('loads the role and locks the role id', async () => {
      await create('Admin');

      expect(component.isEdit).toBeTrue();
      expect(service.getById).toHaveBeenCalledOnceWith('Admin');
      expect(el().querySelector('h1')?.textContent).toContain('編輯角色');
      expect(component.form.getRawValue()).toEqual({
        roleId: 'Admin',
        roleName: 'Administrator',
        permissionLevel: 1,
        description: '系統管理員',
      });
      expect((el().querySelector('#roleId') as HTMLInputElement).disabled).toBeTrue();
      expect((el().querySelector('#roleName') as HTMLInputElement).value).toBe('Administrator');
    });

    it('updates the role (key included) and opens its detail page', async () => {
      await create('Admin');
      service.update.and.callFake((request) => of({ ...admin, ...request }));
      component.form.patchValue({ roleName: 'Super Admin', permissionLevel: 5, description: '' });

      submit();

      expect(service.update).toHaveBeenCalledOnceWith({
        roleId: 'Admin',
        roleName: 'Super Admin',
        permissionLevel: 5,
        description: null,
      });
      expect(service.create).not.toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'Admin']);
    });

    it('reports a failed update and stays on the page', async () => {
      await create('Admin');
      service.update.and.returnValue(throwError(() => ({ status: 500 })));

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
      expect(router.navigate).not.toHaveBeenCalled();
    });

    it('shows not-found and hides save when the role does not exist', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await create('Nobody');

      expect(el().querySelector('.not-found')?.textContent).toContain('找不到此角色');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('cancel returns to the detail page', async () => {
      await create('Admin');

      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'Admin']);
    });
  });

  it('shows the change history badge when editing', async () => {
    await create('Admin');

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppRole', pkid: 1 });
  });

  it('shows no change history badge when adding', async () => {
    await create();

    expect(auditBadgeTarget(fixture)).toBeNull();
  });
});
