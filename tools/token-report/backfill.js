#!/usr/bin/env node
'use strict';
// Resends past Claude Code sessions to the CMS API (fills days the SessionEnd hook missed).
// Usage and exit codes: docs/token-report-hook.md, "補報過去的用量".
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { backfill } = require('./lib/backfill');
const { projectName, remoteRepoName } = require('./lib/project-name');

const logFile = process.env.CMS_TOKEN_REPORT_LOG || path.join(os.homedir(), '.claude', 'cms-token-report.log');

function log(line) {
  try {
    fs.mkdirSync(path.dirname(logFile), { recursive: true });
    fs.appendFileSync(logFile, new Date().toISOString() + ' backfill ' + line + os.EOL);
  } catch {
    // the terminal still shows it
  }
}

backfill({
  argv: process.argv.slice(2),
  env: process.env,
  fetch: globalThis.fetch,
  projectName,
  remoteRepoName,
  log,
  out: (line) => console.log(line),
  defaultProjectsDir: path.join(os.homedir(), '.claude', 'projects'),
})
  .then((code) => {
    process.exitCode = code;
  })
  .catch((err) => {
    console.error('failed: ' + (err && err.message));
    process.exitCode = 1;
  });
