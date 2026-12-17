import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DrawerModule } from 'primeng/drawer';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { isServerError } from '../../../core/http/server-error';
import { AppRole, AppRoleQuery } from '../app-role.model';
import { AppRoleService } from '../app-role.service';

export const FILTERS_KEY = 'app-role-list-filters';
export const SORT_KEY = 'app-role-list-sort';
export const PAGE_KEY = 'app-role-list-page';

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

const emptyFilters = (): AppRoleQuery => ({
  keyword: null,
  permissionLevelMin: null,
  permissionLevelMax: null,
});

@Component({
  selector: 'app-app-role-list',
  imports: [FormsModule, TableModule, ButtonModule, DrawerModule, InputTextModule, InputNumberModule],
  templateUrl: './app-role-list.html',
  styleUrl: './app-role-list.scss',
})
export class AppRoleList implements OnInit {
  private readonly service = inject(AppRoleService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  readonly roles = signal<AppRole[]>([]);
  readonly loading = signal(false);

  /** Filters currently applied to the list. */
  filters: AppRoleQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: AppRoleQuery = emptyFilters();
  filterVisible = false;

  sortField = 'roleId';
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
      next: (roles) => {
        this.roles.set(roles);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.roles.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得角色資料' });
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
      permissionLevelMin: this.draftFilters.permissionLevelMin ?? null,
      permissionLevelMax: this.draftFilters.permissionLevelMax ?? null,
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
    void this.router.navigate(['/app-roles', 'new']);
  }

  view(role: AppRole): void {
    void this.router.navigate(['/app-roles', role.roleId]);
  }

  edit(role: AppRole): void {
    void this.router.navigate(['/app-roles', role.roleId, 'edit']);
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
    const filters = this.read<AppRoleQuery>(FILTERS_KEY);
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
