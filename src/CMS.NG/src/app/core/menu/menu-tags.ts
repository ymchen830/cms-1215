import { Component, input } from '@angular/core';
import { TagModule } from 'primeng/tag';

/** What an Admin should notice about a menu group or item on the maintenance pages: 已停用, 尚未授權. */
@Component({
  selector: 'app-menu-tags',
  imports: [TagModule],
  template: `
    @if (!entry().isActive) {
      <p-tag severity="secondary" value="已停用" />
    }
    @if (entry().authorizedRoleCount === 0) {
      <p-tag severity="warn" value="尚未授權" title="除了 Admin，沒有角色看得到此項目" />
    }
  `,
  styles: ':host { display: contents; }', // the tags take part in the row's own flex layout
})
export class MenuTags {
  /** Only items have an authorizedRoleCount: groups are not authorized. */
  readonly entry = input.required<{ isActive: boolean; authorizedRoleCount?: number }>();
}
