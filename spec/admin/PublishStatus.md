# Build Spec for PublishStatus
- database schema: `.\database\admin.sql`

## Summary

`PublishStatus` is a small code table describing the publishing state of content (draft / published / discontinued). Its primary key is a **user-assigned `tinyint`** (not IDENTITY), so the key is entered on create and is immutable afterwards. It has no foreign keys of its own; `Course` and `Promotion2` reference it, and it is used as an FK dropdown elsewhere, so it needs a lookup endpoint.

| Item | Detail |
|------|--------|
| Primary Key | `pkid` tinyint, **not** IDENTITY — supplied by the user on create, read-only on edit |
| Foreign Keys | N/A |
| Required Fields | `pkid`, `Description`, `IsDraft`, `IsPublished`, `IsDiscontinued` |
| N-N Relationships | N/A |
| Primary-Foreign Links | `Course.PublishStatus_pkid` (course.sql), `Promotion2.PublishStatus_pkid` (promotion.sql) |
| Query Filters | keyword (Description), IsDraft, IsPublished, IsDiscontinued (tri-state) |
| Default Sort | `pkid ASC` |

---

## Localization

### Chinese Table Name

- PublishStatus: 發布狀態
- Description: 內容發布狀態代碼表（草稿／已發布／已停用）

### Chinese Column Names

- pkid: 主代碼
- Description: 狀態名稱
- IsDraft: 草稿
- IsPublished: 已發布
- IsDiscontinued: 已停用
- CourseCount (computed): 課程數
- Promotion2Count (computed): 促銷活動數

---

## Required Fields

Required (NOT NULL):
- `pkid` (tinyint 0–255, user-supplied, unique)
- `Description` (nvarchar(50))
- `IsDraft`, `IsPublished`, `IsDiscontinued` (bit — always sent; default `false`)

Optional (nullable): none.

---

## Foreign Keys

**N/A**

---

## Foreign-Primary Links

**N/A**

---

## Primary-Foreign Links

- **Course** (`PublishStatus_pkid`)
  - Column header: 對應課程
  - Button label: 查看課程 (icon: `pi pi-list`)
  - Link target: `/courses?publishStatusPkid={pkid}`
- **Promotion2** (`PublishStatus_pkid`)
  - Column header: 對應促銷活動
  - Button label: 查看促銷活動 (icon: `pi pi-list`)
  - Link target: `/promotion2s?publishStatusPkid={pkid}`

Neither the Course nor the Promotion2 feature exists in the client yet, so for now the list/detail show the **reference counts** (`CourseCount`, `Promotion2Count`) only. Add the link buttons when those list pages are built.

Delete is rejected with **409** while either count is > 0 (same rule as AppRole with assigned users).

---

## N-N Relationships

**N/A**

---

## Query Filters

- **keyword**: LIKE on `Description`
- **IsDraft**: `bool?` — tri-state (null = 全部, true = 是, false = 否)
- **IsPublished**: `bool?` — tri-state
- **IsDiscontinued**: `bool?` — tri-state

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/publishStatuses` | New | `{ pkid, description }[]` ordered by `pkid ASC` (for Course / Promotion2 dropdowns) |

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/publishStatuses` | List all |
| `POST` | `/api/publishStatuses/query` | Filtered query (body: `PublishStatusQuery`) |
| `GET` | `/api/publishStatuses/{id}` | Get by pkid (byte); 404 if missing |
| `POST` | `/api/publishStatuses` | Create; **409** if pkid already exists |
| `PUT` | `/api/publishStatuses` | Update (pkid from body); 404 if missing |
| `DELETE` | `/api/publishStatuses/{id}` | 204; 404 if missing; **409** if referenced by Course/Promotion2 |
| `GET` | `/api/lookups/publishStatuses` | Slim lookup |

No auth exceptions (no auth in the API yet).

---

## Backend Notes

### Models

```csharp
public class PublishStatus
{
    public byte Pkid { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }
    public int CourseCount { get; set; }      // subquery, read-only
    public int Promotion2Count { get; set; }  // subquery, read-only
}

public class PublishStatusLookup { public byte Pkid; public string Description; }

public class PublishStatusRequest
{
    [Range(0, 255)] public byte Pkid { get; set; }          // user-supplied key
    [Required, StringLength(50)] public string Description { get; set; } = string.Empty;
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }
}

public class PublishStatusQuery
{
    public string? Keyword { get; set; }
    public bool? IsDraft { get; set; }
    public bool? IsPublished { get; set; }
    public bool? IsDiscontinued { get; set; }
}
```

### SQL — SELECT

```sql
SELECT s.pkid AS Pkid, s.Description, s.IsDraft, s.IsPublished, s.IsDiscontinued,
       (SELECT COUNT(*) FROM dbo.Course c WHERE c.PublishStatus_pkid = s.pkid) AS CourseCount,
       (SELECT COUNT(*) FROM dbo.Promotion2 p WHERE p.PublishStatus_pkid = s.pkid) AS Promotion2Count
FROM dbo.PublishStatus s
ORDER BY s.pkid ASC
```

### SQL — INSERT

```sql
INSERT INTO dbo.PublishStatus (pkid, Description, IsDraft, IsPublished, IsDiscontinued)
VALUES (@Pkid, @Description, @IsDraft, @IsPublished, @IsDiscontinued);
```
No `SCOPE_IDENTITY()` — the key is supplied; re-select by `@Pkid` afterwards.

### SQL — UPDATE

```sql
UPDATE dbo.PublishStatus
SET Description = @Description, IsDraft = @IsDraft, IsPublished = @IsPublished, IsDiscontinued = @IsDiscontinued
WHERE pkid = @Pkid;
```

### Special Column Notes

- `pkid` is `tinyint` → C# `byte`, TS `number` (0–255). Not IDENTITY.
- PK constraint is named `PK_PublishingStatus` (legacy name; no effect on code).
- No `nchar`, `date`, `time` or computed columns.
- The three bit flags are independent in the schema; no mutual-exclusion rule is enforced.

---

## Frontend Notes

Files under `features/publish-statuses/`: `publish-status-list`, `publish-status-detail`, `publish-status-form`, `publish-status.model.ts`, `publish-status.service.ts`.
Routes: `/publish-statuses`, `/publish-statuses/new`, `/publish-statuses/:id`, `/publish-statuses/:id/edit`.
Sidebar: under existing group **系統管理 Admin** — `發布狀態 PublishStatus`, icon `pi pi-flag`.

### List columns

主代碼 | 狀態名稱 | 草稿 | 已發布 | 已停用 | 課程數 | 促銷活動數 | 操作 (檢視 / 編輯 / 刪除). Bools render as check / dash icons.

### Delete Confirmation Message

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.description}」？
```
Uses `p-confirmdialog` with a component-level `ConfirmationService`. 409 → toast「此狀態仍被課程或促銷活動使用，無法刪除」.

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `publish-status-list-filters` | Last query filter values |
| `publish-status-list-sort` | `{ field, order }` |
| `publish-status-list-page` | `{ first, rows }` |

No incoming query params.

### Filter drawer

- 關鍵字 (`pInputText`, placeholder 狀態名稱)
- 草稿 / 已發布 / 已停用 — `p-select` with options 全部 (null) / 是 (true) / 否 (false), `appendTo="body"`

### Form layout

- 主代碼 — `p-inputnumber` (0–255, no grouping), required; **disabled in edit mode**; 409 → 「主代碼已存在」
- 狀態名稱 — `pInputText`, required, maxlength 50
- 草稿 / 已發布 / 已停用 — `p-checkbox [binary]="true"`

### Special Form Behaviors / Sub-panels

**N/A**

---

## Tests

- Backend: `FakePublishStatusRepository` (swapped in `CmsApiFactory`) + `PublishStatusesEndpointTests`: list order, camelCase JSON, keyword + bool filters, get (found / 404), create (201 / 409 duplicate / 400 missing description / 400 too long), update (200 / 404 / 400), delete (204 / 409 referenced / 404), lookup endpoint.
- Frontend: `publish-status.service.spec.ts` (URL + verb for every method), `publish-status-list.spec.ts`, `publish-status-detail.spec.ts`, `publish-status-form.spec.ts` (render, required validation, pkid disabled in edit, 409 handling).

---

## Files to create / modify

| Side | File | Action |
|------|------|--------|
| API | `Models/PublishStatus.cs`, `PublishStatusLookup.cs`, `PublishStatusRequest.cs`, `PublishStatusQuery.cs` | Create |
| API | `Repositories/IPublishStatusRepository.cs`, `PublishStatusRepository.cs` | Create |
| API | `Controllers/PublishStatusesController.cs` | Create |
| API | `Controllers/LookupsController.cs`, `Program.cs` | Modify |
| Tests | `Fakes/FakePublishStatusRepository.cs`, `PublishStatusesEndpointTests.cs` | Create |
| Tests | `CmsApiFactory.cs` | Modify |
| NG | `features/publish-statuses/**` (model, service, list, detail, form + specs) | Create |
| NG | `app.routes.ts`, `app.ts` | Modify (sidebar is data-driven from `app.ts`; `app.html` needs no change) |
