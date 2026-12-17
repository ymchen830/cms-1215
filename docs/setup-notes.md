# Setup notes

One-time environment setup for the CMS repo. Day-to-day rules live in [CLAUDE.md](../CLAUDE.md).

## Prerequisites
- .NET SDK 9
- Node.js + npm (Angular CLI 20 is a dev dependency; `npx ng` works without a global install)
- SQL Server Express, default instance name `SQLEXPRESS`
- Chrome (Karma runs the client tests in it)

## Database
1. Create an empty database named `CMS` on `.\SQLEXPRESS`.
2. Run the scripts in `database/`. Each begins with `USE [CMS]`.
   - The scripts are per-subsystem exports and **overlap**: `AppRole`, `AppUser`, `AppUserRole` and `SysConfig` are in both `auth.sql` and `admin.sql`; `Partner`, `PartnerCourseGroup`, `PublishStatus` and `TrainingCenter` are in both `course.sql` and `promotion.sql`. A second `CREATE TABLE` for the same table fails, so skip or ignore the duplicates.
   - Run `menu.sql` after `auth.sql` or `admin.sql` (it references `AppRole`). It creates the sidebar menu tables and the initial menu; without it the sidebar shows 選單載入失敗. Create the `User` role first so it gets its default menu items; if it was created later, run the last `INSERT` in `menu.sql` (into `AppRoleMenuItem`) on its own.
   - `menu.sql` contains Chinese text in UTF-8. With `sqlcmd`, add `-f 65001`.
   - Run `agent.sql` after `auth.sql` or `admin.sql` (it references `AppUser`). It creates `AgentTokenSession`, where `POST /api/agent-token-sessions` stores Claude Code token usage reports. That endpoint takes the `X-Api-Key` header instead of a JWT; set the key in `AgentTokenReport:ApiKey` (empty = every report is refused) with user secrets or the environment variable `AgentTokenReport__ApiKey`, never in a committed file: this repo is public.
3. The connection string is `ConnectionStrings:DefaultConnection` in `src/CMS.API/appsettings.json` (Windows authentication, `Server=.\SQLEXPRESS;Database=CMS`). Override it locally with user secrets or an environment variable rather than committing a different server.

## Token usage report hook
- To have your Claude Code sessions report their token usage to CMS, install the user-level `SessionEnd` hook: see [token-report-hook.md](token-report-hook.md).

## API
- `dotnet restore src/CMS.sln`, then `dotnet run --project src/CMS.API`.
- The single launch profile (`http`) listens on http://localhost:5000 and opens Swagger at `/swagger`.
- CORS allows any loopback origin on any port, so the Angular dev server needs no extra configuration.
- `src/CMS.API/CMS.API.http` has sample requests.

## Client
- `cd src/CMS.NG && npm install`, then `npm start` (http://localhost:4200).
- The API URL is `http://localhost:5000/api` in both `src/environments/environment.ts` and `environment.development.ts`; the production value still needs to be set before any real deployment.
- The app was scaffolded with Angular CLI 20.3; `src/CMS.NG/README.md` is the stock CLI readme.

## Tests
- `dotnet test src/CMS.sln` needs no database: `CmsApiFactory` replaces the repositories with in-memory fakes.
- `npm test` starts Karma in watch mode; add `-- --watch=false --browsers=ChromeHeadless` for a single headless run.
