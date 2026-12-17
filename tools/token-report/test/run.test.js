const { test } = require('node:test');
const assert = require('node:assert/strict');
const path = require('node:path');
const { run } = require('../lib/run');

const fixtures = path.join(__dirname, 'fixtures');
const env = { CMS_API_URL: 'http://localhost:5000/', CMS_API_KEY: 'test-key', CMS_USER_ID: 'u1' };
const hookInput = (overrides = {}) => JSON.stringify({
  session_id: 'sess-fixture-1',
  transcript_path: path.join(fixtures, 'full', 'sess-fixture-1.jsonl'),
  cwd: __dirname,
  hook_event_name: 'SessionEnd',
  reason: 'other',
  ...overrides,
});

function harness(fetchImpl) {
  const calls = [];
  const lines = [];
  return {
    calls,
    lines,
    deps: {
      env,
      projectName: () => 'widgets',
      log: (line) => lines.push(line),
      fetch: async (url, init) => {
        calls.push({ url, init });
        return fetchImpl ? fetchImpl() : new Response(null, { status: 204 });
      },
    },
  };
}

test('posts the report with the api key and logs the result', async () => {
  const h = harness();
  await run(hookInput(), h.deps);

  assert.equal(h.calls.length, 1);
  const { url, init } = h.calls[0];
  assert.equal(url, 'http://localhost:5000/api/agent-token-sessions');
  assert.equal(init.method, 'POST');
  assert.equal(init.headers['X-Api-Key'], 'test-key');
  assert.equal(init.headers['Content-Type'], 'application/json');
  const body = JSON.parse(init.body);
  assert.equal(body.sessionId, 'sess-fixture-1');
  assert.equal(body.userId, 'u1');
  assert.equal(body.project, 'widgets');
  assert.equal(body.items.length, 3);
  assert.match(h.lines.join('\n'), /sess-fixture-1.*204/);
});

test('sends nothing when the session has no usage', async () => {
  const h = harness();
  await run(hookInput({ session_id: 'sess-empty', transcript_path: path.join(fixtures, 'no-usage', 'sess-empty.jsonl') }), h.deps);
  assert.equal(h.calls.length, 0);
});

test('a missing env var is logged and nothing is sent', async () => {
  const h = harness();
  await run(hookInput(), { ...h.deps, env: { ...env, CMS_API_KEY: '' } });
  assert.equal(h.calls.length, 0);
  assert.match(h.lines.join('\n'), /CMS_API_KEY/);
});

test('an unreadable transcript is logged', async () => {
  const h = harness();
  await run(hookInput({ transcript_path: path.join(fixtures, 'missing', 'nope.jsonl') }), h.deps);
  assert.equal(h.calls.length, 0);
  assert.equal(h.lines.length, 1);
});

test('stdin that is not hook json is logged', async () => {
  const h = harness();
  await run('not json', h.deps);
  assert.equal(h.calls.length, 0);
  assert.equal(h.lines.length, 1);
});

test('a non-2xx answer is logged with its status', async () => {
  const h = harness(() => new Response('{"title":"bad"}', { status: 401 }));
  await run(hookInput(), h.deps);
  assert.match(h.lines.join('\n'), /401/);
});

test('a network error is logged, not thrown', async () => {
  const h = harness(() => { throw new TypeError('fetch failed'); });
  await run(hookInput(), h.deps);
  assert.match(h.lines.join('\n'), /fetch failed/);
});
