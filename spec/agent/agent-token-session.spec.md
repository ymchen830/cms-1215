https://github.com/ymchen830/cms-1215/issues/7

## Problem Statement

團隊開發者每天都用 Claude Code 寫程式，但沒有人知道實際用了多少 token、花了多少錢。用量散落在每個人電腦上的 transcript 檔裡，管理員無法看出誰、在哪個專案、用哪個模型、哪一天用了多少，也就無法估算預算或找出異常用量。

## Solution

每當開發者電腦上的 Claude Code session 結束時，一支 `SessionEnd` hook 腳本會自動讀取這個 session 的 transcript（包含 subagent 的記錄），依「台北日期 × 模型」加總 token 數，送到 CMS API。

API 驗證報告後寫入資料庫。同一個 session 重送（例如 `/resume` 後再結束）會整筆覆蓋，不會重複計算。費用由伺服器依設定檔裡的模型價格計算。

管理員在後台「系統管理」選單下的「Agent Token 用量」頁面，可以看到「每人 × 日期 × 專案 × 模型」一筆的每日彙總，並依使用者、日期區間、專案、模型篩選，表格底部顯示合計。

## User Stories

### 開發者（回報端）

1. As a 開發者, I want session 結束時自動回報 token 用量, so that 我不用手動填寫任何東西。
2. As a 開發者, I want hook 只要設定一次就對所有專案生效, so that 不必在每個 repo 各設一次。
3. As a 開發者, I want 用環境變數設定 API 網址、API key 與我的 UserId, so that 機密資訊不必寫進任何 repo。
4. As a 開發者, I want 回報失敗時不阻擋、不干擾 Claude Code 結束, so that 網路或伺服器問題不會影響我工作。
5. As a 開發者, I want 回報失敗時在本機留下 log, so that 我能自行查出原因。
6. As a 開發者, I want `/resume` 後再結束的 session 不會被重複計算, so that 我的用量數字是正確的。
7. As a 開發者, I want 跨過台北時間午夜的 session 被拆到兩天, so that 每日數字反映實際使用的日期。
8. As a 開發者, I want session 中途換模型時依模型分列, so that 不同價格的模型不會混在一起。
9. As a 開發者, I want subagent 的用量也算進同一個 session, so that 用量不會漏算。
10. As a 開發者, I want 專案名稱自動取自 git remote 的 repo 名稱（非 git 目錄則用資料夾名稱）, so that 同一個專案在不同電腦上路徑不同也能歸在一起。
11. As a 開發者, I want 沒有任何 token 用量的 session 不送出報告, so that 不產生無意義的資料。

### API（接收端）

12. As a 系統管理員, I want 回報 API 只接受帶正確 API key 的請求, so that 外人無法灌入假資料。
13. As a 系統管理員, I want 回報中的 UserId 必須是啟用中的 CMS 使用者, so that 每筆用量都能對應到真實的人。
14. As a 系統管理員, I want 格式不正確的報告整份被拒絕並回傳明確的錯誤訊息, so that 資料庫裡不會有半套資料。
15. As a 系統管理員, I want 日期晚於台北今天的報告被拒絕, so that 錯誤的系統時間不會污染資料。
16. As a 系統管理員, I want 同一份報告裡「日期＋模型」重複時被拒絕, so that 每個組合只有一個值。
17. As a 系統管理員, I want 某個 SessionId 已屬於另一位使用者時回報被拒絕（409）, so that 使用者無法覆蓋別人的資料。
18. As a 系統管理員, I want 同一個 SessionId 重送時，舊資料在同一個交易中被整批取代, so that 新舊兩次的日期或模型組合不同也不會殘留舊列。
19. As a 系統管理員, I want 費用由伺服器依設定檔的模型價格計算, so that 價格調整時不必更新每個人電腦上的腳本。
20. As a 系統管理員, I want 價格表沒有的模型照樣寫入、費用留空並記錄警告, so that token 數不會因為缺價格而遺失。

### 管理員（報表端）

21. As a 管理員, I want 在「系統管理」選單看到「Agent Token 用量」, so that 能找到報表。
22. As a 管理員, I want 看到「使用者 × 日期 × 專案 × 模型」一筆的每日彙總, so that 一眼看出用量分布。
23. As a 管理員, I want 依使用者、日期區間、專案、模型篩選, so that 能聚焦在想看的範圍。
24. As a 管理員, I want 表格底部顯示目前篩選結果的輸入 token、輸出 token 與費用合計, so that 不必自己加總。
25. As a 管理員, I want 預設依日期由新到舊排序，並能點欄位標題改變排序, so that 最近的用量最先看到。
26. As a 管理員, I want 費用未知的列明確顯示為未知而不是 0, so that 不會低估花費。
27. As a 管理員, I want 篩選、排序、分頁在離開頁面後回來時保留, so that 跟其他列表頁的操作習慣一致。
28. As a 非 Admin 使用者, I want 看不到這個選單項目、直接輸入網址也進不去, so that 用量資料只有管理員能看。

## Implementation Decisions

### 資料庫

- 新增一個 subsystem schema 腳本，包含資料表 **AgentTokenSession** 與 View **vw_AgentTokenDaily**。
- AgentTokenSession 每列代表「一個 session × 台北日期 × 專案 × 模型」：
  - `pkid` int IDENTITY
  - `SessionId` nvarchar(100)
  - `UserId` nvarchar(200)，FK → `AppUser.UserId`
  - `UsageDate` date（台北時間 UTC+8 的日期）
  - `Project` nvarchar(200)
  - `Model` nvarchar(100)（完整 model id，例如 `claude-opus-5-5`，原樣存放）
  - `TokensIn` bigint = 一般輸入 + cache write + cache read 三者總和
  - `TokensOut` bigint
  - `CacheWriteTokens` bigint、`CacheReadTokens` bigint（細項）
  - `Cost` decimal(18,6) NULL，單位 USD；NULL 表示價格未知
  - `ReportedTime` datetime，由伺服器寫入
  - 唯一鍵 `(SessionId, UsageDate, Project, Model)`
- vw_AgentTokenDaily 依 `UserId, UsageDate, Project, Model` 加總各 token 欄位與 Cost。只要有任一列 Cost 為 NULL，該組的 Cost 就是 NULL（不把未知當成 0）。這個 View 就是需求所說的「每人 × 日期 × 專案 × 模型一筆」。
- 在初始選單的「系統管理 Admin」群組加入「Agent Token 用量」項目（路由 `/agent-token-daily`），並提供對既有資料庫的 INSERT。

### 回報 API

- `POST /api/agent-token-sessions`：不使用 JWT，改用 `X-Api-Key` header。key 放在伺服器設定，所有開發者共用；缺少或錯誤時回 401。
- Request 內容：`sessionId`、`userId`、`project`、`items[]`；每個 item 是 `{ usageDate, model, inputTokens, outputTokens, cacheWriteTokens, cacheReadTokens }`。
- 驗證（任何一條失敗 → 400，整份不寫入）：
  - userId 存在於 AppUser 且 IsActive
  - sessionId、project、model 不可空白，長度不超過欄位上限
  - items 至少一筆，同一份報告內「usageDate＋model」不可重複
  - 所有 token 數 ≥ 0
  - usageDate 不可晚於台北時間的「今天」；不設下限（舊 session 可能在 `/resume` 後才結束）
- 四種 token 數都為 0 的 item 直接略過；略過後若沒有剩下任何 item，視為成功但不寫入。
- SessionId 已存在且屬於另一位 UserId → 409。
- 寫入：在同一個交易中，先刪除該 SessionId 的所有列，再插入這次的 items（取代語意，不是累加）。
- 費用：伺服器依設定檔中 `ModelPricing` 每個 model id（不分大小寫）的五種單價（USD / 百萬 token：Input、Output、CacheWrite5m、CacheWrite1h、CacheRead）計算：Cost = input × Input ＋ output × Output ＋ (CacheWriteTokens − CacheWrite1hTokens) × CacheWrite5m ＋ CacheWrite1hTokens × CacheWrite1h ＋ CacheReadTokens × CacheRead，四捨五入到小數 6 位。input 是純 input（不是 TokensIn）。Haiku 5.5 一律用 ≤ 100k 的價格。找不到模型（或五種單價不全）時 Cost 為 NULL 並記錄 warning log（含 model id）；費用超過 decimal(18,6) 能存的值時回 400。實作時依官方當下價格填入設定。

### 報表 API

- `POST /api/agent-token-daily/query`：限 Admin（`[Authorize(Roles = AuthRoles.Admin)]`）。查詢 vw_AgentTokenDaily，可選的篩選條件有 UserId、日期起訖、Project（關鍵字）、Model。
- 使用者篩選的下拉選單沿用既有的使用者 lookup。

### hook 腳本

- Node.js 腳本放在 repo 內，由開發者在**使用者層級**的 Claude Code 設定中掛在 `SessionEnd` hook，所以所有專案都會回報。安裝步驟寫在 docs。
- 從 stdin 讀取 hook 輸入（`session_id`、`transcript_path`、`cwd`）。從環境變數讀取 `CMS_API_URL`、`CMS_API_KEY`、`CMS_USER_ID`；缺少任何一個時寫 log 後結束。
- 讀取主 transcript 與該 session 的所有 subagent transcript，只取帶有 `usage` 的 assistant 訊息。同一則訊息在 transcript 中可能出現多行，依訊息 id 去重，只算一次。
- 把每則訊息的 UTC 時間轉成台北時間（固定 UTC+8）取日期，依「日期＋模型」加總四種 token。
- 專案名稱：`cwd` 所在 git repo 的 remote repo 名稱；不是 git repo 或沒有 remote 時，用 `cwd` 的資料夾名稱。
- 任何錯誤（解析失敗、網路錯誤、非 2xx 回應）都只寫本機 log，並以 exit code 0 結束，絕不干擾 Claude Code。

### 前端

- 只做唯讀的 list 頁（不做 detail／form 頁，刻意偏離一般 CRUD 慣例）。路由加上 `adminGuard`。
- 欄位：日期、使用者、專案、模型、輸入 token、輸出 token、費用（NULL 顯示「—」）。表格底部有合計列；任一列費用未知時，費用合計加註「部分未知」。
- 篩選放在 drawer，篩選、排序、分頁存在 session storage，與其他列表頁一致。

## Testing Decisions

- 好的測試只驗證外部行為（HTTP 輸入 → 狀態碼／回應／儲存結果；transcript 輸入 → 送出的報告），不驗證內部實作細節。
- **切點 A：HTTP endpoint**（主要切點）。用 `CmsApiFactory` 搭配新增的 `FakeAgentTokenSessionRepository`，涵蓋：
  - API key 缺少或錯誤 → 401
  - 每條驗證規則 → 400
  - 使用者不存在或已停用 → 400
  - 不同使用者的同一個 SessionId → 409
  - 重送時整筆取代（包括新舊 items 組合不同）
  - 全為 0 的 item 被略過
  - 費用計算正確；未知模型 → Cost 為 NULL
  - 報表查詢：未登入 401、非 Admin 403、各篩選條件
  - 既有範例：`MenuItemsEndpointTests`、`AppUsersEndpointTests`
- **切點 B：hook 腳本**（新切點）。給定 transcript fixture（含 subagent 記錄）→ 驗證產生的報告 JSON，涵蓋：
  - 跨台北午夜被拆成兩天
  - 多模型分列
  - 同一則訊息多行時去重
  - 合併 subagent 用量
  - 三種輸入 token 的加總
  - 專案名稱推導
  - 使用 Node 內建的 `node:test`。專案目前沒有類似測試。
- 不寫 repository 對真實資料庫的測試，SQL 以人工執行 schema 腳本驗證。前端唯讀列表頁不寫元件測試。

## Out of Scope

- 每位使用者各自一把 API key，以及發放 key 的管理功能（目前共用一把 key）
- 在後台維護模型價格（價格放在設定檔）
- 價格變動後重算歷史費用
- session 明細頁、圖表、匯出
- Claude Code 以外的 agent 工具
- 回報失敗後的重送佇列（失敗只寫 log）

## Further Notes

- 這是公開 repo：API key、連線字串與真實 UserId 不得出現在 issue、spec 或任何提交的檔案中。
- 共用 API key 只防外人，不防內部人員冒用他人 UserId。這是教學專案為了簡化而做的取捨。
- 「台北日期」一律以固定 UTC+8 計算（台灣沒有日光節約時間）。
