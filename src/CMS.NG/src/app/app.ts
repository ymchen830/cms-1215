import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { ToastModule } from 'primeng/toast';
import { AuthService } from './core/auth/auth.service';
import { menuLabel } from './core/menu/menu-label';
import { MenuService } from './core/menu/menu.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ToastModule, ButtonModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly menu = inject(MenuService);
  private readonly router = inject(Router);

  protected readonly title = 'CMS';
  protected readonly menuLabel = menuLabel;
  /** Starts collapsed on phone-width screens so the 215px sidebar doesn't squeeze the page. */
  protected readonly sidebarCollapsed = signal(
    typeof window !== 'undefined' && !!window.matchMedia?.('(max-width: 767.98px)').matches,
  );

  /** pkids of the menu groups the user has collapsed; kept when the menu is reloaded. */
  protected readonly collapsedGroups = signal<ReadonlySet<number>>(new Set());

  protected logout(): void {
    this.auth.clearSession();
    void this.router.navigate(['/login']);
  }

  protected toggleSidebar(): void {
    this.sidebarCollapsed.update((collapsed) => !collapsed);
  }

  protected toggleGroup(pkid: number): void {
    this.collapsedGroups.update((collapsed) => {
      const next = new Set(collapsed);
      if (!next.delete(pkid)) {
        next.add(pkid);
      }
      return next;
    });
  }
}
