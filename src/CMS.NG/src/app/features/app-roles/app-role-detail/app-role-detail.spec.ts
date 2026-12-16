import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { AppRole } from '../app-role.model';
import { AppRoleService } from '../app-role.service';
import { AppRoleDetail } from './app-role-detail';

describe('AppRoleDetail', () => {
  const admin: AppRole = {
    pkid: 1,
    roleId: 'Admin',
    roleName: 'Administrator',
    permissionLevel: 1,
    description: '系統管理員',
    userCount: 3,
  };

  let service: jasmine.SpyObj<AppRoleService>;
  let fixture: ComponentFixture<AppRoleDetail>;
  let router: Router;

  const field = (name: string) =>
    (fixture.nativeElement as HTMLElement).querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(AppRoleDetail);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['getById']);
    service.getById.and.returnValue(of(admin));

    await TestBed.configureTestingModule({
      imports: [AppRoleDetail],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: AppRoleService, useValue: service },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 'Admin' }) } } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  it('loads the role named in the route and shows every field', () => {
    create();

    expect(service.getById).toHaveBeenCalledOnceWith('Admin');
    expect(field('pkid')).toBe('1');
    expect(field('roleId')).toBe('Admin');
    expect(field('roleName')).toBe('Administrator');
    expect(field('permissionLevel')).toBe('1');
    expect(field('description')).toBe('系統管理員');
    expect(field('userCount')).toBe('3');
  });

  it('shows a dash for an empty description', () => {
    service.getById.and.returnValue(of({ ...admin, description: null }));
    create();

    expect(field('description')).toBe('—');
  });

  it('shows a not-found message and no edit button when the role is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.not-found')?.textContent).toContain('找不到此角色');
    expect(el.querySelector('.edit-btn')).toBeNull();
  });

  it('navigates to the edit page', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.edit-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/app-roles', 'Admin', 'edit']);
  });

  it('navigates back to the list', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.back-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/app-roles']);
  });

  it('shows the change history badge of this record in the toolbar', () => {
    create();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'AppRole', pkid: 1 });
  });
});
