import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { AUTH_STORAGE_KEY, LOGIN_URL } from '../../core/auth/auth.service';
import { makeTestToken, storeTestProfile } from '../../core/auth/auth.testing';
import { Login } from './login';

describe('Login', () => {
  let fixture: ComponentFixture<Login>;
  let http: HttpTestingController;
  let router: Router;

  const el = () => fixture.nativeElement as HTMLElement;

  const create = async (returnUrl?: string) => {
    await TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideNoopAnimations(),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(returnUrl ? { returnUrl } : {}) } },
        },
      ],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    spyOn(router, 'navigateByUrl').and.resolveTo(true);
    fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
  };

  const fillAndSubmit = (userId: string, password: string) => {
    fixture.componentInstance.form.setValue({ userId, password });
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => sessionStorage.clear());
  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  it('shows the 帳號 / 密碼 fields and the 登入 button', async () => {
    await create();

    expect(el().textContent).toContain('帳號');
    expect(el().textContent).toContain('密碼');
    expect(el().querySelector('.login-btn')?.textContent).toContain('登入');
  });

  it('does not call the API when fields are empty', async () => {
    await create();

    fillAndSubmit('', '');

    http.expectNone(LOGIN_URL);
    expect(el().textContent).toContain('帳號為必填');
    expect(el().textContent).toContain('密碼為必填');
  });

  it('posts { userId, password } to /api/Auth/login, stores the profile and goes to the return url', async () => {
    await create('/courses');
    const accessToken = makeTestToken({ role: 'Admin' });

    fillAndSubmit(' alice@example.com ', 'Alice-Pa55!');
    const req = http.expectOne(LOGIN_URL);
    expect(req.request.body).toEqual({ userId: 'alice@example.com', password: 'Alice-Pa55!' });
    req.flush({ userId: 'alice@example.com', userName: 'Alice Chen', accessToken });

    expect(JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY)!).accessToken).toBe(accessToken);
    expect(router.navigateByUrl).toHaveBeenCalledWith('/courses');
  });

  it('ignores a return url that leaves the app', async () => {
    await create('//evil.example.com');

    fillAndSubmit('alice@example.com', 'pw');
    http.expectOne(LOGIN_URL).flush({ userId: 'a', userName: 'A', accessToken: makeTestToken({}) });

    expect(router.navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('shows 帳號或密碼錯誤 on 401 and stores nothing', async () => {
    await create();

    fillAndSubmit('alice@example.com', 'wrong');
    http.expectOne(LOGIN_URL).flush({ message: 'Invalid credentials.' }, { status: 401, statusText: 'Unauthorized' });
    fixture.detectChanges();

    expect(el().textContent).toContain('帳號或密碼錯誤');
    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('skips the form when already signed in', async () => {
    storeTestProfile(['User']);

    await create();

    expect(router.navigateByUrl).toHaveBeenCalledWith('/');
  });
});
