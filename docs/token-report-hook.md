# Token usage report hook

`tools/token-report/report-token-usage.js` is a Claude Code `SessionEnd` hook. Each time a Claude Code session ends, in any project, it reads that session's transcript (subagent transcripts included), sums the tokens per Taipei date (UTC+8) and model, and sends one report to `POST /api/agent-token-sessions`. Resending a session (for example after `/resume`) replaces what the API stored for it.

The script never disturbs Claude Code: it writes nothing to the screen and always exits 0. What happened (sent, nothing to send, or why it failed) is appended to a local log file, by default `~/.claude/cms-token-report.log`.

## Requirements
- Node.js 20 or later on `PATH` (the same Node used for `src/CMS.NG`). The script has no npm dependencies, so no `npm install` is needed.
- `git` on `PATH` (used to name the project; without it the folder name is used).
- A CMS API with `agent.sql` applied and `AgentTokenReport:ApiKey` set (see [setup-notes.md](setup-notes.md)), and an active `AppUser` whose UserId you report as.

## 1. Set the environment variables
| Variable | Meaning | Example (placeholder) |
|---|---|---|
| `CMS_API_URL` | Base URL of the CMS API, without `/api` | `http://localhost:5000` |
| `CMS_API_KEY` | The value of `AgentTokenReport:ApiKey` on that API | `<your-api-key>` |
| `CMS_USER_ID` | Your UserId in CMS (`dbo.AppUser`) | `<your-user-id>` |
| `CMS_TOKEN_REPORT_LOG` | Optional: log file path | `~/.claude/cms-token-report.log` (default) |

Windows (PowerShell, user-level, persists):
```powershell
[Environment]::SetEnvironmentVariable('CMS_API_URL', 'http://localhost:5000', 'User')
[Environment]::SetEnvironmentVariable('CMS_API_KEY', '<your-api-key>', 'User')
[Environment]::SetEnvironmentVariable('CMS_USER_ID', '<your-user-id>', 'User')
```
macOS / Linux: add `export CMS_API_URL=http://localhost:5000` (and the other two) to your shell profile.

The hook inherits Claude Code's environment, so close every terminal and start Claude Code again after setting them. Never commit the key: this repo is public.

## 2. Register the hook in your user settings
Add this to `~/.claude/settings.json` (`C:\Users\<you>\.claude\settings.json` on Windows). User-level settings apply to every project, so you only do this once. If the file already has a `hooks` object, add the `SessionEnd` entry to it instead of replacing it.

```json
{
  "hooks": {
    "SessionEnd": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "node",
            "args": ["C:/path/to/cms/tools/token-report/report-token-usage.js"],
            "timeout": 30
          }
        ]
      }
    ]
  }
}
```

- Replace the path with the **absolute** path of the script in your clone. Forward slashes work on Windows too, and with `args` a path containing spaces needs no quotes.
- Keep `"timeout"`: Claude Code gives `SessionEnd` hooks only 1.5 seconds by default, which is too short for a network call. A hook's own `timeout` (in seconds, at most 60) raises that budget. The script gives up on the API after 10 seconds.

## 3. Check it
1. Start Claude Code in any folder, send one prompt, then exit (`/exit`).
2. Look at the last line of `~/.claude/cms-token-report.log`. Expect `session <id>: sent N item(s), HTTP 204`.
3. In CMS, the session appears under 系統管理 › Agent Token 用量.

Common log lines:
| Log line | Fix |
|---|---|
| `skipped: missing environment variable ...` | Set the variable, then restart Claude Code from a new terminal. |
| `failed: fetch failed (ECONNREFUSED)` | The API is not running at `CMS_API_URL`. |
| `API refused the report, HTTP 401` | `CMS_API_KEY` does not match `AgentTokenReport:ApiKey`. |
| `API refused the report, HTTP 400 ...` | Usually `CMS_USER_ID` is not an active CMS user; the response text follows. |
| `no token usage, nothing sent` | The session made no model calls. Normal. |

## 4. 補報過去的用量（backfill）
hook 只在 session 結束時送一次，失敗了也不會重試（API 沒開、key 不對、環境變數沒設）。這種情況下，資料庫就會缺那幾天。`backfill.js` 會把本機 `~/.claude/projects` 下的所有對話紀錄重送一次。API 收到同一個 session 時會整批覆蓋，所以重複執行是安全的。

```
node tools/token-report/backfill.js --dry-run                 # 只列出會送哪些 session、哪些日期，不呼叫 API
node tools/token-report/backfill.js                           # 全部重送
node tools/token-report/backfill.js --since 2026-12-15        # 只送該日（台北時間）之後有修改的對話紀錄
node tools/token-report/backfill.js --days 7                  # 只送最近 7 天（含今天，台北時間）有修改的對話紀錄
node tools/token-report/backfill.js --projects-dir <path>     # 指定其他對話紀錄資料夾
```

- 需要和 hook 相同的三個環境變數（`--dry-run` 除外）。每個人要在自己的電腦上，用自己的 `CMS_USER_ID` 執行。
- `--since` 和 `--days` 只能擇一；`--days` 是 1 到 366 的整數。
- 每個 session 的結果和最後的摘要 `sent N, no usage M, skipped K, failed F` 會印在終端機，也會寫進同一個 log 檔（每行以 `backfill` 開頭）。
- Exit code：`0` 完成；`1` 有 session 送出失敗（修好原因後再跑一次即可）；`2` 參數錯誤或缺環境變數，什麼都沒送。
- 當初的工作資料夾已經刪除時（例如合併後移除的 worktree），會往上找第一個還存在的資料夾：如果那裡是有 remote 的 git repo，就用 repo 名稱當專案名稱，否則沿用原資料夾的名稱。
- Claude Code 會定期清掉舊的對話紀錄（預設約 30 天），已經被清掉的 session 就補不回來了。

## 5. 每天自動補報（排程）
手動補報很容易忘記，而對話紀錄約 30 天後就會被清掉。設定排程後，電腦每天會自動執行一次 `backfill.js --days 7`。重送是安全的，所以每次都重送最近 7 天，就算 API 或電腦關了幾天，下次執行也會補上。

### Windows（工作排程器）
先完成第 1 步的三個使用者環境變數，然後在 repo 根目錄執行：
```powershell
powershell -ExecutionPolicy Bypass -File tools/token-report/register-daily-backfill.ps1                       # 每天 12:30，補最近 7 天
powershell -ExecutionPolicy Bypass -File tools/token-report/register-daily-backfill.ps1 -At 18:00 -Days 14    # 自訂時間與天數
Start-ScheduledTask -TaskName 'CMS Token Report Backfill'                                                        # 立刻跑一次測試
powershell -ExecutionPolicy Bypass -File tools/token-report/register-daily-backfill.ps1 -Unregister           # 移除排程
```
- 工作名稱是 `CMS Token Report Backfill`，只在你登入時執行，不需要存密碼；用 `conhost --headless` 執行，不會跳出視窗。
- 錯過時間（例如當時沒開機）會在下次開機登入後補跑。
- 時間要選 CMS API 通常有在跑的時段；API 沒開的那天會記錄 `failed: fetch failed (ECONNREFUSED)`，隔天會再補。
- 結果看 log 檔裡以 `backfill` 開頭的行，最後一行是摘要。工作排程器的「上次執行結果」因為隱藏視窗的關係永遠是 0，不代表成功。
- repo 搬了位置，或換了 Node 的安裝路徑，要重新執行一次註冊指令。

### macOS / Linux（cron）
`crontab -e` 加一行（路徑換成你的 clone；cron 不會讀 shell profile，所以三個環境變數要寫在這一行）：
```
30 12 * * * CMS_API_URL=http://localhost:5000 CMS_API_KEY=<your-api-key> CMS_USER_ID=<your-user-id> /usr/local/bin/node /path/to/cms/tools/token-report/backfill.js --days 7 >/dev/null 2>&1
```

## What is reported
- **Project**: the repo name of the session folder's git remote (`origin`, else the first remote), e.g. `https://github.com/<owner>/cms-1215.git` → `cms-1215`. Outside a git repo, or in a repo without a remote, the folder name.
- **Per Taipei date × model**: `inputTokens`, `outputTokens`, `cacheWriteTokens` (all cache writes), `cacheWrite1hTokens` (the 1-hour part of the cache writes) and `cacheReadTokens`. A response written over several transcript lines is counted once, on the date of its first line (if its lines disagree on `output_tokens`, the largest is used).
- Not counted: Claude Code's internal background calls that leave no assistant line in the transcript, so totals can be slightly below Claude Code's own cost figure.

## Development
```
cd tools/token-report
npm test
```
`backfill.js` resends past transcripts (`lib/backfill.js`), `register-daily-backfill.ps1` schedules it on Windows, `lib/report.js` builds the report from transcript files, `lib/project-name.js` names the project, `lib/run.js` handles one hook call (env vars, HTTP, logging) with its I/O passed in, and `report-token-usage.js` wires them to stdin, `fetch` and the log file. The fixtures in `test/fixtures` are synthetic.
