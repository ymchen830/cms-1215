import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '@env/environment';
import { AppRole, AppRoleRequest } from './app-role.model';
import { AppRoleService } from './app-role.service';

describe('AppRoleService', () => {
  const baseUrl = `${environment.apiUrl}/appRoles`;
  const admin: AppRole = {
    pkid: 1,
    roleId: 'Admin',
    roleName: 'Administrator',
    permissionLevel: 1,
    description: '系統管理員',
    userCount: 3,
  };

  let service: AppRoleService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AppRoleService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('targets the API url from the environment file', () => {
    expect(baseUrl).toBe('http://localhost:5000/api/appRoles');
  });

  it('getAll() GETs /appRoles', () => {
    let result: AppRole[] | undefined;
    service.getAll().subscribe((roles) => (result = roles));

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('GET');
    req.flush([admin]);

    expect(result).toEqual([admin]);
  });

  it('query() POSTs the filter to /appRoles/query', () => {
    const filter = { keyword: 'adm', permissionLevelMin: 1, permissionLevelMax: 50 };
    let result: AppRole[] | undefined;
    service.query(filter).subscribe((roles) => (result = roles));

    const req = http.expectOne(`${baseUrl}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([admin]);

    expect(result).toEqual([admin]);
  });

  it('getById() GETs /appRoles/{id}', () => {
    let result: AppRole | undefined;
    service.getById('Admin').subscribe((role) => (result = role));

    const req = http.expectOne(`${baseUrl}/Admin`);
    expect(req.request.method).toBe('GET');
    req.flush(admin);

    expect(result).toEqual(admin);
  });

  it('getById() URL-encodes string keys', () => {
    service.getById('Sales & Ops/1').subscribe();

    const req = http.expectOne(`${baseUrl}/Sales%20%26%20Ops%2F1`);
    expect(req.request.method).toBe('GET');
    req.flush(admin);
  });

  it('getLookup() GETs /lookups/appRoles', () => {
    const lookup = [{ roleId: 'Admin', roleName: 'Administrator' }];
    let result: unknown;
    service.getLookup().subscribe((roles) => (result = roles));

    const req = http.expectOne(`${environment.apiUrl}/lookups/appRoles`);
    expect(req.request.method).toBe('GET');
    req.flush(lookup);

    expect(result).toEqual(lookup);
  });

  it('create() POSTs the request to /appRoles', () => {
    const request: AppRoleRequest = {
      roleId: 'Editor',
      roleName: 'Editor',
      permissionLevel: 50,
      description: null,
    };
    service.create(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({ ...request, pkid: 3, userCount: 0 });
  });

  it('update() PUTs the request to /appRoles with the key in the body', () => {
    const request: AppRoleRequest = {
      roleId: 'Admin',
      roleName: 'Super Admin',
      permissionLevel: 1,
      description: 'changed',
    };
    service.update(request).subscribe();

    const req = http.expectOne(baseUrl);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(request);
    req.flush({ ...admin, ...request });
  });
});
