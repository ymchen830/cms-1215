https://github.com/ymchen830/cms-1215/issues/1

## Problem Statement

後台的側邊欄選單寫死在前端程式裡。想新增、改名、換圖示或調整順序，都要改程式並重新部署。

選單能依角色調整的也只有一處：「系統管理 Admin」群組只給 Admin 看，其他項目所有登入者都看得到。管理員無法自行決定哪個角色看得到哪些功能，使用者則會看到與自己工作無關的項目。

## Solution

把選單搬進資料庫，由管理員在後台自行維護：

1. **側邊欄**依登入者的角色，只顯示看得到的選單群組與項目。
2. **選單編輯 Menu Editor**（限 Admin）維護群組、項目、中英文標籤、頁面路由、圖示、排序與啟用狀態。
3. **選單授權 Menu Authorization**（限 Admin）設定每個角色看得到哪些項目。

上線時帶入現有選單與 `User` 角色的預設授權，使用者看到的選單與改版前相同，Admin 則多出上述兩個管理頁面。

**選單只決定「看不看得到」，不決定「能不能用」。** 頁面與 API 現有的權限檢查完全不變。

## User Stories

### 側邊欄

1. As a 登入者, I want 側邊欄只顯示我的角色看得到的項目, so that 我能專注在自己的工作。
2. As a 擁有多個角色的使用者, I want 看到各角色授權項目的聯集, so that 不會因為多一個角色反而少了功能入口。
3. As a 登入者, I want 沒有可見項目的群組不要出現, so that 不會點開空的群組。
4. As a 登入者, I want 選單標籤以「中文 English」並排顯示, so that 跟現在的使用習慣一致。
5. As a 登入者, I want 群組與項目依管理員設定的順序排列, so that 常用功能容易找到。
6. As a 登入者, I want 繼續能收合群組與整個側邊欄, so that 原有操作方式不變。
7. As a 登入者, I want 選單更新後保留群組的展開狀態, so that 不必重新收合。
8. As a 登入者, I want 選單載入失敗時看到「選單載入失敗」與「重試」按鈕, so that 我知道發生什麼事並能自行恢復。
9. As a 登入者, I want 選單載入失敗時頁面內容與登出功能照常可用, so that 工作不會中斷。
10. As a 登入者, I want 登入後固定進入「上稿作業」首頁, so that 不會因為授權改變而被導到無法使用的頁面。
11. As a 共用電腦的使用者, I want 登出後選單立即清空, so that 下一位登入者不會看到我的選單。
12. As a 使用者, I want 重新整理頁面後看到最新的選單授權, so that 不必重新登入。
13. As a 沒有任何角色的使用者, I want 仍能登入並使用頂端列, so that 我能查看個人資料或登出。
14. As a 登入者, I want 指向不存在頁面的項目不要出現, so that 不會點了卻被默默導回首頁。

### 選單編輯

15. As an Admin, I want 在同一頁看到整棵選單樹, so that 編排時能掌握整體。
16. As an Admin, I want 新增選單群組, so that 能依業務分類功能。
17. As an Admin, I want 在群組下新增選單項目, so that 新功能有入口。
18. As an Admin, I want 分別填寫中文與英文標籤, so that 兩種文字都能正確顯示。
19. As an Admin, I want 從現有頁面清單挑選路由, so that 不會打錯路徑。
20. As an Admin, I want 日後新增的功能頁自動出現在清單中, so that 不必另外維護。
21. As an Admin, I want 已在選單中的頁面不能重複加入, so that 授權設定不會混淆。
22. As an Admin, I want 用可搜尋且有預覽的下拉選單挑圖示, so that 不必記圖示名稱。
23. As an Admin, I want 用上移與下移按鈕調整順序, so that 能簡單地排列選單。
24. As an Admin, I want 把項目改到另一個群組, so that 能重新分類而不必刪除重建。
25. As an Admin, I want 停用項目而不刪除, so that 能暫時隱藏並保留授權設定。
26. As an Admin, I want 停用群組時底下項目一併隱藏, so that 不必逐一停用。
27. As an Admin, I want 刪除項目前先確認並得知授權會一併刪除, so that 不會誤刪。
28. As an Admin, I want 還有項目的群組不能刪除, so that 不會一次失去多個入口。
29. As an Admin, I want 「選單編輯」項目與其群組受到保護, so that 不會把自己鎖在外面。
30. As an Admin, I want 看到「已停用」「尚未授權」「頁面不存在」標示, so that 能發現需要處理的項目。
31. As an Admin, I want 儲存後自己的側邊欄立即更新, so that 能馬上確認結果。
32. As an Admin, I want 查看群組與項目的異動紀錄, so that 知道誰在何時改過。

### 選單授權

33. As an Admin, I want 選擇角色後勾選可見項目, so that 能設定該角色的選單。
34. As an Admin, I want 勾選群組等於全選底下項目, so that 設定更快。
35. As an Admin, I want 一次儲存所有勾選, so that 不會只套用一半。
36. As an Admin, I want 有未儲存的變更時切換角色會先提醒, so that 不會遺失設定。
37. As an Admin, I want Admin 角色顯示為全選且唯讀, so that 清楚知道它永遠看得到全部。
38. As an Admin, I want 看到哪些項目尚未授權給任何角色, so that 新增後不會忘記設定。
39. As an Admin, I want 把 Admin 專用頁面授權給其他角色時看到提示, so that 知道對方看得到但不能使用。
40. As an Admin, I want 停用中的項目仍可設定授權, so that 能在啟用前先準備好。
41. As an Admin, I want 在角色的異動紀錄看到授權曾被修改, so that 能追查是誰在何時改的。
42. As an Admin, I want 刪除角色時授權一併清除, so that 不會留下無用資料。

### 安全與上線

43. As a 非 Admin 使用者, I want 無法開啟或呼叫選單管理功能, so that 選單不會被任意修改。
44. As a 系統負責人, I want 選單授權不影響頁面與 API 的權限, so that 編輯選單不會意外開放功能。
45. As a 系統負責人, I want 上線時帶入現有選單與預設授權, so that 使用者不會察覺中斷。
46. As a 開發者, I want 專案文件說明新功能如何加入選單, so that 不會再去改已移除的寫死選單。

## Implementation Decisions

### 資料表

三張新表放在獨立的選單資料庫腳本，於建立 `AppRole` 的腳本之後執行。所有欄位皆為必填。

| 資料表 | 欄位 | 限制 |
|---|---|---|
| `MenuGroup`（選單群組） | `pkid` int 自動編號、`LabelEn` nvarchar(100)、`LabelZh` nvarchar(100)、`Icon` varchar(50)、`SortOrder` int、`IsActive` bit（預設 1） | 主鍵 `pkid` |
| `MenuItem`（選單項目） | 同上，再加 `MenuGroupPkid` int、`Route` varchar(200) | 主鍵 `pkid`；`Route` 不可重複；外鍵至 `MenuGroup` |
| `AppRoleMenuItem`（角色選單授權） | `RoleId` nvarchar(200)、`MenuItemPkid` int | 複合主鍵；兩個外鍵皆連帶刪除 |

- 選單固定兩層。授權只設在項目上，群組是否顯示由底下的可見項目決定。
- 刪除角色或項目時，由資料庫連帶清除授權。
- 中文標籤在初始資料中使用 Unicode 字串，腳本存成 UTF-8 with BOM。

### 初始資料

| 群組 | 項目 | 路由 | 授權給 `User` |
|---|---|---|---|
| 首頁 Home | 上稿作業 FeaturedPromoItem | `/featured-promo-items` | 是 |
| 系統管理 Admin | 角色 AppRole | `/app-roles` | 否 |
| 系統管理 Admin | 使用者 AppUser | `/app-users` | 否 |
| 系統管理 Admin | 發布狀態 PublishStatus | `/publish-statuses` | 否 |
| 系統管理 Admin | 選單編輯 Menu Editor | `/menu-editor` | 否 |
| 系統管理 Admin | 選單授權 Menu Authorization | `/menu-authorization` | 否 |
| 課程管理 Course | 合作廠商 Partner | `/partners` | 是 |
| 課程管理 Course | 課程群組 CourseGroup | `/course-groups` | 是 |
| 課程管理 Course | 課程 Course | `/courses` | 是 |

- 順序依上表，現有圖示沿用。`User` 角色不存在時，略過授權且不可出錯。
- `Admin` 不寫入授權資料。

### 顯示規則

項目須同時符合以下條件才會顯示：

1. 項目與所屬群組都已啟用。
2. 使用者有 `Admin` 角色，或至少一個角色獲得授權。
3. 路由對應到前端現有的頁面。

- 前兩項由 API 的 C# 程式判斷，**不寫在 SQL 裡**，repository 只負責讀取資料，讓 HTTP 端點測試能驗證真正的規則。第三項由前端判斷。
- 角色取自 JWT，與現有頁面及 API 權限一致。變更使用者的角色後須重新登入才生效；變更角色的選單授權，重新整理頁面即生效。
- 依 `SortOrder`、`pkid` 排序。

### API

| Method | 路徑 | 權限 | 行為 |
|---|---|---|---|
| GET | `/api/menus/mine` | 所有登入者 | 自己的選單，群組內含項目 |
| GET | `/api/menuGroups`、`/api/menuGroups/{id}` | Admin | 讀取群組，含停用 |
| POST、PUT | `/api/menuGroups` | Admin | 新增、修改 |
| PUT | `/api/menuGroups/order` | Admin | 儲存群組順序 |
| DELETE | `/api/menuGroups/{id}` | Admin | 底下還有項目時回 409 |
| GET | `/api/menuItems`、`/api/menuItems/{id}` | Admin | 讀取項目，含停用 |
| POST、PUT | `/api/menuItems` | Admin | 路由重複回 409；群組不存在回 400 |
| PUT | `/api/menuItems/order` | Admin | 儲存單一群組內的項目順序 |
| DELETE | `/api/menuItems/{id}` | Admin | 連同授權一併刪除 |
| GET | `/api/menuAuthorizations/{roleId}` | Admin | 讀取角色授權 |
| PUT | `/api/menuAuthorizations` | Admin | 整批取代角色授權；Admin 角色回 409；項目不存在回 400 |

- 依專案慣例，PUT 的識別值放在 body；找不到資料回 404，驗證失敗回 400。
- 選單資料量小且需整棵載入，因此不提供慣例中的查詢端點。角色清單沿用現有的角色 lookup。
- 標籤、圖示與路由由 API 驗證必填、長度與格式。路由只接受站內路徑；API 不判斷頁面是否存在。
- 新項目與移到其他群組的項目，排在該群組最後；新群組排在所有群組最後。
- 排序請求須剛好包含該範圍內的全部 `pkid`，缺少、重複或多出都回 400，前端提示重新整理。
- 路由重複除事先檢查外，也要處理資料庫唯一限制的錯誤，避免同時新增時回 500。
- 項目回應包含「Admin 以外的授權角色數」與「是否受保護」；群組回應包含項目數與「是否受保護」。
- 角色授權回應包含角色的 `pkid`，供異動紀錄使用，並標明該角色是否看得到全部。

### 受保護項目

路由為 `/menu-editor` 的項目是 Admin 管理選單的入口。以下操作一律回 409：

- 停用、刪除該項目，或變更其路由。
- 把它移到已停用的群組。
- 停用它所屬的群組。

標籤、圖示與順序可以修改，也可以移到其他啟用中的群組。前端同步停用相關控制項並說明原因。

### 可選頁面清單

由前端的路由設定自動產生，只包含功能入口頁，排除登入、個人資料、新增頁、帶參數的頁面與萬用路由。清單同時標明頁面是否僅限 Admin，用於路由下拉選單、側邊欄過濾與提示標示。

### 側邊欄

- 移除寫死的選單，改由共用的選單服務提供資料及載入狀態。
- 登入後與重新整理時載入；登出時清空並取消未完成的請求；選單或授權儲存成功後重新載入。
- 載入失敗時不退回寫死的選單。
- 首頁固定為「上稿作業」。若改為第一個可見項目，遇到 Admin 專用頁時，非 Admin 會在頁面守衛與首頁之間無限循環。

### 管理畫面

- **選單編輯**：單一頁面顯示整棵樹，以對話框新增與編輯，以按鈕排序並立即儲存。這是對 list / detail / form 三頁慣例的刻意例外。
- **選單授權**：先選角色，再於核取方塊樹勾選，按「儲存」整批更新；只送出項目，不送出群組。選 Admin 時唯讀。
- 兩頁皆使用現有的 Admin 頁面守衛，介面文字為繁體中文。

| 情況 | 文字 |
|---|---|
| 群組底下還有項目 | 此群組底下還有項目，請先移走或刪除 |
| 路由重複 | 此頁面已在選單中 |
| 受保護項目 | 「選單編輯」是管理選單的唯一入口，不能停用或刪除 |
| 授權 Admin 專用頁 | 此頁僅限 Admin 使用 |
| 選擇 Admin 角色 | 系統管理員可看到所有啟用的選單 |
| 未儲存就切換角色 | 尚未儲存的變更將會遺失，確定要切換角色？ |

### 異動紀錄

- 沿用現有 `RowAudit` 機制，與資料異動在同一個交易中寫入。
- 群組與項目的新增、修改、刪除及順序變動皆記錄；唯讀的計算欄位不可產生紀錄。
- 授權變更記在該角色（`AppRole`）的歷史，只顯示誰在何時改過，不顯示增減了哪些項目。內容沒變就不記錄。
- 選單相關的歷史僅限 Admin 查看。

### 專案文件

更新專案說明、程式產生慣例、CRUD 技能與環境設定文件：新功能改為在選單資料庫腳本加入項目或使用選單編輯新增，不再修改前端的寫死選單。

## Testing Decisions

好的測試只驗證外部行為：送出請求後得到什麼回應，或操作畫面後看到什麼。不檢查私有方法或內部狀態。全部沿用現有的測試切入點，不新增測試層。

### 1. API 的 HTTP 端點（主要）

以現有的 API 測試主機送出真正的 HTTP 請求，repository 換成記憶體內的假資料。參考現有的角色端點測試與 Admin 授權測試。

- 自己的選單：角色聯集、Admin 看到全部啟用項目、無角色時為空、停用項目與群組、排序、未登入 401。
- 群組與項目：增刪改查、驗證、路由重複、刪除限制、排序清單不完整、更換群組後的順序。
- 受保護項目：每一種禁止操作，以及允許的標籤修改。
- 授權：讀取、整批取代、重複或不存在的項目、不存在的角色、Admin 角色。
- 所有管理端點對非 Admin 回 403；`/api/menus/mine` 對所有登入者開放。

### 2. 前端畫面

畫出真正的元件，以模擬的 HTTP 回應取代 API。參考現有的應用程式外殼測試與角色表單測試。

- 側邊欄：顯示、收合、空選單、隱藏不存在的頁面、失敗與重試、登出清空。
- 選單編輯：新增、編輯、刪除、排序、狀態標示、受保護控制項、錯誤訊息。
- 選單授權：勾選、群組全選、儲存內容、Admin 唯讀、未儲存提醒、Admin 專用頁提示。
- 可選頁面清單以真正的路由設定驗證；Admin 頁面守衛的既有測試納入兩個新頁面。
- 外殼的既有測試須提供模擬選單與測試路由。

### 3. 異動紀錄

以現有的模擬資料庫連線驗證授權變更記在該角色、與異動同一交易，且內容沒變時不記錄。參考現有的合作廠商稽核測試。

### 手動驗證（需要 SQL Server）

自動測試不會執行真正的資料庫，以下須手動確認：

- 選單腳本可成功執行，中文沒有亂碼。
- 以 `User` 登入，選單與改版前相同；以 `Admin` 登入，多出兩個管理頁面。
- 刪除角色與項目後，授權資料一併清除。
- 重複的路由被資料庫限制擋下，且 API 回 409。

## Out of Scope

- 用選單授權控制頁面或 API 的存取權。
- 介面語言切換。
- 三層以上的選單、外部網址、拖曳排序。
- 針對個別使用者（而非角色）設定選單。
- 同時編輯的衝突偵測；後儲存者覆蓋先儲存者。
- 授權異動紀錄列出增減的項目。
- 即時推送選單變更給其他已登入的使用者。
- 依授權調整首頁。

## Further Notes

- 上線順序：先執行選單資料庫腳本，再部署 API 與前端。
- 若選單資料被清空，Admin 仍可直接輸入 `/menu-editor` 重建選單，因為頁面權限不依賴選單資料。
- 此 issue 為規格的唯一依據；專案內的副本是發布當下的快照。
