'use strict';
// Backfill: resends every session transcript under ~/.claude/projects through the same run()
// the SessionEnd hook uses. The API replaces a resent session, so running it twice is safe.
const fs = require('node:fs');
const path = require('node:path');
const { run, REQUIRED_ENV } = require('./run');
const { buildReport } = require('./report');

const USAGE =
  'usage: node tools/token-report/backfill.js [--since YYYY-MM-DD | --days N] [--dry-run] [--projects-dir <path>]';

const DAY_MS = 24 * 3600 * 1000;
const TAIPEI_MS = 8 * 3600 * 1000;
/** The largest --days: a year, far beyond the ~30 days Claude Code keeps transcripts. */
const MAX_DAYS = 366;

class ArgumentError extends Error {}

/** YYYY-MM-DD that names a real calendar day, else null. */
function parseDay(text) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(text || '')) return null;
  const ms = Date.parse(text + 'T00:00:00+08:00'); // the start of that day in Taipei
  if (Number.isNaN(ms)) return null;
  // Date.parse rolls 2026-02-30 over to March: reject a day that did not survive the round trip.
  return new Date(ms + 8 * 3600 * 1000).toISOString().slice(0, 10) === text ? ms : null;
}

/** The start (ms) of the Taipei day days - 1 days before the Taipei day of nowMs: --days 1 is today, --days 7 the last week. */
function daysAgoStart(days, nowMs) {
  const today = new Date(nowMs + TAIPEI_MS).toISOString().slice(0, 10);
  return parseDay(today) - (days - 1) * DAY_MS;
}

/** { sinceMs, dryRun, projectsDir } from the command-line arguments; throws ArgumentError. nowMs is for --days. */
function parseArgs(argv, defaultProjectsDir, nowMs = Date.now()) {
  const options = { sinceMs: null, dryRun: false, projectsDir: defaultProjectsDir };
  let rangeArg = null;
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === '--dry-run') {
      options.dryRun = true;
    } else if (arg === '--since' || arg === '--days' || arg === '--projects-dir') {
      const value = argv[++i];
      if (value === undefined) throw new ArgumentError(arg + ' needs a value');
      if (arg === '--projects-dir') {
        options.projectsDir = value;
        continue;
      }
      if (rangeArg) throw new ArgumentError('use either --since or --days, not both');
      rangeArg = arg;
      if (arg === '--since') {
        options.sinceMs = parseDay(value);
        if (options.sinceMs === null) throw new ArgumentError('--since must be a real date as YYYY-MM-DD, got ' + value);
      } else {
        const days = /^\d+$/.test(value) ? Number(value) : NaN;
        if (!(days >= 1 && days <= MAX_DAYS)) {
          throw new ArgumentError('--days must be a whole number from 1 to ' + MAX_DAYS + ', got ' + value);
        }
        options.sinceMs = daysAgoStart(days, nowMs);
      }
    } else {
      throw new ArgumentError('unknown argument ' + arg);
    }
  }
  let isDir = false;
  try {
    isDir = fs.statSync(options.projectsDir).isDirectory();
  } catch {
    // reported below
  }
  if (!isDir) throw new ArgumentError('projects folder not found: ' + options.projectsDir);
  return options;
}

/** Every <projectsDir>/<folder>/<session id>.jsonl changed on or after sinceMs, oldest first. */
function sessionFiles(projectsDir, sinceMs) {
  const files = [];
  for (const folder of fs.readdirSync(projectsDir, { withFileTypes: true })) {
    if (!folder.isDirectory()) continue;
    const dir = path.join(projectsDir, folder.name);
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
      if (!entry.isFile() || !entry.name.endsWith('.jsonl')) continue;
      const transcriptPath = path.join(dir, entry.name);
      const mtimeMs = fs.statSync(transcriptPath).mtimeMs;
      if (sinceMs !== null && mtimeMs < sinceMs) continue;
      files.push({ sessionId: entry.name.slice(0, -'.jsonl'.length), transcriptPath, mtimeMs });
    }
  }
  return files.sort((a, b) => a.mtimeMs - b.mtimeMs);
}

/** The cwd of the first transcript line that has one, or null. */
function transcriptCwd(transcriptPath) {
  for (const line of fs.readFileSync(transcriptPath, 'utf8').split(/\r?\n/)) {
    if (!line.includes('"cwd"')) continue;
    try {
      const entry = JSON.parse(line);
      if (entry && typeof entry.cwd === 'string' && entry.cwd.trim()) return entry.cwd;
    } catch {
      // a partly written line
    }
  }
  return null;
}

/**
 * The project of a session folder that may since have been deleted (a merged worktree, say):
 * when cwd is gone, the repo name of the nearest existing ancestor, if git finds a remote there;
 * otherwise the folder name of cwd, as the hook would have named it.
 */
function backfillProjectName(cwd, { projectName, remoteRepoName, exists = fs.existsSync }) {
  if (exists(cwd)) return projectName(cwd);
  let dir = path.resolve(cwd);
  while (path.dirname(dir) !== dir) {
    dir = path.dirname(dir);
    if (exists(dir)) return remoteRepoName(dir) || path.basename(path.resolve(cwd));
  }
  return path.basename(path.resolve(cwd));
}

/**
 * Runs a backfill and returns the exit code: 0 done, 1 some sessions failed, 2 bad arguments or
 * missing environment variables (nothing sent).
 * deps: { argv, env, fetch, projectName, remoteRepoName, log(line) (log file), out(line) (terminal), defaultProjectsDir,
 *         now() (optional, for --days) }
 */
async function backfill(deps) {
  const { env, out } = deps;
  let options;
  try {
    options = parseArgs(deps.argv, deps.defaultProjectsDir, deps.now ? deps.now() : Date.now());
  } catch (err) {
    if (!(err instanceof ArgumentError)) throw err;
    out('error: ' + err.message);
    out(USAGE);
    return 2;
  }

  if (!options.dryRun) {
    // Logged too: a scheduled run has no terminal, so the log file is the only place this shows.
    const missing = REQUIRED_ENV.filter((name) => !(env[name] || '').trim());
    if (missing.length) {
      const line = 'error: missing environment variable ' + missing.join(', ') + ' (see docs/token-report-hook.md); nothing sent';
      out(line);
      deps.log(line);
      return 2;
    }
  }

  const nameProject = (cwd) => backfillProjectName(cwd, deps);
  const counts = { sent: 0, 'no-usage': 0, skipped: 0, failed: 0 };
  const both = (line) => {
    out(line);
    deps.log(line);
  };

  for (const { sessionId, transcriptPath } of sessionFiles(options.projectsDir, options.sinceMs)) {
    let cwd;
    try {
      cwd = transcriptCwd(transcriptPath);
    } catch (err) {
      both('session ' + sessionId + ': skipped: transcript unreadable (' + err.message + ')');
      counts.skipped++;
      continue;
    }
    if (!cwd) {
      both('session ' + sessionId + ': skipped: transcript has no cwd');
      counts.skipped++;
      continue;
    }

    if (options.dryRun) {
      const project = nameProject(cwd);
      let report = null;
      try {
        report = buildReport({ sessionId, userId: '-', project, transcriptPath });
      } catch (err) {
        out('session ' + sessionId + ': would fail: ' + err.message);
        counts.failed++;
        continue;
      }
      if (!report) {
        out('session ' + sessionId + ': no token usage');
        counts['no-usage']++;
        continue;
      }
      const dates = [...new Set(report.items.map((i) => i.usageDate))].join(', ');
      out('session ' + sessionId + ': would send project ' + project + ', dates ' + dates);
      counts.sent++;
      continue;
    }

    const stdinText = JSON.stringify({ session_id: sessionId, transcript_path: transcriptPath, cwd });
    const outcome = await run(stdinText, { env, fetch: deps.fetch, projectName: nameProject, log: both });
    counts[outcome in counts ? outcome : 'failed']++;
  }

  const summary =
    (options.dryRun ? 'dry run: would send ' : 'sent ') + counts.sent + ', no usage ' + counts['no-usage'] +
    ', skipped ' + counts.skipped + ', failed ' + counts.failed;
  out(summary);
  if (!options.dryRun) deps.log(summary);
  return counts.failed > 0 ? 1 : 0;
}

module.exports = { backfill, parseArgs, parseDay, daysAgoStart, sessionFiles, transcriptCwd, backfillProjectName, USAGE };
