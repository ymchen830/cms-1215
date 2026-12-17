import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import jsQR from 'jsqr';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { Course } from '../course.model';
import { CoursePrintSheet } from '../course-print-sheet/course-print-sheet';
import { CourseService } from '../course.service';
import { CourseDetail } from './course-detail';

describe('CourseDetail', () => {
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
  let fixture: ComponentFixture<CourseDetail>;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;
  const field = (name: string) => el().querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(CourseDetail);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<CourseService>('CourseService', ['getById']);
    service.getById.and.returnValue(of(azure));

    await TestBed.configureTestingModule({
      imports: [CourseDetail],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: CourseService, useValue: service },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '1' }) } } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  it('loads the course named in the route and shows every field', () => {
    create();

    expect(service.getById).toHaveBeenCalledOnceWith('1');
    expect(field('pkid')).toBe('1');
    expect(field('title')).toBe('Azure 基礎');
    expect(field('courseId')).toBe('AZ-900');
    expect(field('prodCourseId')).toBe('AZ900');
    expect(field('friendlyUrl')).toBe('azure-fundamentals');
    expect(field('displayOrder')).toBe('1');
    expect(field('partner')).toBe('Microsoft');
    expect(field('courseGroup')).toBe('Cloud 雲端');
    expect(field('publishStatus')).toBe('已發布');
    expect(field('canRepeat')).toBe('是');
    expect(field('scheduleOn')).toBe('2026-01-01');
    expect(field('scheduleOff')).toBe('2026-12-31');
    expect(field('hour')).toBe('24');
    expect(field('listPrice')).toBe('18,000');
    expect(field('learningCredit')).toBe('3.0');
    expect(field('objective')).toBe('學會 Azure');
    expect(field('faqCount')).toBe('2');
    expect(field('hotCourseCount')).toBe('1');
    expect(field('jobCategoryCount')).toBe('3');
  });

  it('links to the partner, course group and publish status', () => {
    create();

    const hrefs = Array.from(el().querySelectorAll('dd a')).map((a) => a.getAttribute('href'));
    expect(hrefs).toEqual(['/partners/1', '/course-groups/2', '/publish-statuses/2']);
  });

  it('shows no course group (and no link) when the course has none', () => {
    service.getById.and.returnValue(of({ ...azure, courseGroup: null }));
    create();

    expect(field('courseGroup')).toBe('');
    expect(el().querySelector('[data-field="courseGroup"] a')).toBeNull();
  });

  it('shows a not-found message and no edit button when the course is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    expect(el().querySelector('.not-found')?.textContent).toContain('找不到此課程');
    expect(el().querySelector('.edit-btn')).toBeNull();
  });

  describe('QR code', () => {
    const decode = async (src: string): Promise<string | undefined> => {
      const img = new Image();
      img.src = src;
      await img.decode();
      const canvas = document.createElement('canvas');
      canvas.width = img.width;
      canvas.height = img.height;
      const ctx = canvas.getContext('2d')!;
      ctx.drawImage(img, 0, 0);
      const data = ctx.getImageData(0, 0, canvas.width, canvas.height);
      return jsQR(data.data, data.width, data.height)?.data;
    };

    const createWithQr = async () => {
      create();
      await fixture.whenStable();
      fixture.detectChanges();
    };

    it('encodes the course page URL built from pkid and courseId', async () => {
      await createWithQr();

      const img = el().querySelector('.qr-image') as HTMLImageElement;
      expect(await decode(img.src)).toBe('https://www.uuu.com.tw/Course/Show/1/AZ-900');
    });

    it('shows the courseId as the QR code title', async () => {
      await createWithQr();

      expect(el().querySelector('.qr-title')?.textContent?.trim()).toBe('AZ-900');
      expect(el().querySelector('.qr-image')?.getAttribute('title')).toBe('AZ-900');
    });

    it('downloads the QR code as a PNG named after the courseId', async () => {
      await createWithQr();
      let anchor: HTMLAnchorElement | undefined;
      spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) {
        anchor = this;
      });

      (el().querySelector('.qr-download-btn button') as HTMLButtonElement).click();

      expect(anchor?.download).toBe('AZ-900.png');
      expect(anchor?.href.startsWith('data:image/png;base64,')).toBeTrue();
      expect(await decode(anchor!.href)).toBe('https://www.uuu.com.tw/Course/Show/1/AZ-900');
    });

    it('shows no QR code when the course is missing', async () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      await createWithQr();

      expect(el().querySelector('.qr-image')).toBeNull();
    });
  });

  it('navigates to the edit page', () => {
    create();

    (el().querySelector('.edit-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/courses', 1, 'edit']);
  });

  it('navigates back to the list', () => {
    create();

    (el().querySelector('.back-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/courses']);
  });

  describe('print / save as PDF', () => {
    it('shows the print button once the course is loaded', () => {
      create();

      expect(el().querySelector('.print-btn')).not.toBeNull();
    });

    it('shows no print button while loading', () => {
      service.getById.and.returnValue(new Subject<Course>());
      create();

      expect(el().querySelector('.print-btn')).toBeNull();
    });

    it('shows no print button when the course is missing', () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      create();

      expect(el().querySelector('.print-btn')).toBeNull();
    });

    it('opens the browser print dialog', () => {
      create();
      const print = spyOn(window, 'print');

      (el().querySelector('.print-btn button') as HTMLButtonElement).click();

      expect(print).toHaveBeenCalledTimes(1);
    });

    it('hands the course, its QR code and the load time to the print sheet', async () => {
      jasmine.clock().install();
      try {
        jasmine.clock().mockDate(new Date(2026, 11, 17, 9, 5));
        create();
      } finally {
        jasmine.clock().uninstall();
      }
      await fixture.whenStable();
      fixture.detectChanges();

      const sheet = fixture.debugElement.query(By.directive(CoursePrintSheet)).componentInstance as CoursePrintSheet;
      expect(sheet.course()).toEqual(azure);
      expect(sheet.qrDataUrl()).toBe(fixture.componentInstance.qrDataUrl());
      expect(sheet.qrDataUrl()).toMatch(/^data:image\/png;base64,/);
      expect(sheet.loadedAt()).toEqual(new Date(2026, 11, 17, 9, 5));
    });

    it('renders no print sheet when the course is missing', () => {
      service.getById.and.returnValue(throwError(() => ({ status: 404 })));
      create();

      expect(fixture.debugElement.query(By.directive(CoursePrintSheet))).toBeNull();
    });
  });

  it('shows the change history badge of this record in the toolbar', () => {
    create();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'Course', pkid: 1 });
  });
});
