import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ConfirmationService, MessageService } from 'primeng/api';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { isServerError } from '../../../core/http/server-error';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import {
  FeaturedPromoItem,
  FeaturedPromoItemCopy,
  FeaturedPromoItemRequest,
  Promotion2Lookup,
} from '../featured-promo-item.model';
import { FeaturedPromoItemService } from '../featured-promo-item.service';

type FieldName = 'promotion' | 'topic' | 'description';

/** Required text fields: whitespace-only counts as missing. */
const REQUIRED_TEXT = ['topic', 'description'] as const;

/**
 * Inline Edit / New form of one slot (date + training center + slot) on the list page.
 * Edit: `item` is the existing record. New: `item` is null and the form starts empty, or with the
 * copied values in `seed` (Paste).
 * Questions are shown by the `p-confirmdialog` of the host page, which provides the ConfirmationService.
 */
@Component({
  selector: 'app-featured-promo-item-form',
  imports: [ReactiveFormsModule, AutoCompleteModule, ButtonModule, InputTextModule, RowAuditBadgeComponent],
  templateUrl: './featured-promo-item-form.html',
  styleUrl: './featured-promo-item-form.scss',
})
export class FeaturedPromoItemForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(FeaturedPromoItemService);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  /** ISO `yyyy-MM-dd` day of the slot. */
  readonly scheduleOn = input.required<string>();
  readonly trainingCenterPkid = input.required<number>();
  readonly slot = input.required<number>();
  /** Record being edited; null when the slot is empty (New). */
  readonly item = input<FeaturedPromoItem | null>(null);
  /** pkid of the record being edited; null when the slot is empty (New). */
  readonly pkid = computed(() => this.item()?.pkid ?? null);
  /** Copied values to start a new record with (Paste). */
  readonly seed = input<FeaturedPromoItemCopy | null>(null);

  readonly saved = output<FeaturedPromoItem>();
  readonly cancelled = output<void>();
  /** The save failed because someone else changed the schedule: what the page shows is out of date. */
  readonly outdated = output<void>();

  readonly saving = signal(false);
  /** PromoCode matches offered by the autocomplete. */
  readonly suggestions = signal<Promotion2Lookup[]>([]);

  /** Promotion the current texts belong to; kept while the PromoCode is being retyped. */
  private textPromotion: Promotion2Lookup | null = null;
  /** True while the user is asked whether to replace the texts; nothing is saved meanwhile. */
  private askingOverwrite = false;

  readonly form = this.fb.group({
    promotion: this.fb.control<Promotion2Lookup | null>(null, [Validators.required]),
    topic: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(100)]),
    description: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(300)]),
  });

  get isEdit(): boolean {
    return this.item() !== null;
  }

  ngOnInit(): void {
    const source = this.item() ?? this.seed();
    if (source) {
      this.textPromotion = source.promotion;
      this.form.setValue({
        promotion: source.promotion,
        topic: source.topic,
        description: source.description,
      });
    }
  }

  /** Looks promotions up by (part of) the PromoCode typed into the autocomplete. */
  search(keyword: string): void {
    this.service.searchPromotions(keyword.trim()).subscribe({
      next: (promotions) => this.suggestions.set(promotions),
      error: (err: HttpErrorResponse) => {
        this.suggestions.set([]);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '查詢失敗', detail: '無法查詢活動代碼' });
        }
      },
    });
  }

  /**
   * Picking a promotion fills the topic and description that are blank or still the previous
   * promotion's own texts. Texts edited by hand are replaced only when the user agrees.
   */
  onPromotionSelect(promotion: Promotion2Lookup): void {
    const previous = this.textPromotion;
    this.textPromotion = promotion;

    const edited: (typeof REQUIRED_TEXT)[number][] = [];
    for (const name of REQUIRED_TEXT) {
      const control = this.form.controls[name];
      const text = control.value.trim();
      if (!text || text === previous?.[name].trim()) {
        control.setValue(promotion[name]);
      } else if (previous && previous.pkid !== promotion.pkid && text !== promotion[name].trim()) {
        edited.push(name);
      }
    }

    if (edited.length > 0) {
      this.askOverwrite(promotion, edited);
    }
  }

  showError(name: FieldName, error: string): boolean {
    const control = this.form.controls[name];
    return control.hasError(error) && (control.touched || control.dirty);
  }

  save(): void {
    if (this.saving() || this.askingOverwrite) {
      return;
    }

    // Whitespace-only text counts as missing.
    let blank = false;
    for (const name of REQUIRED_TEXT) {
      const control = this.form.controls[name];
      if (!control.value.trim()) {
        control.setErrors({ ...control.errors, required: true });
        blank = true;
      }
    }

    // Text typed into the autocomplete without picking a promotion is not a promotion.
    const promotion = this.form.controls.promotion.value;
    if (promotion !== null && typeof promotion !== 'object') {
      this.form.controls.promotion.setErrors({ required: true });
      blank = true;
    }

    if (this.form.invalid || blank || !promotion) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const request: FeaturedPromoItemRequest = {
      pkid: this.item()?.pkid ?? 0,
      scheduleOn: this.scheduleOn(),
      trainingCenterPkid: this.trainingCenterPkid(),
      slot: this.slot(),
      promotionPkid: promotion.pkid,
      topic: raw.topic.trim(),
      description: raw.description.trim(),
    };

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (item) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `上稿資料 ${item.pkid} 已儲存` });
        this.saved.emit(item);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail: this.errorDetail(err) });
        }
        if (err.status === 409 || err.status === 404) {
          this.outdated.emit();
        }
      },
    });
  }

  cancel(): void {
    this.cancelled.emit();
  }

  private askOverwrite(promotion: Promotion2Lookup, names: (typeof REQUIRED_TEXT)[number][]): void {
    const labels = { topic: '主題', description: '說明' };
    this.askingOverwrite = true;
    this.confirmation.confirm({
      header: '更換活動代碼',
      icon: 'pi pi-question-circle',
      message: `目前的${names.map((name) => labels[name]).join('與')}是自訂內容，要改用新活動的內容嗎？`,
      acceptLabel: '覆蓋',
      rejectLabel: '保留',
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => {
        this.askingOverwrite = false;
        for (const name of names) {
          this.form.controls[name].setValue(promotion[name]);
        }
      },
      // Also called when the dialog is dismissed.
      reject: () => (this.askingOverwrite = false),
    });
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 404:
        return '找不到此上稿資料';
      case 409:
        return '此版位已有上稿資料';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存上稿資料';
    }
  }
}
