import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DrawerModule } from 'primeng/drawer';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { isServerError } from '../../../core/http/server-error';
import { AppUserLookup } from '../../app-users/app-user.model';
import { AppUserService } from '../../app-users/app-user.service';
import { formatDate, parseDate } from '../../courses/course-date';
import { AgentTokenDaily, AgentTokenDailyQuery } from '../agent-token-daily.model';
import { AgentTokenDailyService } from '../agent-token-daily.service';

export const FILTERS_KEY = 'agent-token-daily-list-filters';
export const SORT_KEY = 'agent-token-daily-list-sort';
export const PAGE_KEY = 'agent-token-daily-list-page';

interface SortState {
  field: string;
  order: number;
}

interface PageState {
  first: number;
  rows: number;
}

/** Filters being edited in the drawer: the query with Date objects for the pickers. */
interface DraftFilters {
  userId: string | null;
  usageDateFrom: Date | null;
  usageDateTo: Date | null;
  project: string | null;
  model: string | null;
}

/** Sums of the rows the current filters return (all pages). */
export interface AgentTokenDailyTotals {
  tokensIn: number;
  tokensOut: number;
  /** Sum of the known costs; null when no row has a known cost (shown as 未知). */
  cost: number | null;
  /** True when part of the cost is unknown: some rows have no known cost, or a row is itself partly unknown (shown as 部分未知). */
  costPartlyUnknown: boolean;
}

const emptyFilters = (): AgentTokenDailyQuery => ({
  userId: null,
  usageDateFrom: null,
  usageDateTo: null,
  project: null,
  model: null,
});

const toDraft = (f: AgentTokenDailyQuery): DraftFilters => ({
  userId: f.userId ?? null,
  usageDateFrom: parseDate(f.usageDateFrom),
  usageDateTo: parseDate(f.usageDateTo),
  project: f.project ?? null,
  model: f.model ?? null,
});

const trimmed = (value: string | null | undefined): string | null => value?.trim() || null;

/** The same cost rule as the Token dashboard: the known costs summed, null only when none is known. */
export function sumTotals(rows: AgentTokenDaily[]): AgentTokenDailyTotals {
  const known = rows.filter((r) => r.cost !== null);
  return {
    tokensIn: rows.reduce((sum, r) => sum + r.tokensIn, 0),
    tokensOut: rows.reduce((sum, r) => sum + r.tokensOut, 0),
    cost: known.length ? known.reduce((sum, r) => sum + (r.cost ?? 0), 0) : null,
    costPartlyUnknown: known.length > 0 && (known.length < rows.length || known.some((r) => r.costPartlyUnknown)),
  };
}

@Component({
  selector: 'app-agent-token-daily-list',
  imports: [
    DecimalPipe,
    FormsModule,
    TableModule,
    ButtonModule,
    DatePickerModule,
    DrawerModule,
    InputTextModule,
    SelectModule,
    TagModule,
  ],
  templateUrl: './agent-token-daily-list.html',
  styleUrl: './agent-token-daily-list.scss',
})
export class AgentTokenDailyList implements OnInit {
  private readonly service = inject(AgentTokenDailyService);
  private readonly userService = inject(AppUserService);
  private readonly messages = inject(MessageService);

  /** The rows the current filters return (all pages). */
  readonly usageRows = signal<AgentTokenDaily[]>([]);
  readonly loading = signal(false);
  readonly totals = computed(() => sumTotals(this.usageRows()));

  /** Filters currently applied to the list. */
  filters: AgentTokenDailyQuery = emptyFilters();
  /** Filters being edited in the drawer (applied on search). */
  draftFilters: DraftFilters = toDraft(emptyFilters());
  filterVisible = false;

  private userOptionList: { pkid: string; label: string }[] = [];

  sortField = 'usageDate';
  sortOrder = -1;
  first = 0;
  rows = 20;
  readonly rowsPerPageOptions = [10, 20, 50, 100];

  /** User dropdown options, mapped to `{ pkid, label }`. */
  get userOptions(): { pkid: string; label: string }[] {
    return this.userOptionList;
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
      next: (rows) => {
        this.usageRows.set(rows);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.usageRows.set([]);
        this.loading.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得 Agent Token 用量' });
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
    this.filters = {
      userId: d.userId ? d.userId : null,
      usageDateFrom: formatDate(d.usageDateFrom),
      usageDateTo: formatDate(d.usageDateTo),
      project: trimmed(d.project),
      model: trimmed(d.model),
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

  private loadLookups(): void {
    this.userService.getLookup().subscribe({
      next: (users: AppUserLookup[]) => {
        this.userOptionList = users.map((u) => ({ pkid: u.userId, label: `${u.userName} (${u.userId})` }));
      },
      error: () => {
        this.userOptionList = [];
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
    const filters = this.read<AgentTokenDailyQuery>(FILTERS_KEY);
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
