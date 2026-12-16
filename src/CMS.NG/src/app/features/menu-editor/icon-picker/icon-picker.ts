import { Component, OnInit, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { PrimeIcons } from 'primeng/api';
import { SelectModule } from 'primeng/select';

interface IconOption {
  /** As stored, e.g. "pi pi-home". */
  value: string;
  /** What the user reads and searches, e.g. "home". */
  name: string;
}

const toOption = (value: string): IconOption => ({ value, name: value.replace('pi pi-', '') });

const ALL_ICONS = Object.values(PrimeIcons as unknown as Record<string, string>)
  .sort()
  .map(toOption);

/** Searchable dropdown of PrimeIcons with a preview of each icon. */
@Component({
  selector: 'app-icon-picker',
  imports: [ReactiveFormsModule, SelectModule],
  templateUrl: './icon-picker.html',
  styleUrl: './icon-picker.scss',
})
export class IconPicker implements OnInit {
  readonly control = input.required<FormControl<string>>();
  readonly inputId = input.required<string>();
  /** id of the label element: the dropdown is not a native input, so the label's "for" does not name it. */
  readonly labelId = input.required<string>();

  protected options = ALL_ICONS;

  ngOnInit(): void {
    // A stored icon outside the list would look empty although it is there, so offer it too.
    const current = this.control().value;
    if (current && !ALL_ICONS.some((icon) => icon.value === current)) {
      this.options = [toOption(current), ...ALL_ICONS];
    }
  }
}
