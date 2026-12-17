import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { forkJoin, of } from 'rxjs';
import { isServerError } from '../../../core/http/server-error';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { CourseGroupService } from '../../course-groups/course-group.service';
import { PartnerService } from '../../partners/partner.service';
import { PublishStatusService } from '../../publish-statuses/publish-status.service';
import { formatDate, parseDate } from '../course-date';
import { CourseRequest } from '../course.model';
import { CourseService } from '../course.service';

type FieldName =
  | 'title'
  | 'officialTitle'
  | 'courseId'
  | 'prodCourseId'
  | 'friendlyUrl'
  | 'displayOrder'
  | 'partnerPkid'
  | 'publishStatusPkid'
  | 'scheduleOn'
  | 'scheduleOff'
  | 'hour'
  | 'listPrice'
  | 'learningCredit'
  | 'material'
  | 'objective'
  | 'target'
  | 'prerequisites'
  | 'note'
  | 'otherInfo';

/** Required text fields: whitespace-only counts as missing. */
const REQUIRED_TEXT = ['title', 'courseId', 'prodCourseId', 'friendlyUrl'] as const;

interface Option {
  pkid: number;
  label: string;
}

@Component({
  selector: 'app-course-form',
  imports: [
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    InputNumberModule,
    SelectModule,
    DatePickerModule,
    TextareaModule,
    ToggleSwitchModule,
    RowAuditBadgeComponent,
  ],
  templateUrl: './course-form.html',
  styleUrl: './course-form.scss',
})
export class CourseForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(CourseService);
  private readonly partnerService = inject(PartnerService);
  private readonly courseGroupService = inject(CourseGroupService);
  private readonly publishStatusService = inject(PublishStatusService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  /** pkid from the route when editing; null when adding. */
  editId: string | null = null;
  /** pkid of the loaded course; null when adding or not loaded yet. */
  readonly pkid = signal<number | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  /** Set when the page could not be loaded; the form is hidden and cannot be saved. */
  readonly loadError = signal<string | null>(null);

  partnerOptions: Option[] = [];
  courseGroupOptions: Option[] = [];
  publishStatusOptions: Option[] = [];

  readonly form = this.fb.group({
    title: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(200)]),
    officialTitle: this.fb.nonNullable.control('', [Validators.maxLength(300)]),
    courseId: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(50)]),
    prodCourseId: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(50)]),
    friendlyUrl: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(100)]),
    displayOrder: this.fb.control<number | null>(0, [Validators.required]),
    partnerPkid: this.fb.control<number | null>(null, [Validators.required]),
    courseGroupPkid: this.fb.control<number | null>(null),
    publishStatusPkid: this.fb.control<number | null>(null, [Validators.required]),
    canRepeat: this.fb.nonNullable.control(false),
    scheduleOn: this.fb.control<Date | null>(null, [Validators.required]),
    scheduleOff: this.fb.control<Date | null>(null, [Validators.required]),
    hour: this.fb.control<number | null>(0, [Validators.required, Validators.min(0), Validators.max(32767)]),
    listPrice: this.fb.control<number | null>(0, [Validators.required, Validators.min(0), Validators.max(999999999)]),
    learningCredit: this.fb.control<number | null>(0, [
      Validators.required,
      Validators.min(0),
      Validators.max(99999999.9),
    ]),
    material: this.fb.nonNullable.control('', [Validators.maxLength(500)]),
    objective: this.fb.nonNullable.control('', [Validators.maxLength(4000)]),
    target: this.fb.nonNullable.control('', [Validators.maxLength(500)]),
    prerequisites: this.fb.nonNullable.control('', [Validators.maxLength(4000)]),
    outline: this.fb.nonNullable.control(''),
    towardCertOrExam: this.fb.nonNullable.control(''),
    note: this.fb.nonNullable.control('', [Validators.maxLength(4000)]),
    otherInfo: this.fb.nonNullable.control('', [Validators.maxLength(4000)]),
  });

  get isEdit(): boolean {
    return this.editId !== null;
  }

  ngOnInit(): void {
    this.editId = this.route.snapshot.paramMap.get('id');

    this.loading.set(true);
    forkJoin({
      partners: this.partnerService.getLookup(),
      courseGroups: this.courseGroupService.getLookup(),
      publishStatuses: this.publishStatusService.getLookup(),
      course: this.editId !== null ? this.service.getById(this.editId) : of(null),
    }).subscribe({
      next: ({ partners, courseGroups, publishStatuses, course }) => {
        this.partnerOptions = partners.map((p) => ({ pkid: p.pkid, label: p.name }));
        this.courseGroupOptions = courseGroups.map((g) => ({ pkid: g.pkid, label: g.description }));
        this.publishStatusOptions = publishStatuses.map((s) => ({ pkid: s.pkid, label: s.description }));
        if (course) {
          this.pkid.set(course.pkid);
          this.form.patchValue({
            title: course.title,
            officialTitle: course.officialTitle ?? '',
            courseId: course.courseId,
            prodCourseId: course.prodCourseId,
            friendlyUrl: course.friendlyUrl,
            displayOrder: course.displayOrder,
            partnerPkid: course.partner.pkid,
            courseGroupPkid: course.courseGroup?.pkid ?? null,
            publishStatusPkid: course.publishStatus.pkid,
            canRepeat: course.canRepeat,
            scheduleOn: parseDate(course.scheduleOn),
            scheduleOff: parseDate(course.scheduleOff),
            hour: course.hour,
            listPrice: course.listPrice,
            learningCredit: course.learningCredit,
            material: course.material ?? '',
            objective: course.objective ?? '',
            target: course.target ?? '',
            prerequisites: course.prerequisites ?? '',
            outline: course.outline ?? '',
            towardCertOrExam: course.towardCertOrExam ?? '',
            note: course.note ?? '',
            otherInfo: course.otherInfo ?? '',
          });
        }
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.loadError.set(this.isEdit && err.status === 404 ? '找不到此課程' : '無法載入資料');
        this.loading.set(false);
      },
    });
  }

  showError(name: FieldName, error: string): boolean {
    const control = this.form.controls[name];
    return control.hasError(error) && (control.touched || control.dirty);
  }

  save(): void {
    if (this.saving() || this.loading() || this.loadError()) {
      return;
    }

    // Whitespace-only text counts as missing.
    let blank = false;
    for (const name of REQUIRED_TEXT) {
      const control = this.form.controls[name];
      if (!control.value.trim()) {
        control.setErrors({ ...control.errors, required: true });
        control.markAsTouched();
        blank = true;
      }
    }

    if (this.form.invalid || blank) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const optional = (value: string): string | null => (value.trim() ? value.trim() : null);
    const request: CourseRequest = {
      pkid: this.pkid() ?? 0,
      title: raw.title.trim(),
      officialTitle: optional(raw.officialTitle),
      courseId: raw.courseId.trim(),
      prodCourseId: raw.prodCourseId.trim(),
      friendlyUrl: raw.friendlyUrl.trim(),
      displayOrder: raw.displayOrder!,
      partnerPkid: raw.partnerPkid!,
      courseGroupPkid: raw.courseGroupPkid,
      publishStatusPkid: raw.publishStatusPkid!,
      scheduleOn: formatDate(raw.scheduleOn)!,
      scheduleOff: formatDate(raw.scheduleOff)!,
      hour: raw.hour!,
      listPrice: raw.listPrice!,
      learningCredit: raw.learningCredit!,
      material: optional(raw.material),
      objective: optional(raw.objective),
      target: optional(raw.target),
      prerequisites: optional(raw.prerequisites),
      outline: optional(raw.outline),
      towardCertOrExam: optional(raw.towardCertOrExam),
      note: optional(raw.note),
      otherInfo: optional(raw.otherInfo),
      canRepeat: raw.canRepeat,
    };

    this.saving.set(true);
    const call = this.isEdit ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (course) => {
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: '儲存成功', detail: `課程 ${course.pkid} 已儲存` });
        void this.router.navigate(['/courses', course.pkid]);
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
    void this.router.navigate(this.isEdit ? ['/courses', this.editId] : ['/courses']);
  }

  private errorDetail(err: HttpErrorResponse): string {
    switch (err.status) {
      case 404:
        return '找不到此課程';
      case 400:
        return '輸入資料有誤';
      default:
        return '無法儲存課程資料';
    }
  }
}
