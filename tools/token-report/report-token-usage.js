#!/usr/bin/env node
'use strict';
// Claude Code SessionEnd hook: reports this session's token usage to the CMS API.
// Install: docs/token-report-hook.md. Writes nothing to stdout/stderr and always exits 0;
// what happened goes to a local log file (CMS_TOKEN_REPORT_LOG, default ~/.claude/cms-token-report.log).
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { run } = require('./lib/run');
const { projectName } = require('./lib/project-name');

const logFile = process.env.CMS_TOKEN_REPORT_LOG || path.join(os.homedir(), '.claude', 'cms-token-report.log');

function log(line) {
  try {
    fs.mkdirSync(path.dirname(logFile), { recursive: true });
    fs.appendFileSync(logFile, new Date().toISOString() + ' ' + line + os.EOL);
  } catch {
    // nowhere left to report to; stay silent
  }
}

function readStdin() {
  return new Promise((resolve) => {
    let text = '';
    process.stdin.setEncoding('utf8');
    process.stdin.on('data', (chunk) => (text += chunk));
    process.stdin.on('end', () => resolve(text));
    process.stdin.on('error', () => resolve(text));
  });
}

readStdin()
  .then((stdinText) => run(stdinText, { env: process.env, fetch: globalThis.fetch, projectName, log }))
  .catch((err) => log('failed: ' + (err && err.message)))
  .finally(() => {
    process.exitCode = 0;
  });
