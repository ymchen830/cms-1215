import { HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { NgTemplateOutlet } from '@angular/common';
import { Component, ElementRef, Injector, OnInit, afterNextRender, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { DatePickerModule } from 'primeng/datepicker';
import { DrawerModule } from 'primeng/drawer';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { isServerError } from '../../../core/http/server-error';
import { CourseGroupService } from '../../course-groups/course-group.service';
import { PartnerService } from '../../partners/partner.service';
import { PublishStatusService } from '../../publish-statuses/publish-status.service';
import { formatDate, parseDate } from '../course-date';
import { Course, CourseQuery } from '../course.model';
import {
  DraftValue,
  EditableField,
  applyDraft,
  draftOf,
  fieldLabel,
  isEditableField,
  isUnchanged,
  toRequest,
  validateCourseField,
} from '../course-inline-edit';
import { CourseService } from '../course.service';

export const FILTERS_KEY = 'course-list-filters';
export const SORT_KEY = 'course-list-sort';
export const PAGE_KEY = 'course-list-page';

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

/** Filters being edited in the drawer: same as CourseQuery but with Date objects for the pickers. */
interface DraftFilters {
  keyword: string | null;
  partnerPkid: number | null;
  courseGroupPkid: number | null;
  publishStatusPkid: number | null;
  canRepeat: boolean | null;
  scheduleOnFrom: Date | null;
  scheduleOnTo: Date | null;
  scheduleOffFrom: Date | null;
  scheduleOffTo: Date | null;
}

interface Option<T = number> {
  pkid: T;
  label: string;
}

const emptyFilters = (): CourseQuery => ({
  keyword: null,
  partnerPkid: null,
  courseGroupPkid: null,
  publishStatusPkid: null,
  canRepeat: null,
  scheduleOnFrom: null,
  scheduleOnTo: null,
  scheduleOffFrom: null,
  scheduleOffTo: null,
});

const toDraft = (f: CourseQuery): DraftFilters => ({
  keyword: f.keyword ?? null,
  partnerPkid: f.partnerPkid ?? null,
  courseGroupPkid: f.courseGroupPkid ?? null,
  publishStatusPkid: f.publishStatusPkid ?? null,
  canRepeat: f.canRepeat ?? null,
  scheduleOnFrom: parseDate(f.scheduleOnFrom),
  scheduleOnTo: parseDate(f.scheduleOnTo),
  scheduleOffFrom: parseDate(f.scheduleOffFrom),
  scheduleOffTo: parseDate(f.scheduleOffTo),
});

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

@Component({
  selector: 'app-course-list',
  imports: [
    DecimalPipe,
    NgTemplateOutlet,
    FormsModule,
    CheckboxModule,
    InputNumberModule,
    TableModule,
    ButtonModule,
    DrawerModule,
    InputTextModule,
    SelectModule,
    DatePickerModule,
    TagModule,
    ConfirmDialogModule,
  ],
  providers: [ConfirmationService],
  templateUrl: './course-list.html',
  styleUrl: './course-list.scss',
})
export class CourseList implements OnInit {
  private readonly service = inject(CourseService);
  private readonly partnerService = inject(PartnerService);
  private readonly courseGroupService = inject(CourseGroupService);
  private readonly publishStatusService = inject(PublishStatusService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly courses = signal<Course[]>([]);
  readonly loading = signal(false);

  /** Filters currently applied to the list. */
  filters: CourseQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: DraftFilters = toDraft(emptyFilters());
  filterVisible = false;

  readonly canRepeatOptions: Option<boolean>[] = [
    { pkid: true, label: '是' },
    { pkid: false, label: '否' },
  ];
  partnerOptions: Option[] = [];
  courseGroupOptions: Option[] = [];
  publishStatusOptions: Option[] = [];

  sortField = 'displayOrder';
  sortOrder = 1;
  first = 0;
  rows = 20;
  readonly rowsPerPageOptions = [10, 20, 50, 100];

  /** Cell currently open in the editor (double-click), if any. */
  readonly editing = signal<{ pkid: number; field: EditableField } | null>(null);
  /** Validation message for the open editor; the cell stays in edit mode while it is set. */
  readonly editError = signal<string | null>(null);
  /** Accessible name of the open text editor: its column header. */
  readonly editingLabel = computed(() => {
    const current = this.editing();
    return current ? fieldLabel(current.field) : '';
  });
  /** Rows whose inline save is in flight. */
  readonly savingPkids = signal<ReadonlySet<number>>(new Set());
  /** Value held by the open editor. */
  draft: DraftValue = null;

  get activeFilterCount(): number {
    return Object.values(this.filters).filter((v) => v !== null && v !== undefined && v !== '').length;
  }

  ngOnInit(): void {
    this.restoreState();
    this.applyQueryParams();
    this.loadLookups();
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.service.query(this.filters).subscribe({
      next: (courses) => {
        this.courses.set(courses);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.courses.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得課程資料' });
        }
      },
    });
  }

  openFilters(): void {
    this.draftFilters = toDraft(this.filters);
    this.filterVisible = true;
  }

  applyFilters(): void {
    const d = this.draftFilters;
    const keyword = d.keyword?.trim();
    this.filters = {
      keyword: keyword ? keyword : null,
      partnerPkid: d.partnerPkid ?? null,
      courseGroupPkid: d.courseGroupPkid ?? null,
      publishStatusPkid: d.publishStatusPkid ?? null,
      canRepeat: d.canRepeat ?? null,
      scheduleOnFrom: formatDate(d.scheduleOnFrom),
      scheduleOnTo: formatDate(d.scheduleOnTo),
      scheduleOffFrom: formatDate(d.scheduleOffFrom),
      scheduleOffTo: formatDate(d.scheduleOffTo),
    };
    this.afterFilterChange();
  }

  clearFilters(): void {
    this.filters = emptyFilters();
    this.draftFilters = toDraft(this.filters);
    this.afterFilterChange();
  }

  onSort(event: { field?: string; order?: number }): void {
    const field = event.field ?? this.sortField;
    const order = event.order ?? this.sortOrder;
    if (field === this.sortField && order === this.sortOrder) {
      return;
    }
    this.sortField = field;
    this.sortOrder = order;
    this.first = 0;
    this.save(SORT_KEY, { field, order } satisfies SortState);
    this.savePage();
  }

  onPage(event: { first: number; rows: number }): void {
    this.first = event.first;
    this.rows = event.rows;
    this.savePage();
  }

  isEditing(course: Course, field: EditableField): boolean {
    const current = this.editing();
    return current?.pkid === course.pkid && current.field === field;
  }

  isSaving(course: Course): boolean {
    return this.savingPkids().has(course.pkid);
  }

  /** Double-click on a cell. Ignores read-only columns, rows being saved, and other cells while an invalid edit is open. */
  startEdit(course: Course, field: EditableField): void {
    if (!isEditableField(field) || this.isSaving(course) || this.isEditing(course, field)) {
      return;
    }
    if (this.editing() && this.editError()) {
      return;
    }
    this.draft = draftOf(course, field);
    this.editError.set(null);
    this.editing.set({ pkid: course.pkid, field });
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>('td.cell-editing input, td.cell-editing [role="combobox"]')?.focus(),
      { injector: this.injector },
    );
  }

  /** Editor lost focus (or picked a value): validate, then save through the update endpoint. */
  commitEdit(): void {
    const current = this.editing();
    if (!current) {
      return;
    }
    const row = this.courses().find((c) => c.pkid === current.pkid);
    if (!row) {
      this.cancelEdit();
      return;
    }

    const error = validateCourseField(current.field, this.draft, row);
    if (error) {
      this.editError.set(error);
      return;
    }
    if (isUnchanged(row, current.field, this.draft)) {
      this.cancelEdit();
      return;
    }

    const updated = applyDraft(row, current.field, this.draft, (pkid) =>
      this.publishStatusOptions.find((o) => o.pkid === pkid)?.label,
    );
    this.cancelEdit();
    this.setSaving(row.pkid, true);
    this.replaceRow(updated);
    this.service.update(toRequest(updated)).subscribe({
      next: (saved) => {
        this.setSaving(row.pkid, false);
        this.replaceRow(saved);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `課程 ${saved.pkid} 已更新` });
      },
      error: (err: HttpErrorResponse) => {
        this.setSaving(row.pkid, false);
        this.replaceRow(row);
        const detail =
          err.status === 404 ? '找不到此課程' : err.status === 400 ? '輸入資料有誤' : '無法儲存課程資料';
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail });
        }
        if (err.status === 404) {
          this.load();
        }
      },
    });
  }

  /** Escape: discard the edit and leave edit mode. */
  cancelEdit(): void {
    this.editing.set(null);
    this.editError.set(null);
  }

  private replaceRow(course: Course): void {
    this.courses.update((rows) => rows.map((r) => (r.pkid === course.pkid ? course : r)));
  }

  private setSaving(pkid: number, saving: boolean): void {
    this.savingPkids.update((current) => {
      const next = new Set(current);
      if (saving) {
        next.add(pkid);
      } else {
        next.delete(pkid);
      }
      return next;
    });
  }

  add(): void {
    void this.router.navigate(['/courses', 'new']);
  }

  view(course: Course): void {
    void this.router.navigate(['/courses', course.pkid]);
  }

  edit(course: Course): void {
    void this.router.navigate(['/courses', course.pkid, 'edit']);
  }

  confirmDelete(course: Course): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要刪除主代碼 <b>${course.pkid}</b>「${escapeHtml(course.title)}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(course),
    });
  }

  private delete(course: Course): void {
    this.service.delete(course.pkid).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `課程 ${course.pkid} 已刪除` });
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        const detail =
          err.status === 409
            ? '此課程仍有常見問題、相關連結、熱門課程、認證或職務類別資料，無法刪除'
            : err.status === 404
              ? '找不到此課程'
              : '無法刪除課程';
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '刪除失敗', detail });
        }
        if (err.status === 404) {
          this.load();
        }
      },
    });
  }

  private loadLookups(): void {
    this.partnerService.getLookup().subscribe({
      next: (items) => (this.partnerOptions = items.map((p) => ({ pkid: p.pkid, label: p.name }))),
      error: () => (this.partnerOptions = []),
    });
    this.courseGroupService.getLookup().subscribe({
      next: (items) => (this.courseGroupOptions = items.map((g) => ({ pkid: g.pkid, label: g.description }))),
      error: () => (this.courseGroupOptions = []),
    });
    this.publishStatusService.getLookup().subscribe({
      next: (items) => (this.publishStatusOptions = items.map((s) => ({ pkid: s.pkid, label: s.description }))),
      error: () => (this.publishStatusOptions = []),
    });
  }

  /** `?partnerPkid=&courseGroupPkid=&publishStatusPkid=` from other pages replaces the saved filters. */
  private applyQueryParams(): void {
    const params = this.route.snapshot.queryParamMap;
    const num = (name: string): number | null => {
      const raw = params.get(name);
      const value = raw === null || raw.trim() === '' ? Number.NaN : Number(raw);
      return Number.isInteger(value) ? value : null;
    };

    const partnerPkid = num('partnerPkid');
    const courseGroupPkid = num('courseGroupPkid');
    const publishStatusPkid = num('publishStatusPkid');
    if (partnerPkid === null && courseGroupPkid === null && publishStatusPkid === null) {
      return;
    }

    this.filters = { ...emptyFilters(), partnerPkid, courseGroupPkid, publishStatusPkid };
    this.first = 0;
    this.save(FILTERS_KEY, this.filters);
    this.savePage();
  }

  private afterFilterChange(): void {
    this.filterVisible = false;
    this.first = 0;
    this.save(FILTERS_KEY, this.filters);
    this.savePage();
    this.load();
  }

  private savePage(): void {
    this.save(PAGE_KEY, { first: this.first, rows: this.rows } satisfies PageState);
  }

  private restoreState(): void {
    const filters = this.read<CourseQuery>(FILTERS_KEY);
    if (filters) {
      this.filters = { ...emptyFilters(), ...filters };
    }

    const sort = this.read<SortState>(SORT_KEY);
    if (sort?.field) {
      this.sortField = sort.field;
      this.sortOrder = sort.order === -1 ? -1 : 1;
    }

    const page = this.read<PageState>(PAGE_KEY);
    if (page) {
      this.first = Number.isInteger(page.first) && page.first >= 0 ? page.first : 0;
      this.rows = this.rowsPerPageOptions.includes(page.rows) ? page.rows : 20;
    }
  }

  private save(key: string, value: unknown): void {
    sessionStorage.setItem(key, JSON.stringify(value));
  }

  private read<T>(key: string): T | null {
    try {
      const raw = sessionStorage.getItem(key);
      return raw ? (JSON.parse(raw) as T) : null;
    } catch {
      return null;
    }
  }
}
