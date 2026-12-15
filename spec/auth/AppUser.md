# Build Spec for AppUser
- database schema: `.\database\auth.sql`

> **注意：AppUser 的 CRUD 已存在於 repo（Initial commit）。** 本規格描述依新的 PasswordHash 規則「重建」後的目標狀態；與現況的差異見最後一節「與現有實作的差異」。

## Summary

`AppUser` 是後台使用者帳號表。主鍵為字串 `UserId`（nvarchar(200)，非 IDENTITY；`pkid` 為 IDENTITY 但不是 PK 約束）。透過 `AppUserRole` 與 `AppRole` 為 N-N。`PasswordHash` 僅限後端處理，前端與 API 皆不接收／回傳。

| Item | Detail |
|------|--------|
| Primary Key | `UserId` nvarchar(200)（使用者輸入，編輯時唯讀）；`pkid` int IDENTITY 為唯讀代碼 |
| Foreign Keys | N/A（FK 在 AppUserRole） |
| Required Fields | `UserId`, `UserName`, `IsActive` |
| N-N Relationships | `AppUserRole` — AppUser ↔ AppRole |
| Primary-Foreign Links | N/A（以 N-N 呈現） |
| Query Filters | keyword (UserId, UserName), IsActive (tri-state), RoleId |
| Default Sort | `UserId ASC` |

---

## Localization

### Chinese Table Name

- AppUser: 使用者
- Description: 後台系統使用者帳號

### Chinese Column Names

- pkid: 主代碼
- UserId: 使用者帳號
- UserName: 使用者名稱
- IsActive: 啟用
- PasswordHash: （不顯示）
- PasswordUpdatedTime: 密碼更新時間（NULL 時顯示「尚未變更過密碼」）
- Roles (N-N): 角色
- RoleCount (computed): 角色數

---

## Required Fields

Required (NOT NULL): `UserId`, `UserName`, `IsActive`（預設 true）、`PasswordHash`（由後端產生，非使用者輸入）

Optional (nullable): `PasswordUpdatedTime`（唯讀，由後端設定）

---

## Foreign Keys

**N/A**

## Foreign-Primary Links

**N/A**

## Primary-Foreign Links

**N/A**（`AppUserRole` 以 N-N 區塊管理）

---

## N-N Relationships

### AppUser ↔ AppRole via `AppUserRole`

- 欄位：`UserId` → AppUser.UserId、`RoleId` → AppRole.RoleId（複合 PK）
- Lookup：`GET /api/lookups/appRoles`（已存在），label = `RoleId + ' ' + RoleName`，排序 `RoleId`
- List / Detail：以標籤顯示角色名稱
- Form：`p-multiselect`，`[maxSelectedLabels]="9999"`
- Request：`RoleIds: List<string>`（後端驗證角色存在，未知角色 → 400）
- Sync：
  1. `DELETE FROM dbo.AppUserRole WHERE UserId = @UserId`
  2. 批次 `INSERT`

---

## Query Filters

- **keyword**：LIKE `UserId`, `UserName`
- **IsActive**：`bool?` 三態（全部 / 是 / 否）
- **RoleId**：`string?`，EXISTS 於 AppUserRole；下拉來源 `/api/lookups/appRoles`

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/appRoles` | Exists | `{ roleId, roleName }[]` |

AppUser 未被其他表 FK 作為下拉來源，不需要新增 lookup。

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/appUsers` | 全部 |
| `POST` | `/api/appUsers/query` | 篩選 (`AppUserQuery`) |
| `GET` | `/api/appUsers/{id}` | 依 UserId；404 |
| `POST` | `/api/appUsers` | 新增；**409** 帳號已存在；**400** 驗證失敗／未知角色；**500/409** 若 SysConfig `appConfig` 缺少或 `defaultPassword` 無效（見下） |
| `PUT` | `/api/appUsers` | 更新（UserId 取自 body）；**不變更 PasswordHash**；404 |
| `DELETE` | `/api/appUsers/{id}` | 204 / 404（連同 AppUserRole 刪除） |
| `POST` | `/api/appUsers/{id}/reset-password` | **新增特殊端點**：無 request body；重設為預設密碼並更新 `PasswordUpdatedTime`；200 / 404 |

無 auth 例外（API 尚無驗證）。

### PasswordHash 規則

- `PasswordHash` **不**出現於 `AppUser`（response）、`AppUserRequest`、任何 Angular model、任何 SELECT。
- **CREATE**：`SELECT configValue FROM dbo.SysConfig WHERE configKey = 'appConfig'` → 解析 JSON → 取 `defaultPassword` → SHA-256 → 存入 `PasswordHash`；`PasswordUpdatedTime = NULL`（尚未變更過密碼）。
- **UPDATE**：UPDATE SQL 不含 PasswordHash / PasswordUpdatedTime。
- **RESET**：同 CREATE 的取值與雜湊流程，僅 `UPDATE ... SET PasswordHash, PasswordUpdatedTime`。
- SysConfig 缺列、JSON 無法解析、或 `defaultPassword` 為空 → 回 **500**（ProblemDetails，訊息說明設定錯誤），不建立使用者。
- SHA-256 輸出格式：**大寫十六進位字串（64 字元）**，符合 nvarchar(800)，輸入以 UTF-8 編碼。

---

## Backend Notes

### Models

```csharp
public class AppUser   // response — no PasswordHash
{
    public int Pkid { get; set; }
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime? PasswordUpdatedTime { get; set; }
    public int RoleCount { get; set; }
    public List<AppRoleLookup> Roles { get; set; } = [];
}

public class AppUserRequest   // no Password, no PasswordHash
{
    [Required, StringLength(200)] public string UserId { get; set; } = "";
    [Required, StringLength(200)] public string UserName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<string> RoleIds { get; set; } = [];
}

public class AppUserQuery { public string? Keyword; public bool? IsActive; public string? RoleId; }
```

### SQL — SELECT

`u.pkid AS Pkid, u.UserId, u.UserName, u.IsActive, u.PasswordUpdatedTime, (SELECT COUNT(*) FROM dbo.AppUserRole ...) AS RoleCount`；角色另以第二個查詢於同一連線載入。**不選 PasswordHash。**

### SQL — INSERT

`INSERT INTO dbo.AppUser (UserId, UserName, IsActive, PasswordHash, PasswordUpdatedTime) VALUES (@UserId, @UserName, @IsActive, @PasswordHash, NULL)`，之後寫入 AppUserRole；整體包在 transaction。`@PasswordHash` 由 repository 呼叫端（controller/service）傳入，不來自 request。

### SQL — UPDATE

`UPDATE dbo.AppUser SET UserName = @UserName, IsActive = @IsActive WHERE UserId = @UserId`，再 delete-then-reinsert AppUserRole。

### 新增元件

- `ISysConfigRepository.GetValueAsync(string key)`（Dapper，參數化）＋ fake。
- `IDefaultPasswordProvider`：讀 `appConfig` → `System.Text.Json` 取 `defaultPassword` → SHA-256（`SHA256.HashData`）→ hex。
- Repository 簽章：`CreateAsync(AppUserRequest, string passwordHash)`、`UpdateAsync(AppUserRequest)`、`ResetPasswordAsync(string userId, string passwordHash)`。

### Special Column Notes

- `UserId` 為字串 PK：controller route `{id}`（無 `:int`），前端 `encodeURIComponent`。
- 無 nchar / date / time 欄位；`PasswordUpdatedTime` 為 datetime（無時區，前端顯示前加 `'Z'`）。
- 專案目前沒有 `RowAuditWriter`／`RowAuditBadgeComponent`，同其他已完成的 CRUD，略過 RowAudit。

---

## Frontend Notes

Files under `features/app-users/`：list / detail / form、`app-user.model.ts`、`app-user.service.ts`（含 specs）。
Routes：`/app-users`、`/app-users/new`、`/app-users/:id`、`/app-users/:id/edit`（`new` 在 `:id` 之前）。
Sidebar：既有群組 **系統管理 Admin** — `使用者 AppUser`（icon `pi pi-user`）。

### Angular model

`AppUser`（pkid, userId, userName, isActive, passwordUpdatedTime, roleCount, roles）、`AppUserRequest`（userId, userName, isActive, roleIds）、`AppUserQuery`。**無任何 password 欄位。**

### List columns

主代碼 | 使用者帳號 | 使用者名稱 | 啟用 | 角色 | 密碼更新時間 | 操作

### Delete Confirmation Message

`確定要刪除使用者 <b>${item.userId}</b>「${item.userName}」？`

### Session Storage Keys

`app-user-list-filters`、`app-user-list-sort`、`app-user-list-page`

### Form layout

- 使用者帳號 — `pInputText`，必填，maxlength 200，**編輯時 disabled**；409 → 「使用者帳號已存在」
- 使用者名稱 — `pInputText`，必填
- 啟用 — `p-checkbox [binary]`
- 角色 — `p-multiselect`
- **無密碼欄位。**新增時顯示提示：「新使用者將使用系統預設密碼」。

### Detail 頁

顯示欄位 + 角色標籤；工具列（編輯模式／詳細頁）提供「重設密碼」按鈕 → 確認對話框 → `POST /reset-password` → toast「已重設為預設密碼」。（此按鈕不傳送、不接收任何密碼值。）

---

## Tests

- Backend：`FakeAppUserRepository`、`FakeSysConfigRepository`（皆在 CmsApiFactory 替換）；`AppUsersEndpointTests`：list/query（keyword、IsActive、RoleId）、get（200/404）、create（201；回應 JSON 不含 passwordHash；雜湊值等於預設密碼 SHA-256；409 重複；400 缺欄位／未知角色；appConfig 缺失或 defaultPassword 缺失 → 500）、update（200/404；PasswordHash 不變）、delete（204/404）、reset-password（200 更新雜湊與時間／404）。另加 `DefaultPasswordProviderTests`（JSON 解析、SHA-256 向量）。
- Frontend：service spec（含 reset-password、encodeURIComponent、request 不含 password）、list / detail / form spec（表單無密碼控制項、必填驗證、UserId 編輯時 disabled、重設密碼流程）。

---

## 與現有實作的差異（需覆寫／移除）

| 項目 | 現況 | 目標 |
|------|------|------|
| `AppUserRequest.Password` | 有（8–100 字元） | 移除 |
| 雜湊 | `Pbkdf2PasswordHasher`（加鹽 PBKDF2）＋ `PasswordHasherTests` | SHA-256（預設密碼，不加鹽）；PBKDF2 hasher 與測試移除或不再被 AppUser 使用 |
| Create 密碼 | 使用者輸入 | SysConfig `appConfig.defaultPassword` |
| Update 密碼 | 有填則更新 | 永不更新 |
| 前端 `password` 欄位 | model、form、spec 皆有 | 全部移除 |
| 重設密碼端點 | 無 | 新增 `POST /api/appUsers/{id}/reset-password` |

## Files to create / modify

| Side | File | Action |
|------|------|--------|
| API | `Models/AppUserRequest.cs` | Modify（移除 Password） |
| API | `Repositories/IAppUserRepository.cs`, `AppUserRepository.cs` | Modify（Update 不含密碼；新增 ResetPasswordAsync） |
| API | `Repositories/ISysConfigRepository.cs`, `SysConfigRepository.cs` | Create |
| API | `Infrastructure/DefaultPasswordProvider.cs` | Create |
| API | `Infrastructure/PasswordHasher.cs` | Remove（已無使用者） |
| API | `Controllers/AppUsersController.cs`, `Program.cs` | Modify |
| Tests | `Fakes/FakeAppUserRepository.cs`, `Fakes/FakeSysConfigRepository.cs`, `CmsApiFactory.cs`, `AppUsersEndpointTests.cs`, `DefaultPasswordProviderTests.cs`, `PasswordHasherTests.cs` | Create / Modify / Remove |
| NG | `app-user.model.ts`, `app-user.service.ts`, form / detail / list（html、ts、spec） | Modify |
| NG | `app.routes.ts`, `app.ts`, `app.html` | 不需變更（已存在） |
