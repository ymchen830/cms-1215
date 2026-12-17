import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { TagModule } from 'primeng/tag';
import { isServerError } from '../../../core/http/server-error';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { AppUser } from '../app-user.model';
import { AppUserService } from '../app-user.service';

const escapeHtml = (value: string): string =>
  value.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);

@Component({
  selector: 'app-app-user-detail',
  imports: [DatePipe, RouterLink, ButtonModule, TagModule, ConfirmDialogModule, RowAuditBadgeComponent],
  providers: [ConfirmationService],
  templateUrl: './app-user-detail.html',
  styleUrl: './app-user-detail.scss',
})
export class AppUserDetail implements OnInit {
  private readonly service = inject(AppUserService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly confirmation = inject(ConfirmationService);
  private readonly messages = inject(MessageService);

  readonly user = signal<AppUser | null>(null);
  readonly loading = signal(true);
  readonly notFound = signal(false);
  readonly resetting = signal(false);
  private readonly auditBadge = viewChild(RowAuditBadgeComponent);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    this.service.getById(id).subscribe({
      next: (user) => {
        this.user.set(user);
        this.loading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }

  back(): void {
    void this.router.navigate(['/app-users']);
  }

  edit(): void {
    const user = this.user();
    if (user) {
      void this.router.navigate(['/app-users', user.userId, 'edit']);
    }
  }

  confirmResetPassword(): void {
    const user = this.user();
    if (!user) {
      return;
    }
    this.confirmation.confirm({
      header: '確認重設密碼',
      icon: 'pi pi-exclamation-triangle',
      message: `確定要將使用者 <b>${escapeHtml(user.userId)}</b>「${escapeHtml(user.userName)}」的密碼重設為系統預設密碼？`,
      acceptLabel: '重設密碼',
      rejectLabel: '取消',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () => this.resetPassword(user.userId),
    });
  }

  /** No password value is sent or received: the API applies the system default. */
  private resetPassword(userId: string): void {
    this.resetting.set(true);
    this.service.resetPassword(userId).subscribe({
      next: (user) => {
        this.user.set(user);
        this.resetting.set(false);
        this.auditBadge()?.reload(); // the reset itself is a new audit row
        this.messages.add({ severity: 'success', summary: '重設成功', detail: '已重設為預設密碼' });
      },
      error: (err: HttpErrorResponse) => {
        this.resetting.set(false);
        const detail = err.status === 404 ? '找不到此使用者' : '無法重設密碼';
        if (!isServerError(err)) {
          this.messages.add({ severity: 'error', summary: '重設失敗', detail });
        }
      },
    });
  }
}
