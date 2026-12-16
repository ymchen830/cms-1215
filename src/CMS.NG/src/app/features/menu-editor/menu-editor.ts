import { HttpErrorResponse } from '@angular/common/http';
import { Component, EnvironmentInjector, OnInit, afterNextRender, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { TagModule } from 'primeng/tag';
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
import { GROUP_HAS_ITEMS, GROUP_NOT_FOUND, ITEM_NOT_FOUND, PROTECTED } from './menu-editor.messages';
import { MenuGroupDialog } from './menu-group-dialog/menu-group-dialog';
import { MenuItemDialog } from './menu-item-dialog/menu-item-dialog';
import { Menu, groupList, itemList } from './menu-list';
import { MenuOrderQueue } from './menu-order-queue';
import { MoveButtons } from './move-buttons/move-buttons';

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

/**
 * Maintains the sidebar menu on one page: the whole tree, inactive entries included, with dialogs to add and
 * edit, and buttons that change the order at once. Deliberately not split into list / detail / form pages.
 */
@Component({
  selector: 'app-menu-editor',
  imports: [ButtonModule, TagModule, ConfirmDialogModule, MenuGroupDialog, MenuItemDialog, MenuTags, MoveButtons],
  providers: [ConfirmationService],
  templateUrl: './menu-editor.html',
  styleUrl: './menu-editor.scss',
})
export class MenuEditor implements OnInit {
  private readonly groupService = inject(MenuGroupService);
  private readonly itemService = inject(MenuItemService);
  private readonly sidebar = inject(MenuService);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);
  /** The app's, so that it still works for an answer that arrives after the user has left the page. */
  private readonly appInjector = inject(EnvironmentInjector);

  protected readonly menuLabel = menuLabel;
  protected readonly protectedMessage = PROTECTED;
  private readonly pages = menuPagesByRoute(inject(Router).config);

  /** In the saved order; what is on screen comes from "orders". */
  protected readonly menu = signal<Menu>({ groups: [], items: [] });
  private readonly orders = new MenuOrderQueue(
    this.menu,
    () => this.onOrderSaved(),
    (err) => this.onOrderFailed(err),
  );
  protected readonly tree = computed(() => {
    const { groups, items } = this.orders.ordered();
    return menuTree(groups, items);
  });
  /** An order was refused because the menu on screen is out of date. */
  protected readonly outdated = signal(false);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  private loadRequest?: Subscription;

  /** The open group dialog: "group" is the one to edit, null adds one. */
  protected readonly groupDialog = signal<{ group: MenuGroup | null } | null>(null);
  /** The open item dialog: "item" is the one to edit, null adds one to the group. */
  protected readonly itemDialog = signal<{ item: MenuItem | null; groupPkid: number } | null>(null);

  ngOnInit(): void {
    this.load();
  }

  /** Keeps showing the current tree until the new one arrives. */
  protected load(): void {
    this.loadRequest?.unsubscribe();
    this.loading.set(true);
    this.loadFailed.set(false);
    this.outdated.set(false);
    this.loadRequest = forkJoin([this.groupService.getAll(), this.itemService.getAll()]).subscribe({
      next: ([groups, items]) => {
        this.keepFocus();
        this.menu.set({ groups, items });
        this.loading.set(false);
      },
      error: () => {
        this.loadFailed.set(true);
        this.loading.set(false);
      },
    });
  }

  /** The dialog has reloaded the sidebar. */
  protected onGroupSaved(group: MenuGroup): void {
    this.groupDialog.set(null);
    // Show it before the reload is done: editing it again must not start from the old values. A new group is last.
    this.updateGroups((groups) =>
      groups.some((g) => g.pkid === group.pkid)
        ? groups.map((g) => (g.pkid === group.pkid ? group : g))
        : [...groups, group],
    );
    this.messages.add({ severity: 'success', summary: '儲存成功', detail: `群組「${menuLabel(group)}」已儲存` });
    this.load();
  }

  /** The dialog has reloaded the sidebar. */
  protected onItemSaved(item: MenuItem): void {
    this.itemDialog.set(null);
    // As with a group, show it at once. A new item, or one that moved to another group, is the last one there.
    this.updateItems((items) =>
      items.some((i) => i.pkid === item.pkid && i.menuGroupPkid === item.menuGroupPkid)
        ? items.map((i) => (i.pkid === item.pkid ? item : i))
        : [...items.filter((i) => i.pkid !== item.pkid), item],
    );
    this.messages.add({ severity: 'success', summary: '儲存成功', detail: `項目「${menuLabel(item)}」已儲存` });
    this.load();
  }

  private updateGroups(change: (groups: MenuGroup[]) => MenuGroup[]): void {
    this.menu.update((menu) => ({ ...menu, groups: change(menu.groups) }));
  }

  private updateItems(change: (items: MenuItem[]) => MenuItem[]): void {
    this.menu.update((menu) => ({ ...menu, items: change(menu.items) }));
  }

  protected moveGroup(group: MenuGroup, step: -1 | 1): void {
    this.keepFocus();
    this.orders.move(groupList(this.groupService), group.pkid, step);
  }

  /** Within its group. */
  protected moveItem(item: MenuItem, step: -1 | 1): void {
    this.keepFocus();
    this.orders.move(itemList(this.itemService, item.menuGroupPkid), item.pkid, step);
  }

  private onOrderSaved(): void {
    this.sidebar.reload();
    if (this.loading()) {
      this.load(); // the tree under way may still have the old order
    }
  }

  private onOrderFailed(err: HttpErrorResponse): void {
    this.keepFocus(); // the rows go back to the saved order
    if (err.status === 400) {
      this.outdated.set(true); // offers the current menu
      this.messages.add({ severity: 'warn', summary: '順序未儲存', detail: '選單已有變動，請重新整理' });
      return;
    }
    if (!isServerError(err)) {
      this.messages.add({ severity: 'error', summary: '儲存失敗', detail: '無法儲存新的順序' });
    }
    if (err.status === 0 || isServerError(err)) {
      this.load(); // it may have been saved after all
    }
  }

  /** Call before a changed order is rendered: an element that is moved in the page loses the focus. */
  private keepFocus(): void {
    const focused = document.activeElement as HTMLElement | null;
    afterNextRender(
      () => {
        if (document.activeElement === document.body) {
          focused?.focus();
        }
      },
      { injector: this.appInjector },
    );
  }

  protected confirmDeleteGroup(group: MenuGroup): void {
    this.confirmDelete(`確定要刪除群組「${escapeHtml(menuLabel(group))}」？`, () => this.deleteGroup(group));
  }

  protected confirmDeleteItem(item: MenuItem): void {
    this.confirmDelete(`確定要刪除項目「${escapeHtml(menuLabel(item))}」？相關的角色授權會一併刪除。`, () => this.deleteItem(item));
  }

  /** The message is shown as HTML. */
  private confirmDelete(message: string, accept: () => void): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept,
    });
  }

  private deleteGroup(group: MenuGroup): void {
    this.groupService.delete(group.pkid).subscribe({
      next: () => {
        // At once: an order that is still to be saved must not include it.
        this.updateGroups((groups) => groups.filter((g) => g.pkid !== group.pkid));
        this.onDeleted(`群組「${menuLabel(group)}」已刪除`);
      },
      error: (err: HttpErrorResponse) =>
        this.onDeleteFailed(err, { 404: GROUP_NOT_FOUND, 409: GROUP_HAS_ITEMS }, '無法刪除群組'),
    });
  }

  private deleteItem(item: MenuItem): void {
    this.itemService.delete(item.pkid).subscribe({
      next: () => {
        // At once: an order that is still to be saved must not include it.
        this.updateItems((items) => items.filter((i) => i.pkid !== item.pkid));
        this.onDeleted(`項目「${menuLabel(item)}」已刪除`);
      },
      error: (err: HttpErrorResponse) =>
        this.onDeleteFailed(err, { 404: ITEM_NOT_FOUND, 409: PROTECTED }, '無法刪除項目'),
    });
  }

  private onDeleted(detail: string): void {
    this.messages.add({ severity: 'success', summary: '刪除成功', detail });
    this.load();
    this.sidebar.reload();
  }

  private onDeleteFailed(err: HttpErrorResponse, reasons: Record<number, string>, otherwise: string): void {
    if (!isServerError(err)) {
      this.messages.add({ severity: 'error', summary: '刪除失敗', detail: reasons[err.status] ?? otherwise });
    }
    if (err.status === 404 || err.status === 409) {
      this.load(); // someone else may have changed the menu
    }
  }

  protected pageExists(item: MenuItem): boolean {
    return this.pages.has(item.route);
  }
}
