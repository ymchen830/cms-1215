import { AbstractControl, AbstractControlOptions, FormControl, Validators } from '@angular/forms';
import { passwordComplexityValidator, passwordsMatchValidator } from './password-policy';

/** The two fields of a "set a new password" form. */
export type NewPasswordField = 'newPassword' | 'confirmNewPassword';

/**
 * Controls for 新密碼 / 確認新密碼 (required, complexity rule on the new one). Spread them into a form group
 * created with {@link NEW_PASSWORD_GROUP_OPTIONS}, alongside any other fields the page needs:
 * `fb.nonNullable.group({ ...newPasswordControls() }, NEW_PASSWORD_GROUP_OPTIONS)`.
 */
export function newPasswordControls(): Record<NewPasswordField, FormControl<string>> {
  return {
    newPassword: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, passwordComplexityValidator],
    }),
    confirmNewPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  };
}

/** Group options: { mismatch: true } on the group when the confirmation differs from the new password. */
export const NEW_PASSWORD_GROUP_OPTIONS: AbstractControlOptions = { validators: passwordsMatchValidator };

/** True when the control has `error` and the user has touched or typed in it. */
export function showControlError(control: AbstractControl, error: string): boolean {
  return control.hasError(error) && (control.touched || control.dirty);
}

/** New / confirm differ, shown once the confirm field has been touched or typed in. */
export function showPasswordMismatch(group: AbstractControl): boolean {
  const confirm = group.get('confirmNewPassword');
  return group.hasError('mismatch') && !!confirm && (confirm.touched || confirm.dirty);
}
