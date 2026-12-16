import { HttpErrorResponse } from '@angular/common/http';
import { NgTemplateOutlet } from '@angular/common';
import { Component, OnInit, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { isServerError } from '../../../core/http/server-error';
import { MenuGroup } from '../../../core/menu/menu-group.model';
import { MenuItem, MenuItemRequest } from '../../../core/menu/menu-item.model';
import { MenuItemService } from '../../../core/menu/menu-item.service';
import { menuLabel } from '../../../core/menu/menu-label';
import { menuPages } from '../../../core/menu/menu-pages';
import { MenuService } from '../../../core/menu/menu.service';
import { RowAuditBadgeComponent } from '../../../core/row-audit/row-audit-badge';
import { IconPicker } from '../icon-picker/icon-picker';
import { ITEM_NOT_FOUND, PROTECTED, ROUTE_IN_USE } from '../menu-editor.messages';
import { notBlank } from '../not-blank';

interface RouteOption {
  route: string;
  adminOnly: boolean;
  /** False only for the item's own route, when the client no longer has that page. */
  exists: boolean;
}

/** Adds or edits a menu item. Open while it exists; the parent removes it on (saved) and (closed). */
@Component({
  selector: 'app-menu-item-dialog',
  imports: [
    NgTemplateOutlet,
    ReactiveFormsModule,
    ButtonModule,
    DialogModule,
    InputTextModule,
    SelectModule,
    TagModule,
    ToggleSwitchModule,
    IconPicker,
    RowAuditBadgeComponent,
  ],
  templateUrl: './menu-item-dialog.html',
  styleUrls: ['../menu-group-dialog/menu-group-dialog.scss', './menu-item-dialog.scss'],
})
export class MenuItemDialog implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(MenuItemService);
  private readonly sidebar = inject(MenuService);
  private readonly pages = menuPages(inject(Router).config);

  /** The item to edit; null adds one. */
  readonly item = input.required<MenuItem | null>();
  /** The group a new item starts in. */
  readonly groupPkid = input.required<number>();
  /** The current menu: where the item can go, and which pages are taken. */
  readonly groups = input.required<MenuGroup[]>();
  readonly items = input.required<MenuItem[]>();
  readonly saved = output<MenuItem>();
  readonly closed = output<void>();
  /** Saving was refused because someone else changed the menu meanwhile. */
  readonly outdated = output<void>();

  protected readonly protectedMessage = PROTECTED;
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    menuGroupPkid: this.fb.control<number | null>(null, Validators.required),
    labelZh: ['', [notBlank, Validators.maxLength(100)]],
    labelEn: ['', [notBlank, Validators.maxLength(100)]],
    route: ['', [Validators.required]],
    icon: ['', [Validators.required]],
    isActive: [true],
  });

  protected readonly groupOptions = computed(() =>
    this.groups().map((group) => ({
      pkid: group.pkid,
      label: menuLabel(group) + (group.isActive ? '' : '（已停用）'),
      // The Menu Editor may not move to an inactive group.
      disabled: !!this.item()?.isProtected && !group.isActive && group.pkid !== this.item()?.menuGroupPkid,
    })),
  );

  protected readonly routeOptions = computed((): RouteOption[] => {
    const item = this.item();
    // Without regard to case, as the API compares them.
    const taken = new Set(
      this.items()
        .filter((other) => other.pkid !== item?.pkid)
        .map((other) => other.route.toLowerCase()),
    );
    const free = this.pages
      .filter((page) => !taken.has(page.route.toLowerCase()))
      .map((page) => ({ ...page, exists: true }));
    return item && !this.pages.some((page) => page.route === item.route)
      ? [{ route: item.route, adminOnly: false, exists: false }, ...free]
      : free;
  });

  constructor() {
    // After the menu was fetched again, a choice that is gone must not stay behind unseen: ask for another one.
    effect(() => {
      const groups = this.groupOptions();
      const routes = this.routeOptions();
      const { menuGroupPkid, route } = this.form.controls;
      if (menuGroupPkid.value !== null && !groups.some((g) => g.pkid === menuGroupPkid.value)) {
        menuGroupPkid.setValue(null);
      }
      if (route.value && !routes.some((r) => r.route === route.value)) {
        route.setValue('');
      }
    });
  }

  ngOnInit(): void {
    const item = this.item();
    if (!item) {
      this.form.controls.menuGroupPkid.setValue(this.groupPkid());
      return;
    }
    this.form.patchValue(item);
    if (item.isProtected) {
      this.form.controls.route.disable();
      if (item.isActive) {
        this.form.controls.isActive.disable();
      }
    }
  }

  protected isMissing(name: 'menuGroupPkid' | 'labelZh' | 'labelEn' | 'route' | 'icon'): boolean {
    const control = this.form.controls[name];
    return control.hasError('required') && (control.touched || control.dirty);
  }

  protected save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    // getRawValue: includes the locked fields of the Menu Editor.
    const value = this.form.getRawValue();
    const request: MenuItemRequest = {
      ...value,
      pkid: this.item()?.pkid ?? 0,
      menuGroupPkid: value.menuGroupPkid!, // required
      labelZh: value.labelZh.trim(),
      labelEn: value.labelEn.trim(),
    };

    this.saving.set(true);
    this.error.set(null);
    const call = this.item() ? this.service.update(request) : this.service.create(request);
    call.subscribe({
      next: (item) => {
        this.saving.set(false);
        // Here, not in the parent: when the user has left the page meanwhile, (saved) no longer reaches it.
        this.sidebar.reload();
        this.saved.emit(item);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        if (!isServerError(err)) {
          this.error.set(this.errorText(err));
        }
        if ([400, 404, 409].includes(err.status)) {
          this.outdated.emit(); // 400: the group may be gone
        }
      },
    });
  }

  /** While saving, the dialog stays: closing it would hide the outcome. */
  protected close(): void {
    if (!this.saving()) {
      this.closed.emit();
    }
  }

  private errorText(err: HttpErrorResponse): string {
    switch (err.status) {
      case 400:
        return '輸入資料有誤';
      case 404:
        return ITEM_NOT_FOUND;
      case 409:
        return err.error?.message ?? ROUTE_IN_USE; // the API says which rule
      default:
        return '無法儲存項目資料';
    }
  }
}
