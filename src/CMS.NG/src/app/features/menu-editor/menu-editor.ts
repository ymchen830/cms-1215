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
import { GROUP_HAS_ITEMS, GROUP_NOT_FOUND } from './menu-editor.messages';
import { MenuGroupDialog } from './menu-group-dialog/menu-group-dialog';
import { MoveButtons } from './move-buttons/move-buttons';

/** A new order of the groups (groupPkid null) or of the items in one group. */
interface MenuOrder {
  groupPkid: number | null;
  pkids: number[];
}

/** Rows the order does not know, added since, go last. */
function inOrder<T extends { pkid: number }>(rows: T[], { pkids }: MenuOrder): T[] {
  const place = (row: T) => (pkids.includes(row.pkid) ? pkids.indexOf(row.pkid) : pkids.length);
  return [...rows].sort((a, b) => place(a) - place(b));
}

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

/**
 * Maintains the sidebar menu on one page: the whole tree, inactive entries included, with dialogs to add and
 * edit, and buttons that change the order at once. Deliberately not split into list / detail / form pages.
 */
@Component({
  selector: 'app-menu-editor',
  imports: [ButtonModule, TagModule, ConfirmDialogModule, MenuGroupDialog, MenuTags, MoveButtons],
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
  private readonly pages = menuPagesByRoute(inject(Router).config);

  private readonly groups = signal<MenuGroup[]>([]);
  private readonly items = signal<MenuItem[]>([]);
  /**
   * Orders on screen that are not saved yet; the first one is being saved. "groups" and "items" keep the saved
   * order, so an order that cannot be saved disappears from the tree by taking it out of this list.
   */
  private readonly unsavedOrders = signal<MenuOrder[]>([]);
  protected readonly tree = computed(() => {
    const orders = this.unsavedOrders();
    return menuTree(
      orders.filter((o) => o.groupPkid === null).reduce(inOrder, this.groups()),
      orders.filter((o) => o.groupPkid !== null).reduce(inOrder, this.items()),
    );
  });
  /** An order was refused because the menu on screen is out of date. */
  protected readonly outdated = signal(false);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  private loadRequest?: Subscription;

  /** The open group dialog: "group" is the one to edit, null adds one. */
  protected readonly groupDialog = signal<{ group: MenuGroup | null } | null>(null);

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
        this.groups.set(groups);
        this.items.set(items);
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
    this.groups.update((groups) =>
      groups.some((g) => g.pkid === group.pkid)
        ? groups.map((g) => (g.pkid === group.pkid ? group : g))
        : [...groups, group],
    );
    this.messages.add({ severity: 'success', summary: '儲存成功', detail: `群組「${menuLabel(group)}」已儲存` });
    this.load();
  }

  /** Moves a group (groupPkid null), or an item within its group, one place up or down. */
  protected move(groupPkid: number | null, pkid: number, step: -1 | 1): void {
    const tree = this.tree();
    const rows = groupPkid === null ? tree.map((n) => n.group) : tree.find((n) => n.group.pkid === groupPkid)!.items;
    const pkids = rows.map((row) => row.pkid);
    const from = pkids.indexOf(pkid);
    [pkids[from], pkids[from + step]] = [pkids[from + step], pkids[from]];

    this.keepFocus();
    // Replaces an order of the same rows that is still waiting, but not the one being saved.
    this.unsavedOrders.update((orders) => [
      ...orders.filter((o, i) => i === 0 || o.groupPkid !== groupPkid),
      { groupPkid, pkids },
    ]);
    if (this.unsavedOrders().length === 1) {
      this.saveNextOrder();
    }
  }

  /** One at a time: two requests under way could be carried out in the wrong order. */
  private saveNextOrder(): void {
    const order = this.unsavedOrders().at(0);
    if (!order) {
      return;
    }
    const { groupPkid, pkids } = order;
    const call = groupPkid === null ? this.groupService.reorder(pkids) : this.itemService.reorder(groupPkid, pkids);
    call.subscribe({
      next: () => {
        if (groupPkid === null) {
          this.groups.update((groups) => inOrder(groups, order));
        } else {
          this.items.update((items) => inOrder(items, order));
        }
        this.unsavedOrders.update((orders) => orders.slice(1));
        this.sidebar.reload();
        if (this.loading()) {
          this.load(); // the tree under way may still have the old order
        }
        this.saveNextOrder();
      },
      error: (err: HttpErrorResponse) => {
        this.keepFocus();
        // Later orders of the same rows were built on this one.
        this.unsavedOrders.update((orders) => orders.filter((o) => o.groupPkid !== groupPkid));
        this.onOrderFailed(err);
        this.saveNextOrder();
      },
    });
  }

  private onOrderFailed(err: HttpErrorResponse): void {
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

  /** Call before changing the order: an element that is moved in the page loses the focus. */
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

  protected confirmDelete(group: MenuGroup): void {
    this.confirmation.confirm({
      header: '確認刪除',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要刪除群組「${escapeHtml(menuLabel(group))}」？`,
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.delete(group),
    });
  }

  private delete(group: MenuGroup): void {
    this.groupService.delete(group.pkid).subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '刪除成功', detail: `群組「${menuLabel(group)}」已刪除` });
        this.load();
        this.sidebar.reload();
      },
      error: (err: HttpErrorResponse) => {
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '刪除失敗', detail: this.deleteErrorText(err) });
        }
        if (err.status === 404 || err.status === 409) {
          this.load(); // someone else may have changed the menu
        }
      },
    });
  }

  private deleteErrorText(err: HttpErrorResponse): string {
    switch (err.status) {
      case 404:
        return GROUP_NOT_FOUND;
      case 409:
        return GROUP_HAS_ITEMS;
      default:
        return '無法刪除群組';
    }
  }

  protected pageExists(item: MenuItem): boolean {
    return this.pages.has(item.route);
  }
}
