import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { isServerError } from '../../../core/http/server-error';
import { MenuGroup, MenuGroupRequest } from '../../../core/menu/menu-group.model';
import { MenuGroupService } from '../../../core/menu/menu-group.service';
import { MenuService } from '../../../core/menu/menu.service';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { IconPicker } from '../icon-picker/icon-picker';
import { GROUP_NOT_FOUND, PROTECTED } from '../menu-editor.messages';

/** Like Validators.required, but spaces alone do not count, as in the API. */
const notBlank = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value.trim() ? null : { required: true };

/** Adds or edits a menu group. Open while it exists; the parent removes it on (saved) and (closed). */
@Component({
  selector: 'app-menu-group-dialog',
  imports: [
    ReactiveFormsModule,
    ButtonModule,
    DialogModule,
    InputTextModule,
    ToggleSwitchModule,
    IconPicker,
    RowAuditBadgeComponent,
  ],
  templateUrl: './menu-group-dialog.html',
  styleUrl: './menu-group-dialog.scss',
})
export class MenuGroupDialog implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(MenuGroupService);
  private readonly sidebar = inject(MenuService);

  /** The group to edit; null adds one. */
  readonly group = input.required<MenuGroup | null>();
  readonly saved = output<MenuGroup>();
  readonly closed = output<void>();
  /** Saving was refused because someone else changed the menu meanwhile. */
  readonly outdated = output<void>();

  protected readonly protectedMessage = PROTECTED;
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    labelZh: ['', [notBlank, Validators.maxLength(100)]],
    labelEn: ['', [notBlank, Validators.maxLength(100)]],
    icon: ['', [Validators.required]],
    isActive: [true],
  });

  ngOnInit(): void {
    const group = this.group();
    if (!group) {
      return;
    }
    this.form.patchValue(group);
    if (this.mustStayActive(group)) {
      this.form.controls.isActive.disable();
    }
  }

  protected mustStayActive(group: MenuGroup | null): boolean {
    return !!group?.isProtected && group.isActive;
  }

  protected isMissing(name: 'labelZh' | 'labelEn' | 'icon'): boolean {
    const control = this.form.controls[name];
    return control.hasError('required') && (control.touched || control.dirty);
  }

  protected save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    // getRawValue: includes isActive also when it is locked.
    const value = this.form.getRawValue();
    const request: MenuGroupRequest = {
      ...value,
      pkid: this.group()?.pkid ?? 0,
      labelZh: value.labelZh.trim(),
      labelEn: value.labelEn.trim(),
    };

    this.saving.set(true);
    this.error.set(null);
    const call = this.group() ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (group) => {
        this.saving.set(false);
        // Here, not in the parent: when the user has left the page meanwhile, (saved) no longer reaches it.
        this.sidebar.reload();
        this.saved.emit(group);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (!isServerError(err)) {
          this.error.set(this.errorText(err));
        }
        if (err.status === 404 || err.status === 409) {
          this.outdated.emit();
        }
      },
    });
  }

  /** While saving, the dialog stays: closing it would hide the outcome. */
  protected close(): void {
    if (!this.saving()) {
      this.closed.emit();
    }
  }

  private errorText(err: HttpErrorResponse): string {
    switch (err.status) {
      case 400:
        return '輸入資料有誤';
      case 404:
        return GROUP_NOT_FOUND;
      case 409:
        return PROTECTED;
      default:
        return '無法儲存群組資料';
    }
  }
}
