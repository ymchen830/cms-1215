import { TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { DatePicker } from 'primeng/datepicker';
import { appConfig } from './app.config';

describe('PrimeNG Traditional Chinese texts', () => {
  it('shows the calendar of the configured app in Traditional Chinese', async () => {
    await TestBed.configureTestingModule({
      imports: [DatePicker, FormsModule],
      providers: [...appConfig.providers, provideNoopAnimations()],
    }).compileComponents();

    const fixture = TestBed.createComponent(DatePicker);
    fixture.componentRef.setInput('inline', true);
    fixture.componentRef.setInput('defaultDate', new Date(2026, 11, 14));
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('.p-datepicker-select-month')?.textContent?.trim()).toBe('12月');
    expect(Array.from(el.querySelectorAll('.p-datepicker-weekday')).map((e) => e.textContent?.trim())).toEqual([
      '日',
      '一',
      '二',
      '三',
      '四',
      '五',
      '六',
    ]);
  });
});
