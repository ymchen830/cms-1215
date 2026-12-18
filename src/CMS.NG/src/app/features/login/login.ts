import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { LoginRequest } from '../../core/auth/auth.model';
import { AuthService } from '../../core/auth/auth.service';
import {
  NEW_PASSWORD_GROUP_OPTIONS,
  NewPasswordField,
  newPasswordControls,
  showControlError,
  showPasswordMismatch,
} from '../../core/password/new-password-form';
import { PASSWORD_COMPLEXITY_MESSAGE, PASSWORD_ERROR_MESSAGES } from '../../core/password/password-policy';

type LoginStep = 'login' | 'changePassword';

/** 429 from login / change-default-password: too many failed attempts for this account or this computer. */
const TOO_MANY_ATTEMPTS_MESSAGE = '嘗試次數過多，請稍後再試';

/**
 * 登入. Step 1 asks for 帳號 / 密碼. When the API answers mustChangePassword (the user still has the system
 * default password), nothing is stored and step 2 首次登入請變更密碼 asks for a new password.
 */
@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, PasswordModule, MessageModule],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly step = signal<LoginStep>('login');
  readonly submitting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly complexityMessage = PASSWORD_COMPLEXITY_MESSAGE;

  readonly form = this.fb.nonNullable.group({
    userId: ['', [Validators.required]],
    password: ['', [Validators.required]],
  });

  readonly passwordForm = this.fb.nonNullable.group(newPasswordControls(), NEW_PASSWORD_GROUP_OPTIONS);

  /**
   * UserId and the password just typed, needed to submit the change in step 2. Kept only in this
   * component's memory: never in the URL or in storage.
   */
  private pendingCredentials: LoginRequest | null = null;

  ngOnInit(): void {
    if (this.auth.hasValidToken()) {
      void this.router.navigateByUrl(this.returnUrl());
    }
  }

  showError(name: 'userId' | 'password'): boolean {
    return showControlError(this.form.controls[name], 'required');
  }

  showPasswordError(name: NewPasswordField, error: string): boolean {
    return showControlError(this.passwordForm.controls[name], error);
  }

  showMismatch(): boolean {
    return showPasswordMismatch(this.passwordForm);
  }

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const { userId, password } = this.form.getRawValue();
    this.submitting.set(true);
    this.errorMessage.set(null);
    this.auth.login({ userId: userId.trim(), password }).subscribe({
      next: (response) => {
        this.submitting.set(false);
        if (response.mustChangePassword) {
          this.pendingCredentials = { userId: response.userId, password };
          this.passwordForm.reset();
          this.step.set('changePassword');
          return;
        }
        void this.router.navigateByUrl(this.returnUrl());
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.form.controls.password.reset();
        this.errorMessage.set(
          err.status === 401
            ? '帳號或密碼錯誤'
            : err.status === 429
              ? TOO_MANY_ATTEMPTS_MESSAGE
              : err.status === 0
                ? '無法連線到伺服器'
                : '登入失敗，請稍後再試',
        );
      },
    });
  }

  /** 變更密碼並登入: sets the new password with the credentials from step 1; the API then signs the user in. */
  changePassword(): void {
    if (this.passwordForm.invalid || this.submitting() || !this.pendingCredentials) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    const { userId, password } = this.pendingCredentials;
    this.submitting.set(true);
    this.errorMessage.set(null);
    this.auth.changeDefaultPassword({ userId, currentPassword: password, ...this.passwordForm.getRawValue() }).subscribe({
      next: () => {
        this.submitting.set(false);
        this.pendingCredentials = null;
        void this.router.navigateByUrl(this.returnUrl());
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        if (err.status === 401) {
          // The credentials no longer check out (e.g. reset or deactivated meanwhile): sign in again.
          this.backToLogin();
          this.errorMessage.set('帳號或密碼錯誤');
          return;
        }
        // Only the Chinese text for a known 400 code: the API's own message also carries English.
        this.errorMessage.set(
          (err.status === 400 && PASSWORD_ERROR_MESSAGES[err.error?.code]) ||
            (err.status === 429
              ? TOO_MANY_ATTEMPTS_MESSAGE
              : err.status === 0
                ? '無法連線到伺服器'
                : '變更密碼失敗，請稍後再試'),
        );
      },
    });
  }

  /** 返回登入: back to step 1, forgetting every password typed so far. */
  backToLogin(): void {
    this.pendingCredentials = null;
    this.passwordForm.reset();
    this.form.controls.password.reset();
    this.errorMessage.set(null);
    this.step.set('login');
  }

  /** Where to go after login: the page that sent us here (same-app paths only), else home. */
  private returnUrl(): string {
    const url = this.route.snapshot.queryParamMap.get('returnUrl');
    return url && url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/login') ? url : '/';
  }
}
