import { Routes } from '@angular/router';
import { adminGuard } from './core/auth/admin.guard';
import { authGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  // Public: the only page reachable without a token.
  {
    path: 'login',
    loadComponent: () => import('./features/login/login').then((m) => m.Login),
  },
  // Everything else needs a token in sessionStorage (authGuard redirects to /login otherwise).
  {
    path: '',
    canActivateChild: [authGuard],
    children: [
      // 系統管理 Admin pages (app-roles, app-users, publish-statuses, menu-editor, menu-authorization,
      // agent-token-daily) also need the Admin role (adminGuard).
      // Home page: fixed, whatever the user's menu shows. It must be open to every signed-in user, because
      // adminGuard redirects here: an Admin page as home would redirect forever.
      { path: '', pathMatch: 'full', redirectTo: 'featured-promo-items' },
    {
      path: 'app-roles',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-roles/app-role-list/app-role-list').then((m) => m.AppRoleList),
    },
    {
      path: 'app-roles/new',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-roles/app-role-form/app-role-form').then((m) => m.AppRoleForm),
    },
    {
      path: 'app-roles/:id',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-roles/app-role-detail/app-role-detail').then((m) => m.AppRoleDetail),
    },
    {
      path: 'app-roles/:id/edit',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-roles/app-role-form/app-role-form').then((m) => m.AppRoleForm),
    },
    {
      path: 'app-users',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-users/app-user-list/app-user-list').then((m) => m.AppUserList),
    },
    {
      path: 'app-users/new',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-users/app-user-form/app-user-form').then((m) => m.AppUserForm),
    },
    {
      path: 'app-users/:id',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-users/app-user-detail/app-user-detail').then((m) => m.AppUserDetail),
    },
    {
      path: 'app-users/:id/edit',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/app-users/app-user-form/app-user-form').then((m) => m.AppUserForm),
    },
    {
      path: 'publish-statuses',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/publish-statuses/publish-status-list/publish-status-list').then((m) => m.PublishStatusList),
    },
    {
      path: 'publish-statuses/new',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/publish-statuses/publish-status-form/publish-status-form').then((m) => m.PublishStatusForm),
    },
    {
      path: 'publish-statuses/:id',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/publish-statuses/publish-status-detail/publish-status-detail').then(
          (m) => m.PublishStatusDetail,
        ),
    },
    {
      path: 'publish-statuses/:id/edit',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/publish-statuses/publish-status-form/publish-status-form').then((m) => m.PublishStatusForm),
    },
    {
      path: 'menu-editor',
      canActivate: [adminGuard],
      loadComponent: () => import('./features/menu-editor/menu-editor').then((m) => m.MenuEditor),
    },
    {
      path: 'menu-authorization',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/menu-authorization/menu-authorization').then((m) => m.MenuAuthorizationPage),
    },
    {
      path: 'agent-token-daily',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/agent-token-daily/agent-token-daily-list/agent-token-daily-list').then(
          (m) => m.AgentTokenDailyList,
        ),
    },
    {
      path: 'agent-token-dashboard',
      canActivate: [adminGuard],
      loadComponent: () =>
        import('./features/agent-token-dashboard/agent-token-dashboard/agent-token-dashboard').then(
          (m) => m.AgentTokenDashboard,
        ),
    },
    {
      path: 'partners',
      loadComponent: () => import('./features/partners/partner-list/partner-list').then((m) => m.PartnerList),
    },
    {
      path: 'partners/new',
      loadComponent: () => import('./features/partners/partner-form/partner-form').then((m) => m.PartnerForm),
    },
    {
      path: 'partners/:id',
      loadComponent: () => import('./features/partners/partner-detail/partner-detail').then((m) => m.PartnerDetail),
    },
    {
      path: 'partners/:id/edit',
      loadComponent: () => import('./features/partners/partner-form/partner-form').then((m) => m.PartnerForm),
    },
    {
      path: 'course-groups',
      loadComponent: () =>
        import('./features/course-groups/course-group-list/course-group-list').then((m) => m.CourseGroupList),
    },
    {
      path: 'course-groups/new',
      loadComponent: () =>
        import('./features/course-groups/course-group-form/course-group-form').then((m) => m.CourseGroupForm),
    },
    {
      path: 'course-groups/:id',
      loadComponent: () =>
        import('./features/course-groups/course-group-detail/course-group-detail').then((m) => m.CourseGroupDetail),
    },
    {
      path: 'course-groups/:id/edit',
      loadComponent: () =>
        import('./features/course-groups/course-group-form/course-group-form').then((m) => m.CourseGroupForm),
    },
    {
      path: 'courses',
      loadComponent: () => import('./features/courses/course-list/course-list').then((m) => m.CourseList),
    },
    {
      path: 'courses/new',
      loadComponent: () => import('./features/courses/course-form/course-form').then((m) => m.CourseForm),
    },
    {
      path: 'courses/:id',
      loadComponent: () => import('./features/courses/course-detail/course-detail').then((m) => m.CourseDetail),
    },
    {
      path: 'courses/:id/edit',
      loadComponent: () => import('./features/courses/course-form/course-form').then((m) => m.CourseForm),
    },
    {
      path: 'featured-promo-items',
      loadComponent: () =>
        import('./features/featured-promo-items/featured-promo-item-list/featured-promo-item-list').then(
          (m) => m.FeaturedPromoItemList,
        ),
    },
    {
      path: 'profile',
      loadComponent: () => import('./features/profile/profile').then((m) => m.Profile),
    },
      { path: '**', redirectTo: 'featured-promo-items' },
    ],
  },
];
