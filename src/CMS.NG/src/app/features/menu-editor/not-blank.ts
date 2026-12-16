import { AbstractControl, ValidationErrors } from '@angular/forms';

/** Like Validators.required, but spaces alone do not count, as in the API. */
export const notBlank = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value.trim() ? null : { required: true };
