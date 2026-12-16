import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { CourseGroup } from '../course-group.model';
import { CourseGroupService } from '../course-group.service';
import { CourseGroupDetail } from './course-group-detail';

describe('CourseGroupDetail', () => {
  const programming: CourseGroup = { pkid: 1, description: 'Programming', courseCount: 5, partnerCourseGroupCount: 1 };

  let service: jasmine.SpyObj<CourseGroupService>;
  let fixture: ComponentFixture<CourseGroupDetail>;
  let router: Router;

  const field = (name: string) =>
    (fixture.nativeElement as HTMLElement).querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(CourseGroupDetail);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<CourseGroupService>('CourseGroupService', ['getById']);
    service.getById.and.returnValue(of(programming));

    await TestBed.configureTestingModule({
      imports: [CourseGroupDetail],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: CourseGroupService, useValue: service },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '1' }) } } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  it('loads the course group named in the route and shows every field', () => {
    create();

    expect(service.getById).toHaveBeenCalledOnceWith('1');
    expect(field('pkid')).toBe('1');
    expect(field('description')).toBe('Programming');
    expect(field('courseCount')).toBe('5');
    expect(field('partnerCourseGroupCount')).toBe('1');
  });

  it('shows a not-found message and no edit button when the course group is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.not-found')?.textContent).toContain('找不到此課程群組');
    expect(el.querySelector('.edit-btn')).toBeNull();
  });

  it('navigates to the edit page', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.edit-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/course-groups', 1, 'edit']);
  });

  it('navigates back to the list', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.back-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/course-groups']);
  });

  it('shows the change history badge of this record in the toolbar', () => {
    create();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'CourseGroup', pkid: 1 });
  });
});
