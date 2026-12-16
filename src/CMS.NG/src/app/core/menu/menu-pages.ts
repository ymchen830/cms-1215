import { Routes } from '@angular/router';
import { adminGuard } from '../auth/admin.guard';

/** A page a menu item can link to. */
export interface MenuPage {
  /** As stored in MenuItem.Route, e.g. "/courses". */
  route: string;
  /** Behind adminGuard: other users may see the menu item, but cannot open the page. */
  adminOnly: boolean;
}

/** Pages that are reached from elsewhere (signing in, the top bar), never from the sidebar. */
const NOT_IN_MENU = ['/login', '/profile'];

/**
 * The pages a menu item can link to, read from the router config so a new feature page is included
 * automatically. Only entry pages: not /new, pages with a parameter (/:id), redirects or the wildcard.
 */
export function menuPages(routes: Routes, parentPath = '', parentAdminOnly = false): MenuPage[] {
  return routes.flatMap((route) => {
    const path = route.path ? `${parentPath}/${route.path}` : parentPath;
    const adminOnly = parentAdminOnly || !!route.canActivate?.includes(adminGuard);
    const isPage = !!(route.component || route.loadComponent);

    return [
      ...(isPage && isMenuPath(path) ? [{ route: path, adminOnly }] : []),
      ...menuPages(route.children ?? [], path, adminOnly || !!route.canActivateChild?.includes(adminGuard)),
    ];
  });
}

/** The same pages, to look up the one a menu item links to by its route. */
export function menuPagesByRoute(routes: Routes): ReadonlyMap<string, MenuPage> {
  return new Map(menuPages(routes).map((page) => [page.route, page]));
}

function isMenuPath(path: string): boolean {
  return path !== '' && !/[:*]/.test(path) && !path.endsWith('/new') && !NOT_IN_MENU.includes(path);
}
