/** Body of POST /api/auth/login. */
export interface LoginRequest {
  userId: string;
  password: string;
}

/**
 * Body of a 200 from POST /api/auth/login. When mustChangePassword is true the user still has the system
 * default password: no accessToken is issued and nothing is stored, the Login page asks for a new password.
 */
export interface LoginResponse {
  userId: string;
  userName: string;
  accessToken?: string;
  mustChangePassword: boolean;
}

/**
 * Body of POST /api/auth/change-default-password (anonymous). currentPassword is the default password the
 * user just signed in with; plain text over HTTPS, the API hashes it.
 */
export interface ChangeDefaultPasswordRequest {
  userId: string;
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

/** Profile of the signed-in user; stored in sessionStorage. */
export interface AuthProfile {
  userId: string;
  userName: string;
  accessToken: string;
}

/** The signed-in user's own profile from GET/PUT /api/auth/profile (roles come from the database). */
export interface UserProfile {
  userId: string;
  userName: string;
  roleIds: string[];
}

/** Body of PUT /api/auth/profile. Only UserName can change; the API takes the UserId from the token. */
export interface UpdateProfileRequest {
  userName: string;
}

/** Body of POST /api/auth/change-password (plain text over HTTPS; the API hashes it, no hash is ever sent). */
export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

/** Role that may open the 系統管理 Admin pages (adminGuard). */
export const ADMIN_ROLE = 'Admin';
