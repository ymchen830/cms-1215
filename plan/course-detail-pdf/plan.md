<!-- /autoplan restore point: "C:\\dev\\cms\\.claude\\worktrees\\feature-course-pdf\\.gstack\\tmp\\autoplan\\worktree-feature-course-pdf-autoplan-restore-20261217-143342.md" -->
## Implementation plan
# 課程明細「列印／存成 PDF」實作計畫

> 狀態：草案｜分支：`worktree-feature-course-pdf` → PR 目標 `develop`｜更新：2026-12-17
> 來源：已核准的決策備忘錄 [docs/memos/course-detail-pdf.md](../../docs/memos/course-detail-pdf.md)

## 1. 目標與範圍

讓業務在課程明細頁（`/courses/:id`）按一個按鈕，用瀏覽器內建列印功能把課程介紹另存成 PDF，附在信件寄給企業客戶。痛點是**正確性**：客戶拿到的定價、時數、大綱必須是系統當下的資料。

**只動前端（CMS.NG），不新增套件、API 或資料表。**

**不在範圍：** 後端產生 PDF、公司 Logo／信紙版型、一次匯出多門課、印出常見問題與相關連結的內容、記錄誰匯出過。

## 2. 現況（已查證）

| 項目 | 現況 | 對本案的影響 |
|---|---|---|
| `features/courses/course-detail/course-detail.html` | 頁首 `.page-header` 有「返回」「編輯」按鈕和 `app-row-audit-badge`；四張 `.card`：課程資料、上架與價格、課程內容、關聯資料；每個值都有 `data-field` 屬性 | 加列印按鈕；用 class 或屬性標記哪些欄位在列印時隱藏 |
| `course-detail.ts` | `course`／`loading`／`notFound` 都是 signal；資料在 `ngOnInit` 從 `CourseService.getById` 讀取；QR Code 用 `qrcode` 產生，內容是前台公開網址 `https://www.uuu.com.tw/Course/Show/{pkid}/{courseId}` | 加 `print()` 方法呼叫 `window.print()` |
| `course-detail.scss` | `.detail` 是兩欄 grid（`dt` 10rem、`dd` 1fr）；`dd.long` 用 `pre-wrap` | 加 `@media print` 規則 |
| `src/app/app.html` | 登入後外層是 `.layout` → `aside.sidebar` ＋ `.main` → `header.topbar` ＋ `main.content`；另有 `p-toast` | 側邊選單和頂端列在元件外面，元件樣式管不到，要在全域 `src/styles.scss` 用 `@media print` 隱藏 |
| 專案裡的列印樣式 | 目前沒有任何 `@media print` | 本案是第一個 |
| `course-detail.spec.ts` | Jasmine＋TestBed，`CourseService` 用 spy，已有 `field(name)` 輔助函式 | 新增按鈕與列印的測試 |

## 3. 實作步驟

1. **`course-detail.ts`**：新增 `loadedAt = signal<Date | null>(null)`，在 `ngOnInit` 的 `next` 拿到資料時設成 `new Date()`（代表資料從系統讀出的時間）；新增 `print(): void { window.print(); }`。imports 加 `DatePipe`。（eng review D1）
2. **`course-detail.html`**：
   - `.actions` 裡、`course()` 有值時，加 `<p-button class="print-btn" icon="pi pi-print" label="列印／存成 PDF" severity="secondary" (onClick)="print()" />`。
   - 在卡片前加一個只在列印時顯示的抬頭 `.print-only`：課程名稱（`h1`）＋官方課程名稱。
   - 在卡片後加只在列印時顯示的頁尾：「資料日期：{{ loadedAt() | date: 'yyyy/MM/dd HH:mm' }}」。
   - **白名單**（eng review D3）：§4 的 12 個客戶欄位，只在 `dd` 加上 `class="customer"`；其他欄位不加任何列印標記，列印時一律隱藏（標題 `dt` 由 CSS `:has()` 一起隱藏，eng review D2）。「關聯資料」卡片沒有客戶欄位，所以整張自動隱藏。
   - 空值欄位：值為 `null` 或空字串的 `dd` 加上 `[class.empty]`，列印時連同標題一起隱藏（eng review D2）。
3. **`course-detail.scss`**：`.print-only { display: none; }`；`@media print` 裡：`.print-only` 顯示、`dd:not(.customer)`、`dd.empty`、`dt:has(+ dd:not(.customer))`、`dt:has(+ dd.empty)`、`.card:not(:has(dd.customer))`、`.page-header` 隱藏、`dt`／`dd` 設 `break-inside: avoid`（長文字 `dd.long` 允許跨頁）、卡片去掉陰影與背景、連結顯示成純文字。
4. **`src/styles.scss`**：`@media print` 隱藏 `aside.sidebar`、`header.topbar`、`p-toast`；`.layout`、`.main` 取消 flex 版面，`main.content` 去掉 padding，內容滿版；`@page { margin: 15mm; }`。
5. **`course-detail.spec.ts`**：
   - 資料載入後顯示 `.print-btn`；載入中、找不到課程時不顯示。
   - 按下按鈕會呼叫 `window.print`（用 `spyOn(window, 'print')`）。
   - 資料載入後，列印頁尾顯示「資料日期：」加上 `yyyy/MM/dd HH:mm` 格式的時間（eng review D1）。
   - 白名單鎖定：`dd.customer` 的 `data-field` 集合剛好等於 `['title','officialTitle','partner','hour','listPrice','material','objective','target','prerequisites','outline','towardCertOrExam','otherInfo']`（eng review D3）。
   - 列印抬頭：顯示課程名稱；`officialTitle` 為 null 時不顯示官方課程名稱那一行。
   - 空值欄位有 `empty` class。

## 4. 客戶版欄位

| 顯示 | 隱藏 | 待業務確認 |
|---|---|---|
| 課程名稱、官方課程名稱、原廠（純文字）、時數、定價、教材、課程目標、適合對象、先備條件、課程大綱、對應認證／考試、其他資訊 | 主代碼、科目代碼、友善網址、顯示順序、課程群組、上架狀態、上架日期、下架日期、允許重聽、備註、關聯資料 | 簡介代碼、點數、QR Code（內容是前台公開網址，對客戶可能有用）；「定價」是不是實際報給客戶的價格 |

第一版「待業務確認」的欄位都不印（白名單不含它們），確認後在該欄位的 `dd` 加上 `customer` class 即可。

## 5. 驗證

- `npm test -- --watch=false --browsers=ChromeHeadless` 全部通過。
- `npm run build` 通過。
- 手動：用 Chrome 開一門大綱很長的課程 →「列印／存成 PDF」→ 預覽中沒有側邊選單、頂端列、按鈕、內部欄位；頁尾有資料日期；長大綱可以正常跨頁。

## 6. 成功條件（來自決策備忘錄）

- 2026-12-24 前交給 1 位具名業務試用。
- 2027-01-15 檢查：這位業務是否替真實客戶產生了至少 3 份 PDF，或對照他之前寄出的 3 份舊檔，是否有不一致的地方。兩者都沒有，就不再擴充。
## Review record

## Eng review（/plan-eng-review，2026-12-17）

審查目標：本檔案 `plan/course-detail-pdf/plan.md`（Scope gate 選 B）。

### Scope Challenge

- 現有可用：`course-detail` 已經顯示所有欄位，每次開頁都從 API 讀取；Angular 內建的 `DatePipe` 可以格式化日期；專案目前沒有任何 `@media print`。
- 複雜度：要改 5 個檔案 [estimated: plan §3]，新增 0 個類別或服務，低於門檻（8 個檔案／2 個類別），所以略過 B。
- 搜尋：沒有新的架構模式；Aside 未安裝。Search unavailable — proceeding with in-distribution knowledge only.
- TODOS.md：專案沒有這個檔案。
- 版面風險已查證：`app.scss` 的 `.layout` 是 `display:flex; min-height:100vh`，`.content` 只有 padding，沒有 `overflow` 或固定高度，列印時不會被截成一頁。

REALITY: premise-table pass 計畫 §2 的 6 項現況都對照過原始碼 src/CMS.NG/src/app/features/courses/course-detail/course-detail.ts:17-50 src/CMS.NG/src/app/app.html:7-106 src/CMS.NG/src/app/app.scss:132-183 src/CMS.NG/src/styles.scss:14-17 src/CMS.NG/src/app/app.config.ts:16，unverified=0
REALITY: already-done pass origin/develop 自 2026-12-16 起沒有列印相關的 commit，最新為 2945e74
REALITY: surface-check pass src/CMS.NG/package.json:7 build、src/CMS.NG/package.json:9 test 都存在；CLAUDE.md 的 npm test 參數相符
REALITY: binding-decisions pass gstack-decision-search 沒有紀錄；計畫遵守已核准的備忘錄 docs/memos/course-detail-pdf.md:1
REALITY: numbers pass 「5 個檔案」[estimated] 來自 plan/course-detail-pdf/plan.md:27；日期 2026-12-24、2027-01-15 來自備忘錄
REALITY: deferred-asks pass 沒有連結的 issue；不在範圍的項目見 plan/course-detail-pdf/plan.md:14
REALITY: pr-count pass 沒有 .gstack/ship-policy.json，預設 1 個 PR，基準 2945e74

### Scope Challenge findings

1. [CRITICAL] (confidence: 8/10) plan/course-detail-pdf/plan.md §3 步驟 1 — 「按下按鈕時設成當下時間，再呼叫 window.print()」。src/app/app.config.ts:16 `provideZoneChangeDetection({ eventCoalescing: true })`：畫面要等事件處理完才更新，但 window.print() 在事件處理當中就會擷取畫面，所以頁尾日期會是空白或上一次的值。
2. [INFORMATIONAL] (confidence: 7/10) plan §3 步驟 2 — 計畫要在每一組 `dt` 和 `dd` 上都加 `internal`／`empty` class，同一個判斷要寫兩次，兩邊容易對不上。另外 course-detail.scss 的 `dt:last-of-type` 規則讓「把 dt/dd 包進 div」這種改法會破壞現有的框線。

## Decision ledger

### R1: 資料日期的取得時機（finding 1）

| Choice | Current | A | B | C |
|---|---|---|---|---|
| R1 資料日期 | 按下按鈕時設定，然後立刻 print（pending） | 改成 `ngOnInit` 拿到資料時記錄 `loadedAt`，用 `DatePipe` 顯示；print() 只呼叫 window.print()；測試改成驗證頁尾日期 | 保留按下時間，在 print 前呼叫 `ChangeDetectorRef.detectChanges()`；測試驗證呼叫順序 | 不改 |
| R2 欄位隱藏標記 | 每組 dt/dd 各加 class（pending） | pending | pending | pending |

Question: D1 — 列印時「資料日期」會是空白
Project/branch/task: cms-1215 / worktree-feature-course-pdf / 課程明細列印計畫
ELI10: 計畫第 3 節步驟 1 寫的是：按下按鈕時，先把「資料日期」設成現在時間，接著馬上呼叫 window.print()。但 Angular 要等這個按鈕的程式跑完，才會把新的日期畫到畫面上（src/app/app.config.ts:16 用的是 provideZoneChangeDetection）。window.print() 會在那之前就把畫面拍下來，所以第一次列印的 PDF 頁尾沒有日期，第二次列印印出的卻是上一次按的時間。這正是我們最在意的「正確性」出錯。
Stakes: PDF 寄出去之後就收不回來，日期印錯會讓業務和客戶都誤判資料的新舊。
Recommendation: A，因為「資料從系統讀出來的時間」才是真正的資料日期，而且不必跟 Angular 的畫面更新時機搶時間。
Completeness: A=10/10, B=8/10, C=2/10
Pros / cons:
A) 改成載入時間（建議）
  ✅ 日期代表資料真正讀出的時間，語意最正確；程式更簡單
  ❌ 如果頁面開了很久才列印，印的是當初載入的時間（這是誠實的，但業務要知道重新整理才會更新）
B) 保留按下時間，強制先更新畫面
  ✅ 印出按下按鈕的時間
  ❌ 要多注入 ChangeDetectorRef 並呼叫 detectChanges()，比較容易被後人誤刪；而且按下時間不等於資料讀出的時間
C) 不改
  ❌ 第一次列印的頁尾會是空白
Net: A 改動最小，又最符合「正確性」這個目標。
Header: 資料日期
Options:
- A) 改成載入時間（建議） — 在 ngOnInit 拿到資料時記錄 loadedAt，頁尾用 DatePipe 印出「資料日期：yyyy/MM/dd HH:mm」，print() 只呼叫 window.print()。測試：載入後頁尾顯示日期；按下按鈕會呼叫 window.print。工作量：人工約 10 分鐘／CC 約 1 分鐘，風險低，維護簡單。
- B) 強制先更新畫面 — 保留按下按鈕的時間，在 window.print() 前呼叫 ChangeDetectorRef.detectChanges()。測試要驗證先更新畫面再列印。工作量：人工約 20 分鐘／CC 約 2 分鐘，風險低，但多一個容易被誤刪的步驟。
- C) 不改 — 照原計畫，第一次列印的頁尾日期會是空白。工作量 0，但會直接違反「正確性」目標。
State: approved
Actual answer: A) 改成載入時間（建議）（D1，2026-12-17）
Accepted scope: 在 ngOnInit 拿到資料時記錄 loadedAt，頁尾用 DatePipe 印出「資料日期：yyyy/MM/dd HH:mm」；print() 只呼叫 window.print()；測試驗證載入後頁尾顯示日期、按下按鈕會呼叫 window.print。

### R2: 欄位隱藏標記（finding 2）

| Choice | Current | A | B |
|---|---|---|---|
| R1 資料日期 | approved：載入時間 loadedAt（D1） | 同左 | 同左 |
| R2 欄位隱藏標記 | 每組 dt/dd 各加 internal／empty class（pending） | 只在 dd 加 internal／empty class；CSS 用 `dt:has(+ dd.internal)`、`dt:has(+ dd.empty)` 一起隱藏；測試照舊檢查 dd 的 class | dt 與 dd 都加 class；測試檢查 dd 的 class |

Question: D2 — 內部欄位與空白欄位的隱藏標記要怎麼加
Project/branch/task: cms-1215 / worktree-feature-course-pdf / 課程明細列印計畫
ELI10: 計畫第 3 節步驟 2 要在每個「要隱藏的欄位」的標題（dt）和內容（dd）上都加 class，大約 25 個欄位、每個寫兩次。同一個判斷寫兩次，之後有人只改一邊，就會變成「標題被藏起來、內容還在」這種奇怪的 PDF。比較簡單的做法是只在內容（dd）上加 class，再用 CSS 的 :has() 讓前面的標題一起隱藏。不採用「把 dt/dd 包進 div」，因為 course-detail.scss 裡的 dt:last-of-type 規則會讓每一列的框線都消失。
Stakes: 寫錯的話，客戶的 PDF 會出現沒有標題的內容，或內部欄位外流。
Recommendation: A，因為判斷只寫一次、不改 HTML 結構，現有測試和樣式都不受影響。
Completeness: A=9/10, B=8/10（兩者都完整涵蓋需求，差在做法）
Pros / cons:
A) 只標記 dd，用 :has() 隱藏標題（建議）
  ✅ 判斷只寫一次，不會兩邊對不上；HTML 結構不變
  ❌ 需要瀏覽器支援 :has()（Chrome／Edge 105 以上、Firefox 121 以上，業務用的瀏覽器都符合）
B) 照原計畫，dt 和 dd 都加 class
  ✅ 不依賴 :has()，任何瀏覽器都可以
  ❌ 同一個判斷寫兩次，約 50 處 class 綁定，容易漏改
Net: A 比較不容易出錯，代價只是瀏覽器版本需求，而這個需求已經滿足。
Header: 隱藏標記
Options:
- A) 只標記 dd（建議） — 只在 dd 加 internal／empty class，CSS 用 dt:has(+ dd.internal)、dt:has(+ dd.empty) 讓標題一起隱藏，HTML 結構不變。測試檢查 dd 的 class。工作量：人工約 15 分鐘／CC 約 1 分鐘，風險低，判斷只寫一次。
- B) dt 和 dd 都加 — 照原計畫，每組 dt 與 dd 都加相同的 class，約 50 處綁定。測試檢查 dd 的 class。工作量：人工約 25 分鐘／CC 約 2 分鐘，風險低，但之後容易兩邊對不上。
State: approved
Actual answer: A) 只標記 dd（建議）（D2，2026-12-17）
Accepted scope: 只在 dd 加 internal／empty class；CSS 用 dt:has(+ dd.internal)、dt:has(+ dd.empty) 讓標題一起隱藏；HTML 結構不變；測試檢查 dd 的 class。

### Eng review Section 1 — Architecture

- 沒有新增模組、服務或對外介面，所以略過 design-twice。
- 資料流：`CourseService.getById` → `course` signal → template；列印只是同一個 DOM 套上 `@media print`，沒有新的資料來源。
- 失敗情境：使用者直接按 Ctrl+P 而不是按按鈕，結果一樣，因為列印樣式只看媒體類型。資料還沒載入時按鈕不顯示；就算按 Ctrl+P，畫面上也只有「載入中…」。全域列印樣式會讓所有頁面列印時都隱藏側邊選單和頂端列，這對其他頁面也是改善，不是回歸。
- 紅旗 #8（Hand-synced list）／#2（Information leakage）：哪些欄位可以給客戶看，散落在 template 的大約 25 個 class 綁定裡，而且採用黑名單，新欄位預設會印出來。見 finding 3。

3. [INFORMATIONAL] (confidence: 7/10) plan §3 步驟 2／§4 — 「對客戶版要隱藏的欄位，只在 `dd` 加上 `class="internal"`」是黑名單：course-detail.html 之後新增的任何 `dd` 預設都會印在客戶 PDF 上；計畫 §3 步驟 5 的測試只抽查 `prodCourseId`、`publishStatus` 兩個欄位。

### R3: 客戶欄位用白名單還是黑名單（finding 3）

| Choice | Current | A | B |
|---|---|---|---|
| R1 資料日期 | approved：loadedAt（D1） | 同左 | 同左 |
| R2 標記位置 | approved：只標記 dd，用 :has() 隱藏 dt（D2） | 同左 | 同左 |
| R3 欄位清單 | 黑名單：13 個內部欄位標 internal（pending） | 白名單：plan §4 的 12 個客戶欄位在 dd 加 customer class；列印時隱藏 `dd:not(.customer)` 和它的 dt，沒有任何 customer 欄位的卡片整張隱藏（`.card:not(:has(dd.customer))`）；測試用一個清單比對「印出的 data-field 剛好是這 12 個」 | 黑名單照舊；測試抽查內部欄位 |

Question: D3 — 新增的欄位會不會預設就印給客戶
Project/branch/task: cms-1215 / worktree-feature-course-pdf / 課程明細列印計畫
ELI10: 現在的計畫是「黑名單」：把 13 個內部欄位標成 internal，其他全部印出來。問題是之後如果有人在課程明細頁加一個新的內部欄位（例如成本價），他只改了 HTML，沒想到列印，這個欄位就會直接出現在寄給客戶的 PDF 上。改成「白名單」就反過來：只有標成 customer 的 12 個欄位會印，其他一律不印，新欄位預設不會外流。
Stakes: PDF 寄出去就收不回來；內部資料（備註、成本之類）外流給客戶是無法撤回的傷害。
Recommendation: A，因為寄給客戶的東西應該「沒說可以就不印」，而且測試可以直接比對「印出的欄位剛好是這 12 個」。
Completeness: A=10/10, B=7/10
Pros / cons:
A) 改成白名單（建議）
  ✅ 新欄位預設不印，不會不小心外流；一個測試就能鎖住完整的客戶欄位清單
  ❌ 之後要讓某個欄位出現在 PDF，必須記得加 customer class（忘了只會少印，不會外流）
B) 維持黑名單
  ✅ 跟原計畫一樣
  ❌ 新增的內部欄位預設會印給客戶，而且測試只抽查幾個欄位，抓不到
Net: A 把出錯的方向從「外流」變成「少印」，後者可以事後補救。
Header: 欄位清單
Options:
- A) 改成白名單（建議） — 12 個客戶欄位的 dd 加 customer class，列印時其他 dd 和它的標題都隱藏，沒有客戶欄位的卡片整張隱藏。一個測試比對印出的欄位剛好是這 12 個。工作量：人工約 15 分鐘／CC 約 1 分鐘，風險低，新欄位預設不外流。
- B) 維持黑名單 — 13 個內部欄位的 dd 加 internal class，其他都印。測試抽查內部欄位。工作量：人工約 15 分鐘／CC 約 1 分鐘，但之後新增的欄位預設會印給客戶。
State: approved
Actual answer: A) 改成白名單（建議）（D3，2026-12-17）
Accepted scope: plan §4 的 12 個客戶欄位在 dd 加 customer class；列印時隱藏 dd:not(.customer) 和它的 dt，沒有客戶欄位的卡片整張隱藏；測試比對印出的 data-field 剛好是這 12 個。

### Eng review Section 2 — Code Quality

4. [INFORMATIONAL] (confidence: 8/10) plan §3 步驟 2 — 「在卡片前加一個只在列印時顯示的抬頭 `.print-only`：課程名稱（`h1`）＋官方課程名稱」。`officialTitle` 可以是 null（course-detail.spec.ts 的測試資料 `officialTitle: null`），抬頭會出現空白的一行。

沒有可以共用的程式碼：專案目前沒有任何列印相關的 helper，這是第一個使用案例，不需要抽出共用元件。錯誤處理：`notFound` 和 `loading` 時按鈕本來就不顯示，沒有新的錯誤路徑。

Dispositions: finding 4 accepted，屬於已核准行為「空值欄位不印」（plan §4、備忘錄 Wedge spec）的必要測試，已加進 §3 步驟 5，不另外發問。

### Eng review Section 3 — Tests

測試框架：Angular（Karma＋Jasmine），指令見 CLAUDE.md「Client tests」與 src/CMS.NG/package.json:9。

```
CODE PATHS                                              USER FLOWS
[+] course-detail.ts                                    [+] 業務列印課程
  ├── ngOnInit → getById                                  ├── [★★ PLANNED] 開明細 → 按鈕 → 列印對話框
  │   ├── next: course + loadedAt  [★★ PLANNED] 頁尾日期    ├── [GAP] 列印預覽版面（@media print 無法單元測試，
  │   └── error: notFound          [★★ TESTED] 既有測試    │         見 plan §5 手動驗證）
  ├── print() → window.print()     [★★ PLANNED] spy         └── [★★ PLANNED] Ctrl+P 與按鈕結果相同（同一份 CSS）
  └── template                                          [+] 狀態
      ├── .print-btn 顯示條件      [★★★ PLANNED] 已載入／載入中／找不到   ├── [★★ PLANNED] 載入中：無按鈕
      ├── dd.customer 白名單       [★★★ PLANNED] 集合完全相等             └── [★★ PLANNED] 找不到：無按鈕
      ├── dd.empty                 [★★ PLANNED]
      └── 抬頭 officialTitle null  [★★ PLANNED]

COVERAGE: 9/10 paths planned or tested  |  GAPS: 1（列印預覽，手動驗證）
QUALITY: ★★★:2 ★★:7  |  E2E: 0  |  EVAL: 0
Legend: ★★★ behavior + edge + error  |  ★★ happy path  |  ★ smoke check
```

- 回歸風險：既有畫面顯示不變；template 只新增 class 和兩個 `.print-only` 區塊，`.print-only` 在畫面上是 `display:none`。既有測試用 `[data-field]` 選取，不受影響。全域列印 CSS 只在 `@media print` 生效。
- 白名單測試 Value: protects=客戶 PDF 只印 12 個核准欄位; fails_when=新增或誤加 customer class、漏標客戶欄位; why_new=現有測試不涵蓋列印; seam=none; no_claim=CSS 是否真的隱藏（需手動預覽）
- 頁尾日期測試 Value: protects=資料日期在載入後就存在且格式正確; fails_when=改回按下時才設定或格式錯誤; why_new=新行為; seam=none; no_claim=瀏覽器實際列印擷取時機

Dispositions: GAP（列印預覽）accepted as 手動驗證，已在 plan §5，不另外發問；不引入 E2E 框架。

### Eng review Section 4 — Performance

No issues found：只有一次既有的 `getById` 請求，列印由瀏覽器處理，沒有迴圈、查詢或快取方面的變化。

### Outside Voice

Running the outside voice automatically (standard step). Disable: `gstack-config set codex_reviews disabled`.
CODEX_MODE: not_installed。Outside voice unavailable: Codex CLI 未安裝；原生替代需要 Bash 的 run_in_background 來做五分鐘計時，但這個環境沒有提供。Fix: `npm install -g @openai/codex` 並 `codex login`，或使用支援背景工作的 Claude Code。Continuing to planning decisions and Approval readiness. (OUTSIDE_VOICE_UNAVAILABLE)

### TODOS.md

沒有新的 TODO：延後的項目（後端 PDF、Logo、批次匯出、待確認欄位、2027-01-15 檢查）都已記在已核准的備忘錄 docs/memos/course-detail-pdf.md，專案也沒有 TODOS.md。

Approval readiness: PASS — R1（D1 答 A）、R2（D2 答 A）、R3（D3 答 A）；finding 4 依 plan §4 已核准的「空值欄位不印」；列印預覽手動驗證依 plan §5。

### NOT in scope
- 後端產生 PDF：備忘錄已決定先驗證需求。
- 公司 Logo／信紙版型、批次匯出、印出常見問題與相關連結、匯出紀錄：備忘錄 Wedge spec 列為之後再說。
- 列印預覽的自動化 E2E：專案沒有 E2E 框架，為一個 CSS 版面引入不划算，改用手動驗證。

### What already exists
- `course-detail` 頁面與 `CourseService.getById`：直接沿用，不重寫。
- Angular `DatePipe`：格式化資料日期，不自己寫格式化。
- 瀏覽器內建列印與另存 PDF：取代 PDF 套件。

### Diagram
```
開啟 /courses/:id ──> getById ──> course + loadedAt ──> 畫面（按鈕出現）
                                        │
         按下「列印／存成 PDF」或 Ctrl+P ─┘──> window.print()
                                                   │
                       @media print：隱藏選單／頂端列／按鈕／非 customer 欄位／空值
                                                   │
                                   抬頭（課程名稱）＋12 個客戶欄位＋資料日期 ──> 另存 PDF
```

### Failure modes
| 路徑 | 實際可能的失敗 | 測試／處理 | 使用者會看到嗎 |
|---|---|---|---|
| 白名單標記 | 新增欄位誤標 customer | 白名單集合測試 | 測試失敗，不會上線 |
| 列印 CSS | 之後改 scss 讓內部欄位又出現 | 手動預覽（plan §5） | 會在 PDF 上看到，靠交付前手動檢查 |
| 資料日期 | 頁面開很久才列印 | 日期誠實顯示載入時間 | 看得到日期，可重新整理 |

Critical gaps: 0（洩漏路徑的源頭「哪些欄位標 customer」有單元測試鎖住）。

### Worktree parallelization strategy
Sequential implementation, no parallelization opportunity.

## Implementation Tasks
Synthesized from this review's findings. Each task derives from a specific
finding above. Run with Claude Code or Codex; checkbox as you ship.

- [x] **T1 (P1, human: ~20min / CC: ~2min)** — course-detail — 記錄載入時間並新增 print()
  - Surfaced by: Scope Challenge — finding 1（D1）
  - Files: src/CMS.NG/src/app/features/courses/course-detail/course-detail.ts
  - Verify: npm test -- --watch=false --browsers=ChromeHeadless
- [x] **T2 (P1, human: ~40min / CC: ~3min)** — course-detail — 按鈕、列印抬頭與頁尾、customer 白名單與 empty 標記
  - Surfaced by: Section 1 finding 3（D3）、Scope Challenge finding 2（D2）、Section 2 finding 4
  - Files: src/CMS.NG/src/app/features/courses/course-detail/course-detail.html
  - Verify: npm test -- --watch=false --browsers=ChromeHeadless
- [x] **T3 (P1, human: ~40min / CC: ~3min)** — styles — 元件與全域 @media print 規則
  - Surfaced by: Scope Challenge finding 2（D2）、Section 1 finding 3（D3）
  - Files: src/CMS.NG/src/app/features/courses/course-detail/course-detail.scss, src/CMS.NG/src/styles.scss
  - Verify: Chrome 列印預覽（plan §5 手動步驟）
- [x] **T4 (P1, human: ~1h / CC: ~3min)** — tests — 按鈕顯示、print 呼叫、頁尾日期、白名單集合、empty、抬頭 null
  - Surfaced by: Section 3 Tests
  - Files: src/CMS.NG/src/app/features/courses/course-detail/course-detail.spec.ts
  - Verify: npm test -- --watch=false --browsers=ChromeHeadless；npm run build

Effort assumption: features ~30x、tests ~50x (human ÷ CC).

### Unresolved decisions
None.

### Completion summary
- Step 0: Scope Challenge — scope accepted as-is
- Reality rows: 7/7 applicable rows emitted, 0 unverified premises
- Architecture Review: 1 issues found
- Code Quality Review: 1 issues found
- Test Review: diagram produced, 1 gaps identified
- Performance Review: 0 issues found
- NOT in scope: written
- What already exists: written
- TODOS.md updates: 0 items proposed to user
- Failure modes: 0 critical gaps flagged
- Unresolved decisions: 0 in this review
- Outside voice: codex, unavailable (not installed; no background-task support for native fallback)
- Parallelization: 1 lanes, 0 parallel / 1 sequential
- Lake Score: 2/3

### Suppressed findings
None.

## GSTACK REVIEW REPORT

| Review | Trigger | Why | Runs | Status | Findings |
|--------|---------|-----|------|--------|----------|
| CEO Review | `/plan-ceo-review` | Scope & strategy | 0 | — | — |
| Outside Review | codex via `/plan-eng-review` | Independent 2nd opinion | 1 | unavailable | — |
| Eng Review | `/plan-eng-review` | Architecture & tests (required) | 1 | ISSUES OPEN | 3 issues, 0 critical gaps |
| Design Review | `/plan-design-review` | UI/UX gaps | 0 | — | — |
| DX Review | `/plan-devex-review` | Developer experience gaps | 0 | — | — |

- **OUTSIDE COVERAGE:** codex, plan-review (eng), unavailable — Codex CLI 未安裝，且原生替代需要背景工作，此環境不支援；沒有外部意見。
- **VERDICT:** 沒有任何審查是 CLEAR；3 個問題都已決定處理方式並寫進計畫，實作後即可解決 — eng review required

NO UNRESOLVED DECISIONS
