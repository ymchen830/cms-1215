# App Insights Runbook（v2）

> 對應計畫：[plan.md](./plan.md)。指令以 **PowerShell** 為主；`<...>` 是要替換的值。
> 所有指令都在 worktree 根目錄 `C:\dev\cms\.claude\worktrees\feat+app-insights` 執行。

## 0. 前置條件
- Azure CLI 2.60 以上（`az version`）、有權限在目標訂閱建立資源群組。
- .NET SDK（本機是 10.0.302，可建置 net9.0）、Node / npm（符合 Angular 20 的需求）。
- 本機 SQL Server Express 上有 `CMS` 資料庫（端對端驗證要用）。

---

## A. 建立 Azure 資源（每個環境 dev / test / prod 各一組）

```powershell
az login
az account set --subscription <subscription-id>
az extension add --name application-insights --upgrade

$envName = "dev"                       # dev | test | prod
$rg  = "rg-cms-$envName"
$loc = "<region>"                      # 例如 eastasia / japaneast
$law = "law-cms-$envName"
$ai  = "appi-cms-$envName"

az group create -n $rg -l $loc
az monitor log-analytics workspace create -g $rg -n $law -l $loc --retention-time 30
az monitor log-analytics workspace update -g $rg -n $law --quota 1    # 每日上限 1 GB

$lawId = az monitor log-analytics workspace show -g $rg -n $law --query id -o tsv
az monitor app-insights component create --app $ai -g $rg -l $loc `
  --kind web --application-type web --workspace $lawId

$cs = az monitor app-insights component show --app $ai -g $rg --query connectionString -o tsv
$cs   # 記錄到該環境的設定來源；不要 commit
```

**檢查點：** Portal → `appi-cms-<env>` → Overview 有 Connection String。

---

## B. 階段 0：SqlClient 相容性 spike（約 30 分鐘）

目的：確認 distro 能不能抓到 Microsoft.Data.SqlClient 7.1.2 的查詢。

1. 先做完 §C 的步驟 1 到 3（只需要後端部分）。
2. 用 dev 的 connection string 啟動 API（見 §E.1），呼叫任何查詢 API，例如 `GET http://localhost:5000/api/partners`。
3. 2 到 5 分鐘後在 Logs 執行：
   ```kusto
   dependencies | where timestamp > ago(15m) and cloud_RoleName == "cms-api"
   | summarize count() by type, target
   ```
4. **有 `type == "SQL"`** → 通過，在 plan.md §6 #1 記下結論。
   **沒有** → 加上後備做法，再重新驗證：
   ```powershell
   dotnet add src/CMS.API package OpenTelemetry.Instrumentation.SqlClient --prerelease
   ```
   然後在 `TelemetryExtensions` 補上 `.WithTracing(t => t.AddSqlClientInstrumentation())`。

---

## C. 後端實作

```powershell
dotnet add src/CMS.API package Azure.Monitor.OpenTelemetry.AspNetCore --version 1.6.0
```

1. 新增 `src/CMS.API/Infrastructure/TelemetryExtensions.cs`（內容見 plan §4.2）。
2. `src/CMS.API/appsettings.json` 新增：
   ```json
   "ApplicationInsights": {
     "ConnectionString": "",
     "SamplingRatio": 1.0,
     "EnableLiveMetrics": true
   }
   ```
3. `src/CMS.API/Program.cs`：
   - 在 `AddControllers()` 附近加 `builder.Services.AddCmsTelemetry(builder.Configuration);` 和 `builder.Services.AddProblemDetails();`
   - 在 `app.UseSwagger()` 之前加 `app.UseExceptionHandler();`
4. `src/CMS.API.Tests/CmsApiFactory.cs`：在 `ConfigureWebHost` 開頭加 `builder.UseSetting("ApplicationInsights:ConnectionString", "");`
5. 新增 `TelemetryExtensionsTests.cs`、`ExceptionHandlingTests.cs`（plan §5.1）。
6. 驗證：
   ```powershell
   dotnet build src/CMS.API
   dotnet test  src/CMS.API.Tests
   ```
   **檢查點：** 全部通過；沒有設定 connection string 時，`dotnet run` 的啟動 log 沒有任何 Azure Monitor 訊息。

---

## D. 前端實作

```powershell
cd src/CMS.NG
npm i @microsoft/applicationinsights-web@^3.4.8
```

1. `src/environments/environment.ts`、`environment.development.ts` 新增 `appInsightsConnectionString: ''`。
2. 建立 `src/app/core/telemetry/` 下的四個檔案（plan §4.3）。
3. `src/app/app.config.ts` 的 providers 加入 `provideTelemetry()`。
4. 新增 spec（plan §5.1）。
5. 驗證：
   ```powershell
   npx ng build                                  # production（environment.ts）
   npx ng build --configuration development
   npx ng test --watch=false --browsers=ChromeHeadless
   ```
   **檢查點：** 建置成功；production bundle 的 initial chunk **不含** App Insights SDK（因為是 lazy import），可從 build 輸出的 Lazy chunk 清單確認。

---

## E. 本機端對端驗證（dev 資源）

### E.1 啟動 API（connection string 只放在當前 shell，不寫入檔案）
```powershell
$env:ApplicationInsights__ConnectionString = "<dev connection string>"
dotnet run --project src/CMS.API --launch-profile http
```

### E.2 啟動前端
- 暫時把 `environment.development.ts` 的 `appInsightsConnectionString` 填成 dev 的值。
- **驗證完要還原**（`git checkout -- src/CMS.NG/src/environments`），commit 前用 `git diff` 確認。
```powershell
cd src/CMS.NG; npm start      # http://localhost:4200
```

### E.3 操作腳本
1. 依序進入：使用者列表 → 某位使用者明細 → 編輯 → 返回，產生 page view 和 AJAX。
2. 用查詢 drawer 做一次篩選（POST `/query`，產生 SQL dependency）。
3. 後端錯誤：用 Swagger 打一個會失敗的請求，例如先停掉 SQL Server 服務再呼叫列表 API，觸發 500。
4. 前端錯誤：在 DevTools console 執行 `setTimeout(() => { throw new Error('ai-smoke-test') })`。
5. 在 Portal → Live Metrics 立即確認有 request；其他資料等 2 到 5 分鐘。

### E.4 KQL 驗證
```kusto
// 1) 兩個 role 都有資料
union requests, pageViews, dependencies, exceptions
| where timestamp > ago(30m)
| summarize count() by cloud_RoleName, itemType

// 2) Page view 以路由樣板命名（不應看到實際 ID）
pageViews | where timestamp > ago(30m) | summarize count() by name

// 3) 端對端鏈路
let op = toscalar(dependencies
    | where timestamp > ago(30m) and cloud_RoleName == "cms-ng" and target has "localhost:5000"
    | top 1 by timestamp | project operation_Id);
union requests, dependencies
| where operation_Id == op
| project timestamp, itemType, cloud_RoleName, name, type, duration, success
| order by timestamp asc
// 預期：cms-ng 的 Ajax/Fetch → cms-api 的 request → cms-api 的 SQL

// 4) 例外
exceptions | where timestamp > ago(30m)
| project timestamp, cloud_RoleName, type, outerMessage, operation_Id

// 5) 敏感資料抽查（預期 0 筆）
union requests, dependencies, traces, exceptions, pageViews
| where timestamp > ago(1d)
| where url has_any ("password","token") or tostring(customDimensions) has_any ("password","token","Authorization")
```

---

## F. 告警

```powershell
az monitor action-group create -g $rg -n ag-cms-$envName --short-name cms$envName `
  --action email ops <ops-mailbox>
$aiId = az monitor app-insights component show --app $ai -g $rg --query id -o tsv
$agId = az monitor action-group show -g $rg -n ag-cms-$envName --query id -o tsv

# API 失敗率：5 分鐘內失敗的 request 超過 5 筆
az monitor metrics alert create -g $rg -n "cms-api-failed-requests" --scopes $aiId `
  --condition "count requests/failed > 5" --window-size 5m --evaluation-frequency 1m `
  --severity 2 --action $agId

# 回應時間：平均 > 2 秒
az monitor metrics alert create -g $rg -n "cms-api-slow-response" --scopes $aiId `
  --condition "avg requests/duration > 2000" --window-size 5m --evaluation-frequency 1m `
  --severity 3 --action $agId
```
**檢查點：** 在 Portal → Action groups → Test 寄一封測試信。

---

## G. 上線檢查清單
- [ ] 目標環境的 `ApplicationInsights__ConnectionString` 已設定（App Service 設定或 Key Vault reference）。
- [ ] 前端正式環境的 connection string 和 apiUrl 已依決議方式注入（plan §6 #3）。
- [ ] 正式環境 CORS 包含前端網域。
- [ ] 已決定 `APPLICATIONINSIGHTS_SDKSTATS_DISABLED`。
- [ ] Workspace daily cap 和保留天數符合預期。
- [ ] 告警已建立，測試通知成功。
- [ ] 上線後 30 分鐘內跑一次 §E.4 的 1、3、5 號查詢。

## H. 疑難排解

| 症狀 | 可能原因 / 檢查 |
|---|---|
| 啟動時丟 `InvalidOperationException`，訊息提到 connection string | 沒有走 `AddCmsTelemetry` 的條件判斷，有人直接呼叫了 `UseAzureMonitor()` |
| 後端完全沒資料 | 環境變數名稱要用**雙底線** `ApplicationInsights__ConnectionString`；防火牆放行 `*.in.applicationinsights.azure.com` 和 `*.livediagnostics.monitor.azure.com`；等 5 分鐘以上 |
| Request 筆數比實際少 | 取樣設定：確認 `TracesPerSecond = null`，以及 `SamplingRatio` |
| 沒有 SQL dependency | 見 §B spike 的後備做法 |
| 前端和 API 沒串起來 | `correlationHeaderDomains` 的 host 和埠號要和 apiUrl 一致；`distributedTracingMode` 是 W3C；瀏覽器 Network 的請求要帶 `traceparent` |
| 前端沒資料 | 廣告攔截器擋了 `/v2/track`；connection string 是否只填在另一個 environment 檔 |
| 測試在開發機送出遙測 | `CmsApiFactory` 的 `UseSetting` 是否生效 |
| 費用異常 | 調低 `SamplingRatio`；檢查 `Logging:LogLevel`；調低 daily cap |

## I. 回復（Rollback）
1. **立即停用（不用重新建置）：** 清空 `ApplicationInsights__ConnectionString` 後重啟 API；前端改回空字串後重新部署（如果採用執行時 config，只要換 config.json）。
2. **移除程式：** revert 本案的 commits，會一併移除 NuGet 和 npm 套件。
3. **刪除資源**（不可逆，會一併刪除遙測資料，執行前確認）：`az group delete -n rg-cms-<env>`
