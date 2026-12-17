import { formatDate, parseDate } from './course-date';
import { Course, CourseRequest } from './course.model';

/** Columns of the course list that can be edited in place (pkid, partner and courseGroup are read-only). */
export const EDITABLE_FIELDS = [
  'displayOrder',
  'courseId',
  'prodCourseId',
  'title',
  'publishStatus',
  'scheduleOn',
  'scheduleOff',
  'hour',
  'listPrice',
  'learningCredit',
  'canRepeat',
] as const;

export type EditableField = (typeof EDITABLE_FIELDS)[number];

/** Value held by an editor: text, number, Date (pickers), pkid (dropdown) or boolean (checkbox). */
export type DraftValue = string | number | boolean | Date | null;

const LABELS: Record<EditableField, string> = {
  displayOrder: '顯示順序',
  courseId: '簡介代碼',
  prodCourseId: '科目代碼',
  title: '課程名稱',
  publishStatus: '上架狀態',
  scheduleOn: '上架日期',
  scheduleOff: '下架日期',
  hour: '時數',
  listPrice: '定價',
  learningCredit: '點數',
  canRepeat: '允許重聽',
};

/** The column name of a field, as in the table header. */
export function fieldLabel(field: EditableField): string {
  return LABELS[field];
}

const MAX_LENGTH: Partial<Record<EditableField, number>> = { title: 200, courseId: 50, prodCourseId: 50 };
const MAX_NUMBER: Partial<Record<EditableField, number>> = {
  hour: 32767,
  listPrice: 999999999,
  learningCredit: 99999999.9,
};
const INTEGER_FIELDS: readonly EditableField[] = ['displayOrder', 'hour'];
const NON_NEGATIVE_FIELDS: readonly EditableField[] = ['hour', 'listPrice', 'learningCredit'];

export function isEditableField(field: string): field is EditableField {
  return (EDITABLE_FIELDS as readonly string[]).includes(field);
}

/** The value an editor starts with. */
export function draftOf(course: Course, field: EditableField): DraftValue {
  switch (field) {
    case 'publishStatus':
      return course.publishStatus.pkid;
    case 'scheduleOn':
    case 'scheduleOff':
      return parseDate(course[field]);
    default:
      return course[field];
  }
}

/** Returns an error message (Traditional Chinese), or null when `value` may be saved for `field` of `row`. */
export function validateCourseField(field: EditableField, value: DraftValue, row: Course): string | null {
  const label = LABELS[field];

  switch (field) {
    case 'title':
    case 'courseId':
    case 'prodCourseId': {
      const text = typeof value === 'string' ? value.trim() : '';
      if (!text) {
        return `${label}為必填`;
      }
      return text.length > MAX_LENGTH[field]! ? `${label}長度不可超過 ${MAX_LENGTH[field]} 字` : null;
    }

    case 'displayOrder':
    case 'hour':
    case 'listPrice':
    case 'learningCredit': {
      if (value === null || value === undefined || value === '') {
        return `${label}為必填`;
      }
      if (typeof value !== 'number' || !Number.isFinite(value)) {
        return `${label}必須為有效數字`;
      }
      if (NON_NEGATIVE_FIELDS.includes(field) && value < 0) {
        return `${label}不可小於 0`;
      }
      if (INTEGER_FIELDS.includes(field) && !Number.isInteger(value)) {
        return `${label}必須為整數`;
      }
      const max = MAX_NUMBER[field];
      return max !== undefined && value > max ? `${label}不可大於 ${max}` : null;
    }

    case 'scheduleOn':
    case 'scheduleOff': {
      if (value === null || value === undefined || value === '') {
        return `${label}為必填`;
      }
      if (!(value instanceof Date) || Number.isNaN(value.getTime())) {
        return `${label}必須為有效日期`;
      }
      const iso = formatDate(value)!;
      if (field === 'scheduleOn' && iso > row.scheduleOff) {
        return '上架日期不可晚於下架日期';
      }
      if (field === 'scheduleOff' && iso < row.scheduleOn) {
        return '上架日期不可晚於下架日期';
      }
      return null;
    }

    case 'publishStatus':
      return typeof value === 'number' ? null : `${label}為必填`;

    case 'canRepeat':
      return null;
  }
}

/** Applies a (validated) editor value to a copy of the course. */
export function applyDraft(
  course: Course,
  field: EditableField,
  value: DraftValue,
  statusLabel: (pkid: number) => string | undefined,
): Course {
  switch (field) {
    case 'title':
    case 'courseId':
    case 'prodCourseId':
      return { ...course, [field]: (value as string).trim() };
    case 'scheduleOn':
    case 'scheduleOff':
      return { ...course, [field]: formatDate(value as Date)! };
    case 'publishStatus': {
      const pkid = value as number;
      return {
        ...course,
        publishStatus: { pkid, description: statusLabel(pkid) ?? course.publishStatus.description },
      };
    }
    default:
      return { ...course, [field]: value as number | boolean };
  }
}

export function toRequest(course: Course): CourseRequest {
  return {
    pkid: course.pkid,
    title: course.title,
    officialTitle: course.officialTitle,
    courseId: course.courseId,
    prodCourseId: course.prodCourseId,
    friendlyUrl: course.friendlyUrl,
    displayOrder: course.displayOrder,
    partnerPkid: course.partner.pkid,
    courseGroupPkid: course.courseGroup?.pkid ?? null,
    publishStatusPkid: course.publishStatus.pkid,
    scheduleOn: course.scheduleOn,
    scheduleOff: course.scheduleOff,
    hour: course.hour,
    listPrice: course.listPrice,
    learningCredit: course.learningCredit,
    material: course.material,
    objective: course.objective,
    target: course.target,
    prerequisites: course.prerequisites,
    outline: course.outline,
    towardCertOrExam: course.towardCertOrExam,
    note: course.note,
    otherInfo: course.otherInfo,
    canRepeat: course.canRepeat,
  };
}

/** True when committing `value` would not change the course. */
export function isUnchanged(course: Course, field: EditableField, value: DraftValue): boolean {
  const before = draftOf(course, field);
  if (before instanceof Date || value instanceof Date) {
    return formatDate(before as Date | null) === formatDate(value as Date | null);
  }
  if (typeof value === 'string') {
    return value.trim() === before;
  }
  return value === before;
}
