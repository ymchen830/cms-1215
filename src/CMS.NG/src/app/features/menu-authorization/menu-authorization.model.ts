/** Response model: which menu items one role sees (dbo.AppRoleMenuItem). */
export interface MenuAuthorization {
  /** The role's pkid; changes are in the history of the AppRole row. */
  pkid: number;
  roleId: string;
  /** Admin: sees every active item without any grants, and cannot be changed. */
  seesAllItems: boolean;
  /** Granted items, inactive ones included. */
  menuItemPkids: number[];
}

/** Write DTO: replaces everything the role may see. */
export interface MenuAuthorizationRequest {
  roleId: string;
  menuItemPkids: number[];
}
