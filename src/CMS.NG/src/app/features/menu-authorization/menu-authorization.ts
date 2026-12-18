import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { SelectModule } from 'primeng/select';
import { Subscription, forkJoin } from 'rxjs';
import { isServerError } from '../../core/http/server-error';
import { MenuGroup } from '../../core/menu/menu-group.model';
import { MenuGroupService } from '../../core/menu/menu-group.service';
import { MenuItem } from '../../core/menu/menu-item.model';
import { MenuItemService } from '../../core/menu/menu-item.service';
import { menuLabel } from '../../core/menu/menu-label';
import { menuPagesByRoute } from '../../core/menu/menu-pages';
import { MenuTags } from '../../core/menu/menu-tags';
import { menuTree } from '../../core/menu/menu-tree';
import { MenuService } from '../../core/menu/menu.service';
import { RowAuditBadgeComponent } from '../../core/row-audit/row-audit-badge';
import { AppRoleService } from '../app-roles/app-role.service';
import { MenuAuthorization } from './menu-authorization.model';
import { MenuAuthorizationService } from './menu-authorization.service';

/**
 * 選單授權: choose a role, check the menu items it sees, save them all at once.
 * Only items are authorized; a group's checkbox just checks or clears the items in it.
 * An Admin-only page (behind adminGuard) cannot be granted to another role: the role could not open it.
 * One granted before can still be cleared.
 */
@Component({
  selector: 'app-menu-authorization',
  imports: [FormsModule, ButtonModule, CheckboxModule, ConfirmDialogModule, SelectModule, MenuTags, RowAuditBadgeComponent],
  providers: [ConfirmationService],
  templateUrl: './menu-authorization.html',
  styleUrl: './menu-authorization.scss',
})
export class MenuAuthorizationPage implements OnInit {
  private readonly service = inject(MenuAuthorizationService);
  private readonly roleService = inject(AppRoleService);
  private readonly groupService = inject(MenuGroupService);
  private readonly itemService = inject(MenuItemService);
  private readonly menu = inject(MenuService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly messages = inject(MessageService);

  private readonly pages = menuPagesByRoute(inject(Router).config);
  private readonly auditBadge = viewChild(RowAuditBadgeComponent);
  private roleRequest?: Subscription;
  /** The role on the page (or being loaded), while the dropdown may already show another one. */
  private roleId: string | null = null;

  protected readonly menuLabel = menuLabel;
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly loadError = signal<string | null>(null);

  readonly roleOptions = signal<{ pkid: string; label: string }[]>([]);
  private readonly groups = signal<MenuGroup[]>([]);
  private readonly items = signal<MenuItem[]>([]);

  /** What the dropdown shows. */
  readonly pickedRoleId = signal<string | null>(null);
  /** The role's authorization as last loaded or saved; null when no role is loaded. */
  readonly authorization = signal<MenuAuthorization | null>(null);
  /** pkids of the checked items. */
  private readonly checked = signal<ReadonlySet<number>>(new Set());

  readonly dirty = computed(() => {
    const saved = this.authorization()?.menuItemPkids ?? [];
    const checked = this.checked();
    return saved.length !== checked.size || saved.some((pkid) => !checked.has(pkid));
  });

  /** The menu with its check marks. Groups without items are left out: there is nothing to authorize. */
  readonly tree = computed(() => {
    const seesAllItems = this.authorization()?.seesAllItems ?? false;
    const checked = this.checked();
    return menuTree(this.groups(), this.items())
      .filter((node) => node.items.length > 0)
      .map((node) => {
        const items = node.items.map((item) => {
          const itemChecked = seesAllItems || checked.has(item.pkid);
          const adminOnly = !seesAllItems && !!this.pages.get(item.route)?.adminOnly;
          // Only clearing is left for an Admin-only page.
          return { ...item, checked: itemChecked, adminOnly, grantable: !adminOnly || itemChecked };
        });
        // The group's mark counts only what can be checked, so a group whose Admin-only pages stay clear is "all".
        const grantable = items.filter((item) => item.grantable);
        const count = grantable.filter((item) => item.checked).length;
        return {
          ...node.group,
          items,
          grantable: grantable.length > 0,
          checked: grantable.length > 0 && count === grantable.length,
          partlyChecked: count > 0 && count < grantable.length,
        };
      });
  });

  ngOnInit(): void {
    forkJoin({
      roles: this.roleService.getLookup(),
      groups: this.groupService.getAll(),
      items: this.itemService.getAll(),
    }).subscribe({
      next: ({ roles, groups, items }) => {
        this.roleOptions.set(roles.map((r) => ({ pkid: r.roleId, label: `${r.roleName} (${r.roleId})` })));
        this.groups.set(groups);
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set('無法載入資料');
        this.loading.set(false);
      },
    });
  }

  /** Asks first when changes would be lost; until then the page keeps the current role. */
  pickRole(roleId: string): void {
    this.pickedRoleId.set(roleId);
    if (!this.dirty()) {
      this.loadRole(roleId);
      return;
    }

    this.confirmation.confirm({
      header: '確認切換角色',
      icon: 'pi pi-exclamation-triangle',
      message: '尚未儲存的變更將會遺失，確定要切換角色？',
      acceptLabel: '切換角色',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.loadRole(roleId),
      reject: () => this.pickedRoleId.set(this.roleId),
    });
  }

  toggleItem(item: { pkid: number; checked: boolean; grantable: boolean }): void {
    if (item.grantable) {
      this.setChecked([item.pkid], !item.checked);
    }
  }

  /** Checks the group's items, leaving its Admin-only pages out, or clears them all. */
  toggleGroup(group: { checked: boolean; items: { pkid: number; adminOnly: boolean }[] }): void {
    const items = group.checked ? group.items : group.items.filter((item) => !item.adminOnly);
    this.setChecked(
      items.map((item) => item.pkid),
      !group.checked,
    );
  }

  save(): void {
    const authorization = this.authorization();
    if (!authorization || authorization.seesAllItems || !this.dirty() || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.service.update({ roleId: authorization.roleId, menuItemPkids: [...this.checked()] }).subscribe({
      next: (saved) => {
        this.saving.set(false);
        this.show(saved);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `角色 ${saved.roleId} 的選單授權已儲存` });
        this.menu.reload();
        this.auditBadge()?.reload();
        this.reloadItems();
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail: this.errorDetail(err) });
        }
      },
    });
  }

  /** For the 尚未授權 marks. When this fails the marks are only out of date, so the page stays as it is. */
  private reloadItems(): void {
    this.itemService.getAll().subscribe({ next: (items) => this.items.set(items), error: () => {} });
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 409:
        return '系統管理員可看到所有啟用的選單';
      case 404:
        return '找不到此角色';
      case 400:
        return '部分選單項目已不存在，請重新整理頁面';
      default:
        return '無法儲存選單授權';
    }
  }

  private setChecked(pkids: number[], checked: boolean): void {
    const next = new Set(this.checked());
    for (const pkid of pkids) {
      if (checked) {
        next.add(pkid);
      } else {
        next.delete(pkid);
      }
    }
    this.checked.set(next);
  }

  private loadRole(roleId: string): void {
    // An answer still on its way for the previous role must not replace this one's.
    this.roleRequest?.unsubscribe();
    this.roleId = roleId;
    this.show(null);
    this.loadError.set(null);
    this.loading.set(true);
    this.roleRequest = this.service.getByRoleId(roleId).subscribe({
      next: (authorization) => {
        this.show(authorization);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.loadError.set(err.status === 404 ? '找不到此角色' : '無法載入選單授權');
        this.loading.set(false);
      },
    });
  }

  private show(authorization: MenuAuthorization | null): void {
    this.authorization.set(authorization);
    this.checked.set(new Set(authorization?.menuItemPkids));
  }
}
