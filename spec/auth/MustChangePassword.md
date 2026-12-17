https://github.com/ymchen830/cms-1215/issues/15

## Problem Statement

使用者帳號建立時，或被 Admin 用「重設為預設密碼」重設後，密碼都是系統預設密碼（SysConfig `appConfig.defaultPassword`）。所有這類帳號共用同一組密碼，知道預設密碼的人就能登入任何還沒改密碼的帳號。目前系統完全不強制使用者更改，用預設密碼登入後就能使用所有功能與 API。

## Solution

使用者用系統預設密碼登入時，**不會被登入**，也不會拿到 access token。登入頁會直接切換到第二步「首次登入請變更密碼」，使用者設定符合密碼規則、且不同於預設密碼的新密碼後，系統才完成登入並帶他到原本要去的頁面。改密碼之前，使用者無法使用應用程式的其他任何部分，也呼叫不到任何受保護的 API（因為沒有 token）。

適用對象：
- 以預設密碼建立（種子資料或 Admin 新增）、還沒改過密碼的使用者。
- 被 Admin 以既有的「重設為預設密碼」動作重設的使用者。

## User Stories

1. 身為以預設密碼建立的使用者，我希望第一次登入時被要求設定新密碼，這樣我的帳號就不會停留在大家都知道的密碼上。
2. 身為剛被 Admin 重設密碼的使用者，我希望下次登入時被要求設定新密碼，這樣重設後的帳號不會一直用預設密碼。
3. 身為用預設密碼登入的使用者，我希望變更密碼的畫面就出現在登入頁上，不用跳到其他頁面。
4. 身為用預設密碼登入的使用者，我希望不必再輸入一次目前密碼，因為我剛剛才輸入過。
5. 身為用預設密碼登入的使用者，我希望看到清楚的說明「您目前使用的是系統預設密碼，請先設定新密碼才能繼續使用系統。」，這樣我知道為什麼還沒進入系統。
6. 身為使用者，我希望新密碼欄位顯示跟個人資料頁一樣的密碼規則提示（至少 8 碼、四類字元至少三類），這樣我一次就能設定出合格的密碼。
7. 身為使用者，我希望新密碼不符合規則時，在送出前就看到錯誤提示。
8. 身為使用者，我希望「新密碼」與「確認新密碼」不一致時看到錯誤提示。
9. 身為使用者，我希望把新密碼設成預設密碼時看到「新密碼不可與預設密碼相同」，這樣我無法用同一組密碼繞過這個機制。
10. 身為使用者，我希望按下「變更密碼並登入」成功後直接進入系統，不必再登入一次。
11. 身為使用者，我希望變更成功後被帶到我原本要去的頁面（returnUrl），沒有的話就到首頁。
12. 身為使用者，我希望能按「返回登入」回到帳號密碼畫面（密碼會被清空），例如我想改用別的帳號登入。
13. 身為使用者，我希望變更密碼請求失敗時（例如帳號在這期間被停用），在登入頁看到錯誤訊息，而不是被莫名其妙導走。
14. 身為使用者，我希望無法連線到伺服器時看到「無法連線到伺服器」。
15. 身為已經改過密碼的使用者，我希望登入流程完全跟以前一樣，不會多出任何步驟。
16. 身為帳號已停用或密碼錯誤的使用者，我希望看到跟以前一樣的「帳號或密碼錯誤」，系統不會透露我的帳號是否還在用預設密碼。
17. 身為 Admin，我希望知道被我重設密碼的使用者一定得先改密碼，才能使用系統（在下次登入時生效）。
18. 身為 Admin，我希望稽核紀錄顯示是使用者本人改了密碼，而不是 "system"。
19. 身為系統管理者，我希望不知道預設密碼的人不能透過新的變更密碼端點更改任何帳號的密碼。
20. 身為系統管理者，我希望已經改過密碼的帳號，不能透過這個匿名端點再改密碼（一般改密碼仍走個人資料頁）。
21. 身為系統管理者，我希望 API 回應中絕不出現密碼雜湊。
22. 身為 API 使用者（例如透過 Swagger），我希望用預設密碼登入時拿不到 token，所以無法呼叫任何受保護的 API。

## Implementation Decisions

### 判斷「必須變更密碼」
- 登入時，帳號、IsActive、密碼的檢查全部通過後，如果使用者儲存的 PasswordHash **等於目前預設密碼的 SHA-256 雜湊**（由既有的 DefaultPasswordProvider 取得），就視為必須變更密碼。
- **不**新增資料表欄位，也**不**使用 PasswordUpdatedTime 判斷：「重設為預設密碼」會把 PasswordUpdatedTime 設為當下時間，所以它不能代表「仍是預設密碼」。
- 預設密碼設定缺漏或無效（DefaultPasswordConfigurationException）時，比照既有行為回 500。

### 登入 API 回應（POST /api/auth/login）
- LoginResponse 新增布林欄位 `mustChangePassword`。
- 一般登入：`mustChangePassword: false`，其他欄位與 token 不變。
- 仍在用預設密碼：200 `{ userId, userName, mustChangePassword: true }`，**不含 accessToken**（空值或省略），不簽發任何 token。
- 失敗情況維持單一的 401 `{ message: "Invalid credentials." }`。

### 新匿名端點（POST /api/auth/change-default-password）
- `[AllowAnonymous]`。Request：`{ userId, currentPassword, newPassword, confirmNewPassword }`（明文，透過 HTTPS 傳送，由 API 雜湊）。
- 依序檢查：
  1. 與登入相同的檢查（UserId 完全相符、IsActive、currentPassword 雜湊相符），**並且**目前的 PasswordHash 必須等於預設密碼雜湊。任何一項不符 → **401** `{ message: "Invalid credentials." }`（與登入相同，不透露是哪一項）。
  2. newPassword 符合既有 PasswordPolicy，否則 → 400 `{ code: "passwordComplexity", message }`。
  3. newPassword 不可等於預設密碼，否則 → 400 `{ code: "sameAsDefaultPassword", message: "新密碼不可與預設密碼相同 (...)" }`。
  4. newPassword 與 confirmNewPassword 相同，否則 → 400 `{ code: "passwordMismatch", message }`。
- 成功：儲存 SHA-256(newPassword)，PasswordUpdatedTime = 現在時間，然後回 200 加上完整的 LoginResponse（含 accessToken，`mustChangePassword: false`），使用者直接完成登入。
- 錯誤回應的格式 `{ code, message }` 沿用既有 change-password 端點。
- 既有需登入的 change-password 端點不變。

### 稽核紀錄
- 匿名請求沒有 JWT，RowAuditWriter 會記成 "system"。因此 auth repository 更新密碼的方法要能接收**明確的操作者名稱**（傳給 row audit writer），新端點傳入使用者自己的 UserName。沒有指定操作者時，行為與現在相同（從 JWT 取得）。

### 前端
- 登入頁變成兩步驟的元件：第 1 步帳號密碼（既有）；第 2 步「首次登入請變更密碼」。
- 第 2 步只在記憶體中保留 userId 與剛輸入的密碼，不寫進 URL 或 storage。表單只有「新密碼」「確認新密碼」，沿用既有的 password policy validators 與規則提示。
- AuthService：登入收到 `mustChangePassword: true` 時**不**儲存 session；新增一個呼叫新端點的方法，成功時跟一般登入一樣把 profile 寫入 sessionStorage。
- auth interceptor 對新端點的處理跟登入 URL 一樣：不附加 Bearer token，401 不清除 session、不導向登入頁；錯誤交給登入頁處理。
- 錯誤顯示：401 →「帳號或密碼錯誤」並回到第 1 步；400 → 顯示 API 回傳的 message；status 0 →「無法連線到伺服器」；其他 →「變更密碼失敗，請稍後再試」。

### Localization（UI 文字）
| 位置 | 文字 |
|---|---|
| 第 2 步標題 | 首次登入請變更密碼 |
| 說明 | 您目前使用的是系統預設密碼，請先設定新密碼才能繼續使用系統。 |
| 欄位 | 新密碼／確認新密碼 |
| 主按鈕 | 變更密碼並登入 |
| 次按鈕 | 返回登入 |
| 錯誤（等於預設密碼） | 新密碼不可與預設密碼相同 |

## Testing Decisions

- 好的測試只驗證外部行為（HTTP 回應、畫面、送出的請求、儲存的狀態），不驗證實作細節。
- **後端：一個測試切入點**。透過 CmsApiFactory（fake repositories）打 HTTP endpoint，跟既有 AuthEndpointTests、ChangePasswordEndpointTests 的寫法相同。涵蓋：
  - 登入：預設密碼 → 200、`mustChangePassword: true`、沒有 token；一般密碼 → 有 token 且 `mustChangePassword: false`；錯誤密碼或停用帳號 → 401 不變；回應不含 passwordHash。
  - 新端點：成功 → 200 含可用的 token、雜湊已更新、PasswordUpdatedTime 已設定、稽核紀錄的操作者是該使用者；拿回的 token 可以呼叫受保護的 API。
  - 新端點 401：錯誤的目前密碼、未知帳號、停用帳號、UserId 大小寫不符、目前密碼已經不是預設密碼。以上都不會改變任何資料。
  - 新端點 400：複雜度不足、等於預設密碼、確認不一致，都帶正確的 `code`，也都不改變資料。
  - 改完之後，用新密碼登入 → `mustChangePassword: false`。
  - 依需要調整 fake auth repository 以支援指定操作者名稱。
- **前端：以 Login 元件 spec 為主**（HttpTestingController），涵蓋：切換到第 2 步、validators、送出的請求內容、成功後的 sessionStorage 與導向 returnUrl、401／400／0 的錯誤處理、「返回登入」。先例：既有的 login.spec.ts、profile.spec.ts。
- **另外補 auth interceptor spec**：新端點不帶 token；401 不清除 session、不導向登入頁。先例：既有的 auth.interceptor.spec.ts。
- 不另外為 AuthService 內部或 controller 私有邏輯寫測試，它們已透過上述切入點間接涵蓋。

## Out of Scope

- **已登入的 session**：Admin 重設密碼時已經登入的使用者，在 JWT（24 小時）到期前不受影響。強制變更只在下次登入時生效；不新增每個請求都查資料庫的檢查。
- **變更預設密碼**：如果之後更改了 SysConfig 的 `appConfig.defaultPassword`，仍在用**舊**預設密碼的使用者不會被偵測到。
- Admin 使用者清單的「仍為預設密碼」標記。
- 新增資料表欄位（例如 MustChangePassword）或資料庫 migration。
- 個人資料頁的改動，以及既有需登入的 change-password 端點的行為改動。
- 新端點的速率限制（與登入端點相同，目前都沒有）。

## Further Notes

- 新端點等於另一個驗證帳密的入口，因此錯誤訊息與登入完全相同，避免透露帳號是否存在或是否仍是預設密碼。
- 「必須仍是預設密碼」這個條件讓新端點只能用在首次變更，不會變成一個不用登入就能隨時改密碼的後門。
- 本 issue 為 source of truth；repo 中的 spec 檔只是快照。
