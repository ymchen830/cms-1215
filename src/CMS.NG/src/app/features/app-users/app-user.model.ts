import { AppRoleLookup } from '../app-roles/app-role.model';

/** Response model (dbo.AppUser). The password hash is never returned by the API. */
export interface AppUser {
  pkid: number;
  userId: string;
  userName: string;
  isActive: boolean;
  /** ISO date-time string, or null when the password was never set through the CMS. */
  passwordUpdatedTime: string | null;
  roleCount: number;
  /** Roles assigned to the user (dbo.AppUserRole). */
  roles: AppRoleLookup[];
}

/** Write DTO. `userId` is the primary key and identifies the row on update. */
export interface AppUserRequest {
  userId: string;
  userName: string;
  isActive: boolean;
  /** Required on create; null on update keeps the current password. */
  password: string | null;
  roleIds: string[];
}

/** Search DTO. */
export interface AppUserQuery {
  keyword?: string | null;
  isActive?: boolean | null;
  roleId?: string | null;
}
