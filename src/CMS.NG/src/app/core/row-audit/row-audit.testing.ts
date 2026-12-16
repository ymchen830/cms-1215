import { Provider } from '@angular/core';
import { ComponentFixture } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { of } from 'rxjs';
import { RowAuditBadgeComponent } from './row-audit-badge';
import { RowAuditService } from './row-audit.service';

/** Test helper: pages containing the badge need no HttpClient; every record has an empty history. */
export function provideRowAuditStub(): Provider {
  return { provide: RowAuditService, useValue: { getHistory: () => of([]) } };
}

/** Test helper: the record the page's toolbar badge points at, or null when the page shows no badge. */
export function auditBadgeTarget(
  fixture: ComponentFixture<unknown>,
  container = '.page-header .start',
): { tableName: string; pkid: number } | null {
  const badge = fixture.debugElement.query(By.css(container))?.query(By.directive(RowAuditBadgeComponent));
  const component = badge?.componentInstance as RowAuditBadgeComponent | undefined;
  return component ? { tableName: component.tableName(), pkid: component.pkid() } : null;
}
