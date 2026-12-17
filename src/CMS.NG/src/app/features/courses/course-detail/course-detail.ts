import { DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import QRCode from 'qrcode';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { Course } from '../course.model';
import { CourseService } from '../course.service';

@Component({
  selector: 'app-course-detail',
  imports: [DecimalPipe, RouterLink, ButtonModule, TagModule, RowAuditBadgeComponent],
  templateUrl: './course-detail.html',
  styleUrl: './course-detail.scss',
})
export class CourseDetail implements OnInit {
  private readonly service = inject(CourseService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly course = signal<Course | null>(null);
  readonly loading = signal(true);
  readonly notFound = signal(false);
  /** PNG data URL of the course's QR code; null until generated. */
  readonly qrDataUrl = signal<string | null>(null);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    this.service.getById(id).subscribe({
      next: (course) => {
        this.course.set(course);
        void this.generateQr(course);
        this.loading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }

  /** Public course page encoded in the QR code. */
  static qrUrl(course: Pick<Course, 'pkid' | 'courseId'>): string {
    return `https://www.uuu.com.tw/Course/Show/${course.pkid}/${course.courseId}`;
  }

  private async generateQr(course: Course): Promise<void> {
    this.qrDataUrl.set(
      await QRCode.toDataURL(CourseDetail.qrUrl(course), { width: 240, margin: 2 }),
    );
  }

  downloadQr(): void {
    const course = this.course();
    const href = this.qrDataUrl();
    if (!course || !href) {
      return;
    }
    const a = document.createElement('a');
    a.href = href;
    a.download = `${course.courseId}.png`;
    a.click();
  }

  back(): void {
    void this.router.navigate(['/courses']);
  }

  edit(): void {
    const course = this.course();
    if (course) {
      void this.router.navigate(['/courses', course.pkid, 'edit']);
    }
  }
}
