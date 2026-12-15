# Build Spec for CourseGroup
- database schema: `.\database\course.sql`

## Summary

`CourseGroup` 是一張小型代碼表，用來把課程分門別類（例如「程式設計」「雲端」）。主鍵為 smallint IDENTITY，只有一個文字欄位 `Description`。它本身沒有外鍵；`Course.CourseGroup_pkid`（nullable）與 `PartnerCourseGroup.CourseGroup_pkid` 參照它，且 Course 表單需要下拉選單，因此要提供 lookup endpoint。

| Item | Detail |
|------|--------|
| Primary Key | `pkid` smallint IDENTITY(1,1) |
| Foreign Keys | N/A |
| Required Fields | `Description` |
| N-N Relationships | N/A（`PartnerCourseGroup` 有自己的 pkid 與 DisplayOrder／Description 欄位，視為子實體而非 junction） |
| Primary-Foreign Links | `Course.CourseGroup_pkid`、`PartnerCourseGroup.CourseGroup_pkid` |
| Query Filters | keyword (Description) |
| Default Sort | `pkid ASC` |

---

## Localization

### Chinese Table Name

- CourseGroup: 課程群組
- Description: 課程分類群組，供課程與合作廠商課程群組參照

### Chinese Column Names

- pkid: 主代碼
- Description: 群組名稱
- CourseCount (computed): 課程數
- PartnerCourseGroupCount (computed): 廠商課程群組數

---

## Required Fields

Required (NOT NULL):
- `Description` (nvarchar(100))

Optional (nullable): none.

---

## Foreign Keys

**N/A**

---

## Foreign-Primary Links

**N/A**

---

## Primary-Foreign Links

- **Course** (`CourseGroup_pkid`)
  - Column header: 對應課程
  - Button label: 查看課程 (icon: `pi pi-list`)
  - Link target: `/courses?courseGroupPkid={pkid}`
- **PartnerCourseGroup** (`CourseGroup_pkid`)
  - Column header: 對應廠商課程群組
  - Button label: 查看廠商課程群組 (icon: `pi pi-list`)
  - Link target: `/partner-course-groups?courseGroupPkid={pkid}`

以上子功能在 client 尚未存在，因此（與 Partner／PublishStatus 相同）目前 list／detail 只顯示**參照筆數**（`CourseCount`、`PartnerCourseGroupCount`），待子清單頁建立後再補連結按鈕。

仍被參照（任一筆數 > 0）時刪除回傳 **409**。

---

## N-N Relationships

**N/A**

---

## Query Filters

- **keyword**: LIKE on `Description`

無 FK、bool、date 欄位 → 無其他篩選。

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/courseGroups` | New | `{ pkid, description }[]`，依 `pkid ASC`（供 Course 表單的課程群組下拉，nullable →「無」） |

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/courseGroups` | List all |
| `POST` | `/api/courseGroups/query` | Filtered query (body: `CourseGroupQuery`) |
| `GET` | `/api/courseGroups/{id}` | Get by pkid (short)；不存在 404 |
| `POST` | `/api/courseGroups` | Create → 201 with Location（body 的 pkid 忽略） |
| `PUT` | `/api/courseGroups` | Update (pkid from body)；不存在 404 |
| `DELETE` | `/api/courseGroups/{id}` | 204；404 if missing；**409** 若被 Course／PartnerCourseGroup 參照 |
| `GET` | `/api/lookups/courseGroups` | Slim lookup |

No auth exceptions (API 目前無驗證)。

---

## Backend Notes

### Models

```csharp
public class CourseGroup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = string.Empty;
    public int CourseCount { get; set; }                // subquery, read-only
    public int PartnerCourseGroupCount { get; set; }    // subquery, read-only
}

public class CourseGroupLookup { public short Pkid; public string Description; }

public class CourseGroupRequest
{
    public short Pkid { get; set; }   // IDENTITY: create 時忽略，update 用來定位
    [Required, StringLength(100)] public string Description { get; set; } = string.Empty;
}

public class CourseGroupQuery
{
    public string? Keyword { get; set; }
}
```

### SQL — SELECT

```sql
SELECT g.pkid AS Pkid, g.Description,
       (SELECT COUNT(*) FROM dbo.Course c WHERE c.CourseGroup_pkid = g.pkid) AS CourseCount,
       (SELECT COUNT(*) FROM dbo.PartnerCourseGroup pg WHERE pg.CourseGroup_pkid = g.pkid) AS PartnerCourseGroupCount
FROM dbo.CourseGroup g
ORDER BY g.pkid ASC
```

### SQL — INSERT

```sql
INSERT INTO dbo.CourseGroup (Description) VALUES (@Description);
SELECT CAST(SCOPE_IDENTITY() AS smallint);
```

### SQL — UPDATE

```sql
UPDATE dbo.CourseGroup SET Description = @Description WHERE pkid = @Pkid;
```

### Special Column Notes

- `pkid` 為 `smallint` → C# `short`，TS `number`。
- 無 `nchar`、`date`、`time` 或計算欄位，不需 RTRIM／型別 handler。
- 專案目前沒有 RowAudit 機制，故不寫入稽核記錄（與既有 Partner／PublishStatus 一致）。

---

## Frontend Notes

Files under `features/course-groups/`: `course-group-list`, `course-group-detail`, `course-group-form`, `course-group.model.ts`, `course-group.service.ts`（依 CLAUDE.md，model／service 放在 feature 資料夾內）。
Routes: `/course-groups`, `/course-groups/new`, `/course-groups/:id`, `/course-groups/:id/edit`。
Sidebar: 既有群組 **課程管理 Course** — `課程群組 CourseGroup`，icon `pi pi-sitemap`（僅修改 `app.ts`，`app.html` 為資料驅動無需更動）。

### List columns

主代碼 | 群組名稱 | 課程數 | 廠商課程群組數 | 操作 (檢視 / 編輯 / 刪除)

### Delete Confirmation Message

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.description}」？
```
`p-confirmdialog`（component-level `ConfirmationService`），description 需 HTML escape。409 → toast「此課程群組仍被課程或廠商課程群組使用，無法刪除」。

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `course-group-list-filters` | Last query filter values |
| `course-group-list-sort` | `{ field, order }` |
| `course-group-list-page` | `{ first, rows }` |

預設排序 `pkid` ASC。無 incoming query params。

### Filter drawer

- 關鍵字 (`pInputText`, placeholder 群組名稱)

### Form layout

- 群組名稱 — `pInputText`, required (空白視為缺漏), maxlength 100
- 主代碼為 IDENTITY，表單不顯示。

### Special Form Behaviors / Sub-panels

**N/A**

---

## Tests

- Backend: `FakeCourseGroupRepository`（於 `CmsApiFactory` 替換）+ `CourseGroupsEndpointTests`：list 排序、camelCase JSON、keyword 篩選（含 trim／不分大小寫／無符合）、get（found／404／非法 id 400）、create（201 + IDENTITY 忽略 body pkid／400 空白／400 過長）、update（200／404／400）、delete（204／409 被參照／404）、lookup endpoint。
- Frontend: `course-group.service.spec.ts`（每個方法的 URL + verb、key encodeURIComponent）、`course-group-list.spec.ts`、`course-group-detail.spec.ts`、`course-group-form.spec.ts`（render、必填驗證、trim、create／update、404／400 處理）。

---

## Files to create / modify

| Side | File | Action |
|------|------|--------|
| API | `Models/CourseGroup.cs`, `CourseGroupLookup.cs`, `CourseGroupRequest.cs`, `CourseGroupQuery.cs` | Create |
| API | `Repositories/ICourseGroupRepository.cs`, `CourseGroupRepository.cs` | Create |
| API | `Controllers/CourseGroupsController.cs` | Create |
| API | `Controllers/LookupsController.cs`, `Program.cs` | Modify |
| Tests | `Fakes/FakeCourseGroupRepository.cs`, `CourseGroupsEndpointTests.cs` | Create |
| Tests | `CmsApiFactory.cs` | Modify |
| NG | `features/course-groups/**` (model, service, list, detail, form + specs) | Create |
| NG | `app.routes.ts`, `app.ts` | Modify |
