import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { environment } from '@env/environment';
import { DEFAULT_SERVER_ERROR, authInterceptor } from './auth.interceptor';
import { AUTH_STORAGE_KEY, AuthService, CHANGE_DEFAULT_PASSWORD_URL, LOGIN_URL } from './auth.service';
import { storeTestProfile } from './auth.testing';

describe('authInterceptor', () => {
  const apiUrl = `${environment.apiUrl}/appRoles`;
  let client: HttpClient;
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        MessageService,
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  it('attaches Authorization: Bearer <token> from sessionStorage to API requests', () => {
    const profile = storeTestProfile(['Admin']);

    client.get(apiUrl).subscribe();

    const req = http.expectOne(apiUrl);
    expect(req.request.headers.get('Authorization')).toBe(`Bearer ${profile.accessToken}`);
    req.flush([]);
  });

  it('reads the token at request time, so a new login is picked up', () => {
    storeTestProfile([], { accessToken: 'first.token.x' });
    client.get(apiUrl).subscribe();
    http.expectOne(apiUrl).flush([]);

    storeTestProfile([], { accessToken: 'second.token.x' });
    client.post(`${apiUrl}/query`, {}).subscribe();

    const req = http.expectOne(`${apiUrl}/query`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer second.token.x');
    req.flush([]);
  });

  it('sends no Authorization header when there is no token', () => {
    client.get(apiUrl).subscribe();

    const req = http.expectOne(apiUrl);
    expect(req.request.headers.has('Authorization')).toBeFalse();
    req.flush([]);
  });

  it('does not send the token to other hosts', () => {
    storeTestProfile(['Admin']);

    client.get('https://example.com/data.json').subscribe();

    const req = http.expectOne('https://example.com/data.json');
    expect(req.request.headers.has('Authorization')).toBeFalse();
    req.flush({});
  });

  it('on 401 clears sessionStorage and redirects to the Login page', () => {
    storeTestProfile(['Admin']);
    sessionStorage.setItem('other', 'value');
    let error: HttpErrorResponse | undefined;

    client.get(apiUrl).subscribe({ error: (e) => (error = e) });
    http.expectOne(apiUrl).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(sessionStorage.length).toBe(0);
    expect(TestBed.inject(AuthService).isLoggedIn()).toBeFalse();
    expect(router.navigate).toHaveBeenCalledWith(['/login'], jasmine.anything());
    expect(error?.status).toBe(401);
  });

  it('other errors keep the session', () => {
    storeTestProfile(['Admin']);

    client.get(apiUrl).subscribe({ error: () => undefined });
    http.expectOne(apiUrl).flush(null, { status: 500, statusText: 'Server Error' });

    expect(sessionStorage.length).toBe(1);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('on 403 keeps the session and shows 權限不足', () => {
    storeTestProfile(['User']);
    const messages = TestBed.inject(MessageService);
    spyOn(messages, 'add');
    let error: HttpErrorResponse | undefined;

    client.get(apiUrl).subscribe({ error: (e) => (error = e) });
    http.expectOne(apiUrl).flush(null, { status: 403, statusText: 'Forbidden' });

    expect(error?.status).toBe(403);
    expect(TestBed.inject(AuthService).isLoggedIn()).toBeTrue();
    expect(sessionStorage.length).toBe(1);
    expect(router.navigate).not.toHaveBeenCalled();
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'warn', summary: '權限不足' }));
  });

  it('on 500 shows the safe message from the response body and keeps the session', () => {
    storeTestProfile(['Admin']);
    const messages = TestBed.inject(MessageService);
    spyOn(messages, 'add');
    let error: HttpErrorResponse | undefined;

    client.get(apiUrl).subscribe({ error: (e) => (error = e) });
    http.expectOne(apiUrl).flush({ message: '來自 API 的安全訊息' }, { status: 500, statusText: 'Server Error' });

    expect(messages.add).toHaveBeenCalledOnceWith({
      severity: 'error',
      summary: '系統錯誤',
      detail: '來自 API 的安全訊息',
    });
    expect(error?.status).toBe(500);
    expect(TestBed.inject(AuthService).isLoggedIn()).toBeTrue();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  for (const [name, body] of [
    ['no body', null],
    ['an HTML page', '<html>stack trace</html>'],
    ['ProblemDetails', { title: 'Config error', detail: 'internal detail' }],
  ] as const) {
    it(`on a 5xx with ${name} shows the default message`, () => {
      const messages = TestBed.inject(MessageService);
      spyOn(messages, 'add');

      client.get(apiUrl).subscribe({ error: () => undefined });
      http.expectOne(apiUrl).flush(body, { status: 503, statusText: 'Service Unavailable' });

      expect(messages.add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ detail: DEFAULT_SERVER_ERROR }));
    });
  }

  for (const status of [400, 401, 404, 409]) {
    it(`on ${status} shows no toast and passes the error on to the caller`, () => {
      const messages = TestBed.inject(MessageService);
      spyOn(messages, 'add');
      const body = { errors: { Name: ['required'] } };
      let error: HttpErrorResponse | undefined;

      client.post(apiUrl, {}).subscribe({ error: (e) => (error = e) });
      http.expectOne(apiUrl).flush(body, { status, statusText: 'Error' });

      expect(messages.add).not.toHaveBeenCalled();
      expect(error?.status).toBe(status);
      expect(error?.error).toEqual(body);
    });
  }

  it('a 401 from the login call itself (wrong password) does not redirect', () => {
    client.post(LOGIN_URL, { userId: 'a', password: 'b' }).subscribe({ error: () => undefined });

    const req = http.expectOne(LOGIN_URL);
    expect(req.request.headers.has('Authorization')).toBeFalse();
    req.flush({ message: 'Invalid credentials.' }, { status: 401, statusText: 'Unauthorized' });

    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('sends no token to change-default-password, and its 401 (wrong credentials) keeps the session and does not redirect', () => {
    storeTestProfile(['User']);
    const stored = sessionStorage.getItem(AUTH_STORAGE_KEY);

    client.post(CHANGE_DEFAULT_PASSWORD_URL, {}).subscribe({ error: () => undefined });

    const req = http.expectOne(CHANGE_DEFAULT_PASSWORD_URL);
    expect(req.request.headers.has('Authorization')).toBeFalse();
    req.flush({ message: 'Invalid credentials.' }, { status: 401, statusText: 'Unauthorized' });

    expect(router.navigate).not.toHaveBeenCalled();
    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBe(stored);
  });
});
