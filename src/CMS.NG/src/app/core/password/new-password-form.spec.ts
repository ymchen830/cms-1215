import { FormGroup } from '@angular/forms';
import {
  NEW_PASSWORD_GROUP_OPTIONS,
  newPasswordControls,
  showControlError,
  showPasswordMismatch,
} from './new-password-form';

describe('new-password-form', () => {
  const create = () => new FormGroup(newPasswordControls(), NEW_PASSWORD_GROUP_OPTIONS);

  it('requires both fields and checks the complexity of the new password', () => {
    const form = create();
    expect(form.controls.newPassword.hasError('required')).toBeTrue();
    expect(form.controls.confirmNewPassword.hasError('required')).toBeTrue();

    form.setValue({ newPassword: 'abcdefgh', confirmNewPassword: 'abcdefgh' });
    expect(form.controls.newPassword.hasError('complexity')).toBeTrue();

    form.setValue({ newPassword: 'N3w-Passw0rd!', confirmNewPassword: 'N3w-Passw0rd!' });
    expect(form.valid).toBeTrue();
  });

  it('resets to empty strings (non-nullable)', () => {
    const form = create();
    form.setValue({ newPassword: 'N3w-Passw0rd!', confirmNewPassword: 'x' });
    form.reset();
    expect(form.getRawValue()).toEqual({ newPassword: '', confirmNewPassword: '' });
  });

  it('showControlError() only once the control is touched or dirty', () => {
    const form = create();
    expect(showControlError(form.controls.newPassword, 'required')).toBeFalse();
    form.controls.newPassword.markAsTouched();
    expect(showControlError(form.controls.newPassword, 'required')).toBeTrue();
    expect(showControlError(form.controls.newPassword, 'complexity')).toBeFalse();
  });

  it('showPasswordMismatch() only when the confirmation differs and has been touched', () => {
    const form = create();
    form.setValue({ newPassword: 'N3w-Passw0rd!', confirmNewPassword: 'N3w-Passw0rd?' });
    expect(showPasswordMismatch(form)).toBeFalse();

    form.controls.confirmNewPassword.markAsDirty();
    expect(showPasswordMismatch(form)).toBeTrue();

    form.controls.confirmNewPassword.setValue('N3w-Passw0rd!');
    expect(showPasswordMismatch(form)).toBeFalse();
  });
});
