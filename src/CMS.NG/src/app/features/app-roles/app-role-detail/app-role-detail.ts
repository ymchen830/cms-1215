import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { AppRole } from '../app-role.model';
import { AppRoleService } from '../app-role.service';

@Component({
  selector: 'app-app-role-detail',
  imports: [ButtonModule, RowAuditBadgeComponent],
  templateUrl: './app-role-detail.html',
  styleUrl: './app-role-detail.scss',
})
export class AppRoleDetail implements OnInit {
  private readonly service = inject(AppRoleService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly role = signal<AppRole | null>(null);
  readonly loading = signal(true);
  readonly notFound = signal(false);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    this.service.getById(id).subscribe({
      next: (role) => {
        this.role.set(role);
        this.loading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }

  back(): void {
    void this.router.navigate(['/app-roles']);
  }

  edit(): void {
    const role = this.role();
    if (role) {
      void this.router.navigate(['/app-roles', role.roleId, 'edit']);
    }
  }
}
