import { HttpErrorResponse } from '@angular/common/http';
import { WritableSignal, computed, signal } from '@angular/core';
import { Menu, MenuList } from './menu-list';

interface MenuOrder {
  list: MenuList;
  pkids: number[];
}

/**
 * Shows a new order at once and saves it in the background, one order at a time: two requests under way could be
 * carried out in the wrong order. It goes on after the user has left the page.
 */
export class MenuOrderQueue {
  /** Orders that are not saved yet; the first one is being saved. */
  private readonly unsaved = signal<MenuOrder[]>([]);

  /** The menu as the user has ordered it. An order that cannot be saved disappears from it again. */
  readonly ordered = computed(() =>
    this.unsaved().reduce((menu, { list, pkids }) => list.inOrder(menu, pkids), this.menu()),
  );

  /** menu: in the saved order. It may change at any time; the queue changes it only when an order was saved. */
  constructor(
    private readonly menu: WritableSignal<Menu>,
    private readonly onSaved: () => void,
    private readonly onFailed: (err: HttpErrorResponse) => void,
  ) {}

  /** Moves a row one place up or down within its list. */
  move(list: MenuList, pkid: number, step: -1 | 1): void {
    const pkids = list.pkids(this.ordered());
    const from = pkids.indexOf(pkid);
    [pkids[from], pkids[from + step]] = [pkids[from + step], pkids[from]];

    // Replaces an order of the same list that is still waiting, but not the one being saved.
    this.unsaved.update((orders) => [...orders.filter((o, i) => i === 0 || o.list.key !== list.key), { list, pkids }]);
    if (this.unsaved().length === 1) {
      this.saveNext();
    }
  }

  private saveNext(): void {
    const next = this.unsaved().at(0);
    if (!next) {
      return;
    }
    const { list } = next;
    // Rows may have been added, deleted or moved to another group since the button was pressed.
    const pkids = list.pkids(list.inOrder(this.menu(), next.pkids));
    list.save(pkids).subscribe({
      next: () => {
        this.menu.update((menu) => list.inOrder(menu, pkids));
        this.unsaved.update((orders) => orders.slice(1));
        this.onSaved();
        this.saveNext();
      },
      error: (err: HttpErrorResponse) => {
        // Later orders of the same list were built on this one.
        this.unsaved.update((orders) => orders.filter((o) => o.list.key !== list.key));
        this.onFailed(err);
        this.saveNext();
      },
    });
  }
}
