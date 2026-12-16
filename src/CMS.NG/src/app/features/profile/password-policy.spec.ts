import { FormControl, FormGroup } from '@angular/forms';
import {
  countPasswordClasses,
  isPasswordComplexEnough,
  passwordComplexityValidator,
  passwordsMatchValidator,
} from './password-policy';

describe('password-policy', () => {
  it('counts uppercase / lowercase / digit / symbol classes', () => {
    expect(countPasswordClasses('')).toBe(0);
    expect(countPasswordClasses('abcdefg1')).toBe(2);
    expect(countPasswordClasses('Abcdefg1')).toBe(3);
    expect(countPasswordClasses('Ab1!')).toBe(4);
    expect(countPasswordClasses('abc defg')).toBe(1); // a space is not a symbol
    expect(countPasswordClasses('中文密碼abc')).toBe(1); // CJK letters are not upper/lower/symbol
  });

  it('requires length >= 8 and at least 3 of the 4 classes', () => {
    expect(isPasswordComplexEnough('Ab1!xyz')).toBeFalse(); // 7 chars
    expect(isPasswordComplexEnough('abcdefgh')).toBeFalse(); // 1 class
    expect(isPasswordComplexEnough('abcdefg1')).toBeFalse(); // 2 classes
    expect(isPasswordComplexEnough('Abcdefgh')).toBeFalse(); // 2 classes
    expect(isPasswordComplexEnough('Abcdefg1')).toBeTrue();
    expect(isPasswordComplexEnough('abcdef1!')).toBeTrue();
    expect(isPasswordComplexEnough('ABCDEFG!')).toBeFalse(); // upper + symbol only
    expect(isPasswordComplexEnough('ABCDEF1!')).toBeTrue();
  });

  it('passwordComplexityValidator leaves an empty value to required', () => {
    expect(passwordComplexityValidator(new FormControl(''))).toBeNull();
    expect(passwordComplexityValidator(new FormControl('short'))).toEqual({ complexity: true });
    expect(passwordComplexityValidator(new FormControl('Abcdefg1'))).toBeNull();
  });

  it('passwordsMatchValidator flags a filled-in confirm that differs', () => {
    const group = (newPassword: string, confirmNewPassword: string) =>
      new FormGroup({ newPassword: new FormControl(newPassword), confirmNewPassword: new FormControl(confirmNewPassword) });

    expect(passwordsMatchValidator(group('Abcdefg1', 'Abcdefg1'))).toBeNull();
    expect(passwordsMatchValidator(group('Abcdefg1', 'abcdefg1'))).toEqual({ mismatch: true });
    expect(passwordsMatchValidator(group('Abcdefg1', ''))).toBeNull();
  });
});
