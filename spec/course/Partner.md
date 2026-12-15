# Build Spec for Partner
- database schema: `.\database\course.sql`

## Summary

`Partner` stores the training partners (vendors / brands such as Microsoft, Cisco …) whose courses and certifications are offered. Each partner has several display names used in different places of the public site, a display order, an optional logo image file name and a short `AppKey` code. It has no foreign keys of its own; `Course`, `Certification` and `PartnerCourseGroup` reference it, and `Course` already expects a `/api/lookups/partners` dropdown, so a lookup endpoint is required.

| Item | Detail |
|------|--------|
| Primary Key | `pkid` smallint IDENTITY(1,1) |
| Foreign Keys | N/A |
| Required Fields | `Name`, `AppKey`, `NameOnPartnerMenu`, `NameOnCourseDetailPage`, `DisplayOrder` |
| N-N Relationships | N/A (`PartnerCourseGroup` has its own pkid + payload columns — treated as a child entity, not a junction) |
| Primary-Foreign Links | `Course.Partner_pkid`, `Certification.Partner_pkid`, `PartnerCourseGroup.Partner_pkid` |
| Query Filters | keyword (Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage, ImageFilename) |
| Default Sort | `DisplayOrder ASC, pkid ASC` |

---

## Localization

### Chinese Table Name

- Partner: 合作廠商
- Description: 提供課程與認證的合作廠商（原廠）資料，含前台各處顯示名稱、排序與圖示檔名

### Chinese Column Names

- pkid: 主代碼
- Name: 廠商名稱
- AppKey: 應用代碼
- NameOnPartnerMenu: 選單顯示名稱
- NameOnCourseDetailPage: 課程頁顯示名稱
- DisplayOrder: 顯示順序
- ImageFilename: 圖片檔名
- CourseCount (computed): 課程數
- CertificationCount (computed): 認證數
- PartnerCourseGroupCount (computed): 課程群組數

---

## Required Fields

Required (NOT NULL):
- `Name` (nvarchar(50))
- `AppKey` (varchar(10))
- `NameOnPartnerMenu` (nvarchar(200))
- `NameOnCourseDetailPage` (nvarchar(50))
- `DisplayOrder` (int)

Optional (nullable):
- `ImageFilename` (varchar(50))

---

## Foreign Keys

**N/A**

---

## Foreign-Primary Links

**N/A**

---

## Primary-Foreign Links

- **Course** (`Partner_pkid`)
  - Column header: 對應課程
  - Button label: 查看課程 (icon: `pi pi-list`)
  - Link target: `/courses?partnerPkid={pkid}`
- **Certification** (`Partner_pkid`)
  - Column header: 對應認證
  - Button label: 查看認證 (icon: `pi pi-list`)
  - Link target: `/certifications?partnerPkid={pkid}`
- **PartnerCourseGroup** (`Partner_pkid`)
  - Column header: 對應課程群組
  - Button label: 查看課程群組 (icon: `pi pi-list`)
  - Link target: `/partner-course-groups?partnerPkid={pkid}`

None of these child features exist in the client yet, so (same as PublishStatus) the list/detail show the **reference counts** (`CourseCount`, `CertificationCount`, `PartnerCourseGroupCount`) only. Add the link buttons when those list pages are built.

Delete is rejected with **409** while any count is > 0.

---

## N-N Relationships

**N/A**

---

## Query Filters

- **keyword**: LIKE on `Name`, `AppKey`, `NameOnPartnerMenu`, `NameOnCourseDetailPage`, `ImageFilename` (all short string columns; none are large text)

No FK, bool or date columns → no other filters.

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/partners` | New | `{ pkid, name }[]` ordered by `DisplayOrder ASC, pkid ASC` (for Course / Certification / PartnerCourseGroup dropdowns) |

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/partners` | List all |
| `POST` | `/api/partners/query` | Filtered query (body: `PartnerQuery`) |
| `GET` | `/api/partners/{id}` | Get by pkid (short); 404 if missing |
| `POST` | `/api/partners` | Create → 201 with Location |
| `PUT` | `/api/partners` | Update (pkid from body); 404 if missing |
| `DELETE` | `/api/partners/{id}` | 204; 404 if missing; **409** if referenced by Course / Certification / PartnerCourseGroup |
| `GET` | `/api/lookups/partners` | Slim lookup |

No auth exceptions (no auth in the API yet).

---

## Backend Notes

### Models

```csharp
public class Partner
{
    public short Pkid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AppKey { get; set; } = string.Empty;
    public string NameOnPartnerMenu { get; set; } = string.Empty;
    public string NameOnCourseDetailPage { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public string? ImageFilename { get; set; }
    public int CourseCount { get; set; }              // subquery, read-only
    public int CertificationCount { get; set; }       // subquery, read-only
    public int PartnerCourseGroupCount { get; set; }  // subquery, read-only
}

public class PartnerLookup { public short Pkid; public string Name; }

public class PartnerRequest
{
    public short Pkid { get; set; }   // ignored on POST, used on PUT
    [Required, StringLength(50)]  public string Name { get; set; } = string.Empty;
    [Required, StringLength(10)]  public string AppKey { get; set; } = string.Empty;
    [Required, StringLength(200)] public string NameOnPartnerMenu { get; set; } = string.Empty;
    [Required, StringLength(50)]  public string NameOnCourseDetailPage { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    [StringLength(50)] public string? ImageFilename { get; set; }
}

public class PartnerQuery
{
    public string? Keyword { get; set; }
}
```

### SQL — SELECT

```sql
SELECT p.pkid AS Pkid, p.Name, p.AppKey, p.NameOnPartnerMenu, p.NameOnCourseDetailPage,
       p.DisplayOrder, p.ImageFilename,
       (SELECT COUNT(*) FROM dbo.Course c WHERE c.Partner_pkid = p.pkid) AS CourseCount,
       (SELECT COUNT(*) FROM dbo.Certification ce WHERE ce.Partner_pkid = p.pkid) AS CertificationCount,
       (SELECT COUNT(*) FROM dbo.PartnerCourseGroup g WHERE g.Partner_pkid = p.pkid) AS PartnerCourseGroupCount
FROM dbo.Partner p
ORDER BY p.DisplayOrder ASC, p.pkid ASC
```

Query adds `WHERE (@Keyword IS NULL OR p.Name LIKE @Kw OR p.AppKey LIKE @Kw OR p.NameOnPartnerMenu LIKE @Kw OR p.NameOnCourseDetailPage LIKE @Kw OR p.ImageFilename LIKE @Kw)`.

### SQL — INSERT

```sql
INSERT INTO dbo.Partner (Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage, DisplayOrder, ImageFilename)
VALUES (@Name, @AppKey, @NameOnPartnerMenu, @NameOnCourseDetailPage, @DisplayOrder, @ImageFilename);
SELECT CAST(SCOPE_IDENTITY() AS smallint);
```

### SQL — UPDATE

```sql
UPDATE dbo.Partner
SET Name = @Name, AppKey = @AppKey, NameOnPartnerMenu = @NameOnPartnerMenu,
    NameOnCourseDetailPage = @NameOnCourseDetailPage, DisplayOrder = @DisplayOrder, ImageFilename = @ImageFilename
WHERE pkid = @Pkid;
```

### Special Column Notes

- `pkid` is `smallint IDENTITY` → C# `short`, TS `number`; `SCOPE_IDENTITY()` cast to `smallint`.
- `AppKey` / `ImageFilename` are `varchar` (non-Unicode) — pass as `DbType.AnsiString` is optional; plain string params are fine.
- Empty `ImageFilename` from the form is saved as `NULL`.
- No `nchar`, `date`, `time`, computed or UNIQUE columns.

---

## Frontend Notes

Files under `features/partners/`: `partner-list`, `partner-detail`, `partner-form`, `partner.model.ts`, `partner.service.ts`.
Routes: `/partners`, `/partners/new`, `/partners/:id`, `/partners/:id/edit`.
Sidebar: **new group 課程管理 Course** (icon `pi pi-book`) — `合作廠商 Partner`, icon `pi pi-building`.

### List columns

主代碼 | 廠商名稱 | 應用代碼 | 選單顯示名稱 | 課程頁顯示名稱 | 顯示順序 | 課程數 | 認證數 | 課程群組數 | 操作 (檢視 / 編輯 / 刪除). Default sort 顯示順序 ASC.

### Delete Confirmation Message

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.name}」？
```
409 → toast「此廠商仍被課程、認證或課程群組使用，無法刪除」.

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `partner-list-filters` | Last query filter values |
| `partner-list-sort` | `{ field, order }` |
| `partner-list-page` | `{ first, rows }` |

No incoming query params.

### Filter drawer

- 關鍵字 (`pInputText`, placeholder 廠商名稱／應用代碼／顯示名稱／圖片檔名)

### Form layout

- 廠商名稱 — `pInputText`, required, maxlength 50
- 應用代碼 — `pInputText`, required, maxlength 10
- 選單顯示名稱 — `pInputText`, required, maxlength 200
- 課程頁顯示名稱 — `pInputText`, required, maxlength 50
- 顯示順序 — `p-inputnumber` (integer, no grouping), required, default 0
- 圖片檔名 — `pInputText`, optional, maxlength 50

### Special Form Behaviors / Sub-panels

**N/A**

---

## Tests

- Backend: `FakePartnerRepository` (swapped in `CmsApiFactory`) + `PartnersEndpointTests`: list order, camelCase JSON, keyword filter, get (found / 404), create (201 / 400 missing name / 400 AppKey too long), update (200 / 404 / 400), delete (204 / 409 referenced / 404), lookup endpoint.
- Frontend: `partner.service.spec.ts` (URL + verb for every method), `partner-list.spec.ts`, `partner-detail.spec.ts`, `partner-form.spec.ts` (render, required validation, create vs. edit submit).

---

## Files to create / modify

| Side | File | Action |
|------|------|--------|
| API | `Models/Partner.cs`, `PartnerLookup.cs`, `PartnerRequest.cs`, `PartnerQuery.cs` | Create |
| API | `Repositories/IPartnerRepository.cs`, `PartnerRepository.cs` | Create |
| API | `Controllers/PartnersController.cs` | Create |
| API | `Controllers/LookupsController.cs`, `Program.cs` | Modify |
| Tests | `Fakes/FakePartnerRepository.cs`, `PartnersEndpointTests.cs` | Create |
| Tests | `CmsApiFactory.cs` | Modify |
| NG | `features/partners/**` (model, service, list, detail, form + specs) | Create |
| NG | `app.routes.ts`, `app.ts` (new 課程管理 Course group) | Modify |
