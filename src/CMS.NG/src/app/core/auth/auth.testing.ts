import { AUTH_STORAGE_KEY } from './auth.service';
import { AuthProfile } from './auth.model';

/** Test helper: an unsigned JWT-shaped token with the given payload (the client never checks signatures). */
export function makeTestToken(payload: Record<string, unknown>): string {
  const encode = (value: unknown) =>
    btoa(String.fromCharCode(...new TextEncoder().encode(JSON.stringify(value))))
      .replace(/\+/g, '-')
      .replace(/\//g, '_')
      .replace(/={1,2}$/, ''); // base64 padding is at most two '='
  return `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode(payload)}.test-signature`;
}

/** Test helper: stores a signed-in profile in sessionStorage, as a successful login does. */
export function storeTestProfile(roles: string[] = [], overrides: Partial<AuthProfile> = {}): AuthProfile {
  const profile: AuthProfile = {
    userId: 'alice@example.com',
    userName: 'Alice Chen',
    accessToken: makeTestToken({
      sub: 'alice@example.com',
      name: 'Alice Chen',
      role: roles.length === 1 ? roles[0] : roles,
      exp: Math.floor(Date.now() / 1000) + 3600,
    }),
    ...overrides,
  };
  sessionStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(profile));
  return profile;
}
