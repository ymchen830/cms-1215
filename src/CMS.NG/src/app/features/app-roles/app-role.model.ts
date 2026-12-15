/** Response model (dbo.AppRole). */
export interface AppRole {
  pkid: number;
  roleId: string;
  roleName: string;
  permissionLevel: number;
  description: string | null;
  /** Number of users assigned to the role. */
  userCount: number;
}

/** Slim role used for dropdowns and as the nav object on AppUser. */
export interface AppRoleLookup {
  roleId: string;
  roleName: string;
}

/** Write DTO. `roleId` is the primary key and identifies the row on update. */
export interface AppRoleRequest {
  roleId: string;
  roleName: string;
  permissionLevel: number;
  description: string | null;
}

/** Search DTO. */
export interface AppRoleQuery {
  keyword?: string | null;
  permissionLevelMin?: number | null;
  permissionLevelMax?: number | null;
}
