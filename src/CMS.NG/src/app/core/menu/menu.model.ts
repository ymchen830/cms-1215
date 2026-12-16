/** A sidebar link to one page. */
export interface MenuItem {
  pkid: number;
  labelEn: string;
  labelZh: string;
  icon: string;
  route: string;
}

/** A first-level sidebar entry with the items the signed-in user may see (GET /api/menus/mine). */
export interface MenuGroup {
  pkid: number;
  labelEn: string;
  labelZh: string;
  icon: string;
  items: MenuItem[];
}
