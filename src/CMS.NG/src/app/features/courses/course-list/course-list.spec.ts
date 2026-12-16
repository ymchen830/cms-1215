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
    service = jasmine.createSpyObj<CourseService>('CourseService', ['query', 'delete', 'update']);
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

  describe('inline editing', () => {
    const COL = { pkid: 0, displayOrder: 1, courseId: 2, prodCourseId: 3, title: 4, partner: 5, group: 6, status: 7, on: 8, off: 9, hour: 10, price: 11, credit: 12, repeat: 13 };

    const cell = (col: number, row = 0) =>
      el().querySelectorAll('tr.course-row')[row].querySelectorAll('td')[col] as HTMLTableCellElement;
    const editor = (col: number, row = 0) => cell(col, row).querySelector('input') as HTMLInputElement | null;
    const dblclick = (col: number, row = 0) => {
      cell(col, row).dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      fixture.detectChanges();
    };
    const type = (input: HTMLInputElement, value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    const blur = (input: HTMLInputElement) => {
      input.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
    };
    const lastRequest = () => service.update.calls.mostRecent().args[0];
    type Field = Parameters<CourseList['startEdit']>[1];

    beforeEach(() => {
      service.update.and.callFake((r) => of({ ...azure, ...r, partner: azure.partner, courseGroup: azure.courseGroup, publishStatus: azure.publishStatus } as Course));
      create();
    });

    describe('entering edit mode', () => {
      it('double-click opens an editor', async () => {
        dblclick(COL.title);
        await fixture.whenStable();

        expect(editor(COL.title)).not.toBeNull();
        expect(editor(COL.title)!.value).toBe('Azure 基礎');
      });

      it('single click does not open an editor', () => {
        cell(COL.title).click();
        fixture.detectChanges();

        expect(editor(COL.title)).toBeNull();
        expect(component.editing()).toBeNull();
      });

      it('uses a matching editor per column', () => {
        dblclick(COL.displayOrder);
        expect(cell(COL.displayOrder).querySelector('p-inputnumber')).not.toBeNull();
        component.cancelEdit();
        dblclick(COL.on);
        expect(cell(COL.on).querySelector('p-datepicker')).not.toBeNull();
        component.cancelEdit();
        dblclick(COL.status);
        expect(cell(COL.status).querySelector('p-select')).not.toBeNull();
        component.cancelEdit();
        dblclick(COL.repeat);
        expect(cell(COL.repeat).querySelector('p-checkbox')).not.toBeNull();
        component.cancelEdit();
        dblclick(COL.courseId);
        expect(editor(COL.courseId)).not.toBeNull();
      });

      it('cannot edit 主代碼, 原廠 and 課程群組', () => {
        for (const col of [COL.pkid, COL.partner, COL.group]) {
          dblclick(col);
          expect(component.editing()).toBeNull();
          expect(cell(col).querySelector('input, p-select, p-inputnumber, p-datepicker')).toBeNull();
        }
        expect(cell(COL.pkid).textContent!.trim()).toBe('1');
      });

      it('rejects read-only fields even when called directly', () => {
        component.startEdit(azure, 'pkid' as never);
        component.startEdit(azure, 'partner' as never);
        component.startEdit(azure, 'courseGroup' as never);

        expect(component.editing()).toBeNull();
      });
    });

    describe('saving on blur', () => {
      it('calls update with the full row and the new value', () => {
        dblclick(COL.title);
        type(editor(COL.title)!, '  Azure 進階  ');
        blur(editor(COL.title)!);

        expect(service.update).toHaveBeenCalledTimes(1);
        expect(lastRequest()).toEqual(
          jasmine.objectContaining({
            pkid: 1,
            title: 'Azure 進階',
            courseId: 'AZ-900',
            partnerPkid: 1,
            courseGroupPkid: 2,
            publishStatusPkid: 2,
            scheduleOn: '2026-01-01',
            scheduleOff: '2026-12-31',
            hour: 24,
            listPrice: 18000,
            learningCredit: 3,
            canRepeat: true,
          }),
        );
        expect(component.editing()).toBeNull();
        expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      });

      it('keeps a course without a group as null', () => {
        component.startEdit(cisco, 'title');
        component.draft = 'CCNA 新版';
        component.commitEdit();

        expect(lastRequest().courseGroupPkid).toBeNull();
        expect(lastRequest().pkid).toBe(3);
      });

      it('does not call update when nothing changed', () => {
        dblclick(COL.title);
        blur(editor(COL.title)!);

        expect(service.update).not.toHaveBeenCalled();
        expect(component.editing()).toBeNull();
      });

      it('saves each editable type', () => {
        const save = (field: Field, value: unknown) => {
          component.startEdit(azure, field);
          component.draft = value as never;
          component.commitEdit();
          return lastRequest();
        };

        expect(save('displayOrder', 7).displayOrder).toBe(7);
        expect(save('courseId', 'AZ-104').courseId).toBe('AZ-104');
        expect(save('prodCourseId', 'AZ104').prodCourseId).toBe('AZ104');
        expect(save('scheduleOn', new Date(2026, 1, 3)).scheduleOn).toBe('2026-02-03');
        expect(save('scheduleOff', new Date(2027, 0, 9)).scheduleOff).toBe('2027-01-09');
        expect(save('hour', 8).hour).toBe(8);
        expect(save('listPrice', 0).listPrice).toBe(0);
        expect(save('learningCredit', 1.5).learningCredit).toBe(1.5);
        expect(save('canRepeat', false).canRepeat).toBeFalse();
        expect(save('publishStatus', 3).publishStatusPkid).toBe(3);
      });

      it('Enter blurs the editor, which saves', () => {
        dblclick(COL.title);
        const input = editor(COL.title)!;
        input.focus();
        type(input, 'Azure 進階');
        input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
        fixture.detectChanges();

        expect(service.update).toHaveBeenCalledTimes(1);
      });

      it('Escape cancels without saving', () => {
        dblclick(COL.title);
        const input = editor(COL.title)!;
        type(input, 'changed');
        input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
        fixture.detectChanges();

        expect(service.update).not.toHaveBeenCalled();
        expect(component.editing()).toBeNull();
        expect(cell(COL.title).textContent!.trim()).toBe('Azure 基礎');
      });

      it('shows the saved value in the cell', () => {
        dblclick(COL.title);
        type(editor(COL.title)!, 'Azure 進階');
        blur(editor(COL.title)!);

        expect(cell(COL.title).textContent!.trim()).toBe('Azure 進階');
      });
    });

    describe('validation', () => {
      const attempt = (field: Field, value: unknown, course: Course = azure) => {
        component.startEdit(course, field);
        component.draft = value as never;
        component.commitEdit();
      };
      const expectBlocked = (message?: string) => {
        expect(service.update).not.toHaveBeenCalled();
        expect(component.editing()).not.toBeNull();
        expect(component.editError()).toBeTruthy();
        if (message) {
          expect(component.editError()).toBe(message);
        }
      };

      it('shows the error inline and stays in edit mode', () => {
        dblclick(COL.title);
        type(editor(COL.title)!, '   ');
        blur(editor(COL.title)!);

        expect(service.update).not.toHaveBeenCalled();
        expect(editor(COL.title)).not.toBeNull();
        expect(cell(COL.title).querySelector('.cell-error')?.textContent).toContain('課程名稱為必填');
      });

      for (const [field, label] of [['title', '課程名稱'], ['courseId', '簡介代碼'], ['prodCourseId', '科目代碼']] as const) {
        it(`${label} cannot be cleared`, () => {
          attempt(field, '');
          expectBlocked(`${label}為必填`);
        });
      }

      it('rejects over-long text', () => {
        attempt('courseId', 'x'.repeat(51));
        expectBlocked();
      });

      it('requires 顯示順序, 時數, 定價 and 點數', () => {
        for (const field of ['displayOrder', 'hour', 'listPrice', 'learningCredit'] as const) {
          attempt(field, null);
          expectBlocked();
          component.cancelEdit();
        }
      });

      for (const [field, label] of [['hour', '時數'], ['listPrice', '定價'], ['learningCredit', '點數']] as const) {
        it(`${label} must be a non-negative number`, () => {
          attempt(field, -1);
          expectBlocked(`${label}不可小於 0`);
          component.cancelEdit();
          attempt(field, 'abc');
          expectBlocked(`${label}必須為有效數字`);
          component.cancelEdit();
          attempt(field, Number.NaN);
          expectBlocked();
        });

        it(`${label} accepts 0`, () => {
          attempt(field, 0);
          expect(service.update).toHaveBeenCalledTimes(1);
        });
      }

      it('requires whole numbers for 時數', () => {
        attempt('hour', 1.5);
        expectBlocked('時數必須為整數');
      });

      it('dates are required and must be valid', () => {
        attempt('scheduleOn', null);
        expectBlocked('上架日期為必填');
        component.cancelEdit();
        attempt('scheduleOff', new Date('not a date'));
        expectBlocked('下架日期必須為有效日期');
      });

      it('上架日期 must not be after 下架日期', () => {
        attempt('scheduleOn', new Date(2027, 0, 1));
        expectBlocked('上架日期不可晚於下架日期');
        component.cancelEdit();
        attempt('scheduleOff', new Date(2025, 11, 31));
        expectBlocked('上架日期不可晚於下架日期');
      });

      it('上架日期 equal to 下架日期 is allowed', () => {
        attempt('scheduleOn', new Date(2026, 11, 31));
        expect(service.update).toHaveBeenCalledTimes(1);
      });

      it('the next valid blur clears the error and saves', () => {
        attempt('hour', -5);
        expectBlocked();

        component.draft = 12;
        component.commitEdit();

        expect(component.editError()).toBeNull();
        expect(component.editing()).toBeNull();
        expect(lastRequest().hour).toBe(12);
      });

      it('another cell cannot be opened while an invalid edit is pending', () => {
        attempt('hour', -5);
        component.startEdit(azure, 'title');

        expect(component.editing()?.field).toBe('hour');
      });
    });

    describe('failed save', () => {
      it('reverts the cell and reports the error', () => {
        service.update.and.returnValue(throwError(() => ({ status: 400 })));
        dblclick(COL.title);
        type(editor(COL.title)!, 'Azure 進階');
        blur(editor(COL.title)!);

        expect(cell(COL.title).textContent!.trim()).toBe('Azure 基礎');
        expect(component.courses()[0]).toEqual(azure);
        expect(component.editing()).toBeNull();
        expect(messages.add).toHaveBeenCalledWith(
          jasmine.objectContaining({ severity: 'error', summary: '儲存失敗', detail: '輸入資料有誤' }),
        );
      });

      it('reverts a dropdown change', () => {
        service.update.and.returnValue(throwError(() => ({ status: 500 })));
        component.publishStatusOptions = [{ pkid: 2, label: '已發布' }, { pkid: 3, label: '已停用' }];
        component.startEdit(azure, 'publishStatus');
        component.draft = 3;
        component.commitEdit();

        expect(component.courses()[0].publishStatus).toEqual({ pkid: 2, description: '已發布' });
        expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ detail: '無法儲存課程資料' }));
      });

      it('reloads the list when the course no longer exists', () => {
        service.update.and.returnValue(throwError(() => ({ status: 404 })));
        service.query.calls.reset();
        component.startEdit(azure, 'hour');
        component.draft = 5;
        component.commitEdit();

        expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ detail: '找不到此課程' }));
        expect(service.query).toHaveBeenCalledTimes(1);
      });
    });
  });
});
