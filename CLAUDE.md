# CMS

Course-management back office: ASP.NET Core API + Angular client over SQL Server.
First-time setup: see [docs/setup-notes.md](docs/setup-notes.md).

## Layout
- `src/CMS.API` — .NET 9 Web API, Dapper + Microsoft.Data.SqlClient (no EF)
- `src/CMS.API.Tests` — xUnit; `CmsApiFactory` hosts the API with fake repositories (no DB needed)
- `src/CMS.NG` — Angular 20 + PrimeNG 20 (Aura), standalone lazy-loaded components
- `database/{subsystem}.sql` — schema scripts, the source of truth for tables
- `spec/` — feature specs and code-generation conventions

## Commands
- API: `dotnet run --project src/CMS.API` (http://localhost:5000, Swagger at `/swagger`)
- API tests: `dotnet test src/CMS.sln`
- Client (in `src/CMS.NG`): `npm start` (http://localhost:4200), `npm run build`
- Client tests: `npm test -- --watch=false --browsers=ChromeHeadless`

## Building a feature
1. Write `spec/{table}.spec.md` from `spec/feature-spec.template.md` (examples: `spec/sample*.spec.md`).
2. Read and follow `spec/code-gen.convention.md`.
3. Copy the `AppRoles` / `AppUsers` implementation on both sides.

## Rules
- Backend per table: `Models/{Table}.cs`, `{Table}Request.cs`, `{Table}Query.cs`; `I{Table}Repository` + `{Table}Repository`; `{Table}sController` at `/api/{plural}`. Register the repository in `Program.cs`.
- `PUT` takes pkid from the body; search is `POST /api/{plural}/query`; FK dropdowns use `/api/lookups/{plural}`.
- SQL: parameterized Dapper only, SQL text always a `const` (search filters as `(@X IS NULL OR ...)`, see `AppRoleRepository.QuerySql`); `RTRIM()` every `nchar` column; `date`/`time` map to `DateOnly`/`TimeOnly`.
- Every new repository needs a fake in `CMS.API.Tests/Fakes`, swapped in `CmsApiFactory`, plus endpoint tests.
- Frontend per table: `features/{table-plural}/` with `{table}-list`, `-detail`, `-form`, `{table}.model.ts`, `{table}.service.ts`; add routes in `app.routes.ts`.
- The sidebar menu lives in the database (`MenuGroup`, `MenuItem`, `AppRoleMenuItem`), never in the client. Add a new feature's entry page to the initial menu in `database/menu.sql`, and `INSERT` it into existing databases. Menus only decide what is shown: an Admin-only feature still needs `adminGuard` on its routes and `[Authorize(Roles = AuthRoles.Admin)]` on its controller.
- UI text is Traditional Chinese, using the labels in the spec's Localization section.
- API base URL comes from `environment.apiUrl`.

## Working with the user
- 回覆一律使用繁體中文（台灣用語）；程式碼識別名稱、檔案路徑與指令保持原樣。談到「語言」時是指回覆語言，除非使用者要求，否則不要因此修改程式碼。
- 這是教育訓練課程專案：prompt 多半是老師事先寫好、學員直接貼上的，學員不一定理解內容。
- 每次完成任務後，用淺顯的繁體中文簡要講解：做了哪些修改、為什麼這樣做、相關檔案在哪裡、涉及的概念（例如 Repository、Controller、路由）。講重點、不冗長。

## Agent skills

### Issue tracker

Issues and specs live in GitHub Issues (`ymchen830/cms-1215`, public), via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default triage labels, plus `spec` for spec tickets. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.
