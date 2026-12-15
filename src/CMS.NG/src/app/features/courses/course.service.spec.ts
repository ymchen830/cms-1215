import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { Course, CourseRequest } from './course.model';
import { CourseService } from './course.service';

describe('CourseService', () => {
  const baseUrl = `${environment.apiUrl}/courses`;
  const azure: Course = {
    pkid: 1,
    title: 'Azure 基礎',
    officialTitle: null,
    courseId: 'AZ-900',
    prodCourseId: 'AZ900',
    friendlyUrl: 'azure-fundamentals',
    displayOrder: 1,
    partner: { pkid: 1, name: 'Microsoft' },
    courseGroup: { pkid: 2, description: 'Cloud 雲端' },
    publishStatus: { pkid: 2, description: '已發布' },
    scheduleOn: '2026-01-01',
    scheduleOff: '2026-12-31',
    hour: 24,
    listPrice: 18000,
    learningCredit: 3,
    material: null,
    objective: '學會 Azure',
    target: null,
    prerequisites: null,
    outline: null,
    towardCertOrExam: null,
    note: null,
    otherInfo: null,
    canRepeat: true,
    faqCount: 2,
    relatedLinkCount: 0,
    hotCourseCount: 1,
    certificationCount: 0,
    jobCategoryCount: 3,
  };
  const request: CourseRequest = {
    pkid: 0,
    title: 'Docker',
    officialTitle: null,
    courseId: 'DK-100',
    prodCourseId: 'DK100',
    friendlyUrl: 'docker',
    displayOrder: 5,
    partnerPkid: 1,
    courseGroupPkid: null,
    publishStatusPkid: 2,
    scheduleOn: '2026-05-01',
    scheduleOff: '2026-09-30',
    hour: 8,
    listPrice: 6000,
    learningCredit: 1.5,
    material: null,
    objective: null,
    target: null,
    prerequisites: null,
    outline: null,
    towardCertOrExam: null,
    note: null,
    otherInfo: null,
    canRepeat: false,
  };

  let service: CourseService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CourseService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/courses');
  });

  it('getAll() GETs /courses', () => {
    let result: Course[] | undefined;
    service.getAll().subscribe((r) => (result = r));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([azure]);

    expect(result).toEqual([azure]);
  });

  it('query() POSTs the filter to /courses/query', () => {
    const filter = { keyword: 'azure', partnerPkid: 1, scheduleOnFrom: '2026-01-01' };
    service.query(filter).subscribe();

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([azure]);
  });

  it('getById() GETs /courses/{id}', () => {
    let result: Course | undefined;
    service.getById(1).subscribe((r) => (result = r));

    const req = http.expectOne(`${baseUrl}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(azure);

    expect(result).toEqual(azure);
  });

  it('getById() URL-encodes the key taken from the route', () => {
    service.getById('1/2').subscribe();

    const req = http.expectOne(`${baseUrl}/1%2F2`);
    expect(req.request.method).toBe('GET');
    req.flush(azure);
  });

  it('create() POSTs the request', () => {
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ ...azure, pkid: 4 });
  });

  it('update() PUTs the request with the key in the body', () => {
    const update = { ...request, pkid: 1 };
    service.update(update).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(update);
    req.flush(azure);
  });

  it('delete() DELETEs /courses/{id} with an encoded key', () => {
    let done = false;
    service.delete('2/3').subscribe(() => (done = true));

    const req = http.expectOne(`${baseUrl}/2%2F3`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBeTrue();
  });
});
