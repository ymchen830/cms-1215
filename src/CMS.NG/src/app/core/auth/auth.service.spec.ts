import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AUTH_STORAGE_KEY, AuthService, CHANGE_PASSWORD_URL, LOGIN_URL, PROFILE_URL, rolesFromToken } from './auth.service';
import { makeTestToken, storeTestProfile } from './auth.testing';

describe('AuthService', () => {
  let http: HttpTestingController;

  const create = () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(AuthService);
  };

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
  });
  afterEach(() => {
    http?.verify();
    sessionStorage.clear();
  });

  it('posts to /api/Auth/login', () => {
    expect(LOGIN_URL).toBe('http://localhost:5000/api/Auth/login');
  });

  it('login() posts { userId, password } and stores the profile in sessionStorage (not localStorage)', () => {
    const auth = create();
    const accessToken = makeTestToken({ sub: 'alice@example.com', role: ['Admin', 'User'] });

    auth.login({ userId: 'alice@example.com', password: 'pw' }).subscribe();
    const req = http.expectOne(LOGIN_URL);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ userId: 'alice@example.com', password: 'pw' });
    req.flush({ userId: 'alice@example.com', userName: 'Alice Chen', accessToken });

    expect(JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY)!)).toEqual({
      userId: 'alice@example.com',
      userName: 'Alice Chen',
      accessToken,
    });
    expect(localStorage.length).toBe(0);
    expect(auth.isLoggedIn()).toBeTrue();
    expect(auth.userName()).toBe('Alice Chen');
    expect(auth.roles()).toEqual(['Admin', 'User']);
    expect(auth.getToken()).toBe(accessToken);
  });

  it('login() with mustChangePassword: true stores no session and is not signed in', () => {
    const auth = create();
    let result: unknown;

    auth.login({ userId: 'alice@example.com', password: 'Def@ult-Pa55' }).subscribe((r) => (result = r));
    http.expectOne(LOGIN_URL).flush({ userId: 'alice@example.com', userName: 'Alice Chen', mustChangePassword: true });

    expect(result).toEqual({ userId: 'alice@example.com', userName: 'Alice Chen', mustChangePassword: true });
    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(sessionStorage.length).toBe(0);
    expect(auth.isLoggedIn()).toBeFalse();
    expect(auth.getToken()).toBeNull();
  });

  it('login() errors when the API answers mustChangePassword: false without an accessToken', () => {
    const auth = create();
    let error: unknown;
    let succeeded = false;

    auth.login({ userId: 'alice@example.com', password: 'pw' }).subscribe({
      next: () => (succeeded = true),
      error: (e) => (error = e),
    });
    http.expectOne(LOGIN_URL).flush({ userId: 'alice@example.com', userName: 'Alice Chen', mustChangePassword: false });

    expect(succeeded).toBeFalse();
    expect(error).toBeDefined();
    expect(sessionStorage.length).toBe(0);
    expect(auth.isLoggedIn()).toBeFalse();
  });

  it('a failed login stores nothing', () => {
    const auth = create();

    auth.login({ userId: 'x', password: 'bad' }).subscribe({ error: () => undefined });
    http.expectOne(LOGIN_URL).flush({ message: 'Invalid credentials.' }, { status: 401, statusText: 'Unauthorized' });

    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(auth.isLoggedIn()).toBeFalse();
  });

  it('restores the signed-in user from sessionStorage', () => {
    storeTestProfile(['Admin']);
    const auth = create();

    expect(auth.isLoggedIn()).toBeTrue();
    expect(auth.userName()).toBe('Alice Chen');
    expect(auth.hasRole('Admin')).toBeTrue();
    expect(auth.hasValidToken()).toBeTrue();
  });

  it('clearSession() empties sessionStorage and signs out', () => {
    storeTestProfile(['Admin']);
    const auth = create();

    auth.clearSession();

    expect(sessionStorage.length).toBe(0);
    expect(auth.isLoggedIn()).toBeFalse();
    expect(auth.roles()).toEqual([]);
  });

  it('hasValidToken() is false for an expired token', () => {
    storeTestProfile([], { accessToken: makeTestToken({ exp: Math.floor(Date.now() / 1000) - 60 }) });

    expect(create().hasValidToken()).toBeFalse();
  });

  it('updateProfile() puts { userName } and refreshes the UserName in sessionStorage, keeping the token', () => {
    const stored = storeTestProfile(['Admin']);
    const auth = create();

    auth.updateProfile({ userName: 'Alice Wu' }).subscribe();
    const req = http.expectOne(PROFILE_URL);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ userName: 'Alice Wu' });
    req.flush({ userId: 'alice@example.com', userName: 'Alice Wu', roleIds: ['Admin'] });

    expect(auth.userName()).toBe('Alice Wu');
    expect(JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY)!)).toEqual({ ...stored, userName: 'Alice Wu' });
  });

  it('changePassword() posts to /api/Auth/change-password', () => {
    const auth = create();
    const body = { currentPassword: 'a', newPassword: 'Abcdefg1', confirmNewPassword: 'Abcdefg1' };

    auth.changePassword(body).subscribe();
    const req = http.expectOne(CHANGE_PASSWORD_URL);
    expect(CHANGE_PASSWORD_URL).toBe('http://localhost:5000/api/Auth/change-password');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('rolesFromToken() reads a single role, an array of roles, or none', () => {
    expect(rolesFromToken(makeTestToken({ role: 'Admin' }))).toEqual(['Admin']);
    expect(rolesFromToken(makeTestToken({ role: ['Admin', 'User'] }))).toEqual(['Admin', 'User']);
    expect(rolesFromToken(makeTestToken({ sub: 'bob' }))).toEqual([]);
    expect(rolesFromToken('not-a-token')).toEqual([]);
    expect(rolesFromToken(null)).toEqual([]);
  });

  it('rolesFromToken() decodes UTF-8 claims', () => {
    expect(rolesFromToken(makeTestToken({ role: ['管理員'] }))).toEqual(['管理員']);
  });
});
