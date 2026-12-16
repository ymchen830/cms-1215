import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { DatePickerModule } from 'primeng/datepicker';
import { TabsModule } from 'primeng/tabs';
import { isServerError } from '../../../core/http/server-error';
import { formatDate, parseDate } from '../../courses/course-date';
import { FeaturedPromoItemForm } from '../featured-promo-item-form/featured-promo-item-form';
import { addDays, dayLabel, mondayOf, weekDays, weekLabel } from '../featured-promo-item-week';
import {
  FeaturedPromoItem,
  FeaturedPromoItemCopy,
  MAX_SLOT,
  MIN_SLOT,
  TrainingCenterLookup,
} from '../featured-promo-item.model';
import { FeaturedPromoItemService } from '../featured-promo-item.service';

export const FILTERS_KEY = 'featured-promo-item-list-filters';

/** Filters kept in session storage: the active tab and the Monday of the shown week. */
interface SavedFilters {
  trainingCenterPkid: number | null;
  weekOf: string | null;
}

export interface SlotRow {
  slot: number;
  /** Null when nothing is scheduled in this slot yet. */
  item: FeaturedPromoItem | null;
}

export interface DayGroup {
  /** ISO `yyyy-MM-dd`. */
  date: string;
  /** `3/16 (一)`. */
  label: string;
  slots: SlotRow[];
}

/** The slot whose inline form is open. */
interface EditTarget {
  date: string;
  slot: number;
  /** Existing record (Edit); null for a new one. */
  item: FeaturedPromoItem | null;
  /** Copied values a new record starts with (Paste). */
  seed: FeaturedPromoItemCopy | null;
}

const SLOTS = Array.from({ length: MAX_SLOT - MIN_SLOT + 1 }, (_, i) => MIN_SLOT + i);

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

@Component({
  selector: 'app-featured-promo-item-list',
  imports: [FormsModule, ButtonModule, ConfirmDialogModule, DatePickerModule, TabsModule, FeaturedPromoItemForm],
  providers: [ConfirmationService],
  templateUrl: './featured-promo-item-list.html',
  styleUrl: './featured-promo-item-list.scss',
})
export class FeaturedPromoItemList implements OnInit {
  private readonly service = inject(FeaturedPromoItemService);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  readonly minSlot = MIN_SLOT;
  readonly maxSlot = MAX_SLOT;

  /** One tab per training center. */
  readonly centers = signal<TrainingCenterLookup[]>([]);
  /** pkid of the active tab; null until the training centers are loaded. */
  readonly centerPkid = signal<number | null>(null);
  /** Monday of the week shown. */
  readonly weekStart = signal<Date>(mondayOf(new Date()));
  /** Items of the active training center in the shown week. */
  readonly items = signal<FeaturedPromoItem[]>([]);
  readonly loading = signal(false);
  /** Set when the training centers could not be loaded; nothing else is shown. */
  readonly loadError = signal<string | null>(null);
  /** Values taken by Copy, offered by Paste. */
  readonly copied = signal<FeaturedPromoItemCopy | null>(null);
  readonly editing = signal<EditTarget | null>(null);

  /** `2026/3/16 -- 3/22`. */
  readonly weekLabel = computed(() => weekLabel(this.weekStart()));

  /** Monday to Sunday, each with slots 1-3 (filled or empty). */
  readonly days = computed<DayGroup[]>(() => {
    const items = this.items();
    return weekDays(this.weekStart()).map((day) => {
      const date = formatDate(day)!;
      return {
        date,
        label: dayLabel(day),
        slots: SLOTS.map((slot) => ({
          slot,
          item: items.find((i) => i.scheduleOn === date && i.slot === slot) ?? null,
        })),
      };
    });
  });

  /** Increased by every load so a slow response of an earlier tab / week is dropped. */
  private loadSeq = 0;

  ngOnInit(): void {
    const saved = this.restoreFilters();
    const savedWeek = parseDate(saved.weekOf);
    if (savedWeek) {
      this.weekStart.set(mondayOf(savedWeek));
    }

    this.loading.set(true);
    this.service.getTrainingCenters().subscribe({
      next: (centers) => {
        this.centers.set(centers);
        const active = centers.find((c) => c.pkid === saved.trainingCenterPkid) ?? centers[0];
        this.centerPkid.set(active?.pkid ?? null);
        this.load();
      },
      error: () => {
        this.loading.set(false);
        this.loadError.set('無法載入訓練中心資料');
      },
    });
  }

  /** Loads the active training center's items of the shown week. */
  load(): void {
    const trainingCenterPkid = this.centerPkid();
    if (trainingCenterPkid === null) {
      this.items.set([]);
      this.loading.set(false);
      return;
    }

    const seq = ++this.loadSeq;
    this.loading.set(true);
    this.service.query({ trainingCenterPkid, weekOf: formatDate(this.weekStart()) }).subscribe({
      next: (items) => {
        if (seq !== this.loadSeq) {
          return;
        }
        this.items.set(items);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        if (seq !== this.loadSeq) {
          return;
        }
        this.items.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得上稿資料' });
        }
      },
    });
  }

  /** A tab was activated: filter by that training center. */
  selectCenter(value: string | number | undefined): void {
    const pkid = Number(value);
    if (value === undefined || !Number.isInteger(pkid) || pkid === this.centerPkid()) {
      return;
    }
    this.centerPkid.set(pkid);
    this.afterFilterChange();
  }

  previousWeek(): void {
    this.showWeek(addDays(this.weekStart(), -7));
  }

  nextWeek(): void {
    this.showWeek(addDays(this.weekStart(), 7));
  }

  thisWeek(): void {
    this.showWeek(mondayOf(new Date()));
  }

  /** Jumps to the week containing the day picked in the calendar. */
  goToDate(date: Date): void {
    this.showWeek(mondayOf(date));
  }

  isEditing(date: string, slot: number): boolean {
    const target = this.editing();
    return target !== null && target.date === date && target.slot === slot;
  }

  /** Edit on a filled slot opens its values; on an empty slot it opens an empty form (New). */
  edit(day: DayGroup, row: SlotRow): void {
    this.editing.set({ date: day.date, slot: row.slot, item: row.item, seed: null });
  }

  copy(item: FeaturedPromoItem): void {
    this.copied.set({ promotion: item.promotion, topic: item.topic, description: item.description });
    this.messages.add({
      severity: 'info',
      summary: '已複製',
      detail: `${item.promotion.promoCode} 可貼到空白版位`,
    });
  }

  /** Paste on an empty slot opens the form with the copied values (saved only on Save). */
  paste(day: DayGroup, row: SlotRow): void {
    const seed = this.copied();
    if (!seed || row.item) {
      return;
    }
    this.editing.set({ date: day.date, slot: row.slot, item: null, seed });
  }

  cancelEdit(): void {
    this.editing.set(null);
  }

  onSaved(): void {
    this.editing.set(null);
    this.load();
  }

  /** "+": slot + 1 (e.g. 1 -> 2). */
  moveDown(item: FeaturedPromoItem): void {
    if (item.slot < MAX_SLOT) {
      this.move(this.service.moveDown(item.pkid));
    }
  }

  /** "-": slot - 1 (e.g. 2 -> 1). */
  moveUp(item: FeaturedPromoItem): void {
    if (item.slot > MIN_SLOT) {
      this.move(this.service.moveUp(item.pkid));
    }
  }

  confirmDelete(item: FeaturedPromoItem): void {
    const day = parseDate(item.scheduleOn);
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message:
        `確定要刪除 ${day ? dayLabel(day) : item.scheduleOn} 版位 <b>${item.slot}</b>` +
        `「${escapeHtml(item.promotion.promoCode)}　${escapeHtml(item.topic)}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(item),
    });
  }

  private delete(item: FeaturedPromoItem): void {
    this.service.delete(item.pkid).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `上稿資料 ${item.pkid} 已刪除` });
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        const detail = err.status === 404 ? '找不到此上稿資料' : '無法刪除上稿資料';
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '刪除失敗', detail });
        }
        if (err.status === 404) {
          this.load();
        }
      },
    });
  }

  private move(call: ReturnType<FeaturedPromoItemService['moveUp']>): void {
    this.editing.set(null);
    call.subscribe({
      next: () => this.load(),
      error: (err: HttpErrorResponse) => {
        const detail = err.status === 404 ? '找不到此上稿資料' : '無法調整版位';
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '調整失敗', detail });
        }
        this.load();
      },
    });
  }

  private showWeek(monday: Date): void {
    this.weekStart.set(monday);
    this.afterFilterChange();
  }

  private afterFilterChange(): void {
    this.editing.set(null);
    this.saveFilters();
    this.load();
  }

  private saveFilters(): void {
    const filters: SavedFilters = {
      trainingCenterPkid: this.centerPkid(),
      weekOf: formatDate(this.weekStart()),
    };
    try {
      sessionStorage.setItem(FILTERS_KEY, JSON.stringify(filters));
    } catch {
      // Storage unavailable: the page still works, it just forgets the tab and week.
    }
  }

  private restoreFilters(): SavedFilters {
    try {
      const saved = JSON.parse(sessionStorage.getItem(FILTERS_KEY) ?? 'null') as Partial<SavedFilters> | null;
      return {
        trainingCenterPkid: typeof saved?.trainingCenterPkid === 'number' ? saved.trainingCenterPkid : null,
        weekOf: typeof saved?.weekOf === 'string' ? saved.weekOf : null,
      };
    } catch {
      return { trainingCenterPkid: null, weekOf: null };
    }
  }
}
