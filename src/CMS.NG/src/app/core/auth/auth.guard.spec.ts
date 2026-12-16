import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { authGuard } from './auth.guard';
import { makeTestToken, storeTestProfile } from './auth.testing';

@Component({ template: 'login page' })
class LoginStub {}

@Component({ template: 'protected page' })
class ProtectedStub {}

describe('authGuard', () => {
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: LoginStub },
          { path: '', canActivateChild: [authGuard], children: [{ path: 'courses', component: ProtectedStub }] },
        ]),
      ],
    });
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => sessionStorage.clear());

  const url = () => TestBed.inject(Router).url;

  it('redirects to /login (with returnUrl) when there is no token', async () => {
    await harness.navigateByUrl('/courses');

    expect(url()).toBe('/login?returnUrl=%2Fcourses');
    expect(harness.routeNativeElement?.textContent).toContain('login page');
  });

  it('lets the route through with a token in sessionStorage', async () => {
    storeTestProfile(['User']);

    await harness.navigateByUrl('/courses');

    expect(url()).toBe('/courses');
    expect(harness.routeNativeElement?.textContent).toContain('protected page');
  });

  it('redirects and clears the session when the stored token has expired', async () => {
    storeTestProfile([], { accessToken: makeTestToken({ exp: Math.floor(Date.now() / 1000) - 60 }) });

    await harness.navigateByUrl('/courses');

    expect(url()).toBe('/login?returnUrl=%2Fcourses');
    expect(sessionStorage.length).toBe(0);
  });

  it('keeps the Login page public', async () => {
    await harness.navigateByUrl('/login');

    expect(url()).toBe('/login');
  });
});
