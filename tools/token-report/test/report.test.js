const { test } = require('node:test');
const assert = require('node:assert/strict');
const path = require('node:path');
const { buildReport } = require('../lib/report');

const fixtures = path.join(__dirname, 'fixtures');

test('report splits a session by Taipei date and model, counts each message once and includes subagents', () => {
  const report = buildReport({
    sessionId: 'sess-fixture-1',
    userId: 'u1',
    project: 'widgets',
    transcriptPath: path.join(fixtures, 'full', 'sess-fixture-1.jsonl'),
  });

  assert.deepEqual(report, {
    sessionId: 'sess-fixture-1',
    userId: 'u1',
    project: 'widgets',
    items: [
      // msg_A: two lines (23:59:58 and 00:00:01 Taipei), counted once on the first line's date
      { usageDate: '2026-01-01', model: 'claude-opus-5-5', inputTokens: 10, outputTokens: 200, cacheWriteTokens: 300, cacheWrite1hTokens: 300, cacheReadTokens: 5000 },
      // msg_B: 16:05Z = 00:05 Taipei the next day
      { usageDate: '2026-01-02', model: 'claude-opus-5-5', inputTokens: 20, outputTokens: 50, cacheWriteTokens: 100, cacheWrite1hTokens: 0, cacheReadTokens: 6000 },
      // msg_C (main, no cache_creation breakdown) + msg_D (subagent)
      { usageDate: '2026-01-02', model: 'claude-sonnet-5-5', inputTokens: 12, outputTokens: 110, cacheWriteTokens: 400, cacheWrite1hTokens: 250, cacheReadTokens: 3000 },
    ],
  });
});

test('a response whose lines repeat with different output_tokens counts the largest, on the first line\'s date', () => {
  const report = buildReport({
    sessionId: 'sess-growing',
    userId: 'u1',
    project: 'widgets',
    transcriptPath: path.join(fixtures, 'growing-output', 'sess-growing.jsonl'),
  });

  assert.deepEqual(report.items, [
    // msg_G: output 5, 80, 120 (23:59:59, 00:00:10, 00:00:20 Taipei) -> 120 on 2026-01-01
    { usageDate: '2026-01-01', model: 'claude-opus-5-5', inputTokens: 10, outputTokens: 120, cacheWriteTokens: 0, cacheWrite1hTokens: 0, cacheReadTokens: 1000 },
    // msg_H: output 300 then 40 -> 300 on 2026-01-02
    { usageDate: '2026-01-02', model: 'claude-opus-5-5', inputTokens: 7, outputTokens: 300, cacheWriteTokens: 0, cacheWrite1hTokens: 0, cacheReadTokens: 1000 },
  ]);
});

test('a session with no usage gives no report', () => {
  const report = buildReport({
    sessionId: 'sess-empty',
    userId: 'u1',
    project: 'widgets',
    transcriptPath: path.join(fixtures, 'no-usage', 'sess-empty.jsonl'),
  });
  assert.equal(report, null);
});
