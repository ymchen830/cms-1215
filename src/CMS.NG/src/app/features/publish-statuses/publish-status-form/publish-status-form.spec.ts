import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { PublishStatus } from '../publish-status.model';
import { PublishStatusService } from '../publish-status.service';
import { PublishStatusForm } from './publish-status-form';

describe('PublishStatusForm', () => {
  const draft: PublishStatus = {
    pkid: 1,
    description: '草稿',
    isDraft: true,
    isPublished: false,
    isDiscontinued: false,
    courseCount: 2,
    promotion2Count: 0,
  };

  let service: jasmine.SpyObj<PublishStatusService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<PublishStatusForm>;
  let component: PublishStatusForm;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const errors = () => Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());

  /** Builds the component for the add page (no id) or the edit page (id). */
  const create = async (id?: string) => {
    await TestBed.configureTestingModule({
      imports: [PublishStatusForm],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: PublishStatusService, useValue: service },
        { provide: MessageService, useValue: messages },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id === undefined ? {} : { id }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(PublishStatusForm);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<PublishStatusService>('PublishStatusService', ['getById', 'create', 'update']);
    service.getById.and.returnValue(of(draft));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('add', () => {
    beforeEach(async () => create());

    it('starts with an empty form and all flags off', () => {
      expect(component.isEdit).toBeFalse();
      expect(service.getById).not.toHaveBeenCalled();
      expect(el().querySelector('h1')?.textContent).toContain('新增發布狀態');
      expect(component.form.getRawValue()).toEqual({
        pkid: null,
        description: '',
        isDraft: false,
        isPublished: false,
        isDiscontinued: false,
      });
      expect(component.form.controls.pkid.enabled).toBeTrue();
    });

    it('does not submit an invalid form and shows required errors', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['主代碼為必填', '狀態名稱為必填']);
    });

    it('rejects a pkid outside the tinyint range', () => {
      component.form.patchValue({ pkid: 256, description: '超出' });
      component.form.controls.pkid.markAsTouched();
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('主代碼須介於 0 到 255');
    });

    it('treats a whitespace-only description as missing', () => {
      component.form.patchValue({ pkid: 10, description: '   ' });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('狀態名稱為必填');
    });

    it('creates the status with trimmed values and opens its detail page', () => {
      service.create.and.callFake((request) => of({ ...request, courseCount: 0, promotion2Count: 0 }));
      component.form.setValue({
        pkid: 10,
        description: ' 審核中 ',
        isDraft: true,
        isPublished: false,
        isDiscontinued: false,
      });

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        pkid: 10,
        description: '審核中',
        isDraft: true,
        isPublished: false,
        isDiscontinued: false,
      });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', 10]);
    });

    it('flags a duplicate pkid when the API answers 409', () => {
      service.create.and.returnValue(throwError(() => ({ status: 409 })));
      component.form.patchValue({ pkid: 1, description: 'Again' });

      submit();

      expect(component.form.controls.pkid.hasError('duplicate')).toBeTrue();
      expect(errors()).toContain('主代碼已存在');
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', detail: '主代碼已存在' }));
      expect(router.navigate).not.toHaveBeenCalled();
      expect(component.saving()).toBeFalse();
    });

    it('cancel returns to the list', () => {
      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses']);
    });
  });

  describe('edit', () => {
    it('loads the status and locks the pkid', async () => {
      await create('1');

      expect(component.isEdit).toBeTrue();
      expect(service.getById).toHaveBeenCalledOnceWith('1');
      expect(el().querySelector('h1')?.textContent).toContain('編輯發布狀態');
      expect(component.form.getRawValue()).toEqual({
        pkid: 1,
        description: '草稿',
        isDraft: true,
        isPublished: false,
        isDiscontinued: false,
      });
      expect(component.form.controls.pkid.disabled).toBeTrue();
      expect((el().querySelector('#description') as HTMLInputElement).value).toBe('草稿');
    });

    it('updates the status (key included) and opens its detail page', async () => {
      await create('1');
      service.update.and.callFake((request) => of({ ...draft, ...request }));
      component.form.patchValue({ description: '草稿（新）', isDraft: false, isDiscontinued: true });

      submit();

      expect(service.update).toHaveBeenCalledOnceWith({
        pkid: 1,
        description: '草稿（新）',
        isDraft: false,
        isPublished: false,
        isDiscontinued: true,
      });
      expect(service.create).not.toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', 1]);
    });

    it('reports a failed update and stays on the page', async () => {
      await create('1');
      service.update.and.returnValue(throwError(() => ({ status: 500 })));

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
      expect(router.navigate).not.toHaveBeenCalled();
    });

    it('shows not-found and hides save when the status does not exist', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await create('99');

      expect(el().querySelector('.not-found')?.textContent).toContain('找不到此發布狀態');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('cancel returns to the detail page', async () => {
      await create('1');

      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', '1']);
    });
  });

  it('shows the change history badge when editing', async () => {
    await create('1');

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'PublishStatus', pkid: 1 });
  });

  it('shows no change history badge when adding', async () => {
    await create();

    expect(auditBadgeTarget(fixture)).toBeNull();
  });
});
