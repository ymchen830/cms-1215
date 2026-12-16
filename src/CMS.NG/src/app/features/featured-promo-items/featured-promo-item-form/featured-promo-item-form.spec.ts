import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { auditBadgeTarget, provideRowAuditStub } from '../../../core/row-audit/row-audit.testing';
import {
  FeaturedPromoItem,
  FeaturedPromoItemCopy,
  FeaturedPromoItemRequest,
  Promotion2Lookup,
} from '../featured-promo-item.model';
import { FeaturedPromoItemService } from '../featured-promo-item.service';
import { FeaturedPromoItemForm } from './featured-promo-item-form';

describe('FeaturedPromoItemForm', () => {
  const skill: Promotion2Lookup = {
    pkid: 1,
    promoCode: '20251204_SkillTrainAI',
    topic: '成為能AI協作的程式設計師',
    description: '轉職就業養成班',
  };
  const n8n: Promotion2Lookup = {
    pkid: 3,
    promoCode: '20251215_n8n',
    topic: 'n8n自動化三部曲',
    description: '從自動化新手到企業級AI架構師學習路徑',
  };
  const existing: FeaturedPromoItem = {
    pkid: 5,
    scheduleOn: '2026-03-16',
    slot: 2,
    topic: '自訂主題',
    description: '自訂說明',
    trainingCenter: { pkid: 2, name: '台北' },
    promotion: skill,
  };

  let service: jasmine.SpyObj<FeaturedPromoItemService>;
  let messages: jasmine.SpyObj<MessageService>;
  let fixture: ComponentFixture<FeaturedPromoItemForm>;
  let component: FeaturedPromoItemForm;
  let saved: FeaturedPromoItem[];
  let cancelled: number;
  let outdated: number;
  let confirm: jasmine.Spy;

  const el = () => fixture.nativeElement as HTMLElement;
  const errors = () => Array.from(el().querySelectorAll('small.error')).map((e) => e.textContent?.trim());
  const input = (id: string) => el().querySelector(`#${id}`) as HTMLInputElement;

  const create = async (inputs: { item?: FeaturedPromoItem | null; seed?: FeaturedPromoItemCopy | null } = {}) => {
    await TestBed.configureTestingModule({
      imports: [FeaturedPromoItemForm],
      providers: [
        provideNoopAnimations(),
        provideRowAuditStub(),
        { provide: FeaturedPromoItemService, useValue: service },
        { provide: MessageService, useValue: messages },
        ConfirmationService,
      ],
    }).compileComponents();
    confirm = spyOn(TestBed.inject(ConfirmationService), 'confirm');

    fixture = TestBed.createComponent(FeaturedPromoItemForm);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('scheduleOn', '2026-03-16');
    fixture.componentRef.setInput('trainingCenterPkid', 2);
    fixture.componentRef.setInput('slot', 2);
    fixture.componentRef.setInput('item', inputs.item ?? null);
    fixture.componentRef.setInput('seed', inputs.seed ?? null);
    saved = [];
    cancelled = 0;
    outdated = 0;
    component.saved.subscribe((item) => saved.push(item));
    component.cancelled.subscribe(() => cancelled++);
    component.outdated.subscribe(() => outdated++);
    fixture.detectChanges();
  };

  /** Picks a promotion the way the autocomplete does. */
  const pick = (promotion: Promotion2Lookup) => {
    component.form.controls.promotion.setValue(promotion);
    component.onPromotionSelect(promotion);
    fixture.detectChanges();
  };
  const question = () => confirm.calls.mostRecent().args[0] as Confirmation;
  const texts = () => [component.form.controls.topic.value, component.form.controls.description.value];

  const submit = () => {
    (el().querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    service = jasmine.createSpyObj<FeaturedPromoItemService>('FeaturedPromoItemService', [
      'create',
      'update',
      'searchPromotions',
    ]);
    service.searchPromotions.and.returnValue(of([n8n]));
    messages = jasmine.createSpyObj<MessageService>('MessageService', ['add']);
  });

  describe('new (empty slot)', () => {
    beforeEach(async () => create());

    it('starts with empty values', () => {
      expect(component.isEdit).toBeFalse();
      expect(component.form.getRawValue()).toEqual({ promotion: null, topic: '', description: '' });
      expect(input('promoCode').value).toBe('');
      expect(input('topic').value).toBe('');
      expect(input('description').value).toBe('');
    });

    it('does not submit an empty form and shows the required errors', () => {
      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['活動代碼為必填，請由清單選取', '主題為必填', '說明為必填']);
      expect(saved).toEqual([]);
    });

    it('looks the typed PromoCode up and offers the matches', () => {
      component.search(' n8n ');

      expect(service.searchPromotions).toHaveBeenCalledOnceWith('n8n');
      expect(component.suggestions()).toEqual([n8n]);
    });

    it('reports a failed PromoCode lookup and offers nothing', () => {
      service.searchPromotions.and.returnValue(throwError(() => ({ status: 500 })));

      component.search('n8n');

      expect(component.suggestions()).toEqual([]);
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', summary: '查詢失敗' }));
    });

    it('fills the blank topic and description from the picked promotion', () => {
      component.form.controls.promotion.setValue(n8n);
      component.onPromotionSelect(n8n);
      fixture.detectChanges();

      expect(input('topic').value).toBe('n8n自動化三部曲');
      expect(input('description').value).toBe('從自動化新手到企業級AI架構師學習路徑');
    });

    it('keeps a topic and description that were already typed', () => {
      component.form.patchValue({ topic: '我的主題', description: '我的說明' });

      component.onPromotionSelect(n8n);

      expect(component.form.controls.topic.value).toBe('我的主題');
      expect(component.form.controls.description.value).toBe('我的說明');
      expect(confirm).not.toHaveBeenCalled();
    });

    it('replaces the first promotion\'s untouched texts when another one is picked', () => {
      pick(skill);
      component.form.controls.promotion.setValue(null); // cleared while retyping the PromoCode
      pick(n8n);

      expect(texts()).toEqual([n8n.topic, n8n.description]);
      expect(confirm).not.toHaveBeenCalled();
    });

    it('creates the item for its slot with Promotion_pkid set from the PromoCode lookup', () => {
      service.create.and.callFake((r: FeaturedPromoItemRequest) =>
        of({ ...existing, pkid: 9, topic: r.topic, description: r.description, promotion: n8n }),
      );
      component.form.setValue({ promotion: n8n, topic: ' n8n 工作坊 ', description: ' 三天實作 ' });

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        pkid: 0,
        scheduleOn: '2026-03-16',
        trainingCenterPkid: 2,
        slot: 2,
        promotionPkid: 3,
        topic: 'n8n 工作坊',
        description: '三天實作',
      });
      expect(service.update).not.toHaveBeenCalled();
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success' }));
      expect(saved.map((i) => i.pkid)).toEqual([9]);
      expect(component.saving()).toBeFalse();
    });

    it('treats whitespace-only text as missing', () => {
      component.form.setValue({ promotion: n8n, topic: '   ', description: '說明' });

      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['主題為必填']);
    });

    it('rejects over-long values', () => {
      component.form.setValue({ promotion: n8n, topic: 'x'.repeat(101), description: 'y'.repeat(301) });

      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['主題不可超過 100 字', '說明不可超過 300 字']);
    });

    it('rejects a PromoCode that was typed but not picked from the lookup', () => {
      component.form.setValue({
        promotion: 'no-such-code' as unknown as Promotion2Lookup,
        topic: '主題',
        description: '說明',
      });

      submit();

      expect(service.create).not.toHaveBeenCalled();
      expect(errors()).toEqual(['活動代碼為必填，請由清單選取']);
    });

    it('reports an occupied slot and stays open', () => {
      service.create.and.returnValue(throwError(() => ({ status: 409 })));
      component.form.setValue({ promotion: n8n, topic: '主題', description: '說明' });

      submit();

      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', detail: '此版位已有上稿資料' }),
      );
      expect(outdated).toBe(1);
      expect(saved).toEqual([]);
      expect(component.saving()).toBeFalse();
    });

    it('reports a rejected request', () => {
      service.create.and.returnValue(throwError(() => ({ status: 400 })));
      component.form.setValue({ promotion: n8n, topic: '主題', description: '說明' });

      submit();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', detail: '輸入資料有誤' }));
      expect(outdated).toBe(0);
    });

    it('cancel closes the form without saving', () => {
      (el().querySelector('.cancel-btn button') as HTMLButtonElement).click();

      expect(cancelled).toBe(1);
      expect(service.create).not.toHaveBeenCalled();
    });
  });

  describe('new from copied values (paste)', () => {
    const seed: FeaturedPromoItemCopy = { promotion: n8n, topic: '複製的主題', description: '複製的說明' };

    beforeEach(async () => create({ seed }));

    it('shows the copied values', async () => {
      await fixture.whenStable();
      fixture.detectChanges();

      expect(component.isEdit).toBeFalse();
      expect(component.form.getRawValue()).toEqual(seed);
      expect(input('promoCode').value).toBe('20251215_n8n');
      expect(input('topic').value).toBe('複製的主題');
      expect(input('description').value).toBe('複製的說明');
    });

    it('creates a new item in the target slot (not an update)', () => {
      service.create.and.returnValue(of({ ...existing, pkid: 10 }));

      submit();

      expect(service.create).toHaveBeenCalledOnceWith({
        pkid: 0,
        scheduleOn: '2026-03-16',
        trainingCenterPkid: 2,
        slot: 2,
        promotionPkid: 3,
        topic: '複製的主題',
        description: '複製的說明',
      });
      expect(service.update).not.toHaveBeenCalled();
    });
  });

  describe('edit', () => {
    beforeEach(async () => create({ item: existing }));

    it('shows the existing values', async () => {
      await fixture.whenStable();
      fixture.detectChanges();

      expect(component.isEdit).toBeTrue();
      expect(component.form.getRawValue()).toEqual({ promotion: skill, topic: '自訂主題', description: '自訂說明' });
      expect(input('promoCode').value).toBe('20251204_SkillTrainAI');
      expect(input('topic').value).toBe('自訂主題');
      expect(input('description').value).toBe('自訂說明');
    });

    it('updates the item (key included) with the newly picked promotion', () => {
      service.update.and.callFake((r: FeaturedPromoItemRequest) => of({ ...existing, topic: r.topic, promotion: n8n }));
      pick(n8n);
      question().reject!(); // keep the edited texts
      component.form.controls.topic.setValue('改過的主題');

      submit();

      expect(service.update).toHaveBeenCalledOnceWith({
        pkid: 5,
        scheduleOn: '2026-03-16',
        trainingCenterPkid: 2,
        slot: 2,
        promotionPkid: 3,
        topic: '改過的主題',
        description: '自訂說明',
      });
      expect(service.create).not.toHaveBeenCalled();
      expect(saved.map((i) => i.topic)).toEqual(['改過的主題']);
    });

    it('does not update when the PromoCode was cleared', () => {
      component.form.controls.promotion.setValue(null);

      submit();

      expect(service.update).not.toHaveBeenCalled();
      expect(errors()).toEqual(['活動代碼為必填，請由清單選取']);
    });

    it('reports an item that no longer exists', () => {
      service.update.and.returnValue(throwError(() => ({ status: 404 })));

      submit();

      expect(messages.add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error', detail: '找不到此上稿資料' }),
      );
      expect(outdated).toBe(1);
      expect(saved).toEqual([]);
    });
  });

  describe('changing the promotion of an existing item', () => {
    it('replaces texts that are still the old promotion\'s own, without asking', async () => {
      await create({ item: { ...existing, topic: skill.topic, description: skill.description } });

      pick(n8n);

      expect(texts()).toEqual([n8n.topic, n8n.description]);
      expect(confirm).not.toHaveBeenCalled();
    });

    it('asks before replacing edited texts and replaces them when accepted', async () => {
      await create({ item: existing });

      pick(n8n);

      expect(confirm).toHaveBeenCalledTimes(1);
      expect(question().message).toContain('主題與說明');
      expect(texts()).toEqual(['自訂主題', '自訂說明']); // unchanged until answered

      question().accept!();
      expect(texts()).toEqual([n8n.topic, n8n.description]);
    });

    it('keeps edited texts when rejected', async () => {
      await create({ item: existing });

      pick(n8n);
      question().reject!();

      expect(texts()).toEqual(['自訂主題', '自訂說明']);
      expect(component.form.controls.promotion.value).toEqual(n8n);
    });

    it('asks only about the edited text and replaces the untouched one', async () => {
      await create({ item: { ...existing, topic: skill.topic } });

      pick(n8n);

      expect(texts()).toEqual([n8n.topic, '自訂說明']);
      expect(question().message).toContain('說明');
      expect(question().message).not.toContain('主題');
    });

    it('does not ask when the same promotion is picked again', async () => {
      await create({ item: existing });

      pick(skill);

      expect(texts()).toEqual(['自訂主題', '自訂說明']);
      expect(confirm).not.toHaveBeenCalled();
    });

    it('does not save until the question is answered', async () => {
      await create({ item: existing });
      service.update.and.returnValue(of(existing));

      pick(n8n);
      submit();
      expect(service.update).not.toHaveBeenCalled();

      question().accept!();
      submit();
      expect(service.update).toHaveBeenCalledOnceWith(
        jasmine.objectContaining({ promotionPkid: 3, topic: n8n.topic, description: n8n.description }),
      );
    });
  });

  it('shows the change history badge when editing', async () => {
    await create({ item: existing });

    expect(auditBadgeTarget(fixture, '.form-actions')).toEqual({ tableName: 'FeaturedPromoItem', pkid: 5 });
  });

  it('shows no change history badge for a new item', async () => {
    await create();

    expect(auditBadgeTarget(fixture, '.form-actions')).toBeNull();
  });
});
