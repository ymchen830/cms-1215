/** Slim TrainingCenter (one tab per record). */
export interface TrainingCenterLookup {
  pkid: number;
  name: string;
}

/** Slim Promotion2, looked up by its PromoCode. */
export interface Promotion2Lookup {
  pkid: number;
  promoCode: string;
  topic: string;
  description: string;
}

/** Response model (dbo.FeaturedPromoItem). `scheduleOn` is an ISO `yyyy-MM-dd` string. */
export interface FeaturedPromoItem {
  /** int IDENTITY key. */
  pkid: number;
  scheduleOn: string;
  /** Position within the day (1-3); unique per date and training center. */
  slot: number;
  topic: string;
  description: string;
  trainingCenter: TrainingCenterLookup;
  /** The Promotion2 row behind Promotion_pkid (carries the PromoCode). */
  promotion: Promotion2Lookup;
}

/** Write DTO. `pkid` is ignored on create (IDENTITY) and identifies the row on update. */
export interface FeaturedPromoItemRequest {
  pkid: number;
  scheduleOn: string;
  trainingCenterPkid: number;
  slot: number;
  promotionPkid: number;
  topic: string;
  description: string;
}

/** Search DTO. `weekOf` is any `yyyy-MM-dd` day of the wanted Monday-Sunday week. */
export interface FeaturedPromoItemQuery {
  trainingCenterPkid?: number | null;
  weekOf?: string | null;
}

/** Values taken by Copy and offered by Paste on an empty slot. */
export interface FeaturedPromoItemCopy {
  promotion: Promotion2Lookup;
  topic: string;
  description: string;
}

export const MIN_SLOT = 1;
export const MAX_SLOT = 3;
