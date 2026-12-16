import { Observable } from 'rxjs';
import { MenuGroup } from '../../core/menu/menu-group.model';
import { MenuGroupService } from '../../core/menu/menu-group.service';
import { MenuItem } from '../../core/menu/menu-item.model';
import { MenuItemService } from '../../core/menu/menu-item.service';

export interface Menu {
  groups: MenuGroup[];
  items: MenuItem[];
}

/** Rows that are ordered together: all the groups, or the items of one group. Made by groupList and itemList. */
export interface MenuList {
  /** The same for two objects that stand for the same rows. */
  readonly key: string;
  /** The rows in the menu now, in order. */
  pkids(menu: Menu): number[];
  /** The menu with the rows in this order. Rows it does not name go last; names without a row are ignored. */
  inOrder(menu: Menu, pkids: number[]): Menu;
  /** The API wants exactly the current rows. */
  save(pkids: number[]): Observable<void>;
}

function sortBy<T extends { pkid: number }>(rows: T[], pkids: number[]): T[] {
  const place = (row: T) => (pkids.includes(row.pkid) ? pkids.indexOf(row.pkid) : pkids.length);
  return [...rows].sort((a, b) => place(a) - place(b));
}

export function groupList(service: MenuGroupService): MenuList {
  return {
    key: 'groups',
    pkids: (menu) => menu.groups.map((group) => group.pkid),
    inOrder: (menu, pkids) => ({ ...menu, groups: sortBy(menu.groups, pkids) }),
    save: (pkids) => service.reorder(pkids),
  };
}

export function itemList(service: MenuItemService, groupPkid: number): MenuList {
  const isHere = (item: MenuItem) => item.menuGroupPkid === groupPkid;
  return {
    key: `items of group ${groupPkid}`,
    pkids: (menu) => menu.items.filter(isHere).map((item) => item.pkid),
    inOrder: (menu, pkids) => ({
      ...menu,
      items: [...sortBy(menu.items.filter(isHere), pkids), ...menu.items.filter((item) => !isHere(item))],
    }),
    save: (pkids) => service.reorder(groupPkid, pkids),
  };
}
