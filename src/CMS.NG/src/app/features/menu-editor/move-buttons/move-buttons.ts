import { Component, input, output } from '@angular/core';
import { ButtonModule } from 'primeng/button';

/**
 * 上移 / 下移 for one row of the menu tree. At either end a button is aria-disabled rather than disabled: a
 * disabled button loses the focus, which would throw out a keyboard user who has just moved the row there.
 */
@Component({
  selector: 'app-move-buttons',
  imports: [ButtonModule],
  template: `
    <button
      pButton
      type="button"
      icon="pi pi-arrow-up"
      severity="secondary"
      [text]="true"
      [rounded]="true"
      [attr.aria-label]="'上移' + name()"
      [attr.aria-disabled]="first()"
      (click)="first() || moved.emit(-1)"
    ></button>
    <button
      pButton
      type="button"
      icon="pi pi-arrow-down"
      severity="secondary"
      [text]="true"
      [rounded]="true"
      [attr.aria-label]="'下移' + name()"
      [attr.aria-disabled]="last()"
      (click)="last() || moved.emit(1)"
    ></button>
  `,
  styles: `
    :host {
      display: contents; /* the buttons take part in the row's own layout */
    }
    [aria-disabled='true'] {
      opacity: 0.35;
      cursor: default;
    }
  `,
})
export class MoveButtons {
  /** Says which row it is, e.g. "群組 課程管理 Course". */
  readonly name = input.required<string>();
  readonly first = input.required<boolean>();
  readonly last = input.required<boolean>();
  /** One place up (-1) or down (1). */
  readonly moved = output<-1 | 1>();
}
