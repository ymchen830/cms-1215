/** Body of POST /api/Auth/login. */
export interface LoginRequest {
  userId: string;
  password: string;
}

/** Profile returned by a successful login; stored in sessionStorage. */
export interface AuthProfile {
  userId: string;
  userName: string;
  accessToken: string;
}

/** The signed-in user's own profile from GET/PUT /api/Auth/profile (roles come from the database). */
export interface UserProfile {
  userId: string;
  userName: string;
  roleIds: string[];
}

/** Body of PUT /api/Auth/profile. Only UserName can change; the API takes the UserId from the token. */
export interface UpdateProfileRequest {
  userName: string;
}

/** Body of POST /api/Auth/change-password (plain text over HTTPS; the API hashes it, no hash is ever sent). */
export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

/** Role that may open the 系統管理 Admin pages (adminGuard). */
export const ADMIN_ROLE = 'Admin';
