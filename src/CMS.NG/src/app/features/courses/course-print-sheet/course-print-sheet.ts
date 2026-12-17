import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { Course } from '../course.model';

/** Organisation name printed in the DM heading. */
export const BRAND_NAME = 'CMS 課程中心';

/** Long-text fields printed as sections, in print order. */
type SectionField =
  | 'objective'
  | 'target'
  | 'prerequisites'
  | 'outline'
  | 'material'
  | 'towardCertOrExam'
  | 'otherInfo';

export const PRINT_SECTIONS: readonly { field: SectionField; label: string }[] = [
  { field: 'objective', label: '課程目標' },
  { field: 'target', label: '適合對象' },
  { field: 'prerequisites', label: '先備條件' },
  { field: 'outline', label: '課程大綱' },
  { field: 'material', label: '教材' },
  { field: 'towardCertOrExam', label: '對應認證／考試' },
  { field: 'otherInfo', label: '其他資訊' },
];

/**
 * One-page course DM shown only when printing the course detail page (列印／存成 PDF).
 * The template is the whitelist: only the fields marked with data-print-field can reach the PDF,
 * so internal fields (備註, 上架狀態, …) are never printed.
 */
@Component({
  selector: 'app-course-print-sheet',
  imports: [DatePipe, DecimalPipe],
  templateUrl: './course-print-sheet.html',
  styleUrl: './course-print-sheet.scss',
})
export class CoursePrintSheet {
  readonly course = input.required<Course>();
  /** PNG data URL of the course QR code; null until generated (the course code still prints). */
  readonly qrDataUrl = input<string | null>(null);
  /** When the course was read from the API; printed as 資料日期. */
  readonly loadedAt = input<Date | null>(null);

  protected readonly brandName = BRAND_NAME;
  protected readonly sections = PRINT_SECTIONS;

  /** Null, undefined or blank text is left out of the DM. */
  protected isEmpty(value: string | null | undefined): boolean {
    return value === null || value === undefined || value.trim() === '';
  }
}
