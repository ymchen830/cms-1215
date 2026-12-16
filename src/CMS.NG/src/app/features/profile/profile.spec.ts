import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';
import { environment } from '@env/environment';
import { MessageService } from 'primeng/api';
import { App } from '../../app';
import { UserProfile } from '../../core/auth/auth.model';
import { AUTH_STORAGE_KEY, AuthService, CHANGE_PASSWORD_URL, PROFILE_URL } from '../../core/auth/auth.service';
import { storeTestProfile } from '../../core/auth/auth.testing';
import { Profile } from './profile';

describe('Profile', () => {
  const alice: UserProfile = { userId: 'alice@example.com', userName: 'Alice Chen', roleIds: ['Admin', 'User'] };

  let fixture: ComponentFixture<Profile>;
  let http: HttpTestingController;
  let messages: MessageService;

  const el = () => fixture.nativeElement as HTMLElement;
  const userIdInput = () => el().querySelector('#userId') as HTMLInputElement;
  const userNameInput = () => el().querySelector('#userName') as HTMLInputElement;
  const roleTexts = () => Array.from(el().querySelectorAll('.roles .role')).map((r) => r.textContent?.trim());

  const create = async (profile: UserProfile = alice) => {
    await TestBed.configureTestingModule({
      imports: [Profile, App],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
      ],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    messages = TestBed.inject(MessageService);
    spyOn(messages, 'add');
    fixture = TestBed.createComponent(Profile);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: PROFILE_URL }).flush(profile);
    fixture.detectChanges();
  };

  const typeUserName = (value: string) => {
    userNameInput().value = value;
    userNameInput().dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };

  const submit = () => {
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    sessionStorage.clear();
    storeTestProfile(['Admin', 'User']);
  });
  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  it('shows the 我的資料 title and the signed-in user from GET /api/Auth/profile', async () => {
    await create();

    expect(el().querySelector('h1')?.textContent).toContain('我的資料');
    expect(userIdInput().value).toBe('alice@example.com');
    expect(userNameInput().value).toBe('Alice Chen');
  });

  it('shows the UserId read-only (not part of the editable form)', async () => {
    await create();

    expect(userIdInput().readOnly).toBeTrue();
    expect(userIdInput().hasAttribute('formcontrolname')).toBeFalse();
    expect(Object.keys(fixture.componentInstance.form.controls)).toEqual(['userName']);
  });

  it('shows the roles as display-only tags, without any input', async () => {
    await create();

    expect(roleTexts()).toEqual(['Admin', 'User']);
    expect(el().querySelectorAll('.roles input, .roles select, .roles button').length).toBe(0);
  });

  it('shows 尚未指派角色 when the user has no roles', async () => {
    await create({ ...alice, roleIds: [] });

    expect(roleTexts()).toEqual([]);
    expect(el().querySelector('.roles')?.textContent).toContain('尚未指派角色');
  });

  it('saving sends only the trimmed UserName to PUT /api/Auth/profile', async () => {
    await create();

    typeUserName('  Alice Wu  ');
    submit();

    const req = http.expectOne({ method: 'PUT', url: PROFILE_URL });
    expect(req.request.body).toEqual({ userName: 'Alice Wu' });
    req.flush({ ...alice, userName: 'Alice Wu' });
    fixture.detectChanges();

    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success', summary: '儲存成功' }));
    expect(userNameInput().value).toBe('Alice Wu');
  });

  it('saving updates the UserName in the app shell header and in sessionStorage', async () => {
    await create();
    const shell = TestBed.createComponent(App);
    shell.detectChanges();
    http.expectOne(`${environment.apiUrl}/menus/mine`).flush([]); // the shell's sidebar
    const headerName = () => (shell.nativeElement as HTMLElement).querySelector('.topbar .user-name')?.textContent;
    expect(headerName()).toContain('Alice Chen');

    typeUserName('Alice Wu');
    submit();
    http.expectOne({ method: 'PUT', url: PROFILE_URL }).flush({ ...alice, userName: 'Alice Wu' });
    shell.detectChanges();

    expect(headerName()).toContain('Alice Wu');
    expect(TestBed.inject(AuthService).userName()).toBe('Alice Wu');
    const stored = JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY)!);
    expect(stored.userName).toBe('Alice Wu');
    expect(stored.userId).toBe('alice@example.com');
  });

  it('does not call the API for an empty or whitespace UserName', async () => {
    await create();

    typeUserName('   ');
    submit();

    http.expectNone({ method: 'PUT', url: PROFILE_URL });
    expect(el().textContent).toContain('使用者名稱為必填');
  });

  it('keeps the shell UserName when saving fails', async () => {
    await create();

    typeUserName('Alice Wu');
    submit();
    http.expectOne({ method: 'PUT', url: PROFILE_URL }).flush({}, { status: 400, statusText: 'Bad Request' });

    expect(TestBed.inject(AuthService).userName()).toBe('Alice Chen');
    expect(JSON.parse(sessionStorage.getItem(AUTH_STORAGE_KEY)!).userName).toBe('Alice Chen');
    expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'error', summary: '儲存失敗' }));
  });

  // ---------- 變更密碼 ----------

  describe('change password', () => {
    const COMPLEXITY = '密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號';

    const passwordForm = () => el().querySelector('form.password-card') as HTMLFormElement;
    const passwordErrors = () =>
      Array.from(passwordForm().querySelectorAll('small.error')).map((e) => e.textContent?.trim() ?? '');

    const typePassword = (id: string, value: string) => {
      const input = el().querySelector(`#${id}`) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
    };

    const fill = (current: string, next: string, confirm: string) => {
      typePassword('currentPassword', current);
      typePassword('newPassword', next);
      typePassword('confirmNewPassword', confirm);
    };

    const submitPassword = () => {
      passwordForm().dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    };

    it('shows 目前密碼 / 新密碼 / 確認新密碼 password fields', async () => {
      await create();

      expect(passwordForm().textContent).toContain('變更密碼');
      for (const id of ['currentPassword', 'newPassword', 'confirmNewPassword']) {
        expect((el().querySelector(`#${id}`) as HTMLInputElement).type).toBe('password');
      }
      expect(passwordForm().textContent).toContain('目前密碼');
      expect(passwordForm().textContent).toContain('確認新密碼');
    });

    it('requires all three fields and does not call the API when empty', async () => {
      await create();

      submitPassword();

      http.expectNone(CHANGE_PASSWORD_URL);
      expect(passwordErrors()).toEqual(['目前密碼為必填', '新密碼為必填', '確認新密碼為必填']);
    });

    for (const weak of ['Ab1!xyz', 'abcdefgh', 'abcdefg1', 'Abcdefgh', 'ABCDEFG!']) {
      it(`rejects a new password that breaks the complexity rule: "${weak}"`, async () => {
        await create();

        fill('Alice-Pa55!', weak, weak);
        submitPassword();

        http.expectNone(CHANGE_PASSWORD_URL);
        const message = passwordForm().querySelector('.complexity-error')?.textContent ?? '';
        expect(message).toContain(COMPLEXITY);
        expect(message).toContain('Password must be at least 8 characters');
      });
    }

    it('does not flag the complexity rule for a valid new password', async () => {
      await create();

      typePassword('newPassword', 'Abcdefg1');

      expect(passwordForm().querySelector('.complexity-error')).toBeNull();
    });

    it('rejects a confirm password that does not match', async () => {
      await create();

      fill('Alice-Pa55!', 'N3w-Passw0rd', 'N3w-Passw0rd!');
      submitPassword();

      http.expectNone(CHANGE_PASSWORD_URL);
      expect(passwordForm().querySelector('.mismatch-error')?.textContent).toContain('新密碼與確認新密碼不一致');
    });

    it('clears the mismatch error once the passwords match', async () => {
      await create();

      fill('Alice-Pa55!', 'N3w-Passw0rd', 'other');
      expect(passwordForm().querySelector('.mismatch-error')).not.toBeNull();

      typePassword('confirmNewPassword', 'N3w-Passw0rd');
      expect(passwordForm().querySelector('.mismatch-error')).toBeNull();
    });

    it('posts the plain passwords (never a hash) and resets the form on success', async () => {
      await create();

      fill('Alice-Pa55!', 'N3w-Passw0rd', 'N3w-Passw0rd');
      submitPassword();

      const req = http.expectOne({ method: 'POST', url: CHANGE_PASSWORD_URL });
      expect(req.request.body).toEqual({
        currentPassword: 'Alice-Pa55!',
        newPassword: 'N3w-Passw0rd',
        confirmNewPassword: 'N3w-Passw0rd',
      });
      req.flush(null, { status: 204, statusText: 'No Content' });
      fixture.detectChanges();

      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ severity: 'success', summary: '變更成功' }));
      expect(fixture.componentInstance.passwordForm.getRawValue()).toEqual({
        currentPassword: '',
        newPassword: '',
        confirmNewPassword: '',
      });
    });

    it('shows 目前密碼不正確 when the API rejects the current password, without signing out', async () => {
      await create();

      fill('wrong', 'N3w-Passw0rd', 'N3w-Passw0rd');
      submitPassword();
      http
        .expectOne(CHANGE_PASSWORD_URL)
        .flush({ code: 'invalidCurrentPassword', message: 'x' }, { status: 400, statusText: 'Bad Request' });
      fixture.detectChanges();

      expect(passwordForm().querySelector('.password-error')?.textContent).toContain('目前密碼不正確');
      expect(TestBed.inject(AuthService).isLoggedIn()).toBeTrue();
    });

    it('shows the bilingual complexity message when the API rejects the new password', async () => {
      await create();

      fill('Alice-Pa55!', 'N3w-Passw0rd', 'N3w-Passw0rd');
      submitPassword();
      http
        .expectOne(CHANGE_PASSWORD_URL)
        .flush({ code: 'passwordComplexity', message: 'x' }, { status: 400, statusText: 'Bad Request' });
      fixture.detectChanges();

      expect(passwordForm().querySelector('.password-error')?.textContent).toContain(COMPLEXITY);
    });
  });

  it('shows 無法載入資料 when the profile cannot be loaded', async () => {
    await TestBed.configureTestingModule({
      imports: [Profile],
      providers: [provideRouter([]), provideNoopAnimations(), provideHttpClient(), provideHttpClientTesting(), MessageService],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Profile);
    fixture.detectChanges();

    http.expectOne(PROFILE_URL).flush({}, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(el().textContent).toContain('無法載入資料');
    expect(el().querySelector('.save-btn')).toBeNull();
  });
});
