import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { Partner } from '../partner.model';
import { PartnerService } from '../partner.service';
import { PartnerDetail } from './partner-detail';

describe('PartnerDetail', () => {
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
  let fixture: ComponentFixture<PartnerDetail>;
  let router: Router;

  const field = (name: string) =>
    (fixture.nativeElement as HTMLElement).querySelector(`[data-field="${name}"]`)?.textContent?.trim();

  const create = () => {
    fixture = TestBed.createComponent(PartnerDetail);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<PartnerService>('PartnerService', ['getById']);
    service.getById.and.returnValue(of(microsoft));

    await TestBed.configureTestingModule({
      imports: [PartnerDetail],
      providers: [
        provideRouter([]),
        provideRowAuditStub(),
        { provide: PartnerService, useValue: service },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '1' }) } } },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  it('loads the partner named in the route and shows every field', () => {
    create();

    expect(service.getById).toHaveBeenCalledOnceWith('1');
    expect(field('pkid')).toBe('1');
    expect(field('name')).toBe('Microsoft');
    expect(field('appKey')).toBe('MS');
    expect(field('nameOnPartnerMenu')).toBe('微軟 Microsoft');
    expect(field('nameOnCourseDetailPage')).toBe('微軟');
    expect(field('displayOrder')).toBe('2');
    expect(field('imageFilename')).toBe('ms.png');
    expect(field('courseCount')).toBe('4');
    expect(field('certificationCount')).toBe('2');
    expect(field('partnerCourseGroupCount')).toBe('1');
  });

  it('shows a dash when there is no image file name', () => {
    service.getById.and.returnValue(of({ ...microsoft, imageFilename: null }));
    create();

    expect(field('imageFilename')).toBe('—');
  });

  it('shows a not-found message and no edit button when the partner is missing', () => {
    service.getById.and.returnValue(throwError(() => ({ status: 404 })));
    create();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.not-found')?.textContent).toContain('找不到此合作廠商');
    expect(el.querySelector('.edit-btn')).toBeNull();
  });

  it('navigates to the edit page', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.edit-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/partners', 1, 'edit']);
  });

  it('navigates back to the list', () => {
    create();

    ((fixture.nativeElement as HTMLElement).querySelector('.back-btn button') as HTMLButtonElement).click();

    expect(router.navigate).toHaveBeenCalledWith(['/partners']);
  });

  it('shows the change history badge of this record in the toolbar', () => {
    create();

    expect(auditBadgeTarget(fixture)).toEqual({ tableName: 'Partner', pkid: 1 });
  });
});
