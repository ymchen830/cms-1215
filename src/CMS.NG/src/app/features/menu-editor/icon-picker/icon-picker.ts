import { Component, OnInit, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { PrimeIcons } from 'primeng/api';
import { SelectModule } from 'primeng/select';
import { isMissing } from '../required';

interface IconOption {
  /** As stored, e.g. "pi pi-home". */
  value: string;
  /** What the user reads and searches, e.g. "home". */
  name: string;
}

const toOption = (value: string): IconOption => ({ value, name: value.replace('pi pi-', '') });

const ALL_ICONS = Object.values(PrimeIcons as unknown as Record<string, string>)
  .sort((a, b) => a.localeCompare(b))
  .map(toOption);

/** The icon of a menu group or item, as a field of a dialog's form: a searchable dropdown of PrimeIcons with previews. */
@Component({
  selector: 'app-icon-picker',
  imports: [ReactiveFormsModule, SelectModule],
  templateUrl: './icon-picker.html',
  styleUrl: './icon-picker.scss',
})
export class IconPicker implements OnInit {
  readonly control = input.required<FormControl<string>>();
  readonly inputId = input.required<string>();

  protected readonly isMissing = isMissing;
  protected options = ALL_ICONS;

  ngOnInit(): void {
    // A stored icon outside the list would look empty although it is there, so offer it too.
    const current = this.control().value;
    if (current && !ALL_ICONS.some((icon) => icon.value === current)) {
      this.options = [toOption(current), ...ALL_ICONS];
    }
  }
}
