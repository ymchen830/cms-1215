import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import {
  FeaturedPromoItem,
  FeaturedPromoItemRequest,
  Promotion2Lookup,
  TrainingCenterLookup,
} from './featured-promo-item.model';
import { FeaturedPromoItemService } from './featured-promo-item.service';

describe('FeaturedPromoItemService', () => {
  const baseUrl = `${environment.apiUrl}/featuredPromoItems`;
  const n8n: Promotion2Lookup = {
    pkid: 3,
    promoCode: '20251215_n8n',
    topic: 'n8n自動化三部曲',
    description: '從自動化新手到企業級AI架構師學習路徑',
  };
  const item: FeaturedPromoItem = {
    pkid: 1,
    scheduleOn: '2026-03-16',
    slot: 1,
    topic: 'n8n自動化三部曲',
    description: '從自動化新手到企業級AI架構師學習路徑',
    trainingCenter: { pkid: 2, name: '台北' },
    promotion: n8n,
  };
  const request: FeaturedPromoItemRequest = {
    pkid: 0,
    scheduleOn: '2026-03-18',
    trainingCenterPkid: 2,
    slot: 2,
    promotionPkid: 3,
    topic: 'n8n 工作坊',
    description: '三天實作',
  };

  let service: FeaturedPromoItemService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(FeaturedPromoItemService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/featuredPromoItems');
  });

  it('getAll() GETs /featuredPromoItems', () => {
    let result: FeaturedPromoItem[] | undefined;
    service.getAll().subscribe((r) => (result = r));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([item]);

    expect(result).toEqual([item]);
  });

  it('query() POSTs the training center and week filter to /featuredPromoItems/query', () => {
    const filter = { trainingCenterPkid: 2, weekOf: '2026-03-16' };
    let result: FeaturedPromoItem[] | undefined;
    service.query(filter).subscribe((r) => (result = r));

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([item]);

    expect(result).toEqual([item]);
  });

  it('getById() GETs /featuredPromoItems/{id}', () => {
    let result: FeaturedPromoItem | undefined;
    service.getById(1).subscribe((r) => (result = r));

    const req = http.expectOne(`${baseUrl}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(item);

    expect(result).toEqual(item);
  });

  it('getById() URL-encodes the key', () => {
    service.getById('1/2').subscribe();

    const req = http.expectOne(`${baseUrl}/1%2F2`);
    expect(req.request.method).toBe('GET');
    req.flush(item);
  });

  it('create() POSTs the request', () => {
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ ...item, pkid: 7 });
  });

  it('update() PUTs the request with the key in the body', () => {
    const update = { ...request, pkid: 1 };
    service.update(update).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(update);
    req.flush(item);
  });

  it('moveUp() POSTs to /featuredPromoItems/{id}/moveUp without a body', () => {
    let result: FeaturedPromoItem | undefined;
    service.moveUp(2).subscribe((r) => (result = r));

    const req = http.expectOne(`${baseUrl}/2/moveUp`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toBeNull();
    req.flush(item);

    expect(result).toEqual(item);
  });

  it('moveDown() POSTs to /featuredPromoItems/{id}/moveDown without a body', () => {
    service.moveDown(1).subscribe();

    const req = http.expectOne(`${baseUrl}/1/moveDown`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toBeNull();
    req.flush({ ...item, slot: 2 });
  });

  it('delete() DELETEs /featuredPromoItems/{id} with an encoded key', () => {
    let done = false;
    service.delete('2/3').subscribe(() => (done = true));

    const req = http.expectOne(`${baseUrl}/2%2F3`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBeTrue();
  });

  it('getTrainingCenters() GETs /lookups/trainingCenters', () => {
    const centers: TrainingCenterLookup[] = [
      { pkid: 2, name: '台北' },
      { pkid: 3, name: '新竹' },
    ];
    let result: TrainingCenterLookup[] | undefined;
    service.getTrainingCenters().subscribe((r) => (result = r));

    const req = http.expectOne(`${environment.apiUrl}/lookups/trainingCenters`);
    expect(req.request.method).toBe('GET');
    req.flush(centers);

    expect(result).toEqual(centers);
  });

  it('searchPromotions() GETs /lookups/promotion2s with the PromoCode as an encoded keyword', () => {
    let result: Promotion2Lookup[] | undefined;
    service.searchPromotions('n8n & more').subscribe((r) => (result = r));

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/lookups/promotion2s`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('keyword')).toBe('n8n & more');
    expect(req.request.urlWithParams).toBe(`${environment.apiUrl}/lookups/promotion2s?keyword=n8n%20%26%20more`);
    req.flush([n8n]);

    expect(result).toEqual([n8n]);
  });
});
