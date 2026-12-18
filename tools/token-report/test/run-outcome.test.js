const { test } = require('node:test');
const assert = require('node:assert/strict');
const path = require('node:path');
const { run } = require('../lib/run');

const fixtures = path.join(__dirname, 'fixtures');
const env = { CMS_API_URL: 'http://localhost:5000', CMS_API_KEY: 'k', CMS_USER_ID: 'u1' };
const input = (o = {}) => JSON.stringify({
  session_id: 'sess-fixture-1',
  transcript_path: path.join(fixtures, 'full', 'sess-fixture-1.jsonl'),
  cwd: __dirname,
  ...o,
});
const deps = (fetchImpl) => ({
  env,
  projectName: () => 'widgets',
  log: () => {},
  fetch: async () => (fetchImpl ? fetchImpl() : new Response(null, { status: 204 })),
});

test("run returns 'sent' after a 2xx answer", async () => {
  assert.equal(await run(input(), deps()), 'sent');
});

test("run returns 'no-usage' for a session without tokens", async () => {
  const stdin = input({ session_id: 'sess-empty', transcript_path: path.join(fixtures, 'no-usage', 'sess-empty.jsonl') });
  assert.equal(await run(stdin, deps()), 'no-usage');
});

test("run returns 'skipped' for a missing env var or incomplete hook input", async () => {
  assert.equal(await run(input(), { ...deps(), env: { ...env, CMS_USER_ID: ' ' } }), 'skipped');
  assert.equal(await run(JSON.stringify({ session_id: 'x' }), deps()), 'skipped');
});

test("run returns 'failed' for a refused report, a network error or bad stdin", async () => {
  assert.equal(await run(input(), deps(() => new Response('no', { status: 401 }))), 'failed');
  assert.equal(await run(input(), deps(() => { throw new TypeError('fetch failed'); })), 'failed');
  assert.equal(await run('not json', deps()), 'failed');
});
