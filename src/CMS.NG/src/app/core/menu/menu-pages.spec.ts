import { Component } from '@angular/core';
import { Routes } from '@angular/router';
import { routes } from '../../app.routes';
import { adminGuard } from '../auth/admin.guard';
import { menuPages } from './menu-pages';

@Component({ template: '' })
class PageStub {}

describe('menuPages', () => {
  it('lists feature entry pages only', () => {
    const config: Routes = [
      { path: 'login', component: PageStub },
      {
        path: '',
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'courses' },
          { path: 'courses', component: PageStub },
          { path: 'courses/new', component: PageStub },
          { path: 'courses/:id', component: PageStub },
          { path: 'courses/:id/edit', component: PageStub },
          { path: 'old-courses', redirectTo: 'courses' },
          { path: 'profile', component: PageStub },
          { path: '**', redirectTo: 'courses' },
        ],
      },
    ];

    expect(menuPages(config)).toEqual([{ route: '/courses', adminOnly: false }]);
  });

  it('joins nested paths and marks pages behind adminGuard, also when a parent has the guard', () => {
    const config: Routes = [
      { path: 'app-roles', canActivate: [adminGuard], component: PageStub },
      { path: 'reports', canActivateChild: [adminGuard], children: [{ path: 'sales', component: PageStub }] },
      { path: 'courses', component: PageStub },
    ];

    expect(menuPages(config)).toEqual([
      { route: '/app-roles', adminOnly: true },
      { route: '/reports/sales', adminOnly: true },
      { route: '/courses', adminOnly: false },
    ]);
  });

  it("reads the app's own routes", () => {
    const pages = menuPages(routes);

    expect(pages).toContain({ route: '/featured-promo-items', adminOnly: false });
    expect(pages).toContain({ route: '/courses', adminOnly: false });
    expect(pages).toContain({ route: '/app-roles', adminOnly: true });
    expect(pages).toContain({ route: '/publish-statuses', adminOnly: true });
    expect(pages).toContain({ route: '/menu-editor', adminOnly: true });
    expect(pages).toContain({ route: '/menu-authorization', adminOnly: true });
    const paths = pages.map((p) => p.route);
    expect(paths).not.toContain('/login');
    expect(paths).not.toContain('/profile');
    expect(paths.filter((p) => p.includes(':') || p.includes('*') || p.endsWith('/new'))).toEqual([]);
  });
});
