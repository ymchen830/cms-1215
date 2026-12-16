/** Response model (dbo.MenuGroup), for maintaining the menu. The user's own sidebar uses MyMenuGroup. */
export interface MenuGroup {
  pkid: number;
  labelEn: string;
  labelZh: string;
  icon: string;
  sortOrder: number;
  isActive: boolean;
  /** Items in the group, inactive ones included. */
  itemCount: number;
  /** The group holds the Menu Editor item, so it must stay active. */
  isProtected: boolean;
}

/** Write DTO. pkid is ignored on create; a new group goes last, and an update keeps its place. */
export interface MenuGroupRequest {
  pkid: number;
  labelEn: string;
  labelZh: string;
  icon: string;
  isActive: boolean;
}
