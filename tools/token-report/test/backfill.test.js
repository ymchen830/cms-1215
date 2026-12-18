const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { execFileSync } = require('node:child_process');
const { backfill, backfillProjectName, daysAgoStart, parseDay } = require('../lib/backfill');
const { projectName, remoteRepoName } = require('../lib/project-name');

const fixture = fs.readFileSync(path.join(__dirname, 'fixtures', 'full', 'sess-fixture-1.jsonl'), 'utf8');
const empty = fs.readFileSync(path.join(__dirname, 'fixtures', 'no-usage', 'sess-empty.jsonl'), 'utf8');
const env = { CMS_API_URL: 'http://localhost:5000', CMS_API_KEY: 'k', CMS_USER_ID: 'u1' };

/** A projects folder: { 'folder/session.jsonl': { cwd, body, mtime } }. */
function projectsDir(files) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'token-backfill-'));
  for (const [rel, { cwd, body = fixture, mtime }] of Object.entries(files)) {
    const file = path.join(root, rel);
    fs.mkdirSync(path.dirname(file), { recursive: true });
    const first = cwd === undefined ? '' : JSON.stringify({ type: 'system', cwd }) + '\n';
    fs.writeFileSync(file, first + body);
    if (mtime) fs.utimesSync(file, mtime, mtime);
  }
  return root;
}

function harness(argv, { fetchImpl, envOverride, now } = {}) {
  const calls = [];
  const out = [];
  const logged = [];
  return {
    calls,
    out,
    logged,
    go: () =>
      backfill({
        argv,
        env: envOverride || env,
        fetch: async (url, init) => {
          calls.push(JSON.parse(init.body));
          return fetchImpl ? fetchImpl() : new Response(null, { status: 204 });
        },
        projectName: () => 'widgets',
        remoteRepoName: () => '',
        log: (l) => logged.push(l),
        out: (l) => out.push(l),
        defaultProjectsDir: path.join(os.tmpdir(), 'definitely-not-here-' + process.pid),
        now: now && (() => now),
      }),
  };
}

test('sends every session file, counts outcomes and exits 0', async () => {
  const dir = projectsDir({
    'a/s1.jsonl': { cwd: __dirname },
    'b/s2.jsonl': { cwd: __dirname },
    'b/s3.jsonl': { cwd: __dirname, body: empty },
    'b/s4.jsonl': { body: fixture },
  });
  fs.mkdirSync(path.join(dir, 'b', 's2', 'subagents'), { recursive: true }); // a session folder is not a session
  const h = harness(['--projects-dir', dir]);
  assert.equal(await h.go(), 0);
  assert.deepEqual(h.calls.map((c) => c.sessionId).sort(), ['s1', 's2']);
  assert.equal(h.calls[0].project, 'widgets');
  assert.equal(h.out.at(-1), 'sent 2, no usage 1, skipped 1, failed 0');
  assert.ok(h.logged.some((l) => /s4: skipped: transcript has no cwd/.test(l)));
});

test('a refused session makes the exit code 1', async () => {
  const dir = projectsDir({ 'a/s1.jsonl': { cwd: __dirname } });
  const h = harness(['--projects-dir', dir], { fetchImpl: () => new Response('x', { status: 409 }) });
  assert.equal(await h.go(), 1);
  assert.equal(h.out.at(-1), 'sent 0, no usage 0, skipped 0, failed 1');
});

test('--since skips files last changed before that Taipei day', async () => {
  const dir = projectsDir({
    'a/old.jsonl': { cwd: __dirname, mtime: new Date('2026-12-14T15:59:00Z') }, // 12-14 23:59 Taipei
    'a/new.jsonl': { cwd: __dirname, mtime: new Date('2026-12-14T16:00:00Z') }, // 12-15 00:00 Taipei
  });
  const h = harness(['--since', '2026-12-15', '--projects-dir', dir]);
  assert.equal(await h.go(), 0);
  assert.deepEqual(h.calls.map((c) => c.sessionId), ['new']);
});

test('--dry-run lists what would be sent without env vars or network', async () => {
  const dir = projectsDir({ 'a/s1.jsonl': { cwd: __dirname } });
  const h = harness(['--dry-run', '--projects-dir', dir], { envOverride: {} });
  assert.equal(await h.go(), 0);
  assert.equal(h.calls.length, 0);
  assert.match(h.out.join('\n'), /s1: would send project widgets, dates 2026-01-01/);
  assert.equal(h.out.at(-1), 'dry run: would send 1, no usage 0, skipped 0, failed 0');
});

test('missing env vars exit 2 before anything is sent', async () => {
  const dir = projectsDir({ 'a/s1.jsonl': { cwd: __dirname } });
  const h = harness(['--projects-dir', dir], { envOverride: { CMS_API_URL: 'http://x' } });
  assert.equal(await h.go(), 2);
  assert.equal(h.calls.length, 0);
  assert.match(h.out[0], /CMS_API_KEY, CMS_USER_ID/);
  assert.match(h.logged[0], /CMS_API_KEY, CMS_USER_ID/); // a scheduled run has only the log
});

test('--days N keeps files changed since the start of the Taipei day N - 1 days ago', async () => {
  const dir = projectsDir({
    'a/old.jsonl': { cwd: __dirname, mtime: new Date('2026-12-15T15:59:00Z') }, // 12-15 23:59 Taipei
    'a/new.jsonl': { cwd: __dirname, mtime: new Date('2026-12-15T16:00:00Z') }, // 12-16 00:00 Taipei
  });
  // 2026-12-17 16:30 UTC is already 12-18 00:30 in Taipei, so --days 3 starts at 12-16.
  const h = harness(['--days', '3', '--projects-dir', dir], { now: Date.parse('2026-12-17T16:30:00Z') });
  assert.equal(await h.go(), 0);
  assert.deepEqual(h.calls.map((c) => c.sessionId), ['new']);
  assert.equal(h.logged.at(-1), 'sent 1, no usage 0, skipped 0, failed 0'); // the summary reaches the log
});

test('daysAgoStart: --days 1 is today in Taipei', () => {
  const now = Date.parse('2026-12-18T01:00:00Z');
  assert.equal(daysAgoStart(1, now), parseDay('2026-12-18'));
  assert.equal(daysAgoStart(7, now), parseDay('2026-12-12'));
});

for (const [name, argv] of [
  ['an unknown argument', ['--sinse', '2026-12-15']],
  ['a badly formatted --since', ['--since', '2026/12/15']],
  ['an impossible --since date', ['--since', '2026-02-30']],
  ['--days 0', ['--days', '0']],
  ['a fractional --days', ['--days', '1.5']],
  ['--days over a year', ['--days', '367']],
  ['--since together with --days', ['--since', '2026-12-15', '--days', '3']],
  ['a missing projects folder', ['--projects-dir', path.join(os.tmpdir(), 'nope-' + process.pid)]],
]) {
  test(name + ' exits 2 with the usage and sends nothing (also in dry run)', async () => {
    for (const extra of [[], ['--dry-run']]) {
      const h = harness([...argv, ...extra]);
      assert.equal(await h.go(), 2);
      assert.equal(h.calls.length, 0);
      assert.match(h.out.join('\n'), /usage: node tools\/token-report\/backfill\.js/);
    }
  });
}

test('parseDay accepts real days only', () => {
  assert.equal(parseDay('2026-12-15'), Date.parse('2026-12-14T16:00:00Z'));
  assert.equal(parseDay('2026-13-01'), null);
  assert.equal(parseDay('2026-1-1'), null);
});

const git = (cwd, ...args) => execFileSync('git', args, { cwd, stdio: 'ignore' });

test('a deleted worktree inside a repo is named after the repo', () => {
  const repo = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'token-backfill-')), 'checkout');
  fs.mkdirSync(repo);
  git(repo, 'init', '-q');
  git(repo, 'remote', 'add', 'origin', 'https://github.com/acme/cms-1215.git');
  const gone = path.join(repo, '.claude', 'worktrees', 'feature-course-pdf');
  assert.equal(backfillProjectName(gone, { projectName, remoteRepoName }), 'cms-1215');
});

test('a deleted folder outside any repo keeps its own folder name', () => {
  const base = fs.mkdtempSync(path.join(os.tmpdir(), 'token-backfill-'));
  const gone = path.join(base, 'old-stuff', 'gone-folder');
  assert.equal(backfillProjectName(gone, { projectName, remoteRepoName }), 'gone-folder');
});
