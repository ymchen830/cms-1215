import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { isServerError } from '../../../core/http/server-error';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { PublishStatusRequest } from '../publish-status.model';
import { PublishStatusService } from '../publish-status.service';

type FieldName = 'pkid' | 'description';

@Component({
  selector: 'app-publish-status-form',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, InputNumberModule, CheckboxModule, RowAuditBadgeComponent],
  templateUrl: './publish-status-form.html',
  styleUrl: './publish-status-form.scss',
})
export class PublishStatusForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(PublishStatusService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  /** pkid from the route when editing; null when adding. */
  editId: string | null = null;
  /** pkid of the loaded record; null when adding or not loaded yet. */
  readonly pkid = signal<number | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly notFound = signal(false);

  readonly form = this.fb.group({
    pkid: this.fb.control<number | null>(null, [Validators.required, Validators.min(0), Validators.max(255)]),
    description: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(50)]),
    isDraft: this.fb.nonNullable.control(false),
    isPublished: this.fb.nonNullable.control(false),
    isDiscontinued: this.fb.nonNullable.control(false),
  });

  get isEdit(): boolean {
    return this.editId !== null;
  }

  ngOnInit(): void {
    this.editId = this.route.snapshot.paramMap.get('id');
    if (this.editId === null) {
      return;
    }

    // The primary key cannot be changed once the status exists.
    this.form.controls.pkid.disable();
    this.loading.set(true);
    this.service.getById(this.editId).subscribe({
      next: (status) => {
        this.pkid.set(status.pkid);
        this.form.patchValue({
          pkid: status.pkid,
          description: status.description,
          isDraft: status.isDraft,
          isPublished: status.isPublished,
          isDiscontinued: status.isDiscontinued,
        });
        this.loading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }

  showError(name: FieldName, error: string): boolean {
    const control = this.form.controls[name];
    return control.hasError(error) && (control.touched || control.dirty);
  }

  save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const request: PublishStatusRequest = {
      pkid: raw.pkid!,
      description: raw.description.trim(),
      isDraft: raw.isDraft,
      isPublished: raw.isPublished,
      isDiscontinued: raw.isDiscontinued,
    };

    if (!request.description) {
      this.form.controls.description.setErrors({ required: true });
      this.form.controls.description.markAsTouched();
      return;
    }

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (status) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `發布狀態 ${status.pkid} 已儲存` });
        void this.router.navigate(['/publish-statuses', status.pkid]);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (err.status === 409) {
          this.form.controls.pkid.setErrors({ duplicate: true });
          this.form.controls.pkid.markAsTouched();
        }
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail: this.errorDetail(err) });
        }
      },
    });
  }

  cancel(): void {
    void this.router.navigate(this.isEdit ? ['/publish-statuses', this.editId] : ['/publish-statuses']);
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 409:
        return '主代碼已存在';
      case 404:
        return '找不到此發布狀態';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存發布狀態資料';
    }
  }
}
