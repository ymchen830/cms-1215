import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { environment } from '@env/environment';
import { PartnerList } from '../../features/partners/partner-list/partner-list';
import { authInterceptor } from '../auth/auth.interceptor';
import { storeTestProfile } from '../auth/auth.testing';

/** A real page together with the real interceptor: each failure is reported by exactly one toast. */
describe('failed request on a page', () => {
  let http: HttpTestingController;
  let add: jasmine.Spy;

  beforeEach(() => {
    sessionStorage.clear();
    storeTestProfile(['Admin']);
    TestBed.configureTestingModule({
      imports: [PartnerList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        MessageService,
      ],
    });
    http = TestBed.inject(HttpTestingController);
    add = spyOn(TestBed.inject(MessageService), 'add');
    TestBed.createComponent(PartnerList).detectChanges();
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  const query = () => http.expectOne(`${environment.apiUrl}/partners/query`);

  it('500: only the 系統錯誤 toast from the interceptor', () => {
    query().flush({ message: '安全訊息' }, { status: 500, statusText: 'Server Error' });

    expect(add).toHaveBeenCalledOnceWith({ severity: 'error', summary: '系統錯誤', detail: '安全訊息' });
  });

  it('API unreachable: only the toast from the page', () => {
    query().error(new ProgressEvent('error'));

    expect(add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ severity: 'error', summary: '載入失敗' }));
  });
});
