import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Course } from '../course.model';
import { CoursePrintSheet } from './course-print-sheet';

describe('CoursePrintSheet', () => {
  const azure: Course = {
    pkid: 1,
    title: 'Azure 基礎',
    officialTitle: 'Microsoft Azure Fundamentals',
    courseId: 'AZ-900',
    prodCourseId: 'AZ900',
    friendlyUrl: 'azure-fundamentals',
    displayOrder: 1,
    partner: { pkid: 1, name: 'Microsoft' },
    courseGroup: { pkid: 2, description: 'Cloud 雲端' },
    publishStatus: { pkid: 2, description: '已發布' },
    scheduleOn: '2026-01-01',
    scheduleOff: '2026-12-31',
    hour: 24,
    listPrice: 18000,
    learningCredit: 3,
    material: '原廠電子教材',
    objective: '學會 Azure',
    target: 'IT 人員',
    prerequisites: '網路基礎',
    outline: '1. 雲端概念\n2. 核心服務',
    towardCertOrExam: 'AZ-900',
    note: '內部備註：不可外流',
    otherInfo: '提供重聽',
    canRepeat: true,
    faqCount: 2,
    relatedLinkCount: 0,
    hotCourseCount: 1,
    certificationCount: 0,
    jobCategoryCount: 3,
  };
  const qr = 'data:image/png;base64,iVBORw0KGgo=';
  const loadedAt = new Date(2026, 11, 17, 9, 5);

  /** The approved customer whitelist (docs/designs/course-print-dm.md). */
  const whitelist = [
    'title',
    'officialTitle',
    'partner',
    'hour',
    'listPrice',
    'learningCredit',
    'courseId',
    'qrCode',
    'material',
    'objective',
    'target',
    'prerequisites',
    'outline',
    'towardCertOrExam',
    'otherInfo',
  ];

  let fixture: ComponentFixture<CoursePrintSheet>;
  const el = () => fixture.nativeElement as HTMLElement;
  const field = (name: string) => el().querySelector(`[data-print-field="${name}"]`);
  const text = (name: string) => field(name)?.textContent?.trim();
  const printedFields = () =>
    Array.from(el().querySelectorAll('[data-print-field]')).map((e) => e.getAttribute('data-print-field'));

  const render = (course: Course, qrDataUrl: string | null = qr, at: Date | null = loadedAt) => {
    fixture = TestBed.createComponent(CoursePrintSheet);
    fixture.componentRef.setInput('course', course);
    fixture.componentRef.setInput('qrDataUrl', qrDataUrl);
    fixture.componentRef.setInput('loadedAt', at);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [CoursePrintSheet] }).compileComponents();
  });

  it('prints exactly the approved customer fields and nothing internal', () => {
    render(azure);

    expect(printedFields().sort()).toEqual([...whitelist].sort());
    expect(el().textContent).not.toContain('內部備註');
    expect(el().textContent).not.toContain('已發布');
  });

  it('prints the brand heading with the partner, and keeps the partner out of the fact row', () => {
    render(azure);

    expect(el().querySelector('.brand-name')?.textContent?.trim()).toBe('CMS 課程中心 課程簡介');
    expect(text('partner')).toBe('Microsoft 原廠課程');
    expect(el().querySelector('.facts [data-print-field="partner"]')).toBeNull();
  });

  it('prints the title and the official title', () => {
    render(azure);

    expect(text('title')).toBe('Azure 基礎');
    expect(text('officialTitle')).toBe('Microsoft Azure Fundamentals');
  });

  it('prints hour, list price and credits in the fact row', () => {
    render(azure);

    expect(text('hour')).toBe('24 小時');
    expect(text('listPrice')).toBe('NT$18,000');
    expect(text('learningCredit')).toBe('3.0');
  });

  it('leaves out fact cells whose value is 0 (the database default)', () => {
    render({ ...azure, hour: 0, listPrice: 18000, learningCredit: 0 });

    expect(field('hour')).toBeNull();
    expect(text('listPrice')).toBe('NT$18,000');
    expect(field('learningCredit')).toBeNull();
  });

  it('leaves out the whole fact row when every value is 0', () => {
    render({ ...azure, hour: 0, listPrice: 0, learningCredit: 0 });

    expect(el().querySelector('.facts')).toBeNull();
  });

  it('prints the content sections in order', () => {
    render(azure);

    const headings = Array.from(el().querySelectorAll('.block h2')).map((h) => h.textContent?.trim());
    expect(headings).toEqual(['課程目標', '適合對象', '先備條件', '課程大綱', '教材', '對應認證／考試', '其他資訊']);
    expect(text('outline')).toBe('1. 雲端概念\n2. 核心服務');
  });

  it('leaves out empty or blank text, heading included', () => {
    render({ ...azure, officialTitle: null, material: null, target: '   ', outline: '' });

    expect(field('officialTitle')).toBeNull();
    expect(field('material')).toBeNull();
    expect(field('target')).toBeNull();
    expect(field('outline')).toBeNull();
    const headings = Array.from(el().querySelectorAll('.block h2')).map((h) => h.textContent?.trim());
    expect(headings).toEqual(['課程目標', '先備條件', '對應認證／考試', '其他資訊']);
  });

  it('prints the QR code with the course code under it', () => {
    render(azure);

    expect((field('qrCode') as HTMLImageElement).getAttribute('src')).toBe(qr);
    expect(text('courseId')).toBe('AZ-900');
    expect(el().querySelector('.scan-hint')?.textContent?.trim()).toBe('掃描看課程網頁');
  });

  it('still prints the course code when the QR code is not ready', () => {
    render(azure, null);

    expect(field('qrCode')).toBeNull();
    expect(el().querySelector('.scan-hint')).toBeNull();
    expect(text('courseId')).toBe('AZ-900');
  });

  it('prints when the data was loaded as 資料日期', () => {
    render(azure);

    expect(el().querySelector('.data-date')?.textContent?.trim()).toBe('資料日期：2026/12/17 09:05');
  });

  it('prints no data date before the data is loaded', () => {
    render(azure, qr, null);

    expect(el().querySelector('.data-date')).toBeNull();
  });
});
