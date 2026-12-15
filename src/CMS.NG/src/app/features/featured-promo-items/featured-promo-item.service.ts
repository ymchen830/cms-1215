import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import {
  FeaturedPromoItem,
  FeaturedPromoItemQuery,
  FeaturedPromoItemRequest,
  Promotion2Lookup,
  TrainingCenterLookup,
} from './featured-promo-item.model';

@Injectable({ providedIn: 'root' })
export class FeaturedPromoItemService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/featuredPromoItems`;

  getAll(): Observable<FeaturedPromoItem[]> {
    return this.http.get<FeaturedPromoItem[]>(this.baseUrl);
  }

  query(query: FeaturedPromoItemQuery): Observable<FeaturedPromoItem[]> {
    return this.http.post<FeaturedPromoItem[]>(`${this.baseUrl}/query`, query);
  }

  getById(pkid: number | string): Observable<FeaturedPromoItem> {
    return this.http.get<FeaturedPromoItem>(`${this.baseUrl}/${encodeURIComponent(pkid)}`);
  }

  create(request: FeaturedPromoItemRequest): Observable<FeaturedPromoItem> {
    return this.http.post<FeaturedPromoItem>(this.baseUrl, request);
  }

  update(request: FeaturedPromoItemRequest): Observable<FeaturedPromoItem> {
    return this.http.put<FeaturedPromoItem>(this.baseUrl, request);
  }

  /** Slot - 1 (e.g. 2 -> 1); the item already in that slot takes this one. */
  moveUp(pkid: number | string): Observable<FeaturedPromoItem> {
    return this.http.post<FeaturedPromoItem>(`${this.baseUrl}/${encodeURIComponent(pkid)}/moveUp`, null);
  }

  /** Slot + 1 (e.g. 1 -> 2); the item already in that slot takes this one. */
  moveDown(pkid: number | string): Observable<FeaturedPromoItem> {
    return this.http.post<FeaturedPromoItem>(`${this.baseUrl}/${encodeURIComponent(pkid)}/moveDown`, null);
  }

  delete(pkid: number | string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(pkid)}`);
  }

  /** Training centers in display order (one tab each). */
  getTrainingCenters(): Observable<TrainingCenterLookup[]> {
    return this.http.get<TrainingCenterLookup[]>(`${environment.apiUrl}/lookups/trainingCenters`);
  }

  /** Promotions whose PromoCode contains the keyword, an exact match first. */
  searchPromotions(keyword: string): Observable<Promotion2Lookup[]> {
    return this.http.get<Promotion2Lookup[]>(`${environment.apiUrl}/lookups/promotion2s`, {
      params: { keyword },
    });
  }
}
