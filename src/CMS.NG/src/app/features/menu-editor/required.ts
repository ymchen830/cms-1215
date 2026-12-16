import { AbstractControl, ValidationErrors } from '@angular/forms';

/** Like Validators.required, but spaces alone do not count, as in the API. */
export const notBlank = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value.trim() ? null : { required: true };

/** True when "…為必填" is to be shown: not before the user has been at the field or has tried to save. */
export const isMissing = (control: AbstractControl): boolean =>
  control.hasError('required') && (control.touched || control.dirty);
