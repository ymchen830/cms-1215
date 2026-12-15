import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { Course } from '../course.model';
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
});
