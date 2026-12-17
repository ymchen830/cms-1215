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
import { PartnerRequest } from '../partner.model';
import { PartnerService } from '../partner.service';

type FieldName = 'name' | 'appKey' | 'nameOnPartnerMenu' | 'nameOnCourseDetailPage' | 'displayOrder' | 'imageFilename';

/** Required text fields: whitespace-only counts as missing. */
const REQUIRED_TEXT: FieldName[] = ['name', 'appKey', 'nameOnPartnerMenu', 'nameOnCourseDetailPage'];

@Component({
  selector: 'app-partner-form',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, InputNumberModule, RowAuditBadgeComponent],
  templateUrl: './partner-form.html',
  styleUrl: './partner-form.scss',
})
export class PartnerForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(PartnerService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  /** pkid from the route when editing; null when adding. */
  editId: string | null = null;
  /** pkid of the loaded partner; null when adding or not loaded yet. */
  readonly pkid = signal<number | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly notFound = signal(false);

  readonly form = this.fb.group({
    name: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(50)]),
    appKey: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(10)]),
    nameOnPartnerMenu: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(200)]),
    nameOnCourseDetailPage: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(50)]),
    displayOrder: this.fb.control<number | null>(0, [Validators.required]),
    imageFilename: this.fb.nonNullable.control('', [Validators.maxLength(50)]),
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
      next: (partner) => {
        this.pkid.set(partner.pkid);
        this.form.patchValue({
          name: partner.name,
          appKey: partner.appKey,
          nameOnPartnerMenu: partner.nameOnPartnerMenu,
          nameOnCourseDetailPage: partner.nameOnCourseDetailPage,
          displayOrder: partner.displayOrder,
          imageFilename: partner.imageFilename ?? '',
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
    const imageFilename = raw.imageFilename.trim();
    const request: PartnerRequest = {
      pkid: this.pkid() ?? 0,
      name: raw.name.trim(),
      appKey: raw.appKey.trim(),
      nameOnPartnerMenu: raw.nameOnPartnerMenu.trim(),
      nameOnCourseDetailPage: raw.nameOnCourseDetailPage.trim(),
      displayOrder: raw.displayOrder!,
      imageFilename: imageFilename ? imageFilename : null,
    };

    const blank = REQUIRED_TEXT.filter((name) => !request[name as keyof PartnerRequest]);
    if (blank.length) {
      for (const name of blank) {
        this.form.controls[name].setErrors({ required: true });
        this.form.controls[name].markAsTouched();
      }
      return;
    }

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (partner) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `合作廠商 ${partner.pkid} 已儲存` });
        void this.router.navigate(['/partners', partner.pkid]);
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
    void this.router.navigate(this.isEdit ? ['/partners', this.editId] : ['/partners']);
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 404:
        return '找不到此合作廠商';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存合作廠商資料';
    }
  }
}
