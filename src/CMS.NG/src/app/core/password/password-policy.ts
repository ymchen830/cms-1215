import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Same rule as the API's PasswordPolicy: length >= 8 and at least 3 of the 4 character classes. */
export const PASSWORD_MIN_LENGTH = 8;
export const PASSWORD_MIN_CLASSES = 3;

export const PASSWORD_COMPLEXITY_MESSAGE =
  '密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號 ' +
  '(Password must be at least 8 characters and contain at least 3 of the 4 classes: uppercase / lowercase / digit / symbol.)';

/** Chinese messages for the API's 400 { code } on change-password / change-default-password. */
export const PASSWORD_ERROR_MESSAGES: Readonly<Record<string, string>> = {
  invalidCurrentPassword: '目前密碼不正確',
  passwordComplexity: PASSWORD_COMPLEXITY_MESSAGE,
  sameAsDefaultPassword: '新密碼不可與預設密碼相同',
  passwordMismatch: '新密碼與確認新密碼不一致',
};

/** Number of character classes used: uppercase A-Z, lowercase a-z, digit 0-9, symbol (other non-whitespace). */
export function countPasswordClasses(password: string): number {
  let upper = false;
  let lower = false;
  let digit = false;
  let symbol = false;
  for (const c of password) {
    if (c >= 'A' && c <= 'Z') upper = true;
    else if (c >= 'a' && c <= 'z') lower = true;
    else if (c >= '0' && c <= '9') digit = true;
    else if (!/\s/.test(c) && !/[\p{L}\p{N}]/u.test(c)) symbol = true;
  }
  return [upper, lower, digit, symbol].filter(Boolean).length;
}

export function isPasswordComplexEnough(password: string): boolean {
  return password.length >= PASSWORD_MIN_LENGTH && countPasswordClasses(password) >= PASSWORD_MIN_CLASSES;
}

/** Control validator: { complexity: true } when a non-empty value breaks the rule (empty is left to required). */
export const passwordComplexityValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = (control.value as string) ?? '';
  return !value || isPasswordComplexEnough(value) ? null : { complexity: true };
};

/** Group validator: { mismatch: true } when confirmNewPassword is filled in and differs from newPassword. */
export const passwordsMatchValidator: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const newPassword = group.get('newPassword')?.value ?? '';
  const confirm = group.get('confirmNewPassword')?.value ?? '';
  return confirm && newPassword !== confirm ? { mismatch: true } : null;
};
