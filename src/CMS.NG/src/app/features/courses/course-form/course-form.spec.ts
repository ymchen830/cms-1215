import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { CourseGroupService } from '../../course-groups/course-group.service';
import { PartnerService } from '../../partners/partner.service';
import { PublishStatusService } from '../../publish-statuses/publish-status.service';
import { Course, CourseRequest } from '../course.model';
import { CourseService } from '../course.service';
import { CourseForm } from './course-form';

describe('CourseForm', () => {
  const azure: Course = {
    pkid: 1,
    title: 'Azure 基礎',
    officialTitle: null,
    courseId: 'AZ-900',
    prodCourseId: 'AZ900',
    friendlyUrl: 'azure-fundamentals',
    displayOrder: 1,
    partner: { pkid: 1, name: 'Microsoft' },
    courseGroup: { pkid: 2, description: 'Cloud 雲端' },
    publishStatus: { pkid: 2, description: '已發布' },
    scheduleOn: '2026-01-01',
    scheduleOff: '2026-12-31',
    hour: 24,
    listPrice: 18000,
    learningCredit: 3,
    material: null,
    objective: '學會 Azure',
    target: null,
    prerequisites: null,
    outline: null,
    towardCertOrExam: null,
    note: null,
    otherInfo: null,
    canRepeat: true,
    faqCount: 2,
    relatedLinkCount: 0,
    hotCourseCount: 1,
    certificationCount: 0,
    jobCategoryCount: 3,
  };

  let service: jasmine.SpyObj<CourseService>;
  let partners: jasmine.SpyObj<PartnerService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<CourseForm>;
  let component: CourseForm;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const errors = () => Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());

  const create = async (id?: string) => {
    await TestBed.configureTestingModule({
      imports: [CourseForm],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        provideNoopAnimations(),
        { provide: CourseService, useValue: service },
        { provide: PartnerService, useValue: partners },
        {
          provide: CourseGroupService,
          useValue: { getLookup: () => of([{ pkid: 2, description: 'Cloud 雲端' }]) },
        },
        {
          provide: PublishStatusService,
          useValue: { getLookup: () => of([{ pkid: 2, description: '已發布' }]) },
        },
        { provide: MessageService, useValue: messages },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id === undefined ? {} : { id }) } },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(CourseForm);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const expectStickyToolbar = () => {
    const toolbar = el().querySelector('.sticky-toolbar') as HTMLElement;
    expect(toolbar).withContext('toolbar').not.toBeNull();
    const style = getComputedStyle(toolbar);
    expect(style.position).toBe('sticky');
    expect(style.top).toBe('0px');
    expect(Number(style.zIndex)).toBeGreaterThan(0);
    expect(toolbar.querySelector('.cancel-btn')).withContext('cancel').not.toBeNull();
    expect(toolbar.querySelector('.save-btn')).withContext('save').not.toBeNull();
    expect(toolbar.querySelector('.cancel-btn')?.textContent).toContain('取消');
    expect(toolbar.querySelector('.save-btn')?.textContent).toContain('儲存');
    // toolbar is outside the cards, so only the form body scrolls beneath it
    expect(toolbar.closest('.card')).toBeNull();
  };

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  const fillValid = () =>
    component.form.patchValue({
      title: ' Docker 入門 ',
      courseId: 'DK-100',
      prodCourseId: 'DK100',
      friendlyUrl: 'docker',
      partnerPkid: 1,
      publishStatusPkid: 2,
      scheduleOn: new Date(2026, 4, 1),
      scheduleOff: new Date(2026, 8, 30),
      hour: 8,
      listPrice: 6000,
      learningCredit: 1.5,
      note: '   ',
    });

  beforeEach(() => {
    service = jasmine.createSpyObj<CourseService>('CourseService', ['getById', 'create', 'update']);
    service.getById.and.returnValue(of(azure));
    partners = jasmine.createSpyObj<PartnerService>('PartnerService', ['getLookup']);
    partners.getLookup.and.returnValue(of([{ pkid: 1, name: 'Microsoft' }]));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('add', () => {
    beforeEach(async () => create());

    it('starts with defaults and loads the three lookups', () => {
      expect(component.isEdit).toBeFalse();
      expect(service.getById).not.toHaveBeenCalled();
      expect(el().querySelector('h1')?.textContent).toContain('新增課程');
      expect(component.partnerOptions).toEqual([{ pkid: 1, label: 'Microsoft' }]);
      expect(component.courseGroupOptions).toEqual([{ pkid: 2, label: 'Cloud 雲端' }]);
      expect(component.publishStatusOptions).toEqual([{ pkid: 2, label: '已發布' }]);
      const v = component.form.getRawValue();
      expect(v.title).toBe('');
      expect(v.displayOrder).toBe(0);
      expect(v.partnerPkid).toBeNull();
      expect(v.canRepeat).toBeFalse();
      expect(v.scheduleOn).toBeNull();
    });

    it('does not submit an invalid form and shows the required errors', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(
        jasmine.arrayContaining([
          '課程名稱為必填',
          '簡介代碼為必填',
          '科目代碼為必填',
          '友善網址為必填',
          '原廠為必選',
          '上架狀態為必選',
          '上架日期為必填',
          '下架日期為必填',
        ]),
      );
    });

    it('does not require the optional fields (official title, course group, content)', () => {
      submit();

      expect(component.form.controls.officialTitle.valid).toBeTrue();
      expect(component.form.controls.courseGroupPkid.valid).toBeTrue();
      expect(component.form.controls.outline.valid).toBeTrue();
    });

    it('rejects over-long values', () => {
      fillValid();
      component.form.patchValue({ title: 'x'.repeat(201), friendlyUrl: 'y'.repeat(101) });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(
        jasmine.arrayContaining(['課程名稱不可超過 200 字', '友善網址不可超過 100 字']),
      );
    });

    it('rejects a negative price', () => {
      fillValid();
      component.form.patchValue({ listPrice: -1 });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(component.form.controls.listPrice.hasError('min')).toBeTrue();
    });

    it('treats whitespace-only required text as missing', () => {
      fillValid();
      component.form.patchValue({ courseId: '   ' });
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toContain('簡介代碼為必填');
    });

    it('creates the course with trimmed text, ISO dates and null for blank optional fields', () => {
      service.create.and.callFake((request: CourseRequest) => of({ ...azure, pkid: 4, title: request.title }));
      fillValid();

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        pkid: 0,
        title: 'Docker 入門',
        officialTitle: null,
        courseId: 'DK-100',
        prodCourseId: 'DK100',
        friendlyUrl: 'docker',
        displayOrder: 0,
        partnerPkid: 1,
        courseGroupPkid: null,
        publishStatusPkid: 2,
        scheduleOn: '2026-05-01',
        scheduleOff: '2026-09-30',
        hour: 8,
        listPrice: 6000,
        learningCredit: 1.5,
        material: null,
        objective: null,
        target: null,
        prerequisites: null,
        outline: null,
        towardCertOrExam: null,
        note: null,
        otherInfo: null,
        canRepeat: false,
      });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(router.navigate).toHaveBeenCalledWith(['/courses', 4]);
    });

    it('reports a failed create and stays on the page', () => {
      service.create.and.returnValue(throwError(() => ({ status: 400 })));
      fillValid();

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', detail: '輸入資料有誤' }));
      expect(router.navigate).not.toHaveBeenCalled();
      expect(component.saving()).toBeFalse();
    });

    it('renders a sticky action toolbar with Save and Cancel', () => {
      expectStickyToolbar();
    });

    it('cancel returns to the list', () => {
      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/courses']);
    });
  });

  describe('edit', () => {
    it('loads the course into the form (dates as Date, null group as null)', async () => {
      service.getById.and.returnValue(of({ ...azure, courseGroup: null }));
      await create('1');

      expect(component.isEdit).toBeTrue();
      expect(service.getById).toHaveBeenCalledOnceWith('1');
      expect(el().querySelector('h1')?.textContent).toContain('編輯課程');
      const v = component.form.getRawValue();
      expect(v.title).toBe('Azure 基礎');
      expect(v.officialTitle).toBe('');
      expect(v.partnerPkid).toBe(1);
      expect(v.courseGroupPkid).toBeNull();
      expect(v.publishStatusPkid).toBe(2);
      expect(v.scheduleOn).toEqual(new Date(2026, 0, 1));
      expect(v.scheduleOff).toEqual(new Date(2026, 11, 31));
      expect(v.listPrice).toBe(18000);
      expect(v.canRepeat).toBeTrue();
      expect(v.objective).toBe('學會 Azure');
      expect((el().querySelector('#title') as HTMLInputElement).value).toBe('Azure 基礎');
    });

    it('updates the course (key included) and opens its detail page', async () => {
      await create('1');
      service.update.and.callFake((request: CourseRequest) => of({ ...azure, title: request.title }));
      component.form.patchValue({ title: 'Azure 進階', courseGroupPkid: null });

      submit();

      expect(service.update).toHaveBeenCalledOnceWith(
        jasmine.objectContaining({
          pkid: 1,
          title: 'Azure 進階',
          partnerPkid: 1,
          courseGroupPkid: null,
          scheduleOn: '2026-01-01',
          scheduleOff: '2026-12-31',
          objective: '學會 Azure',
          canRepeat: true,
        }),
      );
      expect(service.create).not.toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/courses', 1]);
    });

    it('shows not-found and hides save when the course does not exist', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await create('99');

      expect(el().querySelector('.load-error')?.textContent).toContain('找不到此課程');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('shows a generic error and hides save when a lookup fails', async () => {
      partners.getLookup.and.returnValue(throwError(() => ({ status: 500 })));
      await create('1');

      expect(el().querySelector('.load-error')?.textContent).toContain('無法載入資料');
      expect(el().querySelector('.save-btn')).toBeNull();
    });

    it('renders a sticky action toolbar with Save and Cancel', async () => {
      await create('1');

      expectStickyToolbar();
    });

    it('cancel returns to the detail page', async () => {
      await create('1');

      component.cancel();

      expect(router.navigate).toHaveBeenCalledWith(['/courses', '1']);
    });
  });

  it('shows the change history badge when editing', async () => {
    await create('1');

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'Course', pkid: 1 });
  });

  it('shows no change history badge when adding', async () => {
    await create();

    expect(auditBadgeTarget(fixture)).toBeNull();
  });
});
