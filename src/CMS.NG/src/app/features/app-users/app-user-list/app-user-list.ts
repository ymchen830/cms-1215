import { DatePipe } from '@angular/common';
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
import { TagModule } from 'primeng/tag';
import { isServerError } from '../../../core/http/server-error';
import { AppRoleLookup } from '../../app-roles/app-role.model';
import { AppRoleService } from '../../app-roles/app-role.service';
import { AppUser, AppUserQuery } from '../app-user.model';
import { AppUserService } from '../app-user.service';

export const FILTERS_KEY = 'app-user-list-filters';
export const SORT_KEY = 'app-user-list-sort';
export const PAGE_KEY = 'app-user-list-page';

/** Table row: the user plus a flat, sortable role-name column. */
export interface AppUserRow extends AppUser {
  roleNames: string;
}

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

const escapeHtml = (value: string): string =>
  value.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);

const emptyFilters = (): AppUserQuery => ({ keyword: null, isActive: null, roleId: null });

@Component({
  selector: 'app-app-user-list',
  imports: [
    DatePipe,
    FormsModule,
    TableModule,
    ButtonModule,
    DrawerModule,
    InputTextModule,
    SelectModule,
    TagModule,
    ConfirmDialogModule,
  ],
  providers: [ConfirmationService],
  templateUrl: './app-user-list.html',
  styleUrl: './app-user-list.scss',
})
export class AppUserList implements OnInit {
  private readonly service = inject(AppUserService);
  private readonly roleService = inject(AppRoleService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);

  readonly users = signal<AppUserRow[]>([]);
  readonly loading = signal(false);

  /** Filters currently applied to the list. */
  filters: AppUserQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: AppUserQuery = emptyFilters();
  filterVisible = false;

  readonly activeOptions: { pkid: boolean; label: string }[] = [
    { pkid: true, label: '啟用' },
    { pkid: false, label: '停用' },
  ];
  private roleOptionList: { pkid: string; label: string }[] = [];

  sortField = 'userId';
  sortOrder = 1;
  first = 0;
  rows = 20;
  readonly rowsPerPageOptions = [10, 20, 50, 100];

  /** Role dropdown options, mapped to `{ pkid, label }`. */
  get roleOptions(): { pkid: string; label: string }[] {
    return this.roleOptionList;
  }

  get activeFilterCount(): number {
    return Object.values(this.filters).filter((v) => v !== null && v !== undefined && v !== '').length;
  }

  ngOnInit(): void {
    this.restoreState();
    this.loadLookups();
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.service.query(this.filters).subscribe({
      next: (users) => {
        this.users.set(users.map((u) => ({ ...u, roleNames: u.roles.map((r) => r.roleName).join('、') })));
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.users.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得使用者資料' });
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
      isActive: this.draftFilters.isActive ?? null,
      roleId: this.draftFilters.roleId ? this.draftFilters.roleId : null,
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
    void this.router.navigate(['/app-users', 'new']);
  }

  view(user: AppUser): void {
    void this.router.navigate(['/app-users', user.userId]);
  }

  edit(user: AppUser): void {
    void this.router.navigate(['/app-users', user.userId, 'edit']);
  }

  confirmDelete(user: AppUser): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要刪除使用者 <b>${escapeHtml(user.userId)}</b>「${escapeHtml(user.userName)}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(user),
    });
  }

  private delete(user: AppUser): void {
    this.service.delete(user.userId).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `使用者 ${user.userId} 已刪除` });
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        const detail =
          err.status === 404
            ? '找不到此使用者'
            : err.status === 409
              ? (err.error?.message ?? '此使用者仍有相關記錄，無法刪除') // the API says why, e.g. agent token usage
              : '無法刪除使用者';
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
    this.roleService.getLookup().subscribe({
      next: (roles: AppRoleLookup[]) => {
        this.roleOptionList = roles.map((r) => ({ pkid: r.roleId, label: `${r.roleName} (${r.roleId})` }));
      },
      error: () => {
        this.roleOptionList = [];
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
    const filters = this.read<AppUserQuery>(FILTERS_KEY);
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
