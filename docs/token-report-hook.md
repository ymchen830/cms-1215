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

## What is reported
- **Project**: the repo name of the session folder's git remote (`origin`, else the first remote), e.g. `https://github.com/<owner>/cms-1215.git` → `cms-1215`. Outside a git repo, or in a repo without a remote, the folder name.
- **Per Taipei date × model**: `inputTokens`, `outputTokens`, `cacheWriteTokens` (all cache writes), `cacheWrite1hTokens` (the 1-hour part of the cache writes) and `cacheReadTokens`. A response written over several transcript lines is counted once, on the date of its first line (if its lines disagree on `output_tokens`, the largest is used).
- Not counted: Claude Code's internal background calls that leave no assistant line in the transcript, so totals can be slightly below Claude Code's own cost figure.

## Development
```
cd tools/token-report
npm test
```
`lib/report.js` builds the report from transcript files, `lib/project-name.js` names the project, `lib/run.js` handles one hook call (env vars, HTTP, logging) with its I/O passed in, and `report-token-usage.js` wires them to stdin, `fetch` and the log file. The fixtures in `test/fixtures` are synthetic.
