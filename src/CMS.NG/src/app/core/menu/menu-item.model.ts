/** Response model (dbo.MenuItem), for maintaining the menu. The user's own sidebar uses MyMenuItem. */
export interface MenuItem {
  pkid: number;
  menuGroupPkid: number;
  labelEn: string;
  labelZh: string;
  route: string;
  icon: string;
  sortOrder: number;
  isActive: boolean;
  /** Roles that see the item, not counting Admin, which sees every item. */
  authorizedRoleCount: number;
  /** This is the Menu Editor item, so it must stay reachable. */
  isProtected: boolean;
}
