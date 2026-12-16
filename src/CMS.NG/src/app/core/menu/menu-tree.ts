import { MenuGroup } from './menu-group.model';
import { MenuItem } from './menu-item.model';

export interface MenuTreeNode {
  group: MenuGroup;
  items: MenuItem[];
}

/** Puts the items under their groups, both in the order given (the API sends display order). */
export function menuTree(groups: MenuGroup[], items: MenuItem[]): MenuTreeNode[] {
  return groups.map((group) => ({ group, items: items.filter((item) => item.menuGroupPkid === group.pkid) }));
}
