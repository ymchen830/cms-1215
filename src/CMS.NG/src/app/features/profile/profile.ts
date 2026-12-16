import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { PasswordModule } from 'primeng/password';
import { TagModule } from 'primeng/tag';
import { isServerError } from '../../core/http/server-error';
import { UserProfile } from '../../core/auth/auth.model';
import { AuthService } from '../../core/auth/auth.service';
import {
  PASSWORD_COMPLEXITY_MESSAGE,
  passwordComplexityValidator,
  passwordsMatchValidator,
} from './password-policy';

type PasswordField = 'currentPassword' | 'newPassword' | 'confirmNewPassword';

/** Messages for the API's 400 { code } on change-password. */
const PASSWORD_ERRORS: Record<string, string> = {
  invalidCurrentPassword: '目前密碼不正確',
  passwordComplexity: PASSWORD_COMPLEXITY_MESSAGE,
  passwordMismatch: '新密碼與確認新密碼不一致',
};

/** Required after trimming: a name made only of spaces counts as empty. */
function notBlank(control: AbstractControl<string>): ValidationErrors | null {
  return control.value?.trim() ? null : { required: true };
}

/**
 * 我的資料: the signed-in user sees their UserId and roles (read-only), can change only their UserName,
 * and can change their own password.
 */
@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, PasswordModule, TagModule],
  templateUrl: './profile.html',
  styleUrl: './profile.scss',
})
export class Profile implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly messages = inject(MessageService);

  readonly profile = signal<UserProfile | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly loadError = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    userName: ['', [notBlank, Validators.maxLength(200)]],
  });

  readonly complexityMessage = PASSWORD_COMPLEXITY_MESSAGE;
  readonly changingPassword = signal(false);
  /** Error returned by the API for the last change-password attempt. */
  readonly passwordError = signal<string | null>(null);

  readonly passwordForm = this.fb.nonNullable.group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: ['', [Validators.required, passwordComplexityValidator]],
      confirmNewPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatchValidator },
  );

  ngOnInit(): void {
    this.loading.set(true);
    this.auth.getProfile().subscribe({
      next: (profile) => {
        this.apply(profile);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set('無法載入資料');
        this.loading.set(false);
      },
    });
  }

  showError(error: string): boolean {
    const control = this.form.controls.userName;
    return control.hasError(error) && (control.touched || control.dirty);
  }

  showPasswordError(name: PasswordField, error: string): boolean {
    const control = this.passwordForm.controls[name];
    return control.hasError(error) && (control.touched || control.dirty);
  }

  /** New / confirm differ, shown once the confirm field has been touched. */
  showMismatch(): boolean {
    const confirm = this.passwordForm.controls.confirmNewPassword;
    return this.passwordForm.hasError('mismatch') && (confirm.touched || confirm.dirty);
  }

  changePassword(): void {
    if (this.passwordForm.invalid || this.changingPassword()) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    this.changingPassword.set(true);
    this.passwordError.set(null);
    this.auth.changePassword(this.passwordForm.getRawValue()).subscribe({
      next: () => {
        this.changingPassword.set(false);
        this.passwordForm.reset();
        this.messages.add({ severity: 'success', summary: '變更成功', detail: '密碼已變更' });
      },
      error: (err: HttpErrorResponse) => {
        this.changingPassword.set(false);
        const message = (err.status === 400 && PASSWORD_ERRORS[err.error?.code]) || '無法變更密碼';
        this.passwordError.set(message);
        if (err.error?.code === 'invalidCurrentPassword') {
          this.passwordForm.controls.currentPassword.reset();
        }
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '變更失敗', detail: message });
        }
      },
    });
  }

  save(): void {
    if (this.form.invalid || this.saving() || this.loading() || this.loadError()) {
      this.form.markAllAsTouched();
      return;
    }

    // Only UserName is sent: the API identifies the user by the token.
    this.saving.set(true);
    this.auth.updateProfile({ userName: this.form.getRawValue().userName.trim() }).subscribe({
      next: (profile) => {
        this.saving.set(false);
        this.apply(profile);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: '使用者名稱已更新' });
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (!isServerError(err)) {
          this.messages.add({
            severity: 'error',
            summary: '儲存失敗',
            detail: err.status === 400 ? '輸入資料有誤' : err.status === 404 ? '找不到此使用者' : '無法儲存使用者資料',
          });
        }
      },
    });
  }

  private apply(profile: UserProfile): void {
    this.profile.set(profile);
    this.form.reset({ userName: profile.userName });
  }
}
