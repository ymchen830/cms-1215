import { CourseGroupLookup } from '../course-groups/course-group.model';
import { PartnerLookup } from '../partners/partner.model';
import { PublishStatusLookup } from '../publish-statuses/publish-status.model';

/** Response model (dbo.Course). Dates are ISO `yyyy-MM-dd` strings. */
export interface Course {
  /** int IDENTITY key. */
  pkid: number;
  title: string;
  officialTitle: string | null;
  courseId: string;
  prodCourseId: string;
  friendlyUrl: string;
  displayOrder: number;
  partner: PartnerLookup;
  /** Null when the course belongs to no group. */
  courseGroup: CourseGroupLookup | null;
  publishStatus: PublishStatusLookup;
  scheduleOn: string;
  scheduleOff: string;
  hour: number;
  listPrice: number;
  learningCredit: number;
  material: string | null;
  objective: string | null;
  target: string | null;
  prerequisites: string | null;
  outline: string | null;
  towardCertOrExam: string | null;
  note: string | null;
  otherInfo: string | null;
  canRepeat: boolean;
  /** Number of FAQs of this course. */
  faqCount: number;
  relatedLinkCount: number;
  hotCourseCount: number;
  /** Number of certifications (CourseInCertification). */
  certificationCount: number;
  /** Number of job categories (CourseJobCategories). */
  jobCategoryCount: number;
}

/** Write DTO. `pkid` is ignored on create (IDENTITY) and identifies the row on update. */
export interface CourseRequest {
  pkid: number;
  title: string;
  officialTitle: string | null;
  courseId: string;
  prodCourseId: string;
  friendlyUrl: string;
  displayOrder: number;
  partnerPkid: number;
  courseGroupPkid: number | null;
  publishStatusPkid: number;
  scheduleOn: string;
  scheduleOff: string;
  hour: number;
  listPrice: number;
  learningCredit: number;
  material: string | null;
  objective: string | null;
  target: string | null;
  prerequisites: string | null;
  outline: string | null;
  towardCertOrExam: string | null;
  note: string | null;
  otherInfo: string | null;
  canRepeat: boolean;
}

/** Search DTO. Date range bounds are inclusive `yyyy-MM-dd` strings. */
export interface CourseQuery {
  keyword?: string | null;
  partnerPkid?: number | null;
  courseGroupPkid?: number | null;
  publishStatusPkid?: number | null;
  canRepeat?: boolean | null;
  scheduleOnFrom?: string | null;
  scheduleOnTo?: string | null;
  scheduleOffFrom?: string | null;
  scheduleOffTo?: string | null;
}
