import { Component, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { isMissing } from '../required';

/** The Chinese and English label of a menu group or item, as two fields of a dialog's form. */
@Component({
  selector: 'app-label-fields',
  imports: [ReactiveFormsModule, InputTextModule],
  template: `
    <div class="form-field">
      <label [for]="idPrefix() + '-label-zh'">中文標籤 <span class="required">*</span></label>
      <input pInputText [id]="idPrefix() + '-label-zh'" [formControl]="controls().labelZh" maxlength="100" />
      @if (isMissing(controls().labelZh)) {
        <small class="error">中文標籤為必填</small>
      }
    </div>

    <div class="form-field">
      <label [for]="idPrefix() + '-label-en'">英文標籤 <span class="required">*</span></label>
      <input pInputText [id]="idPrefix() + '-label-en'" [formControl]="controls().labelEn" maxlength="100" />
      @if (isMissing(controls().labelEn)) {
        <small class="error">英文標籤為必填</small>
      }
    </div>
  `,
})
export class LabelFields {
  readonly controls = input.required<{ labelZh: FormControl<string>; labelEn: FormControl<string> }>();
  /** Keeps the ids unique in the page. */
  readonly idPrefix = input.required<string>();

  protected readonly isMissing = isMissing;
}
