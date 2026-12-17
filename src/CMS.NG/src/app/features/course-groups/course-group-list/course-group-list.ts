import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { DrawerModule } from 'primeng/drawer';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { isServerError } from '../../../core/http/server-error';
import { CourseGroup, CourseGroupQuery } from '../course-group.model';
import { CourseGroupService } from '../course-group.service';

export const FILTERS_KEY = 'course-group-list-filters';
export const SORT_KEY = 'course-group-list-sort';
export const PAGE_KEY = 'course-group-list-page';

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

const emptyFilters = (): CourseGroupQuery => ({
  keyword: null,
});

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

@Component({
  selector: 'app-course-group-list',
  imports: [FormsModule, TableModule, ButtonModule, DrawerModule, InputTextModule, ConfirmDialogModule],
  providers: [ConfirmationService],
  templateUrl: './course-group-list.html',
  styleUrl: './course-group-list.scss',
})
export class CourseGroupList implements OnInit {
  private readonly service = inject(CourseGroupService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  readonly courseGroups = signal<CourseGroup[]>([]);
  readonly loading = signal(false);

  /** Filters currently applied to the list. */
  filters: CourseGroupQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: CourseGroupQuery = emptyFilters();
  filterVisible = false;

  sortField = 'pkid';
  sortOrder = 1;
  first = 0;
  rows = 20;
  readonly rowsPerPageOptions = [10, 20, 50, 100];

  get activeFilterCount(): number {
    return Object.values(this.filters).filter((v) => v !== null && v !== undefined && v !== '').length;
  }

  ngOnInit(): void {
    this.restoreState();
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.service.query(this.filters).subscribe({
      next: (courseGroups) => {
        this.courseGroups.set(courseGroups);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.courseGroups.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得課程群組資料' });
        }
      },
    });
  }

  openFilters(): void {
    this.draftFilters = { ...this.filters };
    this.filterVisible = true;
  }

  applyFilters(): void {
    const keyword = this.draftFilters.keyword?.trim();
    this.filters = {
      keyword: keyword ? keyword : null,
    };
    this.afterFilterChange();
  }

  clearFilters(): void {
    this.filters = emptyFilters();
    this.draftFilters = emptyFilters();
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

  add(): void {
    void this.router.navigate(['/course-groups', 'new']);
  }

  view(courseGroup: CourseGroup): void {
    void this.router.navigate(['/course-groups', courseGroup.pkid]);
  }

  edit(courseGroup: CourseGroup): void {
    void this.router.navigate(['/course-groups', courseGroup.pkid, 'edit']);
  }

  confirmDelete(courseGroup: CourseGroup): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要刪除主代碼 <b>${courseGroup.pkid}</b>「${escapeHtml(courseGroup.description)}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(courseGroup),
    });
  }

  private delete(courseGroup: CourseGroup): void {
    this.service.delete(courseGroup.pkid).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `課程群組 ${courseGroup.pkid} 已刪除` });
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        const detail =
          err.status === 409
            ? '此課程群組仍被課程或廠商課程群組使用，無法刪除'
            : err.status === 404
              ? '找不到此課程群組'
              : '無法刪除課程群組';
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '刪除失敗', detail });
        }
        if (err.status === 404) {
          this.load();
        }
      },
    });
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
    const filters = this.read<CourseGroupQuery>(FILTERS_KEY);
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
