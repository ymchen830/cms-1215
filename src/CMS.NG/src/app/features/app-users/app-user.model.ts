import { AppRoleLookup } from '../app-roles/app-role.model';

/** Response model (dbo.AppUser). The password hash is never returned by the API. */
export interface AppUser {
  pkid: number;
  userId: string;
  userName: string;
  isActive: boolean;
  /** ISO date-time string, or null while the user still has the default password (shown as 尚未變更過密碼). */
  passwordUpdatedTime: string | null;
  roleCount: number;
  /** Roles assigned to the user (dbo.AppUserRole). */
  roles: AppRoleLookup[];
}

/** Slim AppUser for dropdowns (GET /lookups/appUsers). */
export interface AppUserLookup {
  userId: string;
  userName: string;
}

/**
 * Write DTO. `userId` is the primary key and identifies the row on update.
 * There is no password field: new users get the system default password, set by the API.
 */
export interface AppUserRequest {
  userId: string;
  userName: string;
  isActive: boolean;
  roleIds: string[];
}

/** Search DTO. */
export interface AppUserQuery {
  keyword?: string | null;
  isActive?: boolean | null;
  roleId?: string | null;
}
