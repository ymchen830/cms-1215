'use strict';
const { buildReport } = require('./report');

const REQUIRED_ENV = ['CMS_API_URL', 'CMS_API_KEY', 'CMS_USER_ID'];
const HTTP_TIMEOUT_MS = 10000; // stays well inside the hook timeout set in settings.json

/** text without the trailing characters that are in chars (a loop, not a regex: no backtracking) */
function trimEnd(text, chars) {
  let end = text.length;
  while (end > 0 && chars.includes(text[end - 1])) end--;
  return text.slice(0, end);
}

/** "http://host:5000", "http://host:5000/" or "http://host:5000/api" -> the report endpoint */
function endpoint(apiUrl) {
  const base = trimEnd(apiUrl.trim(), '/').replace(/\/api$/i, '');
  return base + '/api/agent-token-sessions';
}

/**
 * Handles one SessionEnd hook call. Never throws: every outcome, good or bad, becomes one
 * log line, because the hook must not disturb Claude Code.
 * deps: { env, fetch, projectName(cwd), log(line) }
 * Returns the outcome: 'sent', 'no-usage', 'skipped' (missing env var or hook input) or 'failed'.
 * The hook ignores it; backfill.js counts it.
 */
async function run(stdinText, { env, fetch, projectName, log }) {
  let sessionId = '?';
  try {
    const missing = REQUIRED_ENV.filter((name) => !(env[name] || '').trim());
    if (missing.length) {
      log('skipped: missing environment variable ' + missing.join(', '));
      return 'skipped';
    }

    const input = JSON.parse(stdinText);
    sessionId = input.session_id;
    if (!sessionId || !input.transcript_path || !input.cwd) {
      log('skipped: hook input lacks session_id, transcript_path or cwd');
      return 'skipped';
    }

    const report = buildReport({
      sessionId,
      userId: env.CMS_USER_ID.trim(),
      project: projectName(input.cwd),
      transcriptPath: input.transcript_path,
    });
    if (!report) {
      log('session ' + sessionId + ': no token usage, nothing sent');
      return 'no-usage';
    }

    const response = await fetch(endpoint(env.CMS_API_URL), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Api-Key': env.CMS_API_KEY.trim() },
      body: JSON.stringify(report),
      signal: AbortSignal.timeout(HTTP_TIMEOUT_MS),
    });
    if (response.ok) {
      log('session ' + sessionId + ': sent ' + report.items.length + ' item(s), HTTP ' + response.status);
      return 'sent';
    } else {
      const detail = await response.text().catch(() => '');
      log('session ' + sessionId + ': API refused the report, HTTP ' + response.status + ' ' + detail.slice(0, 500));
      return 'failed';
    }
  } catch (err) {
    const cause = err && err.cause ? ' (' + (err.cause.code || err.cause.message) + ')' : '';
    log('session ' + sessionId + ': failed: ' + (err && err.message ? err.message : String(err)) + cause);
    return 'failed';
  }
}

module.exports = { run, endpoint, REQUIRED_ENV };
