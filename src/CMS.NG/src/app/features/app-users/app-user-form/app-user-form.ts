import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { forkJoin, of } from 'rxjs';
import { AppRoleService } from '../../app-roles/app-role.service';
import { AppUserRequest } from '../app-user.model';
import { AppUserService } from '../app-user.service';

export const PASSWORD_MIN_LENGTH = 8;

/** Group validator: the two password fields must be identical. */
function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const password = group.get('password')?.value ?? '';
  const confirm = group.get('confirmPassword')?.value ?? '';
  return password === confirm ? null : { passwordMismatch: true };
}

@Component({
  selector: 'app-app-user-form',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, MultiSelectModule, ToggleSwitchModule],
  templateUrl: './app-user-form.html',
  styleUrl: './app-user-form.scss',
})
export class AppUserForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(AppUserService);
  private readonly roleService = inject(AppRoleService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  /** UserId from the route when editing; null when adding. */
  editId: string | null = null;
  readonly loading = signal(false);
  readonly saving = signal(false);
  /** Set when the page could not be loaded; the form is hidden and cannot be saved. */
  readonly loadError = signal<string | null>(null);
  readonly passwordMinLength = PASSWORD_MIN_LENGTH;

  roleOptions: { pkid: string; label: string }[] = [];

  readonly form = this.fb.nonNullable.group(
    {
      userId: ['', [Validators.required, Validators.maxLength(200)]],
      userName: ['', [Validators.required, Validators.maxLength(200)]],
      isActive: [true],
      password: ['', [Validators.minLength(PASSWORD_MIN_LENGTH), Validators.maxLength(100)]],
      confirmPassword: [''],
      roleIds: [[] as string[]],
    },
    { validators: passwordsMatch },
  );

  get isEdit(): boolean {
    return this.editId !== null;
  }

  ngOnInit(): void {
    this.editId = this.route.snapshot.paramMap.get('id');
    if (this.isEdit) {
      // The primary key cannot be changed once the user exists.
      this.form.controls.userId.disable();
    } else {
      this.form.controls.password.addValidators(Validators.required);
    }

    this.loading.set(true);
    forkJoin({
      roles: this.roleService.getLookup(),
      user: this.editId !== null ? this.service.getById(this.editId) : of(null),
    }).subscribe({
      next: ({ roles, user }) => {
        this.roleOptions = roles.map((r) => ({ pkid: r.roleId, label: `${r.roleName} (${r.roleId})` }));
        if (user) {
          this.form.patchValue({
            userId: user.userId,
            userName: user.userName,
            isActive: user.isActive,
            roleIds: user.roles.map((r) => r.roleId),
          });
        }
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.loadError.set(this.isEdit && err.status === 404 ? '找不到此使用者' : '無法載入資料');
        this.loading.set(false);
      },
    });
  }

  showError(name: 'userId' | 'userName' | 'password', error: string): boolean {
    const control = this.form.controls[name];
    return control.hasError(error) && (control.touched || control.dirty);
  }

  get showPasswordMismatch(): boolean {
    const confirm = this.form.controls.confirmPassword;
    return this.form.hasError('passwordMismatch') && (confirm.touched || confirm.dirty);
  }

  save(): void {
    if (this.form.invalid || this.saving() || this.loading() || this.loadError()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const request: AppUserRequest = {
      userId: raw.userId.trim(),
      userName: raw.userName.trim(),
      isActive: raw.isActive,
      // An empty password on edit means "keep the current one".
      password: raw.password ? raw.password : null,
      roleIds: raw.roleIds,
    };

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (user) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `使用者 ${user.userId} 已儲存` });
        this.router.navigate(['/app-users', user.userId]);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (err.status === 409) {
          this.form.controls.userId.setErrors({ duplicate: true });
          this.form.controls.userId.markAsTouched();
        }
        this.messages.add({ severity: 'error', summary: '儲存失敗', detail: this.errorDetail(err) });
      },
    });
  }

  cancel(): void {
    this.router.navigate(this.isEdit ? ['/app-users', this.editId] : ['/app-users']);
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 409:
        return '使用者帳號已存在';
      case 404:
        return '找不到此使用者';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存使用者資料';
    }
  }
}
