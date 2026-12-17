import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { isServerError } from '../../../core/http/server-error';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { AppRoleRequest } from '../app-role.model';
import { AppRoleService } from '../app-role.service';

@Component({
  selector: 'app-app-role-form',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, InputNumberModule, RowAuditBadgeComponent],
  templateUrl: './app-role-form.html',
  styleUrl: './app-role-form.scss',
})
export class AppRoleForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(AppRoleService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  /** RoleId from the route when editing; null when adding. */
  editId: string | null = null;
  /** pkid of the loaded record; null when adding or not loaded yet. */
  readonly pkid = signal<number | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly notFound = signal(false);

  readonly form = this.fb.group({
    roleId: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(200)]),
    roleName: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(200)]),
    permissionLevel: this.fb.control<number | null>(100, [Validators.required]),
    description: this.fb.control<string | null>(null, [Validators.maxLength(400)]),
  });

  get isEdit(): boolean {
    return this.editId !== null;
  }

  ngOnInit(): void {
    this.editId = this.route.snapshot.paramMap.get('id');
    if (this.editId === null) {
      return;
    }

    // The primary key cannot be changed once the role exists.
    this.form.controls.roleId.disable();
    this.loading.set(true);
    this.service.getById(this.editId).subscribe({
      next: (role) => {
        this.pkid.set(role.pkid);
        this.form.patchValue({
          roleId: role.roleId,
          roleName: role.roleName,
          permissionLevel: role.permissionLevel,
          description: role.description,
        });
        this.loading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }

  showError(name: 'roleId' | 'roleName' | 'permissionLevel' | 'description', error: string): boolean {
    const control = this.form.controls[name];
    return control.hasError(error) && (control.touched || control.dirty);
  }

  save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const description = raw.description?.trim();
    const request: AppRoleRequest = {
      roleId: raw.roleId.trim(),
      roleName: raw.roleName.trim(),
      permissionLevel: raw.permissionLevel!,
      description: description ? description : null,
    };

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (role) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `角色 ${role.roleId} 已儲存` });
        void this.router.navigate(['/app-roles', role.roleId]);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (err.status === 409) {
          this.form.controls.roleId.setErrors({ duplicate: true });
          this.form.controls.roleId.markAsTouched();
        }
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail: this.errorDetail(err) });
        }
      },
    });
  }

  cancel(): void {
    void this.router.navigate(this.isEdit ? ['/app-roles', this.editId] : ['/app-roles']);
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 409:
        return '角色代碼已存在';
      case 404:
        return '找不到此角色';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存角色資料';
    }
  }
}
