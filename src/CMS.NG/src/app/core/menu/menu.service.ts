import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { environment } from '@env/environment';
import { AuthService } from '../auth/auth.service';
import { MyMenuGroup } from './menu.model';
import { menuPages } from './menu-pages';

/**
 * The signed-in user's sidebar menu. Loads on sign-in and page refresh, empties on sign-out.
 * The API decides what the user's roles may see; items whose page this client does not have are dropped here.
 */
@Injectable({ providedIn: 'root' })
export class MenuService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  private readonly loaded = signal<MyMenuGroup[]>([]);
  private readonly isLoading = signal(false);
  private readonly loadFailed = signal(false);
  private readonly reloadCount = signal(0);
  /** Changes only when someone signs in or out, not when the user edits their profile. */
  private readonly token = computed(() => this.auth.profile()?.accessToken);
  private loadedToken: string | undefined;

  readonly loading = this.isLoading.asReadonly();
  readonly failed = this.loadFailed.asReadonly();
  readonly groups = computed(() => {
    const routes = new Set(menuPages(this.router.config).map((page) => page.route));
    return this.loaded()
      .map((group) => ({ ...group, items: group.items.filter((item) => routes.has(item.route)) }))
      .filter((group) => group.items.length > 0);
  });

  constructor() {
    effect((onCleanup) => {
      const token = this.token();
      this.reloadCount();

      // A reload keeps showing the current menu; another user must not see the previous one's.
      if (token !== this.loadedToken) {
        this.loadedToken = token;
        this.loaded.set([]);
      }
      this.loadFailed.set(false);
      this.isLoading.set(!!token);
      if (!token) {
        return;
      }

      const subscription = this.http.get<MyMenuGroup[]>(`${environment.apiUrl}/menus/mine`).subscribe({
        next: (groups) => {
          this.loaded.set(groups);
          this.isLoading.set(false);
        },
        error: () => {
          this.loadFailed.set(true);
          this.isLoading.set(false);
        },
      });
      onCleanup(() => subscription.unsubscribe());
    });
  }

  /** Fetches the menu again: after a failure, or after changing menus or their authorization. */
  reload(): void {
    this.reloadCount.update((n) => n + 1);
  }
}
