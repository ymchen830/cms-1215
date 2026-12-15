/** Response model (dbo.PublishStatus). */
export interface PublishStatus {
  /** User-assigned tinyint key (0–255), not IDENTITY. */
  pkid: number;
  description: string;
  isDraft: boolean;
  isPublished: boolean;
  isDiscontinued: boolean;
  /** Number of courses using this status. */
  courseCount: number;
  /** Number of promotions (Promotion2) using this status. */
  promotion2Count: number;
}

/** Slim status used for dropdowns (e.g. Course / Promotion2 forms). */
export interface PublishStatusLookup {
  pkid: number;
  description: string;
}

/** Write DTO. `pkid` is supplied on create and identifies the row on update. */
export interface PublishStatusRequest {
  pkid: number;
  description: string;
  isDraft: boolean;
  isPublished: boolean;
  isDiscontinued: boolean;
}

/** Search DTO. Bool filters are tri-state: null = no filter. */
export interface PublishStatusQuery {
  keyword?: string | null;
  isDraft?: boolean | null;
  isPublished?: boolean | null;
  isDiscontinued?: boolean | null;
}
