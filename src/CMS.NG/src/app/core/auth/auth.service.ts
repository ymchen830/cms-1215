import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '@env/environment';
import {
  AuthProfile,
  ChangeDefaultPasswordRequest,
  ChangePasswordRequest,
  LoginRequest,
  LoginResponse,
  UpdateProfileRequest,
  UserProfile,
} from './auth.model';

/** sessionStorage key holding the signed-in AuthProfile (JSON). */
export const AUTH_STORAGE_KEY = 'cms.auth';

/** URL of the anonymous login endpoint. */
export const LOGIN_URL = `${environment.apiUrl}/Auth/login`;

/** URL of the signed-in user's own profile (GET / PUT, needs a token). */
export const PROFILE_URL = `${environment.apiUrl}/Auth/profile`;

/**
 * URL for a user still on the system default password to set a new one and sign in (POST, anonymous:
 * the user has no token yet).
 */
export const CHANGE_DEFAULT_PASSWORD_URL = `${environment.apiUrl}/Auth/change-default-password`;

/** URL for the signed-in user to change their own password (POST, needs a token). */
export const CHANGE_PASSWORD_URL = `${environment.apiUrl}/Auth/change-password`;

/**
 * Signs users in and out. The profile (userId, userName, accessToken) lives in sessionStorage,
 * so it is gone when the browser tab closes; roles are read from the token's "role" claims.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly profileState = signal<AuthProfile | null>(readStoredProfile());

  /** The signed-in user, or null. */
  readonly profile = this.profileState.asReadonly();
  readonly userName = computed(() => this.profileState()?.userName ?? '');
  readonly isLoggedIn = computed(() => this.profileState() !== null);
  /** RoleIds from the access token's "role" claim(s). */
  readonly roles = computed(() => rolesFromToken(this.profileState()?.accessToken));

  /**
   * Signs in. When the API answers mustChangePassword (no token), nothing is stored and the user stays
   * signed out; the caller decides what to show. A response with neither a token nor mustChangePassword
   * errors the observable (nothing is stored), so the caller shows its failure message.
   */
  login(request: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(LOGIN_URL, request).pipe(tap((response) => this.startSession(response)));
  }

  /**
   * First password change for a user still on the default password (after login answered mustChangePassword).
   * On success the API signs the user in: the profile is stored exactly as after a login.
   * 401 when the credentials no longer check out; 400 { code, message } when the new password is rejected.
   */
  changeDefaultPassword(request: ChangeDefaultPasswordRequest): Observable<LoginResponse> {
    return this.http
      .post<LoginResponse>(CHANGE_DEFAULT_PASSWORD_URL, request)
      .pipe(tap((response) => this.startSession(response)));
  }

  /** The signed-in user's profile (UserId, UserName, roles) from the API. */
  getProfile(): Observable<UserProfile> {
    return this.http.get<UserProfile>(PROFILE_URL);
  }

  /**
   * Changes the signed-in user's own UserName. On success the new name is written to sessionStorage
   * and the profile signal, so the app shell header updates at once.
   */
  updateProfile(request: UpdateProfileRequest): Observable<UserProfile> {
    return this.http.put<UserProfile>(PROFILE_URL, request).pipe(tap((profile) => this.setUserName(profile.userName)));
  }

  /** Changes the signed-in user's own password. 400 { code, message } when it is rejected. */
  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.http.post<void>(CHANGE_PASSWORD_URL, request);
  }

  /** Access token from sessionStorage (read each time, so a cleared storage takes effect at once). */
  getToken(): string | null {
    return readStoredProfile()?.accessToken ?? null;
  }

  /** True when sessionStorage holds a token that has not expired. */
  hasValidToken(): boolean {
    const token = this.getToken();
    if (!token) {
      return false;
    }
    const exp = decodePayload(token)?.['exp'];
    return typeof exp !== 'number' || exp * 1000 > Date.now();
  }

  hasRole(role: string): boolean {
    return this.roles().includes(role);
  }

  /** Stores the profile from a login-shaped response; nothing when the user must change the password first. */
  private startSession(response: LoginResponse): void {
    if (response.mustChangePassword) {
      return;
    }
    if (!response.accessToken) {
      throw new Error('Login response has no accessToken.');
    }
    const profile: AuthProfile = {
      userId: response.userId,
      userName: response.userName,
      accessToken: response.accessToken,
    };
    sessionStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(profile));
    this.profileState.set(profile);
  }

  private setUserName(userName: string): void {
    const current = this.profileState();
    if (!current) {
      return;
    }
    const updated: AuthProfile = { ...current, userName };
    sessionStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(updated));
    this.profileState.set(updated);
  }

  /** Signs out: clears sessionStorage. Navigation is up to the caller. */
  clearSession(): void {
    sessionStorage.clear();
    this.profileState.set(null);
  }
}

function readStoredProfile(): AuthProfile | null {
  const raw = sessionStorage.getItem(AUTH_STORAGE_KEY);
  if (!raw) {
    return null;
  }
  try {
    const profile = JSON.parse(raw) as Partial<AuthProfile>;
    return typeof profile?.accessToken === 'string' && profile.accessToken
      ? { userId: profile.userId ?? '', userName: profile.userName ?? '', accessToken: profile.accessToken }
      : null;
  } catch {
    return null;
  }
}

/** Decodes a JWT payload (base64url JSON). Only for reading claims — the server checks the signature. */
export function decodePayload(token: string): Record<string, unknown> | null {
  const part = token.split('.')[1];
  if (!part) {
    return null;
  }
  try {
    const base64 = part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '=');
    const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
    const payload = JSON.parse(new TextDecoder().decode(bytes));
    return payload && typeof payload === 'object' ? (payload as Record<string, unknown>) : null;
  } catch {
    return null;
  }
}

/** The token's "role" claim: a single string or an array of strings. */
export function rolesFromToken(token: string | null | undefined): string[] {
  const role = token ? decodePayload(token)?.['role'] : undefined;
  if (typeof role === 'string') {
    return [role];
  }
  return Array.isArray(role) ? role.filter((r): r is string => typeof r === 'string') : [];
}
