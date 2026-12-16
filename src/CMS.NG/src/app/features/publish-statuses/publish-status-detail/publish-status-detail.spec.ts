import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { PublishStatus } from '../publish-status.model';
import { PublishStatusService } from '../publish-status.service';
import { PublishStatusDetail } from './publish-status-detail';

describe('PublishStatusDetail', () => {
  const published: PublishStatus = {
    pkid: 2,
    description: '已發布',
    isDraft: false,
    isPublished: true,
    isDiscontinued: false,
    courseCount: 5,
    promotion2Count: 3,
  };

  let service: jasmine.SpyObj<PublishStatusService>;
  let fixture: ComponentFixture<PublishStatusDetail>;
  let router: Router;

  const field = (name: string) =>
    (fixture.nativeElement as HTMLElement).querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(PublishStatusDetail);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<PublishStatusService>('PublishStatusService', ['getById']);
    service.getById.and.returnValue(of(published));

    await TestBed.configureTestingModule({
      imports: [PublishStatusDetail],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: PublishStatusService, useValue: service },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '2' }) } } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  it('loads the status named in the route and shows every field', () => {
    create();

    expect(service.getById).toHaveBeenCalledOnceWith('2');
    expect(field('pkid')).toBe('2');
    expect(field('description')).toBe('已發布');
    expect(field('isDraft')).toBe('否');
    expect(field('isPublished')).toBe('是');
    expect(field('isDiscontinued')).toBe('否');
    expect(field('courseCount')).toBe('5');
    expect(field('promotion2Count')).toBe('3');
  });

  it('shows a not-found message and no edit button when the status is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.not-found')?.textContent).toContain('找不到此發布狀態');
    expect(el.querySelector('.edit-btn')).toBeNull();
  });

  it('navigates to the edit page', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.edit-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses', 2, 'edit']);
  });

  it('navigates back to the list', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.back-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/publish-statuses']);
  });

  it('shows the change history badge of this record in the toolbar', () => {
    create();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'PublishStatus', pkid: 2 });
  });
});
