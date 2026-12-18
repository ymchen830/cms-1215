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

/** text without the trailing characters that are in chars (a loop, not a regex: no backtracking) */
function trimEnd(text, chars) {
  let end = text.length;
  while (end > 0 && chars.includes(text[end - 1])) end--;
  return text.slice(0, end);
}

/** "https://host/owner/name.git", "git@host:owner/name.git", "C:/repos/name" -> "name" */
function repoNameFromUrl(url) {
  const last = trimEnd(url, '\\/').split(/[\\/:]/).pop() || '';
  return last.replace(/\.git$/i, '');
}

/** The repo name of cwd's git remote (origin, or else the first remote); '' when there is none. */
function remoteRepoName(cwd) {
  const remotes = git(cwd, ['remote']).split(/\r?\n/).filter(Boolean);
  const remote = remotes.includes('origin') ? 'origin' : remotes[0];
  return remote ? repoNameFromUrl(git(cwd, ['remote', 'get-url', remote])) : '';
}

/**
 * The project a session belongs to: the repo name of cwd's git remote (origin, or else the
 * first remote), so the same project is grouped together on every machine. Falls back to the
 * cwd folder name when cwd is not in a git repo or the repo has no remote.
 */
function projectName(cwd) {
  return remoteRepoName(cwd) || path.basename(path.resolve(cwd));
}

module.exports = { projectName, remoteRepoName };
