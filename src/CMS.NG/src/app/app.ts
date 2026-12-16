import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { ToastModule } from 'primeng/toast';
import { ADMIN_ROLE } from './core/auth/auth.model';
import { AuthService } from './core/auth/auth.service';

export interface NavItem {
  label: string;
  icon: string;
  route: string;
}

export interface NavGroup {
  label: string;
  icon: string;
  expanded: boolean;
  items: NavItem[];
  /** When set, the group is shown only to users whose token roles include this RoleId. */
  requiredRole?: string;
}

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ToastModule, ButtonModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly title = 'CMS';
  protected readonly sidebarCollapsed = signal(false);

  /** Sidebar menu. Add new features under the appropriate group. */
  protected readonly navGroups = signal<NavGroup[]>([
    {
      label: '首頁 Home',
      icon: 'pi pi-home',
      expanded: true,
      items: [{ label: '上稿作業 FeaturedPromoItem', icon: 'pi pi-megaphone', route: '/featured-promo-items' }],
    },
    {
      label: '系統管理 Admin',
      icon: 'pi pi-shield',
      expanded: true,
      requiredRole: ADMIN_ROLE,
      items: [
        { label: '角色 AppRole', icon: 'pi pi-id-card', route: '/app-roles' },
        { label: '使用者 AppUser', icon: 'pi pi-user', route: '/app-users' },
        { label: '發布狀態 PublishStatus', icon: 'pi pi-flag', route: '/publish-statuses' },
      ],
    },
    {
      label: '課程管理 Course',
      icon: 'pi pi-book',
      expanded: true,
      items: [
        { label: '合作廠商 Partner', icon: 'pi pi-building', route: '/partners' },
        { label: '課程群組 CourseGroup', icon: 'pi pi-sitemap', route: '/course-groups' },
        { label: '課程 Course', icon: 'pi pi-graduation-cap', route: '/courses' },
      ],
    },
  ]);

  /** Menu groups the signed-in user may see (roles come from the stored token). */
  protected readonly visibleNavGroups = computed(() =>
    this.navGroups().filter((g) => !g.requiredRole || this.auth.roles().includes(g.requiredRole)),
  );

  protected logout(): void {
    this.auth.clearSession();
    this.router.navigate(['/login']);
  }

  protected toggleSidebar(): void {
    this.sidebarCollapsed.update((collapsed) => !collapsed);
  }

  protected toggleGroup(group: NavGroup): void {
    this.navGroups.update((groups) =>
      groups.map((g) => (g === group ? { ...g, expanded: !g.expanded } : g)),
    );
  }
}
