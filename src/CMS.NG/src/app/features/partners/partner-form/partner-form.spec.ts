import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { Partner } from '../partner.model';
import { PartnerService } from '../partner.service';
import { PartnerForm } from './partner-form';

describe('PartnerForm', () => {
  const microsoft: Partner = {
    pkid: 1,
    name: 'Microsoft',
    appKey: 'MS',
    nameOnPartnerMenu: '微軟 Microsoft',
    nameOnCourseDetailPage: '微軟',
    displayOrder: 2,
    imageFilename: 'ms.png',
    courseCount: 4,
    certificationCount: 2,
    partnerCourseGroupCount: 1,
  };

  let service: jasmine.SpyObj<PartnerService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<PartnerForm>;
  let component: PartnerForm;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const errors = () => Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());

  const create = async (id?: string) => {
    await TestBed.configureTestingModule({
      imports: [PartnerForm],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: PartnerService, useValue: service },
        { provide: MessageService, useValue: messages },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id === undefined ? {} : { id }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(PartnerForm);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  const valid = {
    name: ' AWS ',
    appKey: 'AWS',
    nameOnPartnerMenu: '亞馬遜 AWS',
    nameOnCourseDetailPage: '亞馬遜',
    displayOrder: 5,
    imageFilename: '  ',
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<PartnerService>('PartnerService', ['getById', 'create', 'update']);
    service.getById.and.returnValue(of(microsoft));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('add', () => {
    beforeEach(async () => create());

    it('starts with an empty form and display order 0', () => {
      expect(component.isEdit).toBeFalse();
      expect(service.getById).not.toHaveBeenCalled();
      expect(el().querySelector('h1')?.textContent).toContain('新增合作廠商');
      expect(component.form.getRawValue()).toEqual({
        name: '',
        appKey: '',
        nameOnPartnerMenu: '',
        nameOnCourseDetailPage: '',
        displayOrder: 0,
        imageFilename: '',
      });
    });

    it('does not submit an invalid form and shows required errors', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['廠商名稱為必填', '應用代碼為必填', '選單顯示名稱為必填', '課程頁顯示名稱為必填']);
    });

    it('requires a display order', () => {
      component.form.patchValue({ ...valid, displayOrder: null });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('顯示順序為必填');
    });

    it('rejects an app key longer than 10 characters', () => {
      component.form.patchValue({ ...valid, appKey: 'x'.repeat(11) });
      component.form.controls.appKey.markAsTouched();
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('應用代碼不可超過 10 字');
    });

    it('treats whitespace-only required text as missing', () => {
      component.form.patchValue({ ...valid, name: '   ' });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('廠商名稱為必填');
    });

    it('creates the partner with trimmed values (blank image → null) and opens its detail page', () => {
      service.create.and.callFake((request) =>
        of({ ...microsoft, ...request, pkid: 4, courseCount: 0, certificationCount: 0, partnerCourseGroupCount: 0 }),
      );
      component.form.setValue(valid);

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        pkid: 0,
        name: 'AWS',
        appKey: 'AWS',
        nameOnPartnerMenu: '亞馬遜 AWS',
        nameOnCourseDetailPage: '亞馬遜',
        displayOrder: 5,
        imageFilename: null,
      });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(router.navigate).toHaveBeenCalledWith(['/partners', 4]);
    });

    it('reports a failed create and stays on the page', () => {
      service.create.and.returnValue(throwError(() => ({ status: 400 })));
      component.form.setValue(valid);

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', detail: '輸入資料有誤' }));
      expect(router.navigate).not.toHaveBeenCalled();
      expect(component.saving()).toBeFalse();
    });

    it('cancel returns to the list', () => {
      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/partners']);
    });
  });

  describe('edit', () => {
    it('loads the partner into the form', async () => {
      await create('1');

      expect(component.isEdit).toBeTrue();
      expect(service.getById).toHaveBeenCalledOnceWith('1');
      expect(el().querySelector('h1')?.textContent).toContain('編輯合作廠商');
      expect(component.form.getRawValue()).toEqual({
        name: 'Microsoft',
        appKey: 'MS',
        nameOnPartnerMenu: '微軟 Microsoft',
        nameOnCourseDetailPage: '微軟',
        displayOrder: 2,
        imageFilename: 'ms.png',
      });
      expect((el().querySelector('#name') as HTMLInputElement).value).toBe('Microsoft');
    });

    it('updates the partner (key included) and opens its detail page', async () => {
      await create('1');
      service.update.and.callFake((request) => of({ ...microsoft, ...request }));
      component.form.patchValue({ name: 'Microsoft Taiwan', displayOrder: 9 });

      submit();

      expect(service.update).toHaveBeenCalledOnceWith({
        pkid: 1,
        name: 'Microsoft Taiwan',
        appKey: 'MS',
        nameOnPartnerMenu: '微軟 Microsoft',
        nameOnCourseDetailPage: '微軟',
        displayOrder: 9,
        imageFilename: 'ms.png',
      });
      expect(service.create).not.toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/partners', 1]);
    });

    it('shows not-found and hides save when the partner does not exist', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await create('99');

      expect(el().querySelector('.not-found')?.textContent).toContain('找不到此合作廠商');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('cancel returns to the detail page', async () => {
      await create('1');

      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/partners', '1']);
    });
  });

  it('shows the change history badge when editing', async () => {
    await create('1');

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'Partner', pkid: 1 });
  });

  it('shows no change history badge when adding', async () => {
    await create();

    expect(auditBadgeTarget(fixture)).toBeNull();
  });
});
