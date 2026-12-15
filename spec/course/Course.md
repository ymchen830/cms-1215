# Build Spec for Course
- database schema: `.\database\course.sql`

## Summary

`Course` 是課程主檔，也是 course 子系統中最大的一張表（24 欄）。主鍵為 int IDENTITY `pkid`；有三個外鍵：`Partner_pkid`（必填）、`CourseGroup_pkid`（可空）、`PublishStatus_pkid`（必填）。有五張子表參照它（FAQ、相關連結、熱門課程、認證、職務類別），其中 `CourseInCertification`、`CourseJobCategories` 為 n-n 連結表。

| Item | Detail |
|------|--------|
| Primary Key | `pkid` int IDENTITY(1,1) |
| Foreign Keys | `Partner_pkid` → Partner（必填）、`CourseGroup_pkid` → CourseGroup（可空）、`PublishStatus_pkid` → PublishStatus（必填） |
| Required Fields | `Title`、`CourseId`、`ProdCourseId`、`FriendlyUrl`、`DisplayOrder`、`Partner_pkid`、`PublishStatus_pkid`、`ScheduleOn`、`ScheduleOff`、`Hour`、`ListPrice`、`LearningCredit`、`CanRepeat` |
| N-N Relationships | `CourseInCertification`（Certification）、`CourseJobCategories`（JobCategory）— 本次僅顯示筆數，見下方說明 |
| Primary-Foreign Links | `CourseFAQ`、`CourseRelatedLink`、`HotCourse`、`CourseInCertification`、`CourseJobCategories`（皆以 `Course_pkid` 參照） |
| Query Filters | keyword、Partner、CourseGroup、PublishStatus、CanRepeat、ScheduleOn 區間、ScheduleOff 區間 |
| Default Sort | `DisplayOrder ASC, pkid DESC` |

---

## Localization

### Chinese Table Name

- Course: 課程
- Description: 課程主檔（原廠、課程群組、上架狀態、上下架日期、時數、定價、點數等）

### Chinese Column Names

| Column | 中文 | 備註 |
|--------|------|------|
| pkid | 主代碼 | |
| displayOrder | 顯示順序 | |
| courseId | 簡介代碼 | |
| prodCourseId | 科目代碼 | |
| title | 課程名稱 | |
| officialTitle | 官方課程名稱 | 推斷 |
| friendlyUrl | 友善網址 | 推斷 |
| partner | 原廠 | FK → Partner.Name |
| courseGroup | 課程群組 | FK → CourseGroup.Description，可空 |
| publishStatus | 上架狀態 | FK → PublishStatus.Description |
| scheduleOn | 上架日期 | |
| scheduleOff | 下架日期 | |
| hour | 時數 | |
| listPrice | 定價 | |
| learningCredit | 點數 | |
| canRepeat | 允許重聽 | |
| material | 教材 | 推斷 |
| objective | 課程目標 | 推斷 |
| target | 適合對象 | 推斷 |
| prerequisites | 先備條件 | 推斷 |
| outline | 課程大綱 | 推斷 |
| towardCertOrExam | 對應認證／考試 | 推斷 |
| note | 備註 | 推斷 |
| otherInfo | 其他資訊 | 推斷 |
| faqCount (computed) | 常見問題數 | |
| relatedLinkCount (computed) | 相關連結數 | |
| hotCourseCount (computed) | 熱門課程數 | |
| certificationCount (computed) | 認證數 | |
| jobCategoryCount (computed) | 職務類別數 | |

---

## Required Fields

Required (NOT NULL): `Title`(nvarchar 200)、`CourseId`(varchar 50)、`ProdCourseId`(varchar 50)、`FriendlyUrl`(nvarchar 100)、`DisplayOrder`(int)、`Partner_pkid`、`PublishStatus_pkid`、`ScheduleOn`(date)、`ScheduleOff`(date)、`Hour`(smallint)、`ListPrice`(decimal 9,0)、`LearningCredit`(decimal 9,1)、`CanRepeat`(bit)。

Optional (nullable): `OfficialTitle`(300)、`CourseGroup_pkid`、`Material`(500)、`Objective`(4000)、`Target`(500)、`Prerequisites`(4000)、`Outline`(max)、`TowardCertOrExam`(max)、`Note`(4000)、`OtherInfo`(4000)。可空文字欄位空白時存成 NULL。

資料庫沒有 UNIQUE 限制（`CourseId`、`FriendlyUrl` 都不唯一），因此不做重複檢查。

---

## Foreign Keys

| FK Column | Target | Label | Order | Lookup | Nullable |
|-----------|--------|-------|-------|--------|----------|
| `Partner_pkid` (smallint) | Partner | `Name` | `DisplayOrder, pkid` | `GET /api/lookups/partners`（已存在） | 否 |
| `CourseGroup_pkid` (smallint) | CourseGroup | `Description` | `pkid` | `GET /api/lookups/courseGroups`（已存在） | 是（可選「無」） |
| `PublishStatus_pkid` (tinyint) | PublishStatus | `Description` | `pkid` | `GET /api/lookups/publishStatuses`（已存在） | 否 |

回應模型以巢狀物件呈現（`partner`、`courseGroup`、`publishStatus`，各為 `{ pkid, name|description }`），由 Dapper multi-map（LEFT JOIN CourseGroup）填入。寫入時只送 pkid。Controller 在寫入前先驗證三個 pkid 是否存在，不存在回 **400**（避免 FK 違規變成 500）。

---

## Foreign-Primary Links

- **Partner** → 詳細頁連結 `/partners/{pkid}`
- **CourseGroup**（有值時）→ `/course-groups/{pkid}`
- **PublishStatus** → `/publish-statuses/{pkid}`

只在 detail 頁以連結呈現；list 僅顯示名稱文字。

---

## Primary-Foreign Links

| 子表 | 欄位 | 本次呈現 |
|------|------|----------|
| CourseFAQ | `Course_pkid` | detail 顯示筆數 `faqCount`（子清單頁尚未存在） |
| CourseRelatedLink | `Course_pkid` | `relatedLinkCount` |
| HotCourse | `Course_pkid` | `hotCourseCount` |
| CourseInCertification | `Course_pkid` | `certificationCount` |
| CourseJobCategories | `Course_pkid` | `jobCategoryCount` |

子功能頁尚未建立，比照 Partner／CourseGroup 先只顯示參照筆數，待子清單頁建立後再補連結按鈕。任一筆數 > 0 時刪除回傳 **409**（這五個 FK 皆為預設 NO ACTION，直接刪會失敗）。`CourseRecomm` 以 `CourseId` 字串參照、沒有 FK 約束，不計入。

---

## N-N Relationships

- `CourseInCertification`（Course ↔ Certification）
- `CourseJobCategories`（Course ↔ JobCategory）

**範圍決定：本次不提供編輯。** Certification、JobCategory 目前沒有 repository／lookup／CRUD，建立多選下拉需要連帶新增兩個實體。本次僅在 detail 顯示各自的筆數；待 Certification、JobCategory 建好後，再依 AppUser 的 delete-then-reinsert 模式補上多選欄位。

---

## Query Filters

- **keyword**: LIKE on `Title`、`OfficialTitle`、`CourseId`、`ProdCourseId`、`FriendlyUrl`（長文字欄位如 Outline／Objective 不納入，避免對 nvarchar(max) 做全表掃描）
- **partnerPkid**: 原廠下拉
- **courseGroupPkid**: 課程群組下拉
- **publishStatusPkid**: 上架狀態下拉
- **canRepeat**: 允許重聽（是／否／全部）
- **scheduleOnFrom / scheduleOnTo**: 上架日期區間（含邊界）
- **scheduleOffFrom / scheduleOffTo**: 下架日期區間（含邊界）

list 頁另接受 query string `partnerPkid`、`courseGroupPkid`、`publishStatusPkid`（供 Partner／CourseGroup／PublishStatus 日後以 `/courses?...` 連入），有帶時覆寫已儲存的篩選。

---

## Lookup Endpoints Required

無新增。三個 FK 的 lookup 皆已存在。Course 目前不是任何已建 CRUD 的 FK 目標，故不新增 `/api/lookups/courses`。

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/courses` | List all |
| `POST` | `/api/courses/query` | Filtered query (body: `CourseQuery`) |
| `GET` | `/api/courses/{id}` | Get by pkid (int)；不存在 404 |
| `POST` | `/api/courses` | Create → 201 with Location（body 的 pkid 忽略）；FK 不存在 400 |
| `PUT` | `/api/courses` | Update (pkid from body)；不存在 404；FK 不存在 400 |
| `DELETE` | `/api/courses/{id}` | 204；404 if missing；**409** 若被子表參照 |

No auth exceptions (API 目前無驗證)。

---

## Backend Notes

### Models

```csharp
public class Course
{
    public int Pkid { get; set; }
    public string Title { get; set; }
    public string? OfficialTitle { get; set; }
    public string CourseId { get; set; }
    public string ProdCourseId { get; set; }
    public string FriendlyUrl { get; set; }
    public int DisplayOrder { get; set; }
    public PartnerLookup Partner { get; set; }                 // multi-map
    public CourseGroupLookup? CourseGroup { get; set; }        // multi-map, LEFT JOIN
    public PublishStatusLookup PublishStatus { get; set; }     // multi-map
    public DateOnly ScheduleOn { get; set; }
    public DateOnly ScheduleOff { get; set; }
    public short Hour { get; set; }
    public decimal ListPrice { get; set; }
    public decimal LearningCredit { get; set; }
    public string? Material, Objective, Target, Prerequisites, Outline, TowardCertOrExam, Note, OtherInfo;
    public bool CanRepeat { get; set; }
    public int FaqCount, RelatedLinkCount, HotCourseCount, CertificationCount, JobCategoryCount; // subqueries
}

public class CourseRequest
{
    public int Pkid { get; set; }                                  // IDENTITY: create 忽略，update 定位
    [Required, StringLength(200)] string Title;
    [StringLength(300)] string? OfficialTitle;
    [Required, StringLength(50)]  string CourseId, ProdCourseId;
    [Required, StringLength(100)] string FriendlyUrl;
    int DisplayOrder;
    [Required] short? PartnerPkid;
    short? CourseGroupPkid;
    [Required] byte? PublishStatusPkid;
    [Required] DateOnly? ScheduleOn, ScheduleOff;
    [Range(0, short.MaxValue)] short Hour;
    [Range(0, 999999999)] decimal ListPrice;
    [Range(0, 99999999.9)] decimal LearningCredit;
    [StringLength(500)] Material, Target; [StringLength(4000)] Objective, Prerequisites, Note, OtherInfo;
    string? Outline, TowardCertOrExam;                             // nvarchar(max)
    bool CanRepeat;
}

public class CourseQuery
{
    public string? Keyword { get; set; }
    public short? PartnerPkid { get; set; }
    public short? CourseGroupPkid { get; set; }
    public byte? PublishStatusPkid { get; set; }
    public bool? CanRepeat { get; set; }
    public DateOnly? ScheduleOnFrom, ScheduleOnTo, ScheduleOffFrom, ScheduleOffTo;
}
```

### SQL — SELECT

```sql
SELECT c.pkid AS Pkid, c.Title, c.OfficialTitle, c.CourseId, c.ProdCourseId, c.FriendlyUrl, c.DisplayOrder,
       c.ScheduleOn, c.ScheduleOff, c.Hour, c.ListPrice, c.LearningCredit,
       c.Material, c.Objective, c.Target, c.Prerequisites, c.Outline, c.TowardCertOrExam, c.Note, c.OtherInfo, c.CanRepeat,
       (SELECT COUNT(*) FROM dbo.CourseFAQ x WHERE x.Course_pkid = c.pkid)             AS FaqCount,
       (SELECT COUNT(*) FROM dbo.CourseRelatedLink x WHERE x.Course_pkid = c.pkid)     AS RelatedLinkCount,
       (SELECT COUNT(*) FROM dbo.HotCourse x WHERE x.Course_pkid = c.pkid)             AS HotCourseCount,
       (SELECT COUNT(*) FROM dbo.CourseInCertification x WHERE x.Course_pkid = c.pkid) AS CertificationCount,
       (SELECT COUNT(*) FROM dbo.CourseJobCategories x WHERE x.Course_pkid = c.pkid)   AS JobCategoryCount,
       p.pkid AS Pkid,  p.Name,               -- splitOn Pkid → PartnerLookup
       g.pkid AS Pkid,  g.Description,        -- → CourseGroupLookup?  (LEFT JOIN)
       s.pkid AS Pkid,  s.Description         -- → PublishStatusLookup
FROM dbo.Course c
INNER JOIN dbo.Partner p        ON p.pkid = c.Partner_pkid
LEFT  JOIN dbo.CourseGroup g    ON g.pkid = c.CourseGroup_pkid
INNER JOIN dbo.PublishStatus s  ON s.pkid = c.PublishStatus_pkid
ORDER BY c.DisplayOrder ASC, c.pkid DESC
```

### SQL — INSERT / UPDATE

```sql
INSERT INTO dbo.Course (Title, OfficialTitle, CourseId, ProdCourseId, FriendlyUrl, DisplayOrder, Partner_pkid, CourseGroup_pkid,
    PublishStatus_pkid, ScheduleOn, ScheduleOff, Hour, ListPrice, LearningCredit, Material, Objective, Target, Prerequisites,
    Outline, TowardCertOrExam, Note, OtherInfo, CanRepeat)
VALUES (@Title, ..., @CanRepeat);
SELECT CAST(SCOPE_IDENTITY() AS int);

UPDATE dbo.Course SET Title = @Title, ..., CanRepeat = @CanRepeat WHERE pkid = @Pkid;
```

### SQL — DELETE

`DELETE FROM dbo.Course WHERE pkid = @Pkid;`（Controller 先檢查五個子表筆數，> 0 回 409）

### Special Column Notes

- `date` → `DateOnly`（Dapper handler 已於 Program.cs 註冊）；JSON 為 `yyyy-MM-dd`。
- `decimal(9,0)` / `decimal(9,1)` → `decimal`；TS `number`。
- `Hour` 是 SQL 保留字之一但可作欄位名，仍以 `c.Hour` 引用。
- 無 `nchar` 欄位，不需要 RTRIM。
- 專案目前沒有 RowAudit 機制，故不寫入稽核記錄（與既有實體一致）。
- 可空文字欄位空白／純空白字串存成 NULL。

---

## Frontend Notes

Files under `features/courses/`: `course-list`、`course-detail`、`course-form`、`course.model.ts`、`course.service.ts`。
Routes: `/courses`、`/courses/new`、`/courses/:id`、`/courses/:id/edit`。
Sidebar: 既有群組 **課程管理 Course** — `課程 Course`，icon `pi pi-graduation-cap`（僅修改 `app.ts`）。

### List columns

主代碼 | 顯示順序 | 簡介代碼 | 科目代碼 | 課程名稱 | 原廠 (`partner.name`) | 課程群組 (`courseGroup.description`) | 上架狀態 (`publishStatus.description`) | 上架日期 | 下架日期 | 時數 | 定價 | 點數 | 允許重聽 | 操作 (檢視 / 編輯 / 刪除)

- 表格寬，外層可水平捲動；FK 欄位以巢狀欄位排序（`partner.name` 等）。
- 定價 `#,##0`、點數 1 位小數、允許重聽以「是／否」標籤顯示、課程群組為空顯示空白。
- 預設排序 `displayOrder` ASC（伺服器端為 `DisplayOrder ASC, pkid DESC`）。

### Delete Confirmation Message

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.title}」？
```
`p-confirmdialog`，title 需 HTML escape。409 → toast「此課程仍有常見問題、相關連結、熱門課程、認證或職務類別資料，無法刪除」。

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `course-list-filters` | Last query filter values |
| `course-list-sort` | `{ field, order }` |
| `course-list-page` | `{ first, rows }` |

### Filter drawer

- 關鍵字 (`pInputText`, placeholder 課程名稱、簡介代碼、科目代碼、友善網址)
- 原廠 (`p-select`, appendTo body, showClear)
- 課程群組 (`p-select`)
- 上架狀態 (`p-select`)
- 允許重聽 (`p-select`: 是／否)
- 上架日期 起／迄 (`p-datepicker`)
- 下架日期 起／迄 (`p-datepicker`)

### Form layout（reactive form，`forkJoin` 載入三個 lookup + 編輯時的課程）

**課程資料**：課程名稱*、官方課程名稱、簡介代碼*、科目代碼*、友善網址*（皆 `pInputText`）、顯示順序*（`p-inputnumber`）、原廠*（`p-select`）、課程群組（`p-select` showClear，可選「無」）、上架狀態*（`p-select`）、允許重聽（`p-toggleswitch`）

**上架與價格**：上架日期*、下架日期*（`p-datepicker`，ISO 字串 ↔ `Date` 轉換）、時數*、定價*、點數*（`p-inputnumber`，點數 1 位小數）

**課程內容**：教材、課程目標、適合對象、先備條件、課程大綱、對應認證／考試、備註、其他資訊（`pTextarea`）

主代碼為 IDENTITY，表單不顯示。純空白視為缺漏。`p-toolbar`／按鈕列沿用既有 `page-header` 樣式。

### Detail page

三張卡片：課程資料（含原廠／課程群組／上架狀態連結）、上架與價格、課程內容；另一張「關聯資料」卡片顯示五個筆數。

---

## Tests

- Backend: `FakeCourseRepository`（於 `CmsApiFactory` 替換）+ `CoursesEndpointTests`：list 排序（DisplayOrder ASC, pkid DESC）、camelCase JSON 與巢狀物件、keyword（trim／不分大小寫／無符合）、各 FK／bool／日期區間篩選、get（found／404／非法 id 400）、create（201 + IDENTITY 忽略 body pkid／必填 400／過長 400／FK 不存在 400／CourseGroup 可空）、update（200／404／400）、delete（204／409 被參照／404）。
- Frontend: `course.service.spec.ts`、`course-list.spec.ts`、`course-detail.spec.ts`、`course-form.spec.ts`（render、必填驗證、日期轉換、trim、create／update、404／400 處理、query string 預設篩選）。

---

## Files to create / modify

| Side | File | Action |
|------|------|--------|
| API | `Models/Course.cs`, `CourseRequest.cs`, `CourseQuery.cs` | Create |
| API | `Repositories/ICourseRepository.cs`, `CourseRepository.cs` | Create |
| API | `Controllers/CoursesController.cs` | Create |
| API | `Program.cs` | Modify |
| Tests | `Fakes/FakeCourseRepository.cs`, `CoursesEndpointTests.cs` | Create |
| Tests | `CmsApiFactory.cs` | Modify |
| NG | `features/courses/**` (model, service, list, detail, form + specs) | Create |
| NG | `app.routes.ts`, `app.ts` | Modify |
