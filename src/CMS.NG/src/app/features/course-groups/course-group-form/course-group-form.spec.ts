import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { CourseGroup } from '../course-group.model';
import { CourseGroupService } from '../course-group.service';
import { CourseGroupForm } from './course-group-form';

describe('CourseGroupForm', () => {
  const programming: CourseGroup = { pkid: 1, description: 'Programming', courseCount: 5, partnerCourseGroupCount: 1 };

  let service: jasmine.SpyObj<CourseGroupService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<CourseGroupForm>;
  let component: CourseGroupForm;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const errors = () => Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());

  const create = async (id?: string) => {
    await TestBed.configureTestingModule({
      imports: [CourseGroupForm],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: CourseGroupService, useValue: service },
        { provide: MessageService, useValue: messages },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id === undefined ? {} : { id }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(CourseGroupForm);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<CourseGroupService>('CourseGroupService', ['getById', 'create', 'update']);
    service.getById.and.returnValue(of(programming));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('add', () => {
    beforeEach(async () => create());

    it('starts with an empty form', () => {
      expect(component.isEdit).toBeFalse();
      expect(service.getById).not.toHaveBeenCalled();
      expect(el().querySelector('h1')?.textContent).toContain('新增課程群組');
      expect(component.form.getRawValue()).toEqual({ description: '' });
    });

    it('does not submit an invalid form and shows the required error', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['群組名稱為必填']);
    });

    it('rejects a description longer than 100 characters', () => {
      component.form.patchValue({ description: 'x'.repeat(101) });
      component.form.controls.description.markAsTouched();
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('群組名稱不可超過 100 字');
    });

    it('treats whitespace-only text as missing', () => {
      component.form.patchValue({ description: '   ' });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('群組名稱為必填');
    });

    it('creates the course group with a trimmed value and opens its detail page', () => {
      service.create.and.callFake((request) => of({ ...programming, ...request, pkid: 4, courseCount: 0, partnerCourseGroupCount: 0 }));
      component.form.setValue({ description: ' Data ' });

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({ pkid: 0, description: 'Data' });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(router.navigate).toHaveBeenCalledWith(['/course-groups', 4]);
    });

    it('reports a failed create and stays on the page', () => {
      service.create.and.returnValue(throwError(() => ({ status: 400 })));
      component.form.setValue({ description: 'Data' });

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', detail: '輸入資料有誤' }));
      expect(router.navigate).not.toHaveBeenCalled();
      expect(component.saving()).toBeFalse();
    });

    it('cancel returns to the list', () => {
      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/course-groups']);
    });
  });

  describe('edit', () => {
    it('loads the course group into the form', async () => {
      await create('1');

      expect(component.isEdit).toBeTrue();
      expect(service.getById).toHaveBeenCalledOnceWith('1');
      expect(el().querySelector('h1')?.textContent).toContain('編輯課程群組');
      expect(component.form.getRawValue()).toEqual({ description: 'Programming' });
      expect((el().querySelector('#description') as HTMLInputElement).value).toBe('Programming');
    });

    it('updates the course group (key included) and opens its detail page', async () => {
      await create('1');
      service.update.and.callFake((request) => of({ ...programming, ...request }));
      component.form.patchValue({ description: 'Programming 程式' });

      submit();

      expect(service.update).toHaveBeenCalledOnceWith({ pkid: 1, description: 'Programming 程式' });
      expect(service.create).not.toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/course-groups', 1]);
    });

    it('shows not-found and hides save when the course group does not exist', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await create('99');

      expect(el().querySelector('.not-found')?.textContent).toContain('找不到此課程群組');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('cancel returns to the detail page', async () => {
      await create('1');

      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/course-groups', '1']);
    });
  });

  it('shows the change history badge when editing', async () => {
    await create('1');

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'CourseGroup', pkid: 1 });
  });

  it('shows no change history badge when adding', async () => {
    await create();

    expect(auditBadgeTarget(fixture)).toBeNull();
  });
});
