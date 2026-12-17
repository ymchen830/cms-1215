import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { CourseGroup } from '../course-group.model';
import { CourseGroupService } from '../course-group.service';

@Component({
  selector: 'app-course-group-detail',
  imports: [ButtonModule, RowAuditBadgeComponent],
  templateUrl: './course-group-detail.html',
  styleUrl: './course-group-detail.scss',
})
export class CourseGroupDetail implements OnInit {
  private readonly service = inject(CourseGroupService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly courseGroup = signal<CourseGroup | null>(null);
  readonly loading = signal(true);
  readonly notFound = signal(false);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    this.service.getById(id).subscribe({
      next: (courseGroup) => {
        this.courseGroup.set(courseGroup);
        this.loading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }

  back(): void {
    void this.router.navigate(['/course-groups']);
  }

  edit(): void {
    const courseGroup = this.courseGroup();
    if (courseGroup) {
      void this.router.navigate(['/course-groups', courseGroup.pkid, 'edit']);
    }
  }
}
