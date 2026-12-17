import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { DrawerModule } from 'primeng/drawer';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { isServerError } from '../../../core/http/server-error';
import { PublishStatus, PublishStatusQuery } from '../publish-status.model';
import { PublishStatusService } from '../publish-status.service';

export const FILTERS_KEY = 'publish-status-list-filters';
export const SORT_KEY = 'publish-status-list-sort';
export const PAGE_KEY = 'publish-status-list-page';

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

const emptyFilters = (): PublishStatusQuery => ({
  keyword: null,
  isDraft: null,
  isPublished: null,
  isDiscontinued: null,
});

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

@Component({
  selector: 'app-publish-status-list',
  imports: [FormsModule, TableModule, ButtonModule, DrawerModule, InputTextModule, SelectModule, ConfirmDialogModule],
  providers: [ConfirmationService],
  templateUrl: './publish-status-list.html',
  styleUrl: './publish-status-list.scss',
})
export class PublishStatusList implements OnInit {
  private readonly service = inject(PublishStatusService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  readonly statuses = signal<PublishStatus[]>([]);
  readonly loading = signal(false);

  /** Tri-state options for the bool filters (cleared = 全部). */
  readonly boolOptions: { pkid: boolean; label: string }[] = [
    { pkid: true, label: '是' },
    { pkid: false, label: '否' },
  ];

  /** Filters currently applied to the list. */
  filters: PublishStatusQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: PublishStatusQuery = emptyFilters();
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
      next: (statuses) => {
        this.statuses.set(statuses);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.statuses.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得發布狀態資料' });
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
      isDraft: this.draftFilters.isDraft ?? null,
      isPublished: this.draftFilters.isPublished ?? null,
      isDiscontinued: this.draftFilters.isDiscontinued ?? null,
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
    void this.router.navigate(['/publish-statuses', 'new']);
  }

  view(status: PublishStatus): void {
    void this.router.navigate(['/publish-statuses', status.pkid]);
  }

  edit(status: PublishStatus): void {
    void this.router.navigate(['/publish-statuses', status.pkid, 'edit']);
  }

  confirmDelete(status: PublishStatus): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要刪除主代碼 <b>${status.pkid}</b>「${escapeHtml(status.description)}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(status),
    });
  }

  private delete(status: PublishStatus): void {
    this.service.delete(status.pkid).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `發布狀態 ${status.pkid} 已刪除` });
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        const detail =
          err.status === 409
            ? '此狀態仍被課程或促銷活動使用，無法刪除'
            : err.status === 404
              ? '找不到此發布狀態'
              : '無法刪除發布狀態';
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
    const filters = this.read<PublishStatusQuery>(FILTERS_KEY);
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
