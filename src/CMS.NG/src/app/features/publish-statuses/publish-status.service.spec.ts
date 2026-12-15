import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { PublishStatus, PublishStatusRequest } from './publish-status.model';
import { PublishStatusService } from './publish-status.service';

describe('PublishStatusService', () => {
  const baseUrl = `${environment.apiUrl}/publishStatuses`;
  const draft: PublishStatus = {
    pkid: 1,
    description: '草稿',
    isDraft: true,
    isPublished: false,
    isDiscontinued: false,
    courseCount: 2,
    promotion2Count: 0,
  };

  let service: PublishStatusService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(PublishStatusService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/publishStatuses');
  });

  it('getAll() GETs /publishStatuses', () => {
    let result: PublishStatus[] | undefined;
    service.getAll().subscribe((statuses) => (result = statuses));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([draft]);

    expect(result).toEqual([draft]);
  });

  it('query() POSTs the filter to /publishStatuses/query', () => {
    const filter = { keyword: '草', isDraft: true, isPublished: false, isDiscontinued: null };
    let result: PublishStatus[] | undefined;
    service.query(filter).subscribe((statuses) => (result = statuses));

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([draft]);

    expect(result).toEqual([draft]);
  });

  it('getById() GETs /publishStatuses/{id}', () => {
    let result: PublishStatus | undefined;
    service.getById(1).subscribe((status) => (result = status));

    const req = http.expectOne(`${baseUrl}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(draft);

    expect(result).toEqual(draft);
  });

  it('getById() URL-encodes the key taken from the route', () => {
    service.getById('1/2').subscribe();

    const req = http.expectOne(`${baseUrl}/1%2F2`);
    expect(req.request.method).toBe('GET');
    req.flush(draft);
  });

  it('getLookup() GETs /lookups/publishStatuses', () => {
    const lookup = [{ pkid: 1, description: '草稿' }];
    let result: unknown;
    service.getLookup().subscribe((statuses) => (result = statuses));

    const req = http.expectOne(`${environment.apiUrl}/lookups/publishStatuses`);
    expect(req.request.method).toBe('GET');
    req.flush(lookup);

    expect(result).toEqual(lookup);
  });

  it('create() POSTs the request (including the user-supplied pkid)', () => {
    const request: PublishStatusRequest = {
      pkid: 10,
      description: '審核中',
      isDraft: true,
      isPublished: false,
      isDiscontinued: false,
    };
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ ...request, courseCount: 0, promotion2Count: 0 });
  });

  it('update() PUTs the request with the key in the body', () => {
    const request: PublishStatusRequest = {
      pkid: 1,
      description: '草稿（新）',
      isDraft: true,
      isPublished: false,
      isDiscontinued: false,
    };
    service.update(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(request);
    req.flush({ ...draft, ...request });
  });

  it('delete() DELETEs /publishStatuses/{id}', () => {
    let done = false;
    service.delete(3).subscribe(() => (done = true));

    const req = http.expectOne(`${baseUrl}/3`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBeTrue();
  });
});
