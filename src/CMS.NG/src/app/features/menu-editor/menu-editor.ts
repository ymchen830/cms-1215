import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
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

const escapeHtml = (value: string): string =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

/**
 * Maintains the sidebar menu on one page: the whole tree, inactive entries included, with dialogs to add and
 * edit. Deliberately not split into list / detail / form pages. Items are view-only.
 */
@Component({
  selector: 'app-menu-editor',
  imports: [ButtonModule, TagModule, ConfirmDialogModule, MenuGroupDialog, MenuTags],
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

  protected readonly menuLabel = menuLabel;
  private readonly pages = menuPagesByRoute(inject(Router).config);

  private readonly groups = signal<MenuGroup[]>([]);
  private readonly items = signal<MenuItem[]>([]);
  protected readonly tree = computed(() => menuTree(this.groups(), this.items()));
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
    this.loadRequest = forkJoin([this.groupService.getAll(), this.itemService.getAll()]).subscribe({
      next: ([groups, items]) => {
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
