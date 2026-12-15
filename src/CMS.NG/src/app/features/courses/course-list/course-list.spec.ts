import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { CourseGroupService } from '../../course-groups/course-group.service';
import { PartnerService } from '../../partners/partner.service';
import { PublishStatusService } from '../../publish-statuses/publish-status.service';
import { Course } from '../course.model';
import { CourseService } from '../course.service';
import { CourseList, FILTERS_KEY, PAGE_KEY, SORT_KEY } from './course-list';

describe('CourseList', () => {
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
  const cisco: Course = {
    ...azure,
    pkid: 3,
    title: 'CCNA 認證',
    courseId: 'CCNA-1',
    prodCourseId: 'CCNA200',
    displayOrder: 2,
    partner: { pkid: 2, name: 'Cisco' },
    courseGroup: null,
    publishStatus: { pkid: 3, description: '已停用' },
    scheduleOn: '2025-01-01',
    scheduleOff: '2025-12-31',
    hour: 40,
    listPrice: 25000,
    learningCredit: 5,
    canRepeat: false,
  };
  const courses: Course[] = [azure, cisco];
  const empty = {
    keyword: null,
    partnerPkid: null,
    courseGroupPkid: null,
    publishStatusPkid: null,
    canRepeat: null,
    scheduleOnFrom: null,
    scheduleOnTo: null,
    scheduleOffFrom: null,
    scheduleOffTo: null,
  };

  let service: jasmine.SpyObj<CourseService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<CourseList>;
  let component: CourseList;
  let router: Router;

  const route = { snapshot: { queryParamMap: convertToParamMap({}) } };

  const create = (queryParams: Record<string, string> = {}) => {
    route.snapshot.queryParamMap = convertToParamMap(queryParams);
    fixture = TestBed.createComponent(CourseList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const el = () => fixture.nativeElement as HTMLElement;

  const rowTexts = () =>
    Array.from(el().querySelectorAll('tr.course-row')).map((tr) =>
      Array.from(tr.querySelectorAll('td')).map((td) => td.textContent?.trim()),
    );

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<CourseService>('CourseService', ['query', 'delete']);
    service.query.and.returnValue(of(courses));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
    const partners = jasmine.createSpyObj<PartnerService>('PartnerService', ['getLookup']);
    partners.getLookup.and.returnValue(of([{ pkid: 1, name: 'Microsoft' }, { pkid: 2, name: 'Cisco' }]));
    const groups = jasmine.createSpyObj<CourseGroupService>('CourseGroupService', ['getLookup']);
    groups.getLookup.and.returnValue(of([{ pkid: 2, description: 'Cloud 雲端' }]));
    const statuses = jasmine.createSpyObj<PublishStatusService>('PublishStatusService', ['getLookup']);
    statuses.getLookup.and.returnValue(of([{ pkid: 2, description: '已發布' }]));

    await TestBed.configureTestingModule({
      imports: [CourseList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: CourseService, useValue: service },
        { provide: PartnerService, useValue: partners },
        { provide: CourseGroupService, useValue: groups },
        { provide: PublishStatusService, useValue: statuses },
        { provide: MessageService, useValue: messages },
        { provide: ActivatedRoute, useValue: route },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('loads courses on init sorted by display order and renders one row each', () => {
    create();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(component.sortField).toBe('displayOrder');
    expect(rowTexts()).toEqual([
      ['1', '1', 'AZ-900', 'AZ900', 'Azure 基礎', 'Microsoft', 'Cloud 雲端', '已發布', '2026-01-01', '2026-12-31', '24', '18,000', '3.0', '是', ''],
      ['3', '2', 'CCNA-1', 'CCNA200', 'CCNA 認證', 'Cisco', '', '已停用', '2025-01-01', '2025-12-31', '40', '25,000', '5.0', '否', ''],
    ]);
  });

  it('loads the three FK dropdown option lists', () => {
    create();

    expect(component.partnerOptions).toEqual([{ pkid: 1, label: 'Microsoft' }, { pkid: 2, label: 'Cisco' }]);
    expect(component.courseGroupOptions).toEqual([{ pkid: 2, label: 'Cloud 雲端' }]);
    expect(component.publishStatusOptions).toEqual([{ pkid: 2, label: '已發布' }]);
  });

  it('shows the empty message when nothing matches', () => {
    service.query.and.returnValue(of([]));
    create();

    expect(rowTexts()).toEqual([]);
    expect(el().querySelector('td.empty')?.textContent).toContain('查無資料');
  });

  it('reports an error when loading fails', () => {
    service.query.and.returnValue(throwError(() => new Error('boom')));
    create();

    expect(component.courses()).toEqual([]);
    expect(component.loading()).toBeFalse();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error' }));
  });

  it('applies the filters: trims, converts dates to ISO strings, stores them and resets the page', () => {
    create();
    component.onPage({ first: 20, rows: 20 });
    service.query.calls.reset();

    component.openFilters();
    expect(component.filterVisible).toBeTrue();
    component.draftFilters = {
      keyword: '  azure  ',
      partnerPkid: 1,
      courseGroupPkid: 2,
      publishStatusPkid: 2,
      canRepeat: false,
      scheduleOnFrom: new Date(2026, 0, 5),
      scheduleOnTo: new Date(2026, 11, 31),
      scheduleOffFrom: null,
      scheduleOffTo: new Date(2027, 2, 1),
    };
    component.applyFilters();

    const expected = {
      keyword: 'azure',
      partnerPkid: 1,
      courseGroupPkid: 2,
      publishStatusPkid: 2,
      canRepeat: false,
      scheduleOnFrom: '2026-01-05',
      scheduleOnTo: '2026-12-31',
      scheduleOffFrom: null,
      scheduleOffTo: '2027-03-01',
    };
    expect(service.query).toHaveBeenCalledOnceWith(expected);
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual(expected);
    expect(component.first).toBe(0);
    expect(component.filterVisible).toBeFalse();
    expect(component.activeFilterCount).toBe(8);
  });

  it('treats a whitespace-only keyword as no filter', () => {
    create();
    component.draftFilters = { ...component.draftFilters, keyword: '   ' };
    component.applyFilters();

    expect(component.filters).toEqual(empty);
    expect(component.activeFilterCount).toBe(0);
  });

  it('keeps a canRepeat=false filter active (false is a value, not "no filter")', () => {
    create();
    component.draftFilters = { ...component.draftFilters, canRepeat: false };
    component.applyFilters();

    expect(component.filters.canRepeat).toBeFalse();
    expect(component.activeFilterCount).toBe(1);
  });

  it('clears filters and reloads', () => {
    create();
    component.draftFilters = { ...component.draftFilters, keyword: 'azure' };
    component.applyFilters();
    service.query.calls.reset();

    component.clearFilters();

    expect(service.query).toHaveBeenCalledOnceWith(empty);
    expect(component.activeFilterCount).toBe(0);
  });

  it('restores saved filters, sort and page from session storage', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ keyword: 'cisco', partnerPkid: 2 }));
    sessionStorage.setItem(SORT_KEY, JSON.stringify({ field: 'partner.name', order: -1 }));
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: 50, rows: 50 }));
    create();

    expect(service.query).toHaveBeenCalledOnceWith({ ...empty, keyword: 'cisco', partnerPkid: 2 });
    expect(component.sortField).toBe('partner.name');
    expect(component.sortOrder).toBe(-1);
    expect(component.first).toBe(50);
    expect(component.rows).toBe(50);
  });

  it('uses partnerPkid / courseGroupPkid / publishStatusPkid query params as the filter', () => {
    sessionStorage.setItem(FILTERS_KEY, JSON.stringify({ keyword: 'old' }));
    create({ courseGroupPkid: '2', partnerPkid: 'abc' });

    expect(service.query).toHaveBeenCalledOnceWith({ ...empty, courseGroupPkid: 2 });
    expect(JSON.parse(sessionStorage.getItem(FILTERS_KEY)!)).toEqual({ ...empty, courseGroupPkid: 2 });
  });

  it('stores sort and page changes', () => {
    create();

    component.onSort({ field: 'title', order: -1 });
    expect(JSON.parse(sessionStorage.getItem(SORT_KEY)!)).toEqual({ field: 'title', order: -1 });
    expect(component.first).toBe(0);

    component.onPage({ first: 50, rows: 50 });
    expect(JSON.parse(sessionStorage.getItem(PAGE_KEY)!)).toEqual({ first: 50, rows: 50 });
  });

  it('navigates to add, view and edit pages', () => {
    create();

    (el().querySelector('.add-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/courses', 'new']);

    (el().querySelector('tr.course-row .view-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/courses', 1]);

    (el().querySelector('tr.course-row .edit-btn button') as HTMLButtonElement).click();
    expect(router.navigate).toHaveBeenCalledWith(['/courses', 1, 'edit']);
  });

  it('asks for confirmation with the pkid and title before deleting', () => {
    create();
    const confirm = spyConfirm();

    (el().querySelector('tr.course-row .delete-btn button') as HTMLButtonElement).click();

    const options = confirm.calls.mostRecent().args[0] as Confirmation;
    expect(options.message).toBe('確定要刪除主代碼 <b>1</b>「Azure 基礎」？');
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('escapes HTML in the title shown in the confirmation', () => {
    create();
    const confirm = spyConfirm();

    component.confirmDelete({ ...azure, title: '<img src=x>' });

    expect((confirm.calls.mostRecent().args[0] as Confirmation).message).toContain('&lt;img src=x&gt;');
  });

  it('deletes on accept, reports success and reloads', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(of(undefined));
    service.query.calls.reset();

    component.confirmDelete(cisco);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(service.delete).toHaveBeenCalledOnceWith(3);
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
    expect(service.query).toHaveBeenCalledTimes(1);
  });

  it('explains a 409 when the course is still referenced', () => {
    create();
    const confirm = spyConfirm();
    service.delete.and.returnValue(throwError(() => ({ status: 409 })));

    component.confirmDelete(azure);
    (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

    expect(messages.add).toHaveBeenCalledWith(
      jasmine.objectContaining({
        severity: 'error',
        detail: '此課程仍有常見問題、相關連結、熱門課程、認證或職務類別資料，無法刪除',
      }),
    );
  });
});
