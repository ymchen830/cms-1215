/** Response model (dbo.CourseGroup). */
export interface CourseGroup {
  /** smallint IDENTITY key. */
  pkid: number;
  description: string;
  /** Number of courses in this group. */
  courseCount: number;
  /** Number of partner course groups using this group. */
  partnerCourseGroupCount: number;
}

/** Slim course group used for dropdowns (e.g. Course form). */
export interface CourseGroupLookup {
  pkid: number;
  description: string;
}

/** Write DTO. `pkid` is ignored on create (IDENTITY) and identifies the row on update. */
export interface CourseGroupRequest {
  pkid: number;
  description: string;
}

/** Search DTO. */
export interface CourseGroupQuery {
  keyword?: string | null;
}
