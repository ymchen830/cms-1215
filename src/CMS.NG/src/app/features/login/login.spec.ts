import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { AUTH_STORAGE_KEY, CHANGE_DEFAULT_PASSWORD_URL, LOGIN_URL } from '../../core/auth/auth.service';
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

  it('shows the generic failure message when the API returns no token and no mustChangePassword', async () => {
    await create();

    fillAndSubmit('alice@example.com', 'Alice-Pa55!');
    http.expectOne(LOGIN_URL).flush({ userId: 'alice@example.com', userName: 'Alice Chen', mustChangePassword: false });
    fixture.detectChanges();

    expect(el().textContent).toContain('登入失敗，請稍後再試');
    expect(el().textContent).not.toContain('首次登入請變更密碼');
    expect(sessionStorage.length).toBe(0);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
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

  it('shows 嘗試次數過多，請稍後再試 on 429 and stores nothing', async () => {
    await create();

    fillAndSubmit('alice@example.com', 'wrong');
    http
      .expectOne(LOGIN_URL)
      .flush({ message: 'Too many failed attempts. Try again later.' }, { status: 429, statusText: 'Too Many Requests' });
    fixture.detectChanges();

    expect(el().textContent).toContain('嘗試次數過多，請稍後再試');
    expect(el().textContent).not.toContain('Too many failed attempts');
    expect(fixture.componentInstance.form.controls.password.value).toBe('');
    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  // ---------- Step 2: the default password must be changed first ----------

  const USER_ID = 'alice@example.com';
  const DEFAULT_PASSWORD = 'Def@ult-Pa55';

  /** Signs in with the default password; the API answers mustChangePassword without a token. */
  const loginWithDefaultPassword = async (returnUrl?: string) => {
    await create(returnUrl);
    fillAndSubmit(USER_ID, DEFAULT_PASSWORD);
    http.expectOne(LOGIN_URL).flush({ userId: USER_ID, userName: 'Alice Chen', mustChangePassword: true });
    fixture.detectChanges();
  };

  const setStep2 = (newPassword: string, confirmNewPassword: string) => {
    const form = fixture.componentInstance.passwordForm;
    form.setValue({ newPassword, confirmNewPassword });
    form.markAllAsTouched();
    fixture.detectChanges();
  };

  const submitButton = () => el().querySelector('.change-password-btn button') as HTMLButtonElement;

  it('on mustChangePassword stores no session, does not navigate and shows step 2', async () => {
    await loginWithDefaultPassword('/courses');

    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(sessionStorage.length).toBe(0);
    expect(localStorage.length).toBe(0);
    expect(router.navigateByUrl).not.toHaveBeenCalled();

    const text = el().textContent!;
    expect(text).toContain('首次登入請變更密碼');
    expect(text).toContain('您目前使用的是系統預設密碼，請先設定新密碼才能繼續使用系統。');
    expect(el().querySelector('#newPassword')).not.toBeNull();
    expect(el().querySelector('#confirmNewPassword')).not.toBeNull();
    expect(text).toContain('新密碼');
    expect(text).toContain('確認新密碼');
    expect(text).toContain('密碼長度至少需 8 碼');
    expect(el().querySelector('.back-to-login-btn')?.textContent).toContain('返回登入');
    expect(el().querySelector('.change-password-btn')?.textContent).toContain('變更密碼並登入');
    // step 1 is gone
    expect(el().querySelector('#userId')).toBeNull();
    expect(el().querySelector('.login-btn')).toBeNull();
  });

  const NEW_PASSWORD = 'N3w-Passw0rd!';

  const submitStep2 = () => {
    el().querySelector('.change-password-card')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  it('變更密碼並登入 posts the change, stores the session and goes to the return url', async () => {
    await loginWithDefaultPassword('/courses');
    const accessToken = makeTestToken({ role: 'User' });

    setStep2(NEW_PASSWORD, NEW_PASSWORD);
    expect(submitButton().disabled).toBeFalse();
    submitStep2();

    const req = http.expectOne(CHANGE_DEFAULT_PASSWORD_URL);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      userId: USER_ID,
      currentPassword: DEFAULT_PASSWORD,
      newPassword: NEW_PASSWORD,
      confirmNewPassword: NEW_PASSWORD,
    });
    req.flush({ userId: USER_ID, userName: 'Alice Chen', accessToken, mustChangePassword: false });

    expect(JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY)!).accessToken).toBe(accessToken);
    expect(router.navigateByUrl).toHaveBeenCalledWith('/courses');
  });

  it('step 2 does not call the API while the new password is invalid', async () => {
    await loginWithDefaultPassword();

    setStep2('abcdefgh', 'abcdefgh');
    submitStep2();

    http.expectNone(CHANGE_DEFAULT_PASSWORD_URL);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('on 401 shows 帳號或密碼錯誤 back on step 1 with the password cleared', async () => {
    await loginWithDefaultPassword();
    setStep2(NEW_PASSWORD, NEW_PASSWORD);
    submitStep2();

    http
      .expectOne(CHANGE_DEFAULT_PASSWORD_URL)
      .flush({ message: 'Invalid credentials.' }, { status: 401, statusText: 'Unauthorized' });
    fixture.detectChanges();

    expect(el().querySelector('.login-btn')).not.toBeNull();
    expect(el().textContent).toContain('帳號或密碼錯誤');
    expect(fixture.componentInstance.form.controls.password.value).toBe('');
    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('on 400 stays on step 2 and shows the Chinese message for the API code (no English)', async () => {
    await loginWithDefaultPassword();
    setStep2(NEW_PASSWORD, NEW_PASSWORD);
    submitStep2();

    http.expectOne(CHANGE_DEFAULT_PASSWORD_URL).flush(
      { code: 'sameAsDefaultPassword', message: '新密碼不可與預設密碼相同 (The new password must not be the default password.)' },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(el().textContent).toContain('首次登入請變更密碼');
    expect(el().textContent).toContain('新密碼不可與預設密碼相同');
    expect(el().textContent).not.toContain('The new password must not be the default password.');
    expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
  });

  it('on 400 with an unknown code shows the generic failure message', async () => {
    await loginWithDefaultPassword();
    setStep2(NEW_PASSWORD, NEW_PASSWORD);
    submitStep2();

    http
      .expectOne(CHANGE_DEFAULT_PASSWORD_URL)
      .flush({ code: 'somethingElse', message: 'Something else.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(el().textContent).toContain('變更密碼失敗，請稍後再試');
    expect(el().textContent).not.toContain('Something else.');
  });

  for (const [status, message] of [
    [0, '無法連線到伺服器'],
    [429, '嘗試次數過多，請稍後再試'],
    [500, '變更密碼失敗，請稍後再試'],
  ] as const) {
    it(`on status ${status} stays on step 2 and shows ${message}`, async () => {
      await loginWithDefaultPassword();
      setStep2(NEW_PASSWORD, NEW_PASSWORD);
      submitStep2();

      http.expectOne(CHANGE_DEFAULT_PASSWORD_URL).flush(null, { status, statusText: 'Error' });
      fixture.detectChanges();

      expect(el().textContent).toContain('首次登入請變更密碼');
      expect(el().textContent).toContain(message);
      expect(sessionStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    });
  }

  it('step 2 shows required errors', async () => {
    await loginWithDefaultPassword();

    setStep2('', '');

    expect(el().textContent).toContain('新密碼為必填');
    expect(el().textContent).toContain('確認新密碼為必填');
  });

  it('step 2 shows the complexity error for a weak new password', async () => {
    await loginWithDefaultPassword();

    setStep2('abcdefgh', '');

    expect(el().querySelector('.complexity-error')?.textContent).toContain('密碼長度至少需 8 碼');
  });

  it('step 2 shows an error when the confirmation does not match', async () => {
    await loginWithDefaultPassword();

    setStep2('N3w-Passw0rd!', 'N3w-Passw0rd?');

    expect(el().querySelector('.mismatch-error')?.textContent).toContain('新密碼與確認新密碼不一致');
  });

  it('返回登入 goes back to step 1 and clears the passwords', async () => {
    await loginWithDefaultPassword();
    setStep2('N3w-Passw0rd!', 'N3w-Passw0rd!');

    (el().querySelector('.back-to-login-btn button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(el().textContent).not.toContain('首次登入請變更密碼');
    expect(el().querySelector('.login-btn')).not.toBeNull();
    expect(fixture.componentInstance.form.controls.password.value).toBe('');
    expect(fixture.componentInstance.passwordForm.getRawValue()).toEqual({ newPassword: '', confirmNewPassword: '' });
    expect(sessionStorage.length).toBe(0);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('keeps the user id and password out of the URL and storage', async () => {
    await loginWithDefaultPassword();

    expect(router.navigateByUrl).not.toHaveBeenCalled();
    for (const secret of [USER_ID, DEFAULT_PASSWORD]) {
      expect(router.url).not.toContain(secret);
      expect(router.url).not.toContain(encodeURIComponent(secret));
      expect(JSON.stringify(router.parseUrl(router.url).queryParams)).not.toContain(secret);
      expect(JSON.stringify(TestBed.inject(ActivatedRoute).snapshot.queryParamMap)).not.toContain(secret);
      expect(location.href).not.toContain(secret);
      expect(location.href).not.toContain(encodeURIComponent(secret));
      expect(JSON.stringify({ ...sessionStorage })).not.toContain(secret);
      expect(JSON.stringify({ ...localStorage })).not.toContain(secret);
    }
  });

  it('skips the form when already signed in', async () => {
    storeTestProfile(['User']);

    await create();

    expect(router.navigateByUrl).toHaveBeenCalledWith('/');
  });
});
