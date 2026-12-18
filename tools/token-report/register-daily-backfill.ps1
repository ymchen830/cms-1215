<#
.SYNOPSIS
  Registers (or removes) a Windows scheduled task that runs backfill.js once a day.

.DESCRIPTION
  The SessionEnd hook sends each session once and never retries, so a day the API was off is missing until a backfill
  resends it. This task runs "node backfill.js --days <Days>" every day for the current user, so missed sessions are
  sent before Claude Code deletes old transcripts (about 30 days). Resending a session replaces it, so overlapping runs
  are safe.

  - Runs only while you are signed in (no password is stored), hidden (conhost --headless), and catches up after a
    missed start (the PC was off).
  - Reads CMS_API_URL, CMS_API_KEY and CMS_USER_ID from your user environment variables, like the hook.
  - Every run writes its result to ~/.claude/cms-token-report.log (lines starting with "backfill"). The task's
    "Last Run Result" is always 0 because of the hidden console, so read the log instead.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools/token-report/register-daily-backfill.ps1
  powershell -ExecutionPolicy Bypass -File tools/token-report/register-daily-backfill.ps1 -At 18:00 -Days 14
  powershell -ExecutionPolicy Bypass -File tools/token-report/register-daily-backfill.ps1 -Unregister
#>
[CmdletBinding()]
param(
  # Daily start time (24-hour, local time). Pick a time when the CMS API is usually running.
  [ValidatePattern('^([01]?\d|2[0-3]):[0-5]\d$')]
  [string] $At = '12:30',

  # How many Taipei days back each run resends. 7 covers a week the API or the PC was off.
  [ValidateRange(1, 30)]
  [int] $Days = 7,

  [switch] $Unregister
)

$ErrorActionPreference = 'Stop'
$taskName = 'CMS Token Report Backfill'

if ($Unregister) {
  if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
    Write-Host "Removed scheduled task '$taskName'."
  } else {
    Write-Host "Scheduled task '$taskName' does not exist."
  }
  return
}

$node = (Get-Command node -ErrorAction SilentlyContinue).Source
if (-not $node) { throw 'node was not found on PATH. Install Node.js 20 or later first.' }

$script = Join-Path $PSScriptRoot 'backfill.js'
if (-not (Test-Path $script)) { throw "backfill.js not found next to this script: $script" }

$missing = @('CMS_API_URL', 'CMS_API_KEY', 'CMS_USER_ID') |
  Where-Object { -not [Environment]::GetEnvironmentVariable($_, 'User') }
if ($missing) {
  Write-Warning ("User environment variable(s) not set: " + ($missing -join ', ') +
    ". The task will run but log 'missing environment variable' until they are set (docs/token-report-hook.md, step 1).")
}

$arguments = "--headless `"$node`" `"$script`" --days $Days"
$action = New-ScheduledTaskAction -Execute 'conhost.exe' -Argument $arguments -WorkingDirectory $PSScriptRoot
$trigger = New-ScheduledTaskTrigger -Daily -At $At
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
  -ExecutionTimeLimit (New-TimeSpan -Minutes 30) -MultipleInstances IgnoreNew
$principal = New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive

Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal `
  -Description "Resends the last $Days days of Claude Code sessions to the CMS API (tools/token-report/backfill.js)." `
  -Force | Out-Null

Write-Host "Registered '$taskName': every day at $At, node backfill.js --days $Days."
Write-Host "Run it now:   Start-ScheduledTask -TaskName '$taskName'"
Write-Host "Results:      ~/.claude/cms-token-report.log (lines starting with 'backfill')"
Write-Host "Remove it:    powershell -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Unregister"
