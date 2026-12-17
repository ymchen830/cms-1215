import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { AppUser, AppUserLookup, AppUserRequest } from './app-user.model';
import { AppUserService } from './app-user.service';

describe('AppUserService', () => {
  const baseUrl = `${environment.apiUrl}/appUsers`;
  const alice: AppUser = {
    pkid: 1,
    userId: 'alice@example.com',
    userName: 'Alice Chen',
    isActive: true,
    passwordUpdatedTime: '2026-01-02T03:04:05',
    roleCount: 1,
    roles: [{ roleId: 'Admin', roleName: 'Administrator' }],
  };

  let service: AppUserService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AppUserService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/appUsers');
  });

  it('getAll() GETs /appUsers', () => {
    let result: AppUser[] | undefined;
    service.getAll().subscribe((users) => (result = users));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([alice]);

    expect(result).toEqual([alice]);
  });

  it('getLookup() GETs /lookups/appUsers', () => {
    const lookup = [{ userId: 'alice@example.com', userName: 'Alice Chen' }];
    let result: AppUserLookup[] | undefined;
    service.getLookup().subscribe((users) => (result = users));

    const req = http.expectOne(`${environment.apiUrl}/lookups/appUsers`);
    expect(req.request.method).toBe('GET');
    req.flush(lookup);

    expect(result).toEqual(lookup);
  });

  it('query() POSTs the filter to /appUsers/query', () => {
    const filter = { keyword: 'ali', isActive: true, roleId: 'Admin' };
    let result: AppUser[] | undefined;
    service.query(filter).subscribe((users) => (result = users));

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([alice]);

    expect(result).toEqual([alice]);
  });

  it('getById() GETs /appUsers/{id} with the string key URL-encoded', () => {
    let result: AppUser | undefined;
    service.getById('alice@example.com').subscribe((user) => (result = user));

    const req = http.expectOne(`${baseUrl}/alice%40example.com`);
    expect(req.request.method).toBe('GET');
    req.flush(alice);

    expect(result).toEqual(alice);
  });

  it('create() POSTs the request to /appUsers', () => {
    const request: AppUserRequest = {
      userId: 'dave',
      userName: 'Dave',
      isActive: true,
      roleIds: ['User'],
    };
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(alice);
  });

  it('update() PUTs the request to /appUsers with the key in the body', () => {
    const request: AppUserRequest = {
      userId: 'alice@example.com',
      userName: 'Alice C.',
      isActive: false,
      roleIds: [],
    };
    service.update(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(request);
    expect(Object.keys(req.request.body)).not.toContain('password');
    req.flush(alice);
  });

  it('delete() DELETEs /appUsers/{id} with the string key URL-encoded', () => {
    let done = false;
    service.delete('alice@example.com').subscribe(() => (done = true));

    const req = http.expectOne(`${baseUrl}/alice%40example.com`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);

    expect(done).toBeTrue();
  });

  it('resetPassword() POSTs an empty body to /appUsers/{id}/reset-password', () => {
    let result: AppUser | undefined;
    service.resetPassword('alice@example.com').subscribe((user) => (result = user));

    const req = http.expectOne(`${baseUrl}/alice%40example.com/reset-password`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toBeNull();
    req.flush(alice);

    expect(result).toEqual(alice);
  });
});
