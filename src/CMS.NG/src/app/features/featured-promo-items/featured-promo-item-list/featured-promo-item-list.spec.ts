import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { DatePicker } from 'primeng/datepicker';
import { Subject, of, throwError } from 'rxjs';
import { provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import { formatDate } from '../../courses/course-date';
import { FeaturedPromoItemForm } from '../featured-promo-item-form/featured-promo-item-form';
import { mondayOf } from '../featured-promo-item-week';
import { FeaturedPromoItem, Promotion2Lookup, TrainingCenterLookup } from '../featured-promo-item.model';
import { FeaturedPromoItemService } from '../featured-promo-item.service';
import { FILTERS_KEY, FeaturedPromoItemList } from './featured-promo-item-list';

describe('FeaturedPromoItemList', () => {
  const centers: TrainingCenterLookup[] = [
    { pkid: 2, name: '台北' },
    { pkid: 3, name: '新竹' },
    { pkid: 1, name: '台中' },
  ];
  const skill: Promotion2Lookup = {
    pkid: 1,
    promoCode: '20251204_SkillTrainAI',
    topic: '成為能AI協作的程式設計師',
    description: '轉職就業養成班',
  };
  const google: Promotion2Lookup = {
    pkid: 2,
    promoCode: '251211_GoogleAI',
    topic: 'Google AI工具一次掌握',
    description: '不需技術基礎',
  };
  const build = (pkid: number, scheduleOn: string, slot: number, promotion: Promotion2Lookup): FeaturedPromoItem => ({
    pkid,
    scheduleOn,
    slot,
    topic: promotion.topic,
    description: promotion.description,
    trainingCenter: centers[0],
    promotion,
  });
  // Week 2026-03-16 (Mon) .. 2026-03-22 (Sun).
  const monSlot1 = build(1, '2026-03-16', 1, skill);
  const monSlot2 = build(2, '2026-03-16', 2, google);
  const sunSlot3 = build(3, '2026-03-22', 3, skill);
  const items = [monSlot1, monSlot2, sunSlot3];

  let service: jasmine.SpyObj<FeaturedPromoItemService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<FeaturedPromoItemList>;
  let component: FeaturedPromoItemList;

  /** Creates the page on the week of 2026-03-16 (restored from session storage) unless told otherwise. */
  const create = (saved: object | null = { trainingCenterPkid: null, weekOf: '2026-03-16' }) => {
    if (saved) {
      sessionStorage.setItem(FILTERS_KEY, JSON.stringify(saved));
    }
    fixture = TestBed.createComponent(FeaturedPromoItemList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  };

  const el = () => fixture.nativeElement as HTMLElement;
  const text = (node: Element | null | undefined) => node?.textContent?.trim() ?? '';
  const tabs = () => Array.from(el().querySelectorAll<HTMLElement>('p-tab'));
  const dayHeaders = () => Array.from(el().querySelectorAll('.day-header')).map(text);
  const day = (index: number) => el().querySelectorAll<HTMLElement>('section.day')[index];
  const rows = (dayIndex: number) => Array.from(day(dayIndex).querySelectorAll<HTMLElement>('.slot-row'));
  const cells = (row: HTMLElement) =>
    [row.querySelector('.slot-no'), ...Array.from(row.querySelectorAll('.cell'))].map(text);
  const button = (row: HTMLElement, cls: string) => row.querySelector<HTMLButtonElement>(`.${cls} button`);
  const click = (target: HTMLElement | null) => {
    target!.click();
    fixture.detectChanges();
  };
  const savedFilters = () => JSON.parse(sessionStorage.getItem(FILTERS_KEY) ?? 'null');

  const spyConfirm = () => {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    return spyOn(confirmation, 'confirm').and.returnValue(confirmation);
  };

  beforeEach(async () => {
    sessionStorage.clear();
    service = jasmine.createSpyObj<FeaturedPromoItemService>('FeaturedPromoItemService', [
      'query',
      'getTrainingCenters',
      'moveUp',
      'moveDown',
      'delete',
      'create',
      'update',
      'searchPromotions',
    ]);
    service.getTrainingCenters.and.returnValue(of(centers));
    service.query.and.returnValue(of(items));
    service.searchPromotions.and.returnValue(of([]));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);

    await TestBed.configureTestingModule({
      imports: [FeaturedPromoItemList],
      providers: [
        provideNoopAnimations(),
        provideRowAuditStub(),
        { provide: FeaturedPromoItemService, useValue: service },
        { provide: MessageService, useValue: messages },
      ],
    }).compileComponents();
  });

  afterEach(() => sessionStorage.clear());

  // ---------- TrainingCenter tabs ----------

  describe('training center tabs', () => {
    it('shows one tab per training center, labelled with its name, in lookup order', () => {
      create();

      expect(tabs().map(text)).toEqual(['台北', '新竹', '台中']);
    });

    it('activates the first tab and filters by its pkid', () => {
      create();

      expect(component.centerPkid()).toBe(2);
      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2026-03-16' });
      expect(tabs()[0].getAttribute('data-p-active')).toBe('true');
    });

    it('clicking a tab filters by that training center and keeps the week', () => {
      create();
      service.query.calls.reset();
      service.query.and.returnValue(of([]));

      click(tabs()[1]);

      expect(component.centerPkid()).toBe(3);
      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 3, weekOf: '2026-03-16' });
      expect(savedFilters()).toEqual({ trainingCenterPkid: 3, weekOf: '2026-03-16' });
      expect(el().querySelectorAll('.slot-row.empty-slot').length).toBe(21);
    });

    it('activating the current tab again does not reload', () => {
      create();
      service.query.calls.reset();

      component.selectCenter(2);

      expect(service.query).not.toHaveBeenCalled();
    });

    it('restores the saved tab', () => {
      create({ trainingCenterPkid: 1, weekOf: '2026-03-16' });

      expect(component.centerPkid()).toBe(1);
      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 1, weekOf: '2026-03-16' });
    });

    it('falls back to the first tab when the saved training center is gone', () => {
      create({ trainingCenterPkid: 99, weekOf: '2026-03-16' });

      expect(component.centerPkid()).toBe(2);
    });

    it('ignores the response of a tab that is no longer active', () => {
      const slow = new Subject<FeaturedPromoItem[]>();
      service.query.and.returnValue(slow);
      create();
      service.query.and.returnValue(of([]));

      component.selectCenter(3);
      slow.next(items);
      fixture.detectChanges();

      expect(component.items()).toEqual([]);
    });

    it('shows an error instead of the schedule when the training centers cannot be loaded', () => {
      service.getTrainingCenters.and.returnValue(throwError(() => ({ status: 500 })));
      create();

      expect(text(el().querySelector('.load-error'))).toBe('無法載入訓練中心資料');
      expect(el().querySelector('section.day')).toBeNull();
      expect(service.query).not.toHaveBeenCalled();
    });

    it('says so when there is no training center', () => {
      service.getTrainingCenters.and.returnValue(of([]));
      create();

      expect(text(el().querySelector('.empty'))).toBe('尚無訓練中心資料');
      expect(service.query).not.toHaveBeenCalled();
    });
  });

  // ---------- One-week ScheduleOn filter ----------

  describe('week', () => {
    it('defaults to the current Monday-Sunday week', () => {
      create(null);

      const monday = formatDate(mondayOf(new Date()));
      expect(formatDate(component.weekStart())).toBe(monday);
      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: monday });
    });

    it('shows the week range and one section per day, Monday to Sunday', () => {
      create();

      expect(text(el().querySelector('.week-label'))).toBe('2026/3/16 -- 3/22');
      expect(dayHeaders()).toEqual([
        '3/16 (一)',
        '3/17 (二)',
        '3/18 (三)',
        '3/19 (四)',
        '3/20 (五)',
        '3/21 (六)',
        '3/22 (日)',
      ]);
    });

    it('snaps a saved mid-week day to its Monday', () => {
      create({ trainingCenterPkid: 2, weekOf: '2026-03-19' });

      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2026-03-16' });
    });

    it('next week filters ScheduleOn by the following week', () => {
      create();
      service.query.calls.reset();

      click(el().querySelector('.next-week-btn button'));

      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2026-03-23' });
      expect(text(el().querySelector('.week-label'))).toBe('2026/3/23 -- 3/29');
      expect(dayHeaders()[0]).toBe('3/23 (一)');
      expect(savedFilters()).toEqual({ trainingCenterPkid: 2, weekOf: '2026-03-23' });
    });

    it('previous week filters ScheduleOn by the preceding week', () => {
      create();
      service.query.calls.reset();

      click(el().querySelector('.prev-week-btn button'));

      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2026-03-09' });
      expect(text(el().querySelector('.week-label'))).toBe('2026/3/9 -- 3/15');
    });

    it('this-week returns to the current week', () => {
      create();
      service.query.calls.reset();

      click(el().querySelector('.this-week-btn button'));

      expect(service.query).toHaveBeenCalledOnceWith({
        trainingCenterPkid: 2,
        weekOf: formatDate(mondayOf(new Date())),
      });
    });

    it('picking any day in the calendar jumps to its Monday-Sunday week', async () => {
      create();
      service.query.calls.reset();
      const picker = fixture.debugElement.query(By.directive(DatePicker)).componentInstance as DatePicker;

      picker.onSelect.emit(new Date(2027, 5, 13)); // Sunday
      fixture.detectChanges();
      await fixture.whenStable();

      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2027-06-07' });
      expect(text(el().querySelector('.week-label'))).toBe('2027/6/7 -- 6/13');
      expect(savedFilters()).toEqual({ trainingCenterPkid: 2, weekOf: '2027-06-07' });
      expect(el().querySelector<HTMLInputElement>('#goToDate')!.value).toBe('2027/06/07');
    });

    it('the calendar follows the previous / next week buttons', async () => {
      create();
      click(el().querySelector('.next-week-btn button'));
      await fixture.whenStable();

      expect(el().querySelector<HTMLInputElement>('#goToDate')!.value).toBe('2026/03/23');
    });

    it('only places items of the shown week', () => {
      service.query.and.returnValue(of([...items, build(9, '2026-03-23', 1, google)]));
      create();

      expect(el().querySelectorAll('.slot-row:not(.empty-slot)').length).toBe(3);
    });
  });

  // ---------- Slots and columns ----------

  describe('slots', () => {
    beforeEach(() => create());

    it('shows slots 1, 2 and 3 for every day', () => {
      for (let i = 0; i < 7; i++) {
        expect(rows(i).map((r) => text(r.querySelector('.slot-no')))).toEqual(['1', '2', '3']);
      }
    });

    it('shows slot, PromoCode (looked up from Promotion_pkid), topic and description', () => {
      expect(rows(0).map(cells)).toEqual([
        ['1', '20251204_SkillTrainAI', '成為能AI協作的程式設計師', '轉職就業養成班'],
        ['2', '251211_GoogleAI', 'Google AI工具一次掌握', '不需技術基礎'],
        ['3', '', '', ''],
      ]);
      expect(cells(rows(6)[2])).toEqual(['3', '20251204_SkillTrainAI', '成為能AI協作的程式設計師', '轉職就業養成班']);
    });

    it('shows the full text of truncated cells as a tooltip', () => {
      const titles = (row: HTMLElement) =>
        Array.from(row.querySelectorAll('.cell')).map((cell) => cell.getAttribute('title'));

      expect(titles(rows(0)[0])).toEqual(['20251204_SkillTrainAI', '成為能AI協作的程式設計師', '轉職就業養成班']);
      expect(titles(rows(0)[2])).toEqual([null, null, null]);
    });

    it('offers move, edit, copy and delete on a filled slot', () => {
      const row = rows(0)[0];

      expect(button(row, 'move-down-btn')).not.toBeNull();
      expect(button(row, 'move-up-btn')).not.toBeNull();
      expect(text(button(row, 'edit-btn'))).toBe('編輯');
      expect(text(button(row, 'copy-btn'))).toBe('複製');
      expect(text(button(row, 'delete-btn'))).toBe('刪除');
      expect(button(row, 'paste-btn')).toBeNull();
    });

    it('offers only edit and paste on an empty slot', () => {
      const row = rows(0)[2];

      expect(row.classList).toContain('empty-slot');
      expect(text(button(row, 'edit-btn'))).toBe('編輯');
      expect(text(button(row, 'paste-btn'))).toBe('貼上');
      expect(button(row, 'copy-btn')).toBeNull();
      expect(button(row, 'delete-btn')).toBeNull();
      expect(button(row, 'move-down-btn')).toBeNull();
    });

    it('reports a failed load and shows empty slots', () => {
      service.query.and.returnValue(throwError(() => ({ status: 500 })));

      component.load();
      fixture.detectChanges();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', summary: '載入失敗' }));
      expect(el().querySelectorAll('.slot-row.empty-slot').length).toBe(21);
    });
  });

  // ---------- Move slot ----------

  describe('move', () => {
    beforeEach(() => {
      create();
      service.query.calls.reset();
    });

    it('"+" moves the item one slot down and reloads', () => {
      service.moveDown.and.returnValue(of({ ...monSlot1, slot: 2 }));

      click(button(rows(0)[0], 'move-down-btn'));

      expect(service.moveDown).toHaveBeenCalledOnceWith(1);
      expect(service.moveUp).not.toHaveBeenCalled();
      expect(service.query).toHaveBeenCalledTimes(1);
    });

    it('"-" moves the item one slot up and reloads', () => {
      service.moveUp.and.returnValue(of({ ...monSlot2, slot: 1 }));

      click(button(rows(0)[1], 'move-up-btn'));

      expect(service.moveUp).toHaveBeenCalledOnceWith(2);
      expect(service.moveDown).not.toHaveBeenCalled();
      expect(service.query).toHaveBeenCalledTimes(1);
    });

    it('cannot move the first slot up or the last slot down', () => {
      expect(button(rows(0)[0], 'move-up-btn')!.disabled).toBeTrue();
      expect(button(rows(0)[0], 'move-down-btn')!.disabled).toBeFalse();
      expect(button(rows(6)[2], 'move-down-btn')!.disabled).toBeTrue();
      expect(button(rows(6)[2], 'move-up-btn')!.disabled).toBeFalse();

      component.moveUp(monSlot1);
      component.moveDown(sunSlot3);

      expect(service.moveUp).not.toHaveBeenCalled();
      expect(service.moveDown).not.toHaveBeenCalled();
    });

    it('reports a failed move and reloads', () => {
      service.moveDown.and.returnValue(throwError(() => ({ status: 500 })));

      click(button(rows(0)[0], 'move-down-btn'));

      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', summary: '調整失敗', detail: '無法調整版位' }),
      );
      expect(service.query).toHaveBeenCalledTimes(1);
    });
  });

  // ---------- Edit / New / Paste ----------

  describe('inline form', () => {
    const form = () =>
      fixture.debugElement.query((d) => d.componentInstance instanceof FeaturedPromoItemForm)
        ?.componentInstance as FeaturedPromoItemForm | undefined;

    beforeEach(() => create());

    it('is closed until Edit is clicked', () => {
      expect(form()).toBeUndefined();
    });

    it('Edit on a filled slot opens the form with the existing values', () => {
      click(button(rows(0)[1], 'edit-btn'));

      const opened = form()!;
      expect(rows(0)[1].classList).toContain('editing');
      expect(opened.isEdit).toBeTrue();
      expect(opened.scheduleOn()).toBe('2026-03-16');
      expect(opened.trainingCenterPkid()).toBe(2);
      expect(opened.slot()).toBe(2);
      expect(opened.form.getRawValue()).toEqual({
        promotion: google,
        topic: 'Google AI工具一次掌握',
        description: '不需技術基礎',
      });
      expect(el().querySelectorAll('app-featured-promo-item-form').length).toBe(1);
    });

    it('Edit on an empty slot opens an empty form for that day and slot', () => {
      click(button(rows(1)[2], 'edit-btn'));

      const opened = form()!;
      expect(opened.isEdit).toBeFalse();
      expect(opened.scheduleOn()).toBe('2026-03-17');
      expect(opened.slot()).toBe(3);
      expect(opened.form.getRawValue()).toEqual({ promotion: null, topic: '', description: '' });
    });

    it('Paste is disabled until something is copied', () => {
      expect(button(rows(0)[2], 'paste-btn')!.disabled).toBeTrue();

      click(button(rows(0)[0], 'copy-btn'));

      expect(button(rows(0)[2], 'paste-btn')!.disabled).toBeFalse();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'info', summary: '已複製' }));
    });

    it('Paste on an empty slot opens a new form with the copied values', () => {
      click(button(rows(0)[1], 'copy-btn'));
      click(button(rows(2)[0], 'paste-btn'));

      const opened = form()!;
      expect(opened.isEdit).toBeFalse();
      expect(opened.scheduleOn()).toBe('2026-03-18');
      expect(opened.slot()).toBe(1);
      expect(opened.form.getRawValue()).toEqual({
        promotion: google,
        topic: 'Google AI工具一次掌握',
        description: '不需技術基礎',
      });
      expect(service.create).not.toHaveBeenCalled(); // saved only on Save
    });

    it('only one form is open at a time', () => {
      click(button(rows(0)[0], 'edit-btn'));
      click(button(rows(0)[1], 'edit-btn'));

      expect(el().querySelectorAll('app-featured-promo-item-form').length).toBe(1);
      expect(form()!.slot()).toBe(2);
    });

    it('Cancel closes the form without reloading', () => {
      click(button(rows(0)[0], 'edit-btn'));
      service.query.calls.reset();

      click(el().querySelector('app-featured-promo-item-form .cancel-btn button'));

      expect(form()).toBeUndefined();
      expect(service.query).not.toHaveBeenCalled();
    });

    it('Save closes the form and reloads the week', () => {
      service.update.and.returnValue(of({ ...monSlot1, topic: '新主題' }));
      click(button(rows(0)[0], 'edit-btn'));
      service.query.calls.reset();
      form()!.form.controls.topic.setValue('新主題');

      form()!.save();
      fixture.detectChanges();

      expect(service.update).toHaveBeenCalledOnceWith(jasmine.objectContaining({ pkid: 1, topic: '新主題', slot: 1 }));
      expect(form()).toBeUndefined();
      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2026-03-16' });
    });

    it('a slot conflict reloads the week, keeps the form, and Cancel shows the other record', () => {
      service.create.and.returnValue(throwError(() => ({ status: 409 })));
      click(button(rows(0)[0], 'copy-btn'));
      click(button(rows(0)[2], 'paste-btn'));
      service.query.calls.reset();
      service.query.and.returnValue(of([...items, build(8, '2026-03-16', 3, google)]));

      form()!.save();
      fixture.detectChanges();

      expect(service.query).toHaveBeenCalledOnceWith({ trainingCenterPkid: 2, weekOf: '2026-03-16' });
      expect(form()!.form.controls.topic.value).toBe('成為能AI協作的程式設計師');

      click(el().querySelector('app-featured-promo-item-form .cancel-btn button'));
      expect(cells(rows(0)[2])).toEqual(['3', '251211_GoogleAI', 'Google AI工具一次掌握', '不需技術基礎']);
    });

    it('changing the tab or the week closes the form', () => {
      click(button(rows(0)[0], 'edit-btn'));
      click(tabs()[1]);
      expect(form()).toBeUndefined();

      click(button(rows(0)[0], 'edit-btn'));
      click(el().querySelector('.next-week-btn button'));
      expect(form()).toBeUndefined();
    });
  });

  // ---------- Delete ----------

  describe('delete', () => {
    beforeEach(() => {
      create();
      service.query.calls.reset();
    });

    it('asks for confirmation naming the day, slot and PromoCode, and does not delete yet', () => {
      const confirm = spyConfirm();

      click(button(rows(0)[1], 'delete-btn'));

      const message = (confirm.calls.mostRecent().args[0] as Confirmation).message!;
      expect(message).toContain('3/16 (一)');
      expect(message).toContain('<b>2</b>');
      expect(message).toContain('251211_GoogleAI');
      expect(service.delete).not.toHaveBeenCalled();
    });

    it('escapes HTML of the topic in the confirmation', () => {
      const confirm = spyConfirm();

      component.confirmDelete({ ...monSlot1, topic: '<img src=x>' });

      expect((confirm.calls.mostRecent().args[0] as Confirmation).message).toContain('&lt;img src=x&gt;');
    });

    it('deletes the selected record when confirmed and reloads', () => {
      service.delete.and.returnValue(of(undefined));
      const confirm = spyConfirm();

      click(button(rows(0)[1], 'delete-btn'));
      (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

      expect(service.delete).toHaveBeenCalledOnceWith(2);
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success', summary: '刪除成功' }));
      expect(service.query).toHaveBeenCalledTimes(1);
    });

    it('does nothing when the confirmation is rejected', () => {
      const confirm = spyConfirm();

      click(button(rows(0)[1], 'delete-btn'));
      (confirm.calls.mostRecent().args[0] as Confirmation).reject?.();

      expect(service.delete).not.toHaveBeenCalled();
      expect(service.query).not.toHaveBeenCalled();
    });

    it('reports a record that is already gone and reloads', () => {
      service.delete.and.returnValue(throwError(() => ({ status: 404 })));
      const confirm = spyConfirm();

      component.confirmDelete(monSlot1);
      (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', detail: '找不到此上稿資料' }),
      );
      expect(service.query).toHaveBeenCalledTimes(1);
    });

    it('reports a failed delete without reloading', () => {
      service.delete.and.returnValue(throwError(() => ({ status: 500 })));
      const confirm = spyConfirm();

      component.confirmDelete(monSlot1);
      (confirm.calls.mostRecent().args[0] as Confirmation).accept!();

      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', detail: '無法刪除上稿資料' }),
      );
      expect(service.query).not.toHaveBeenCalled();
    });
  });
});
