import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { isServerError } from '../../../core/http/server-error';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { CourseGroupRequest } from '../course-group.model';
import { CourseGroupService } from '../course-group.service';

type FieldName = 'description';

@Component({
  selector: 'app-course-group-form',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, RowAuditBadgeComponent],
  templateUrl: './course-group-form.html',
  styleUrl: './course-group-form.scss',
})
export class CourseGroupForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(CourseGroupService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  /** pkid from the route when editing; null when adding. */
  editId: string | null = null;
  /** pkid of the loaded course group; null when adding or not loaded yet. */
  readonly pkid = signal<number | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly notFound = signal(false);

  readonly form = this.fb.group({
    description: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(100)]),
  });

  get isEdit(): boolean {
    return this.editId !== null;
  }

  ngOnInit(): void {
    this.editId = this.route.snapshot.paramMap.get('id');
    if (this.editId === null) {
      return;
    }

    this.loading.set(true);
    this.service.getById(this.editId).subscribe({
      next: (courseGroup) => {
        this.pkid.set(courseGroup.pkid);
        this.form.patchValue({ description: courseGroup.description });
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

    const request: CourseGroupRequest = {
      pkid: this.pkid() ?? 0,
      description: this.form.getRawValue().description.trim(),
    };

    // Whitespace-only text counts as missing.
    if (!request.description) {
      this.form.controls.description.setErrors({ required: true });
      this.form.controls.description.markAsTouched();
      return;
    }

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (courseGroup) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `課程群組 ${courseGroup.pkid} 已儲存` });
        void this.router.navigate(['/course-groups', courseGroup.pkid]);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail: this.errorDetail(err) });
        }
      },
    });
  }

  cancel(): void {
    void this.router.navigate(this.isEdit ? ['/course-groups', this.editId] : ['/course-groups']);
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 404:
        return '找不到此課程群組';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存課程群組資料';
    }
  }
}
