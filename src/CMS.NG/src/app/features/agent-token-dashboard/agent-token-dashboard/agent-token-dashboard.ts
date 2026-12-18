import { DecimalPipe, PercentPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ChartModule } from 'primeng/chart';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { SelectButtonModule } from 'primeng/selectbutton';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TooltipModule } from 'primeng/tooltip';
import { isServerError } from '../../../core/http/server-error';
import { AppUserLookup } from '../../app-users/app-user.model';
import { AppUserService } from '../../app-users/app-user.service';
import { formatDate, parseDate } from '../../courses/course-date';
import { FILTERS_KEY as LIST_FILTERS_KEY, PAGE_KEY as LIST_PAGE_KEY } from '../../agent-token-daily/agent-token-daily-list/agent-token-daily-list';
import { AgentTokenSummary, AgentTokenSummaryDay, AgentTokenSummaryGroup } from '../agent-token-dashboard.model';
import { AgentTokenDashboardService } from '../agent-token-dashboard.service';
import {
  Comparison,
  OTHER_COLOR,
  OTHER_LABEL,
  PeriodPreset,
  cacheHitRate,
  compactNumber,
  costComparison,
  dayCount,
  insights,
  modelColors,
  presetRange,
  previousRange,
  rangeError,
  shortDate,
  taipeiToday,
  tokenComparison,
  weekday,
} from '../agent-token-insights';

export const DASHBOARD_STATE_KEY = 'agent-token-dashboard-state';

type Metric = 'cost' | 'tokensIn' | 'tokensOut';
type GroupTab = 'model' | 'project' | 'user';

/** What the page remembers in sessionStorage. */
interface DashboardState {
  preset: PeriodPreset;
  customFrom: string | null;
  customTo: string | null;
  userId: string | null;
  project: string | null;
  model: string | null;
}

const defaultState = (): DashboardState => ({
  preset: '30d',
  customFrom: null,
  customTo: null,
  userId: null,
  project: null,
  model: null,
});

const trimmed = (value: string | null | undefined): string | null => value?.trim() || null;

@Component({
  selector: 'app-agent-token-dashboard',
  imports: [
    DecimalPipe,
    PercentPipe,
    FormsModule,
    ButtonModule,
    ChartModule,
    DatePickerModule,
    InputTextModule,
    SelectModule,
    SelectButtonModule,
    TableModule,
    TagModule,
    TooltipModule,
  ],
  templateUrl: './agent-token-dashboard.html',
  styleUrl: './agent-token-dashboard.scss',
})
export class AgentTokenDashboard implements OnInit {
  private readonly service = inject(AgentTokenDashboardService);
  private readonly userService = inject(AppUserService);
  private readonly messages = inject(MessageService);
  private readonly router = inject(Router);

  readonly presetOptions: { label: string; value: PeriodPreset }[] = [
    { label: '近 7 天', value: '7d' },
    { label: '近 30 天', value: '30d' },
    { label: '本月', value: 'month' },
    { label: '上月', value: 'lastMonth' },
    { label: '自訂', value: 'custom' },
  ];
  readonly metricOptions: { label: string; value: Metric }[] = [
    { label: '費用', value: 'cost' },
    { label: '輸入 token', value: 'tokensIn' },
    { label: '輸出 token', value: 'tokensOut' },
  ];
  readonly groupOptions: { label: string; value: GroupTab }[] = [
    { label: '模型', value: 'model' },
    { label: '專案', value: 'project' },
    { label: '使用者', value: 'user' },
  ];

  /** Filters being edited in the filter row (applied on 搜尋). */
  state: DashboardState = defaultState();
  customFrom: Date | null = null;
  customTo: Date | null = null;
  userOptions: { pkid: string; label: string }[] = [];

  readonly summary = signal<AgentTokenSummary | null>(null);
  readonly loading = signal(false);
  /** The range of the summary shown. */
  readonly range = signal<{ from: string; to: string } | null>(null);
  readonly metric = signal<Metric>('cost');
  readonly groupTab = signal<GroupTab>('model');

  readonly hasUsage = computed(() => (this.summary()?.totals.sessionCount ?? 0) > 0);
  readonly insightList = computed(() => {
    const s = this.summary();
    return s ? insights(s) : [];
  });
  /** Newest first for the table. */
  readonly tableDays = computed(() => [...(this.summary()?.days ?? [])].reverse());
  readonly previousLabel = computed(() => {
    const r = this.range();
    if (!r) return '';
    const p = previousRange(r.from, r.to);
    return `與 ${p.from}～${p.to} 比較`;
  });
  readonly costChange = computed(() => {
    const s = this.summary();
    return s ? costComparison(s.totals, s.previousTotals) : ({ kind: 'none' } as Comparison);
  });
  readonly tokenChange = computed(() => {
    const s = this.summary();
    return s ? tokenComparison(s.totals, s.previousTotals) : ({ kind: 'none' } as Comparison);
  });
  readonly cacheRate = computed(() => {
    const t = this.summary()?.totals;
    return t ? cacheHitRate(t.cacheReadTokens, t.tokensIn) : null;
  });
  /** Percentage points against the previous period; null when it had no input. */
  readonly cacheRatePoints = computed(() => {
    const s = this.summary();
    const now = this.cacheRate();
    if (!s || now === null || s.previousTotals.sessionCount === 0) return null;
    const before = cacheHitRate(s.previousTotals.cacheReadTokens, s.previousTotals.tokensIn);
    return before === null ? null : Math.round((now - before) * 100);
  });
  readonly dayTotal = computed(() => {
    const r = this.range();
    return r ? dayCount(r.from, r.to) : 0;
  });

  /** The top five groups of the selected tab, with the bar width (share of the largest known cost). */
  readonly topGroups = computed(() => {
    const s = this.summary();
    if (!s) return [];
    const groups: AgentTokenSummaryGroup[] =
      this.groupTab() === 'model' ? s.byModel : this.groupTab() === 'project' ? s.byProject : s.byUser;
    const top = groups.slice(0, 5);
    const max = Math.max(0, ...top.map((g) => g.cost ?? 0));
    return top.map((g) => ({ ...g, width: g.cost && max > 0 ? Math.max(2, (g.cost / max) * 100) : 0 }));
  });

  /** Stacked daily bars, one dataset per model (models past the seventh color folded into 其他). */
  readonly chartData = computed(() => {
    const s = this.summary();
    if (!s) return null;
    const metric = this.metric();
    const colors = modelColors(s.dayModels.map((m) => m.model));
    const index = new Map(s.days.map((d, i) => [d.usageDate, i]));
    const series = new Map<string, { label: string; color: string; data: number[] }>();
    for (const m of s.dayModels) {
      const color = colors.get(m.model) ?? OTHER_COLOR;
      const label = color === OTHER_COLOR ? OTHER_LABEL : m.model;
      let set = series.get(label);
      if (!set) {
        set = { label, color, data: s.days.map(() => 0) };
        series.set(label, set);
      }
      const i = index.get(m.usageDate);
      if (i !== undefined) set.data[i] += metric === 'cost' ? (m.cost ?? 0) : m[metric];
    }
    return {
      labels: s.days.map((d) => shortDate(d.usageDate)),
      datasets: [...series.values()].map((set) => ({
        label: set.label,
        data: set.data,
        backgroundColor: set.color,
        // A 2px surface gap between stacked segments.
        borderColor: '#ffffff',
        borderWidth: { top: 2 },
        borderSkipped: false,
        maxBarThickness: 28,
      })),
    };
  });

  readonly chartOptions = computed(() => {
    const metric = this.metric();
    const format = (v: number) => (metric === 'cost' ? 'US$' + v.toFixed(2) : v.toLocaleString());
    return {
      maintainAspectRatio: false,
      animation: false,
      interaction: { mode: 'index', intersect: false },
      plugins: {
        legend: { position: 'top', align: 'start', labels: { color: '#191919', boxWidth: 12 } },
        tooltip: {
          callbacks: {
            label: (ctx: { dataset: { label: string }; parsed: { y: number } }) =>
              `${ctx.dataset.label}: ${format(ctx.parsed.y)}`,
          },
        },
      },
      scales: {
        x: { stacked: true, grid: { display: false }, ticks: { color: '#666666', autoSkip: true, maxRotation: 0 } },
        y: {
          stacked: true,
          beginAtZero: true,
          grid: { color: '#ececec' },
          ticks: { color: '#666666', callback: (v: number) => (metric === 'cost' ? '$' + v : compactNumber(v)) },
        },
      },
    };
  });

  readonly compact = compactNumber;
  readonly weekday = weekday;
  readonly hitRate = cacheHitRate;

  ngOnInit(): void {
    this.restoreState();
    this.loadLookups();
    this.search();
  }

  /** Applies the filter row: works out the range and loads the summary. */
  search(): void {
    const s = this.state;
    s.customFrom = formatDate(this.customFrom);
    s.customTo = formatDate(this.customTo);
    const range =
      s.preset === 'custom' ? { from: s.customFrom, to: s.customTo } : presetRange(s.preset, taipeiToday())!;
    const error = rangeError(range.from, range.to);
    if (error) {
      this.messages.add({ severity: 'warn', summary: '期間不正確', detail: error });
      return;
    }
    s.project = trimmed(s.project);
    s.model = trimmed(s.model);
    sessionStorage.setItem(DASHBOARD_STATE_KEY, JSON.stringify(s));
    this.load(range.from!, range.to!);
  }

  clearFilters(): void {
    this.state = { ...defaultState(), preset: this.state.preset, customFrom: this.state.customFrom, customTo: this.state.customTo };
    this.search();
  }

  /** Opens the daily list on that day, with the same filters, on its first page. */
  openDay(day: AgentTokenSummaryDay): void {
    sessionStorage.setItem(
      LIST_FILTERS_KEY,
      JSON.stringify({
        userId: this.state.userId,
        usageDateFrom: day.usageDate,
        usageDateTo: day.usageDate,
        project: this.state.project,
        model: this.state.model,
      }),
    );
    let rows = 20;
    try {
      rows = JSON.parse(sessionStorage.getItem(LIST_PAGE_KEY) ?? '{}').rows ?? 20;
    } catch {
      // keep 20
    }
    sessionStorage.setItem(LIST_PAGE_KEY, JSON.stringify({ first: 0, rows }));
    void this.router.navigate(['/agent-token-daily']);
  }

  /** "+12%" / "−8%" (with 部分未知 when either period has unpriced rows). */
  changeText(c: Comparison): string {
    if (c.kind !== 'change') return '—';
    const pct = Math.round(c.ratio * 100);
    return (pct > 0 ? '+' : pct < 0 ? '−' : '') + Math.abs(pct) + '%' + (c.partlyUnknown ? '（部分未知）' : '');
  }

  private load(from: string, to: string): void {
    const s = this.state;
    this.loading.set(true);
    this.service
      .summary({ usageDateFrom: from, usageDateTo: to, userId: s.userId, project: s.project, model: s.model })
      .subscribe({
        next: (summary) => {
          this.summary.set(summary);
          this.range.set({ from, to });
          this.loading.set(false);
        },
        error: (err: HttpErrorResponse) => {
          this.loading.set(false);
          if (!isServerError(err)) {
            this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得 Token 儀表板資料' });
          }
        },
      });
  }

  private loadLookups(): void {
    this.userService.getLookup().subscribe({
      next: (users: AppUserLookup[]) => {
        this.userOptions = users.map((u) => ({ pkid: u.userId, label: `${u.userName} (${u.userId})` }));
      },
      error: () => {
        this.userOptions = [];
      },
    });
  }

  private restoreState(): void {
    try {
      const raw = sessionStorage.getItem(DASHBOARD_STATE_KEY);
      if (raw) this.state = { ...defaultState(), ...(JSON.parse(raw) as Partial<DashboardState>) };
    } catch {
      this.state = defaultState();
    }
    if (!this.presetOptions.some((o) => o.value === this.state.preset)) this.state.preset = '30d';
    this.customFrom = parseDate(this.state.customFrom);
    this.customTo = parseDate(this.state.customTo);
  }
}
