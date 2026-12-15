/** Response model (dbo.Partner). */
export interface Partner {
  /** smallint IDENTITY key. */
  pkid: number;
  name: string;
  appKey: string;
  nameOnPartnerMenu: string;
  nameOnCourseDetailPage: string;
  displayOrder: number;
  imageFilename: string | null;
  /** Number of courses offered by this partner. */
  courseCount: number;
  /** Number of certifications of this partner. */
  certificationCount: number;
  /** Number of partner course groups. */
  partnerCourseGroupCount: number;
}

/** Slim partner used for dropdowns (e.g. Course / Certification forms). */
export interface PartnerLookup {
  pkid: number;
  name: string;
}

/** Write DTO. `pkid` is ignored on create (IDENTITY) and identifies the row on update. */
export interface PartnerRequest {
  pkid: number;
  name: string;
  appKey: string;
  nameOnPartnerMenu: string;
  nameOnCourseDetailPage: string;
  displayOrder: number;
  imageFilename: string | null;
}

/** Search DTO. */
export interface PartnerQuery {
  keyword?: string | null;
}
