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
import { Partner, PartnerQuery } from '../partner.model';
import { PartnerService } from '../partner.service';

export const FILTERS_KEY = 'partner-list-filters';
export const SORT_KEY = 'partner-list-sort';
export const PAGE_KEY = 'partner-list-page';

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

const emptyFilters = (): PartnerQuery => ({
  keyword: null,
});

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

@Component({
  selector: 'app-partner-list',
  imports: [FormsModule, TableModule, ButtonModule, DrawerModule, InputTextModule, ConfirmDialogModule],
  providers: [ConfirmationService],
  templateUrl: './partner-list.html',
  styleUrl: './partner-list.scss',
})
export class PartnerList implements OnInit {
  private readonly service = inject(PartnerService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  readonly partners = signal<Partner[]>([]);
  readonly loading = signal(false);

  /** Filters currently applied to the list. */
  filters: PartnerQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: PartnerQuery = emptyFilters();
  filterVisible = false;

  sortField = 'displayOrder';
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
      next: (partners) => {
        this.partners.set(partners);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.partners.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得合作廠商資料' });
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
    void this.router.navigate(['/partners', 'new']);
  }

  view(partner: Partner): void {
    void this.router.navigate(['/partners', partner.pkid]);
  }

  edit(partner: Partner): void {
    void this.router.navigate(['/partners', partner.pkid, 'edit']);
  }

  confirmDelete(partner: Partner): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要刪除主代碼 <b>${partner.pkid}</b>「${escapeHtml(partner.name)}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(partner),
    });
  }

  private delete(partner: Partner): void {
    this.service.delete(partner.pkid).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `合作廠商 ${partner.pkid} 已刪除` });
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        const detail =
          err.status === 409
            ? '此廠商仍被課程、認證或課程群組使用，無法刪除'
            : err.status === 404
              ? '找不到此合作廠商'
              : '無法刪除合作廠商';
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
    const filters = this.read<PartnerQuery>(FILTERS_KEY);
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
