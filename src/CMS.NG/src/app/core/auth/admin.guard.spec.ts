import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Route, Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { MessageService } from 'primeng/api';
import { routes } from '../../app.routes';
import { adminGuard } from './admin.guard';
import { authGuard } from './auth.guard';
import { storeTestProfile } from './auth.testing';

@Component({ template: 'home page' })
class HomeStub {}

@Component({ template: 'admin page' })
class AdminStub {}

@Component({ template: 'login page' })
class LoginStub {}

describe('adminGuard', () => {
  let harness: RouterTestingHarness;
  let messages: MessageService;

  beforeEach(async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
        provideRouter([
          { path: 'login', component: LoginStub },
          {
            path: '',
            canActivateChild: [authGuard],
            children: [
              { path: '', component: HomeStub },
              { path: 'app-users', canActivate: [adminGuard], component: AdminStub },
            ],
          },
        ]),
      ],
    });
    messages = TestBed.inject(MessageService);
    spyOn(messages, 'add');
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => sessionStorage.clear());

  const url = () => TestBed.inject(Router).url;

  it('lets an Admin through', async () => {
    storeTestProfile(['User', 'Admin']);

    await harness.navigateByUrl('/app-users');

    expect(url()).toBe('/app-users');
    expect(harness.routeNativeElement?.textContent).toContain('admin page');
    expect(messages.add).not.toHaveBeenCalled();
  });

  for (const roles of [[], ['User'], ['admin'], ['Administrators']]) {
    it(`sends a user with roles [${roles}] to the home page with 權限不足`, async () => {
      storeTestProfile(roles);

      await harness.navigateByUrl('/app-users');

      expect(url()).toBe('/');
      expect(harness.routeNativeElement?.textContent).toContain('home page');
      expect(messages.add).toHaveBeenCalledWith(jasmine.objectContaining({ summary: '權限不足' }));
    });
  }

  it('leaves a signed-out user to authGuard (goes to /login)', async () => {
    await harness.navigateByUrl('/app-users');

    expect(url()).toBe('/login?returnUrl=%2Fapp-users');
  });
});

describe('app routes', () => {
  const flatten = (list: Route[]): Route[] => list.flatMap((r) => [r, ...flatten(r.children ?? [])]);
  const ADMIN_PAGES = /^(app-roles|app-users|publish-statuses|menu-editor|menu-authorization|agent-token-daily|agent-token-dashboard)(\/|$)/;
  const all = flatten(routes).filter((r) => r.path && r.loadComponent);

  it('guards every 系統管理 Admin page with adminGuard', () => {
    const adminPages = all.filter((r) => ADMIN_PAGES.test(r.path!));

    expect(adminPages.length).toBe(16);
    for (const route of adminPages) {
      expect(route.canActivate).withContext(route.path!).toContain(adminGuard);
    }
  });

  it('leaves the other pages open to every signed-in user', () => {
    const others = all.filter((r) => !ADMIN_PAGES.test(r.path!));

    expect(others.map((r) => r.path)).toContain('profile');
    expect(others.map((r) => r.path)).toContain('courses');
    for (const route of others) {
      expect(route.canActivate ?? []).withContext(route.path!).not.toContain(adminGuard);
    }
  });
});
