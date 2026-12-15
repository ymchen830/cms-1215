import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { CourseGroup, CourseGroupRequest } from './course-group.model';
import { CourseGroupService } from './course-group.service';

describe('CourseGroupService', () => {
  const baseUrl = `${environment.apiUrl}/courseGroups`;
  const programming: CourseGroup = { pkid: 1, description: 'Programming', courseCount: 5, partnerCourseGroupCount: 1 };
  const request: CourseGroupRequest = { pkid: 0, description: 'Data' };

  let service: CourseGroupService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CourseGroupService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/courseGroups');
  });

  it('getAll() GETs /courseGroups', () => {
    let result: CourseGroup[] | undefined;
    service.getAll().subscribe((r) => (result = r));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([programming]);

    expect(result).toEqual([programming]);
  });

  it('query() POSTs the filter to /courseGroups/query', () => {
    const filter = { keyword: 'prog' };
    service.query(filter).subscribe();

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([programming]);
  });

  it('getById() GETs /courseGroups/{id}', () => {
    let result: CourseGroup | undefined;
    service.getById(1).subscribe((r) => (result = r));

    const req = http.expectOne(`${baseUrl}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(programming);

    expect(result).toEqual(programming);
  });

  it('getById() URL-encodes the key taken from the route', () => {
    service.getById('1/2').subscribe();

    const req = http.expectOne(`${baseUrl}/1%2F2`);
    expect(req.request.method).toBe('GET');
    req.flush(programming);
  });

  it('getLookup() GETs /lookups/courseGroups', () => {
    const lookup = [{ pkid: 1, description: 'Programming' }];
    let result: unknown;
    service.getLookup().subscribe((r) => (result = r));

    const req = http.expectOne(`${environment.apiUrl}/lookups/courseGroups`);
    expect(req.request.method).toBe('GET');
    req.flush(lookup);

    expect(result).toEqual(lookup);
  });

  it('create() POSTs the request', () => {
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ ...programming, ...request, pkid: 4 });
  });

  it('update() PUTs the request with the key in the body', () => {
    const update = { ...request, pkid: 1 };
    service.update(update).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(update);
    req.flush({ ...programming, ...update });
  });

  it('delete() DELETEs /courseGroups/{id} with an encoded key', () => {
    let done = false;
    service.delete('2/3').subscribe(() => (done = true));

    const req = http.expectOne(`${baseUrl}/2%2F3`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBeTrue();
  });
});
