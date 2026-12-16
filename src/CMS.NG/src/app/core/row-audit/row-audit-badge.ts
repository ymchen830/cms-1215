import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { TableModule } from 'primeng/table';
import { RowAuditEntry } from './row-audit.model';
import { RowAuditService } from './row-audit.service';

/**
 * Toolbar badge with the latest change of one record; clicking it opens the full change history.
 * `<app-row-audit-badge tableName="Course" [pkid]="course.pkid" />`
 */
@Component({
  selector: 'app-row-audit-badge',
  imports: [DatePipe, ButtonModule, DialogModule, TableModule],
  templateUrl: './row-audit-badge.html',
  styleUrl: './row-audit-badge.scss',
})
export class RowAuditBadgeComponent {
  private readonly service = inject(RowAuditService);

  /** Database table name, as written to RowAudit.TableName. */
  readonly tableName = input.required<string>();
  readonly pkid = input.required<number>();

  /** Newest first; null until loaded (or when loading failed). */
  readonly entries = signal<RowAuditEntry[] | null>(null);
  readonly failed = signal(false);
  readonly latest = computed(() => this.entries()?.[0] ?? null);
  readonly dialogVisible = signal(false);

  private readonly reloadCount = signal(0);
  private loadedKey = '';

  constructor() {
    // Loads on start, when the record changes, and on reload().
    effect((onCleanup) => {
      const tableName = this.tableName();
      const pkid = this.pkid();
      this.reloadCount();

      // A reload keeps showing the current rows; another record must not show the previous one's.
      const key = `${tableName}/${pkid}`;
      if (key !== this.loadedKey) {
        this.loadedKey = key;
        this.entries.set(null);
      }
      this.failed.set(false);

      const subscription = this.service.getHistory(tableName, pkid).subscribe({
        next: (entries) => this.entries.set(entries),
        error: () => {
          this.entries.set(null);
          this.failed.set(true);
        },
      });
      onCleanup(() => subscription.unsubscribe());
    });
  }

  /** Fetches the history again; call it after changing the record without leaving the page. */
  reload(): void {
    this.reloadCount.update((n) => n + 1);
  }

  open(): void {
    this.reload();
    this.dialogVisible.set(true);
  }
}
