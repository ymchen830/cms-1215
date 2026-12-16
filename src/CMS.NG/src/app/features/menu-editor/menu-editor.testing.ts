import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Routes, provideRouter } from '@angular/router';
import { environment } from '@env/environment';
import { MessageService } from 'primeng/api';
import { storeTestProfile } from '../../core/auth/auth.testing';
import { MenuGroup } from '../../core/menu/menu-group.model';
import { MenuItem } from '../../core/menu/menu-item.model';
import { MenuEditor } from './menu-editor';

export const GROUPS_URL = `${environment.apiUrl}/menuGroups`;
export const ITEMS_URL = `${environment.apiUrl}/menuItems`;
export const SIDEBAR_URL = `${environment.apiUrl}/menus/mine`;

/** Test helper: a menu group as the API returns it. */
export function testGroup(pkid: number, labelZh: string, labelEn: string, overrides: Partial<MenuGroup> = {}): MenuGroup {
  return {
    pkid,
    labelZh,
    labelEn,
    icon: 'pi pi-book',
    sortOrder: pkid,
    isActive: true,
    itemCount: 0,
    isProtected: false,
    ...overrides,
  };
}

/** Test helper: a menu item as the API returns it. */
export function testItem(
  pkid: number,
  menuGroupPkid: number,
  labelZh: string,
  labelEn: string,
  route: string,
  overrides: Partial<MenuItem> = {},
): MenuItem {
  return {
    pkid,
    menuGroupPkid,
    labelZh,
    labelEn,
    route,
    icon: 'pi pi-star',
    sortOrder: pkid,
    isActive: true,
    authorizedRoleCount: 1,
    isProtected: false,
    ...overrides,
  };
}

/** Test helper: everything the page needs, with Admin signed in. "messages" receives the toasts, "routes" are the client's pages. */
export async function setUpMenuEditor(messages: MessageService, routes: Routes = []): Promise<HttpTestingController> {
  sessionStorage.clear();
  storeTestProfile(['Admin']);
  await TestBed.configureTestingModule({
    imports: [MenuEditor],
    providers: [
      provideRouter(routes),
      provideNoopAnimations(),
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: MessageService, useValue: messages },
    ],
  }).compileComponents();
  return TestBed.inject(HttpTestingController);
}

/** Test helper: answers the page's two requests for the menu. */
export function answerMenu(http: HttpTestingController, groups: MenuGroup[], items: MenuItem[]): void {
  http.expectOne({ method: 'GET', url: GROUPS_URL }).flush(groups);
  // After a failed load the other request is left behind, cancelled.
  const itemRequests = http.match({ method: 'GET', url: ITEMS_URL }).filter((request) => !request.cancelled);
  if (itemRequests.length !== 1) {
    throw new Error(`Expected one open request for the menu items, found ${itemRequests.length}`);
  }
  itemRequests[0].flush(items);
}
