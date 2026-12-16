# App Insights 整合計畫（v2）

> 狀態：草案，待確認後實作｜分支：`worktree-feat+app-insights` → PR 目標 `develop`｜更新：2026-12-16
> 執行手冊：[runbook.md](./runbook.md)
>
> v2 修正：(1) 後端 distro 1.5.0 起預設只取樣 5 traces/sec，現在明確設定取樣；(2) 沒有 connection string 時呼叫 `UseAzureMonitor()` 會在啟動時丟例外，所以改成有條件註冊，測試也要明確清空；(3) 更正 environment 檔對應（`environment.ts` 是 **production**）；(4) Angular plugin 的 peer deps 是 `>=15`，相容 Angular 20，v1 寫不相容是錯的，選型理由已改寫；(5) 加入 Microsoft.Data.SqlClient 7.x 相容性 spike。

---

## 1. 目標與範圍

| 範圍 | 收集內容 |
|---|---|
| **CMS.API**（.NET 9） | Request、SQL dependency（Dapper → Microsoft.Data.SqlClient）、未處理例外、`ILogger` 日誌（Warning 以上）、標準 metrics、Live Metrics |
| **CMS.NG**（Angular 20） | Page view（以路由樣板命名）、未處理 JS 例外、對 API 的 XHR/fetch dependency |
| **關聯** | W3C Trace Context（`traceparent`）：一次前端操作可在 Portal 看到 browser → API → SQL 的完整鏈路 |

**不在範圍：** 使用者身分追蹤（目前沒有登入機制）、自訂商業事件、IaC（Bicep/Terraform）、CI/CD 建置。這些列為後續項目，見 §8。

**硬性原則：沒有 connection string 就完全停用。** 本機開發、單元測試、離線環境的行為和現在一模一樣。

---

## 2. 現況（已查證）

| 項目 | 現況 | 對本案的影響 |
|---|---|---|
| `src/CMS.API/Program.cs` | minimal hosting；沒有例外處理中介軟體；CORS 只允許 loopback | 要加 telemetry 註冊和 `UseExceptionHandler`；上線前要擴充 CORS |
| `CMS.API.csproj` | net9.0、Dapper 2.1.100、**Microsoft.Data.SqlClient 7.1.2** | 要驗證 distro 內建的 SqlClient instrumentation 能不能抓到 MDS 7.x（§6 風險 1） |
| 程式中的 `ILogger` | **沒有任何使用** | 例外由 exception handler 記錄；初期只靠自動收集 |
| `appsettings*.json` | 只有連線字串和 Logging | 新增 `ApplicationInsights` 區段 |
| `CMS.API.Tests` | xUnit + `CmsApiFactory : WebApplicationFactory<Program>`，repository 都換成 fakes | factory 要強制清空 connection string，避免開發機的環境變數讓測試送出遙測 |
| `CMS.NG/src/app/app.config.ts` | `provideBrowserGlobalErrorListeners()`、`provideHttpClient()`；沒有 ErrorHandler 或 interceptor | 新增 `provideTelemetry()` |
| environments | `environment.ts`（**production: true**，`angular.json` 預設組態）、`environment.development.ts`（由 fileReplacements 替換）；兩者 apiUrl 都寫死 `localhost:5000` | 新增 `appInsightsConnectionString`；正式環境的注入方式要和部署流程一起決定（§6 風險 3） |
| 各頁面錯誤處理 | 元件裡用 `subscribe({ error })` 搭配 MessageService toast | HTTP 錯誤已由 SDK 的 dependency 追蹤收集，不改既有 UI |
| CI/CD、IaC | 沒有 | runbook 用 `az` CLI 手動建立資源 |
| 本機 SDK | dotnet 10.0.302（可建置 net9.0） | — |

---

## 3. 技術選型

### 3.1 後端：`Azure.Monitor.OpenTelemetry.AspNetCore` 1.6.0（2026-07 GA）
- Microsoft 對 ASP.NET Core 建議的做法；經典的 `Microsoft.ApplicationInsights.AspNetCore` 不採用。
- 內建 ASP.NET Core、HttpClient、**SqlClient（vendored）** instrumentation，加上 Live Metrics 和標準 metrics。
- 要注意的預設行為：
  - **預設取樣是 rate-limited 5 traces/sec**（1.5.0 起）。我們的流量低，改成 `SamplingRatio = 1.0, TracesPerSecond = null`，可由設定調整。
  - 沒有 connection string 時呼叫 `UseAzureMonitor()` 會丟例外 → 有條件註冊。
  - SDK stats 預設開啟（送內部統計給 Microsoft），可用 `APPLICATIONINSIGHTS_SDKSTATS_DISABLED=true` 關閉，由團隊決定。
  - SQL 命令文字預設不收集，維持不收集。

### 3.2 前端：`@microsoft/applicationinsights-web` 3.4.x 加上自寫的薄封裝（建議）
| 選項 | 優點 | 缺點 |
|---|---|---|
| **A. 自寫薄封裝（建議）** | 用 **路由樣板**（`app-users/:id`）命名 page view，避免 ID 分散統計；可 **lazy import SDK**，停用時連 bundle 都不載入；容易寫 no-op 測試 | 要自己寫約 80 行 |
| B. `@microsoft/applicationinsights-angularplugin-js` 15.4.x | 官方套件，peer deps `>=15`，相容 Angular 20 | page view 用實際 URL 命名；SDK 必須 eager 載入；多一個依賴 |

---

## 4. 設計

### 4.1 設定鍵

| 層 | 設定 | 預設（repo 內） | 正式來源 |
|---|---|---|---|
| API | `ApplicationInsights:ConnectionString` | `""` | 環境變數 `ApplicationInsights__ConnectionString`（App Service 設定 / Key Vault reference） |
| API | `ApplicationInsights:SamplingRatio` | `1.0` | 同上 |
| API | `ApplicationInsights:EnableLiveMetrics` | `true` | 同上 |
| NG | `environment.appInsightsConnectionString` | `''` | 建置時替換或執行時 `config.json`（待決，§6） |

Connection string 不算機密（前端本來就會公開），但 **repo 不放實際值**，以免 dev/prod 資料混在一起。

### 4.2 後端

**新增 `Infrastructure/TelemetryExtensions.cs`**
```csharp
public static IServiceCollection AddCmsTelemetry(this IServiceCollection services, IConfiguration config)
{
    var section = config.GetSection("ApplicationInsights");
    var cs = section["ConnectionString"];
    if (string.IsNullOrWhiteSpace(cs)) return services;          // 停用：完全不註冊

    services.AddOpenTelemetry()
        .ConfigureResource(r => r.AddService("cms-api"))           // → cloud_RoleName
        .UseAzureMonitor(o =>
        {
            o.ConnectionString  = cs;
            o.SamplingRatio     = section.GetValue("SamplingRatio", 1.0f);
            o.TracesPerSecond   = null;                            // 停用 1.5.0 起的預設 rate limit
            o.EnableLiveMetrics = section.GetValue("EnableLiveMetrics", true);
        });
    return services;
}
```
> 只讀 `ApplicationInsights:ConnectionString`，不靠 distro 自動讀 `APPLICATIONINSIGHTS_CONNECTION_STRING`，讓「開或關」只由一個鍵決定。

**`Program.cs`**
- `builder.Services.AddCmsTelemetry(builder.Configuration);`
- `builder.Services.AddProblemDetails();`、`app.UseExceptionHandler();`，放在 `UseCors` 之前。未處理例外會回傳 RFC 7807 的 500 並記錄到 ILogger，進而成為 App Insights 的 exception。
- CORS policy 加上 `.WithExposedHeaders("traceresponse")`（選用）。`AllowAnyHeader` 已經允許 `traceparent` 和 `tracestate`。

**相容性**
- `AppUsersController` 裡既有的 `try/catch (DefaultPasswordConfigurationException)` 不受影響。
- 目前前端沒有解析 500 的 body，換成 ProblemDetails 不會影響 UI。實作時用 grep 再確認一次。

### 4.3 前端

新增 `src/app/core/telemetry/`：

| 檔案 | 責任 |
|---|---|
| `telemetry.service.ts` | `init()`：connection string 為空就 return（no-op）；否則 `await import('@microsoft/applicationinsights-web')`，設定 `distributedTracingMode: W3C`、`enableCorsCorrelation: true`、`correlationHeaderDomains: [apiHost]`、`disableFetchTracking: false`、`enableAutoRouteTracking: false`，並用 telemetry initializer 設定 `ai.cloud.role = 'cms-ng'`。對外提供 `trackPageView / trackException / trackEvent`；初始化完成前的呼叫先排隊或丟棄 |
| `telemetry-error-handler.ts` | `implements ErrorHandler`：先呼叫 `trackException`，再交給預設的 `console.error`，不改變現有行為 |
| `route-tracking.ts` | 監聽 `NavigationEnd`，從 `ActivatedRouteSnapshot` 組出路由樣板（如 `app-users/:id/edit`）作為 page name，實際 URL 放在 `uri` |
| `provide-telemetry.ts` | `provideTelemetry()` = `provideAppInitializer(init)` + `{ provide: ErrorHandler, useClass: TelemetryErrorHandler }` + 路由追蹤 |

- `app.config.ts`：加入 `provideTelemetry()`。
- `environment.ts` 和 `environment.development.ts`：新增 `appInsightsConnectionString: ''`。
- `correlationHeaderDomains` 從 `environment.apiUrl` 解析 host，避免把 `traceparent` 送到第三方網域。

### 4.4 隱私與資料治理
- **不收集**：request/response body、SQL 命令文字、密碼、token、Authorization header。
- AppUser 密碼相關 API 只透過 body 傳密碼，URL 不帶；實作時檢查所有 controller 的路由和 query，確認 URL 裡沒有敏感值。
- 前端 page view 用路由樣板命名，URL 裡的 ID 只出現在 `uri` 欄位。
- 不設定 `authenticatedUserContext`，等有登入機制再評估，且只送內部 ID。
- 資料保留：Log Analytics workspace 保留 30 天（可調整）。

---

## 5. 實作階段與工作拆解

| 階段 | 內容 | 產出 | 驗收 |
|---|---|---|---|
| **0. Spike**（0.5h） | 在 dev 資源上確認 distro 1.6.0 能抓到 MDS 7.1.2 的 SQL dependency | 結論寫回本文件 §6 | Portal 看得到 `SQL` 類型的 dependency |
| **1. Azure 資源**（0.5h） | 每個環境建立 Log Analytics 和 App Insights | connection strings | runbook §A |
| **2. 後端**（2–3h） | 套件、`TelemetryExtensions`、ProblemDetails、Program.cs、appsettings | commit 1 | `dotnet test` 全綠 |
| **3. 後端測試**（1h） | 見 §5.1 | 同 commit 1 | 同上 |
| **4. 前端**（2–3h） | 套件、`core/telemetry/*`、app.config、environments | commit 2 | `ng build`（兩種組態）和 `ng test` 全綠 |
| **5. 前端測試**（1h） | 見 §5.1 | 同 commit 2 | 同上 |
| **6. 端對端驗證**（1h） | runbook §D、§E | 驗證截圖或 KQL 結果 | §7 的完成定義 |
| **7. 告警與文件**（1h） | runbook §F；README 補上設定說明 | commit 3 | — |

### 5.1 測試計畫
**後端（xUnit）**
- `CmsApiFactory` 用 `builder.UseSetting("ApplicationInsights:ConnectionString", "")` 強制停用。
- `TelemetryExtensionsTests`：沒有 connection string → 不註冊 `TracerProvider`；有假的 connection string（`InstrumentationKey=00000000-...;IngestionEndpoint=http://localhost`）→ 有註冊，且建置不丟例外。
- `ExceptionHandlingTests`：用測試專用的 fake repository 丟例外 → 回應 500，`Content-Type: application/problem+json`。
- 既有 endpoint 測試全部維持綠燈。

**前端（Karma / Jasmine）**
- `TelemetryService`：connection string 為空時 `init` 和 `track*` 都不丟例外，也不載入 SDK。
- `TelemetryErrorHandler`：會呼叫 `trackException`，也會呼叫 `console.error`（spy）。
- 路由樣板組字：`app-users/:id/edit` 等案例。

---

## 6. 風險與待決事項

| # | 項目 | 影響 | 處理 / 需決策者 |
|---|---|---|---|
| 1 | Distro 內建的 SqlClient instrumentation 對 **Microsoft.Data.SqlClient 7.x** 的支援還沒確認 | 可能看不到 SQL dependency | 階段 0 spike；不行的話另外加 `OpenTelemetry.Instrumentation.SqlClient`（prerelease）並呼叫 `AddSqlClientInstrumentation` |
| 2 | Azure 訂閱、命名、區域，以及有沒有現成的 workspace | 阻擋階段 1 | **需要你或 infra 負責人提供** |
| 3 | 沒有 CI/CD，前端正式環境的 connection string（和 apiUrl）怎麼注入還沒定 | 正式環境前端沒有遙測 | 建議：執行時讀 `/assets/config.json`，同一份 build 可部署到多個環境。**需要決定** |
| 4 | 正式環境 CORS 只允許 loopback | 上線後前端連不到 API，關聯也會失效 | 與本案分開處理，但列入上線檢查 |
| 5 | 成本 | 低流量下費用很低 | workspace daily cap 1 GB；需要時調低 SamplingRatio |
| 6 | SDK stats 預設開啟 | 會送內部統計給 Microsoft | **需要決定**要不要用環境變數關閉 |
| 7 | 廣告攔截器會擋前端遙測 | 前端資料偏少 | 接受；不視為缺陷 |

---

## 7. 完成定義
- [ ] 有和沒有 connection string 兩種情況下，API 和 NG 都能啟動，既有測試全綠，新測試全綠。
- [ ] Portal 的 Application Map 上看得到 `cms-ng` → `cms-api` → SQL。
- [ ] 在 Transaction search 挑一筆前端 AJAX，可以看到同一個 `operation_Id` 的 request 和 SQL dependency。
- [ ] 刻意觸發的前端例外和後端 500 都出現在 Failures 頁面。
- [ ] 敏感資料抽查 KQL（runbook §E）沒有結果。
- [ ] 失敗率、回應時間兩則告警已建立，且測試通知成功。

## 8. 後續（不在本案）
- Bicep 化 Azure 資源和告警；CI/CD 注入設定。
- 登入完成後加上使用者情境（內部 ID）。
- 自訂商業事件（例如課程發佈）和 Workbook 儀表板。
