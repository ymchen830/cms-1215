import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { Partner, PartnerRequest } from './partner.model';
import { PartnerService } from './partner.service';

describe('PartnerService', () => {
  const baseUrl = `${environment.apiUrl}/partners`;
  const microsoft: Partner = {
    pkid: 1,
    name: 'Microsoft',
    appKey: 'MS',
    nameOnPartnerMenu: '微軟 Microsoft',
    nameOnCourseDetailPage: '微軟',
    displayOrder: 2,
    imageFilename: 'ms.png',
    courseCount: 4,
    certificationCount: 2,
    partnerCourseGroupCount: 1,
  };
  const request: PartnerRequest = {
    pkid: 0,
    name: 'AWS',
    appKey: 'AWS',
    nameOnPartnerMenu: '亞馬遜 AWS',
    nameOnCourseDetailPage: '亞馬遜',
    displayOrder: 5,
    imageFilename: null,
  };

  let service: PartnerService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(PartnerService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/partners');
  });

  it('getAll() GETs /partners', () => {
    let result: Partner[] | undefined;
    service.getAll().subscribe((partners) => (result = partners));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([microsoft]);

    expect(result).toEqual([microsoft]);
  });

  it('query() POSTs the filter to /partners/query', () => {
    const filter = { keyword: 'micro' };
    let result: Partner[] | undefined;
    service.query(filter).subscribe((partners) => (result = partners));

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([microsoft]);

    expect(result).toEqual([microsoft]);
  });

  it('getById() GETs /partners/{id}', () => {
    let result: Partner | undefined;
    service.getById(1).subscribe((partner) => (result = partner));

    const req = http.expectOne(`${baseUrl}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(microsoft);

    expect(result).toEqual(microsoft);
  });

  it('getById() URL-encodes the key taken from the route', () => {
    service.getById('1/2').subscribe();

    const req = http.expectOne(`${baseUrl}/1%2F2`);
    expect(req.request.method).toBe('GET');
    req.flush(microsoft);
  });

  it('getLookup() GETs /lookups/partners', () => {
    const lookup = [{ pkid: 1, name: 'Microsoft' }];
    let result: unknown;
    service.getLookup().subscribe((partners) => (result = partners));

    const req = http.expectOne(`${environment.apiUrl}/lookups/partners`);
    expect(req.request.method).toBe('GET');
    req.flush(lookup);

    expect(result).toEqual(lookup);
  });

  it('create() POSTs the request', () => {
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ ...microsoft, ...request, pkid: 4 });
  });

  it('update() PUTs the request with the key in the body', () => {
    const update = { ...request, pkid: 1 };
    service.update(update).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(update);
    req.flush({ ...microsoft, ...update });
  });

  it('delete() DELETEs /partners/{id} with an encoded key', () => {
    let done = false;
    service.delete('2/3').subscribe(() => (done = true));

    const req = http.expectOne(`${baseUrl}/2%2F3`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBeTrue();
  });
});
