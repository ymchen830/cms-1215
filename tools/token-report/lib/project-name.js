'use strict';
const path = require('node:path');
const { execFileSync } = require('node:child_process');

function git(cwd, args) {
  try {
    return execFileSync('git', args, {
      cwd,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'ignore'],
      timeout: 5000,
      windowsHide: true,
    }).trim();
  } catch {
    return ''; // not a git repo, no such remote, or git not installed
  }
}

/** "https://host/owner/name.git", "git@host:owner/name.git", "C:/repos/name" -> "name" */
function repoNameFromUrl(url) {
  const last = url.replace(/[\\/]+$/, '').split(/[\\/:]/).pop() || '';
  return last.replace(/\.git$/i, '');
}

/**
 * The project a session belongs to: the repo name of cwd's git remote (origin, or else the
 * first remote), so the same project is grouped together on every machine. Falls back to the
 * cwd folder name when cwd is not in a git repo or the repo has no remote.
 */
function projectName(cwd) {
  const remotes = git(cwd, ['remote']).split(/\r?\n/).filter(Boolean);
  const remote = remotes.includes('origin') ? 'origin' : remotes[0];
  if (remote) {
    const name = repoNameFromUrl(git(cwd, ['remote', 'get-url', remote]));
    if (name) return name;
  }
  return path.basename(path.resolve(cwd));
}

module.exports = { projectName };
