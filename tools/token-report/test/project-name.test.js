const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { execFileSync } = require('node:child_process');
const { projectName } = require('../lib/project-name');

function tempDir(name) {
  const dir = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'token-report-')), name);
  fs.mkdirSync(dir);
  return dir;
}
const git = (cwd, ...args) => execFileSync('git', args, { cwd, stdio: 'ignore' });

test('project is the repo name of the origin remote (https url)', () => {
  const dir = tempDir('local-checkout');
  git(dir, 'init', '-q');
  git(dir, 'remote', 'add', 'origin', 'https://github.com/acme/widgets.git');
  assert.equal(projectName(dir), 'widgets');
});

test('project is the repo name of the remote from a subfolder, with an scp-style url', () => {
  const dir = tempDir('another-name');
  git(dir, 'init', '-q');
  git(dir, 'remote', 'add', 'origin', 'git@github.com:acme/gadgets.git');
  const sub = path.join(dir, 'src', 'app');
  fs.mkdirSync(sub, { recursive: true });
  assert.equal(projectName(sub), 'gadgets');
});

test('a repo whose only remote is not origin still uses that remote', () => {
  const dir = tempDir('checkout');
  git(dir, 'init', '-q');
  git(dir, 'remote', 'add', 'upstream', 'https://example.com/team/tools-repo');
  assert.equal(projectName(dir), 'tools-repo');
});

test('a git repo with no remote uses the folder name', () => {
  const dir = tempDir('scratch-repo');
  git(dir, 'init', '-q');
  assert.equal(projectName(dir), 'scratch-repo');
});

test('a folder that is not a git repo uses the folder name', () => {
  const dir = tempDir('plain-folder');
  assert.equal(projectName(dir), 'plain-folder');
});
